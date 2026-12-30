using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Kocp.MatchFlow
{
    public enum ApplicationPhase { Frontend, Loading, Running, Results, Leaving, Disposed }
    public enum MatchPhase { Preparing, ResourceContest, Occupancy, Finished, Disposed }
    public enum BossPhase { Locked, Active, Dead }
    public enum LifePhase { Ready, Grounded, DeathSettlement, AirbornePreparation, AwaitingLandingPoint, Insertion, Disconnected, MatchEnded }
    public enum FinishReason { TimeExpired, Aborted }
    public enum ScoreKind { PlayerKill, EnemyKill, EliteKill, BossKill, Contract, Occupancy }
    public enum FlowEventKind { Started, RingChanged, BossActivated, BossDefeated, ParticipantDied, SettlementCompleted, PreparationExpired, InsertionStarted, Landed, Disconnected, Finished }
    [Flags]
    public enum ParticipantCapabilities { None = 0, GroundActions = 1, ConfigureReinforcement = 2, AirSupport = 4, SelectLanding = 8 }

    /// <summary>Durable match/participant/generation key, independent of Unity object identity.</summary>
    public readonly struct LifeKey : IEquatable<LifeKey>
    {
        public string MatchId { get; }
        public int ParticipantId { get; }
        public int Generation { get; }
        public LifeKey(string matchId, int participantId, int generation)
        { MatchId = matchId; ParticipantId = participantId; Generation = generation; }
        public bool Equals(LifeKey other) => MatchId == other.MatchId && ParticipantId == other.ParticipantId && Generation == other.Generation;
        public override bool Equals(object obj) => obj is LifeKey other && Equals(other);
        public override int GetHashCode() => ((MatchId?.GetHashCode() ?? 0) * 397 ^ ParticipantId) * 397 ^ Generation;
    }

    public readonly struct ParticipantRegistration
    {
        public int Id { get; }
        public int SquadId { get; }
        public ParticipantRegistration(int id, int squadId)
        {
            if (id <= 0 || squadId <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            Id = id; SquadId = squadId;
        }
    }

    public readonly struct FlowEvent
    {
        public long Sequence { get; }
        public long AtMilliseconds { get; }
        public FlowEventKind Kind { get; }
        public LifeKey Life { get; }
        public int Value { get; }
        internal FlowEvent(long sequence, long at, FlowEventKind kind, LifeKey life = default, int value = 0)
        { Sequence = sequence; AtMilliseconds = at; Kind = kind; Life = life; Value = value; }
    }

    public readonly struct ParticipantSnapshot
    {
        public LifeKey Life { get; }
        public int SquadId { get; }
        public LifePhase Phase { get; }
        public long PreparationEndsAt { get; }
        public int Budget { get; }
        public bool InScoringZone { get; }
        public bool ActionCapable { get; }
        public ParticipantCapabilities Capabilities { get; }
        internal ParticipantSnapshot(LifeKey life, int squad, LifePhase phase, long endsAt, int budget,
            bool inside, bool capable, ParticipantCapabilities capabilities)
        { Life = life; SquadId = squad; Phase = phase; PreparationEndsAt = endsAt; Budget = budget;
            InScoringZone = inside; ActionCapable = capable; Capabilities = capabilities; }
    }

    public sealed class SquadSnapshot
    {
        public int SquadId { get; }
        public int Rank { get; }
        public decimal Score { get; }
        public long OccupancyMilliseconds { get; }
        public int BossKills { get; }
        public int PlayerKills { get; }
        public IReadOnlyDictionary<ScoreKind, decimal> Breakdown { get; }
        internal SquadSnapshot(int id, int rank, decimal score, long occupied, int bosses, int players, IDictionary<ScoreKind, decimal> breakdown)
        { SquadId = id; Rank = rank; Score = score; OccupancyMilliseconds = occupied; BossKills = bosses; PlayerKills = players;
            Breakdown = new ReadOnlyDictionary<ScoreKind, decimal>(new Dictionary<ScoreKind, decimal>(breakdown)); }
    }

    public sealed class MatchSnapshot
    {
        public string MatchId { get; }
        public MatchPhase Phase { get; }
        public BossPhase Boss { get; }
        public int RingOrder { get; }
        public long ElapsedMilliseconds { get; }
        public long RemainingMilliseconds { get; }
        public long? NextRingAt { get; }
        public FinishReason? FinishReason { get; }
        public IReadOnlyList<ParticipantSnapshot> Participants { get; }
        public IReadOnlyList<SquadSnapshot> Squads { get; }
        internal MatchSnapshot(string id, MatchPhase phase, BossPhase boss, int ring, long elapsed, long remaining,
            long? nextRing, FinishReason? reason, ParticipantSnapshot[] participants, SquadSnapshot[] squads)
        { MatchId = id; Phase = phase; Boss = boss; RingOrder = ring; ElapsedMilliseconds = elapsed;
            RemainingMilliseconds = remaining; NextRingAt = nextRing; FinishReason = reason;
            Participants = Array.AsReadOnly(participants); Squads = Array.AsReadOnly(squads); }
    }

    /// <summary>The composition owns scene objects/subscriptions; the application owns this scope's lifetime.</summary>
    public interface IMatchScope : IDisposable { MatchSession Session { get; } }
}
