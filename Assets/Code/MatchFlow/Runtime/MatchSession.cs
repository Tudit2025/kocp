using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.MatchFlow
{
    /// <summary>
    /// Authority-only orchestration. Commands are synchronous, callbacks are never invoked inside mutations.
    /// Scene adapters advance to an authority timestamp BEFORE submitting facts. DrainEvents is a notification
    /// outbox, not a second state owner. Geometry, damage, inventory and spawn operations remain external.
    /// </summary>
    public sealed class MatchSession : IDisposable
    {
        readonly ParticipantRoster roster;
        readonly ScoreLedger scores;
        readonly Queue<FlowEvent> events = new Queue<FlowEvent>();
        long sequence;
        int ringCursor;
        FinishReason? finishReason;
        MatchSnapshot result;
        public string Id { get; }
        public MatchRules Rules { get; }
        public MatchPhase Phase { get; private set; } = MatchPhase.Preparing;
        public BossPhase Boss { get; private set; } = BossPhase.Locked;
        public long ElapsedMilliseconds { get; private set; }
        public bool Running => Phase == MatchPhase.ResourceContest || Phase == MatchPhase.Occupancy;
        public MatchSnapshot Result => result;
        public MatchSnapshot Snapshot => Phase == MatchPhase.Finished ? result : Capture();

        public MatchSession(string id, MatchRules rules, IEnumerable<ParticipantRegistration> registrations)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128) throw new ArgumentException("A match needs a bounded unique identity.", nameof(id));
            Id = id; Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            roster = new ParticipantRoster(registrations, rules);
            scores = new ScoreLedger(roster.Members.Select(p => p.Squad));
        }

        public bool SetReady(int participantId, bool ready)
        {
            if (Phase != MatchPhase.Preparing || !roster.TryGet(participantId, out var member)) return false;
            member.IsReady = ready; return true;
        }
        public bool Start()
        {
            if (Phase != MatchPhase.Preparing || roster.Members.Any(p => !p.IsReady)) return false;
            foreach (var member in roster.Members) member.Phase = LifePhase.Grounded;
            Phase = MatchPhase.ResourceContest; Emit(FlowEventKind.Started); return true;
        }

        /// <summary>Absolute elapsed milliseconds. Large steps split at every scheduled transition/deadline.</summary>
        public void AdvanceTo(long elapsedMilliseconds)
        {
            if (elapsedMilliseconds < ElapsedMilliseconds) throw new ArgumentOutOfRangeException(nameof(elapsedMilliseconds), "Authority time cannot run backwards.");
            if (!Running) return;
            long end = Math.Min(elapsedMilliseconds, Rules.DurationMilliseconds);
            while (ElapsedMilliseconds < end)
            {
                long next = end;
                if (ringCursor < Rules.Rings.Count) next = Math.Min(next, Rules.Rings[ringCursor].AtMilliseconds);
                foreach (var member in roster.Members)
                    if (member.Phase == LifePhase.AirbornePreparation && member.PreparationEndsAt > ElapsedMilliseconds)
                        next = Math.Min(next, member.PreparationEndsAt);
                long dt = next - ElapsedMilliseconds;
                if (Phase == MatchPhase.Occupancy)
                    foreach (var member in roster.Members)
                        if (Eligible(member)) scores.Occupy(member.Squad, dt, Rules.OccupancyPerSecond);
                ElapsedMilliseconds = next;
                // The scoring interval is [0, duration). No new event is accepted at the endpoint.
                if (ElapsedMilliseconds == Rules.DurationMilliseconds) { Finish(FinishReason.TimeExpired); break; }
                if (ringCursor < Rules.Rings.Count && Rules.Rings[ringCursor].AtMilliseconds == next)
                {
                    var ring = Rules.Rings[ringCursor++]; Emit(FlowEventKind.RingChanged, value: ring.Order);
                    if (ring.OpensBoss) { Boss = BossPhase.Active; Emit(FlowEventKind.BossActivated); }
                }
                foreach (var member in roster.Members)
                    if (member.Phase == LifePhase.AirbornePreparation && member.PreparationEndsAt <= next) ExpirePreparation(member);
            }
        }

        public bool TryGetParticipant(int id, out ParticipantSnapshot value)
        {
            if (roster.TryGet(id, out var member)) { value = Capture(member); return true; }
            value = default; return false;
        }
        public bool SetPresence(LifeKey life, bool inScoringZone, bool actionCapable)
        {
            if (!TryLife(life, LifePhase.Grounded, out var member)) return false;
            member.Inside = inScoringZone; member.Capable = actionCapable; return true;
        }

        /// <summary>Final-hit identity comes from the combat provenance adapter, never a client score request.</summary>
        public bool ReportDeath(LifeKey life, int? killerParticipantId = null)
        {
            if (!TryLife(life, LifePhase.Grounded, out var victim) || !ValidSource(killerParticipantId)) return false;
            if (killerParticipantId.HasValue && roster.TryGet(killerParticipantId.Value, out var killer) && killer.Squad != victim.Squad)
                scores.Award("player:" + victim.Id + ":" + victim.Generation, killer.Squad, ScoreKind.PlayerKill, Rules.PlayerPoints);
            victim.Phase = LifePhase.DeathSettlement; victim.Inside = false;
            victim.PreparationEndsAt = checked(ElapsedMilliseconds + Rules.PreparationMilliseconds);
            victim.Budget = Rules.ReinforcementBudget(scores.Gap(victim.Squad));
            Emit(FlowEventKind.ParticipantDied, Key(victim)); return true;
        }

        /// <summary>Acknowledge only after the resource/death coordinator has committed its own transaction.</summary>
        public bool CompleteDeathSettlement(LifeKey life)
        {
            if (!TryLife(life, LifePhase.DeathSettlement, out var member)) return false;
            member.Phase = LifePhase.AirbornePreparation;
            Emit(FlowEventKind.SettlementCompleted, life);
            if (member.PreparationEndsAt <= ElapsedMilliseconds) ExpirePreparation(member);
            return true;
        }

        /// <summary>Caller first validates the current landing reservation. No automatic fallback or stock grant.</summary>
        public bool BeginInsertion(LifeKey priorLife, out LifeKey newLife)
        {
            newLife = default;
            if (!TryLife(priorLife, LifePhase.AwaitingLandingPoint, out var member)) return false;
            member.Generation = checked(member.Generation + 1); member.Phase = LifePhase.Insertion;
            member.Inside = false; member.Capable = false; newLife = Key(member);
            Emit(FlowEventKind.InsertionStarted, newLife); return true;
        }
        public bool CancelInsertion(LifeKey life)
        {
            if (!TryLife(life, LifePhase.Insertion, out var member)) return false;
            member.Phase = LifePhase.AwaitingLandingPoint; return true;
        }
        public bool ConfirmLanded(LifeKey life)
        {
            if (!TryLife(life, LifePhase.Insertion, out var member)) return false;
            member.Phase = LifePhase.Grounded; member.Capable = true; member.Budget = 0;
            member.PreparationEndsAt = 0; Emit(FlowEventKind.Landed, life); return true;
        }
        public bool Disconnect(LifeKey life)
        {
            if (!Running || !TryCurrent(life, out var member) || member.Phase == LifePhase.Disconnected) return false;
            member.Phase = LifePhase.Disconnected; member.Inside = false;
            Emit(FlowEventKind.Disconnected, life); return true;
        }

        public bool ReportBossDefeated(int? killerParticipantId)
        {
            if (!Running || Boss != BossPhase.Active || !ValidSource(killerParticipantId)) return false;
            if (killerParticipantId.HasValue && roster.TryGet(killerParticipantId.Value, out var killer))
                scores.Award("boss", killer.Squad, ScoreKind.BossKill, Rules.BossPoints);
            Boss = BossPhase.Dead; Phase = MatchPhase.Occupancy;
            Emit(FlowEventKind.BossDefeated); return true;
        }
        public bool ReportEnemyDefeated(string enemyLifeId, int killerParticipantId, bool elite)
        {
            if (!Running || !ValidFactId(enemyLifeId) || !roster.TryGet(killerParticipantId, out var killer)) return false;
            return scores.Award("enemy:" + enemyLifeId, killer.Squad, elite ? ScoreKind.EliteKill : ScoreKind.EnemyKill, elite ? Rules.ElitePoints : Rules.EnemyPoints);
        }
        /// <summary>The task owner supplies its frozen, validated reward; this is not a public purchase/action command.</summary>
        public bool ReportContractCompleted(string contractInstanceId, int squadId, decimal publishedReward)
        {
            if (!Running || !ValidFactId(contractInstanceId) || publishedReward < 0 || publishedReward > 1000000) return false;
            return scores.Award("contract:" + contractInstanceId, squadId, ScoreKind.Contract, publishedReward);
        }
        public bool Abort()
        { if (!Running && Phase != MatchPhase.Preparing) return false; Finish(FinishReason.Aborted); return true; }

        public FlowEvent[] DrainEvents()
        { var copy = events.ToArray(); events.Clear(); return copy; }
        public void Dispose()
        {
            if (Phase == MatchPhase.Disposed) return;
            foreach (var member in roster.Members) { member.Phase = LifePhase.MatchEnded; member.Inside = false; }
            Phase = MatchPhase.Disposed; events.Clear();
        }
        void Finish(FinishReason reason)
        {
            Phase = MatchPhase.Finished; finishReason = reason;
            foreach (var member in roster.Members) { member.Phase = LifePhase.MatchEnded; member.Inside = false; }
            Emit(FlowEventKind.Finished); result = Capture();
        }
        void ExpirePreparation(ParticipantRoster.Member member)
        { member.Phase = LifePhase.AwaitingLandingPoint; Emit(FlowEventKind.PreparationExpired, Key(member)); }
        bool ValidSource(int? id) => !id.HasValue || roster.TryGet(id.Value, out _);
        static bool ValidFactId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128;
        bool TryCurrent(LifeKey key, out ParticipantRoster.Member member)
        {
            member = null;
            return key.MatchId == Id && roster.TryGet(key.ParticipantId, out member) && member.Generation == key.Generation;
        }
        bool TryLife(LifeKey key, LifePhase phase, out ParticipantRoster.Member member) =>
            TryCurrent(key, out member) && Running && member.Phase == phase;
        static bool Eligible(ParticipantRoster.Member member) => member.Phase == LifePhase.Grounded && member.Inside && member.Capable;
        LifeKey Key(ParticipantRoster.Member member) => new LifeKey(Id, member.Id, member.Generation);
        ParticipantSnapshot Capture(ParticipantRoster.Member member)
        {
            var capabilities = ParticipantCapabilities.None;
            if (Running)
            {
                if (member.Phase == LifePhase.Grounded && member.Capable) capabilities = ParticipantCapabilities.GroundActions;
                if (member.Phase == LifePhase.AirbornePreparation && ElapsedMilliseconds < member.PreparationEndsAt)
                    capabilities = ParticipantCapabilities.ConfigureReinforcement | ParticipantCapabilities.AirSupport | ParticipantCapabilities.SelectLanding;
                if (member.Phase == LifePhase.AwaitingLandingPoint) capabilities = ParticipantCapabilities.SelectLanding;
            }
            return new ParticipantSnapshot(Key(member), member.Squad, member.Phase, member.PreparationEndsAt, member.Budget, member.Inside, member.Capable, capabilities);
        }
        MatchSnapshot Capture() => new MatchSnapshot(Id, Phase, Boss, ringCursor == 0 ? 0 : Rules.Rings[ringCursor - 1].Order,
            ElapsedMilliseconds, Rules.DurationMilliseconds - ElapsedMilliseconds,
            ringCursor < Rules.Rings.Count ? (long?)Rules.Rings[ringCursor].AtMilliseconds : null, finishReason,
            roster.Members.OrderBy(p => p.Id).Select(Capture).ToArray(), scores.Snapshot());
        void Emit(FlowEventKind kind, LifeKey life = default, int value = 0) =>
            events.Enqueue(new FlowEvent(++sequence, ElapsedMilliseconds, kind, life, value));
    }
}
