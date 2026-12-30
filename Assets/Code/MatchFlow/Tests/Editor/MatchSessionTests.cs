using System;
using System.Linq;
using NUnit.Framework;

namespace Kocp.MatchFlow.Tests
{
    public sealed class MatchSessionTests
    {
        internal static MatchRules Rules(long duration = 900000, long preparation = 25000) => new MatchRules(
            duration, preparation, 4, 6, 4, 1, 60, 60, .25m, .2m, 80, 10, 1, 5,
            Enumerable.Range(1, 7).Select(i => new RingStep(i, i * 120000L, i == 5)));
        internal static MatchSession Create(bool start = true, string id = "match-a")
        {
            var session = new MatchSession(id, Rules(), Enumerable.Range(1, 16).Select(i => new ParticipantRegistration(i, (i - 1) / 4 + 1)));
            foreach (var p in session.Snapshot.Participants) session.SetReady(p.Life.ParticipantId, true);
            if (start) Assert.That(session.Start(), Is.True);
            return session;
        }
        static LifeKey Life(MatchSession session, int id = 1)
        { Assert.That(session.TryGetParticipant(id, out var p), Is.True); return p.Life; }
        static ParticipantSnapshot Player(MatchSession session, int id = 1)
        { session.TryGetParticipant(id, out var p); return p; }
        static SquadSnapshot Squad(MatchSession session, int id = 1) => session.Snapshot.Squads.Single(s => s.SquadId == id);

        [Test] public void ReadinessIsExplicitAndRosterRejectsIncompleteOrDuplicateSquads()
        {
            using var session = Create(false);
            session.SetReady(16, false);
            Assert.That(session.Start(), Is.False);
            session.AdvanceTo(50000); Assert.That(session.ElapsedMilliseconds, Is.Zero);
            session.SetReady(16, true); Assert.That(session.Start(), Is.True);
            Assert.That(session.Start(), Is.False);
            Assert.Throws<ArgumentException>(() => new MatchSession("x", Rules(), new[] { new ParticipantRegistration(1, 1) }));
            Assert.Throws<ArgumentException>(() => new MatchSession("x", Rules(), Enumerable.Repeat(new ParticipantRegistration(1, 1), 16)));
        }
        [Test] public void LargeTimeAdvanceVisitsAllRingsAndBossActivationDoesNotOpenOccupancy()
        {
            using var session = Create(); session.DrainEvents(); session.AdvanceTo(720000);
            var events = session.DrainEvents();
            Assert.That(events.Where(e => e.Kind == FlowEventKind.RingChanged).Select(e => e.Value), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
            Assert.That(events.Single(e => e.Kind == FlowEventKind.BossActivated).AtMilliseconds, Is.EqualTo(600000));
            Assert.That(session.Boss, Is.EqualTo(BossPhase.Active));
            Assert.That(session.Phase, Is.EqualTo(MatchPhase.ResourceContest));
            Assert.Throws<ArgumentOutOfRangeException>(() => session.AdvanceTo(1));
        }
        [Test] public void RulesDefensivelyCopyAndRejectAmbiguousSchedules()
        {
            var steps = Enumerable.Range(1, 7).Select(i => new RingStep(i, i * 120000L, i == 5)).ToArray();
            MatchRules Make() => new MatchRules(900000, 25000, 4, 6, 4, 1, 60, 60, .25m, .2m, 80, 10, 1, 5, steps);
            var rules = Make(); steps[0] = new RingStep(2, 120000, false);
            Assert.That(rules.Rings[0].Order, Is.EqualTo(1)); Assert.Throws<ArgumentException>(() => Make());
            steps[0] = new RingStep(1, 121000, false); Assert.Throws<ArgumentException>(() => Make());
        }
        [Test] public void TwoFullSquadsScoreIndependentlyAndRepeatedPresenceCannotDuplicatePeople()
        {
            using var session = Create(); session.AdvanceTo(600000);
            for (int i = 1; i <= 8; i++) { session.SetPresence(Life(session, i), true, true); session.SetPresence(Life(session, i), true, true); }
            Assert.That(session.ReportBossDefeated(null), Is.True); session.AdvanceTo(610000);
            Assert.That(Squad(session).Score, Is.EqualTo(8m)); Assert.That(Squad(session, 2).Score, Is.EqualTo(8m));
            Assert.That(Squad(session).OccupancyMilliseconds, Is.EqualTo(40000));
            Assert.That(Squad(session).Rank, Is.EqualTo(1)); Assert.That(Squad(session, 2).Rank, Is.EqualTo(1));
        }
        [Test] public void OccupancyAccountsForExactDeathExitAndIncapacityBoundaries()
        {
            using var session = Create(); session.AdvanceTo(600000); session.ReportBossDefeated(null);
            session.SetPresence(Life(session), true, true); session.AdvanceTo(600100);
            session.SetPresence(Life(session), true, false); session.AdvanceTo(605000);
            session.SetPresence(Life(session), true, true); session.AdvanceTo(605100);
            session.ReportDeath(Life(session)); session.AdvanceTo(610000);
            Assert.That(Squad(session).Score, Is.EqualTo(.04m));
            Assert.That(Squad(session).OccupancyMilliseconds, Is.EqualTo(200));
        }
        [Test] public void OccupancyDoesNotDependOnFramePartitionOrDisplayRounding()
        {
            using var whole = Create(); using var split = Create();
            foreach (var session in new[] { whole, split })
            { session.AdvanceTo(600000); session.ReportBossDefeated(null); session.SetPresence(Life(session), true, true); }
            whole.AdvanceTo(601000);
            for (long at = 600001; at <= 601000; at++) split.AdvanceTo(at);
            Assert.That(Squad(split).Score, Is.EqualTo(.2m)); Assert.That(Squad(whole).Score, Is.EqualTo(Squad(split).Score));
        }
        [Test] public void BossDeathRewardsOnceAndDoesNotStopLaterRings()
        {
            using var session = Create(); Assert.That(session.ReportBossDefeated(1), Is.False);
            session.AdvanceTo(600000); Assert.That(session.ReportBossDefeated(1), Is.True);
            Assert.That(session.ReportBossDefeated(5), Is.False); session.AdvanceTo(840000);
            Assert.That(session.Snapshot.RingOrder, Is.EqualTo(7)); Assert.That(Squad(session).Score, Is.EqualTo(80));
            Assert.That(Squad(session).BossKills, Is.EqualTo(1)); Assert.That(Squad(session, 2).Score, Is.Zero);
        }
        [Test] public void TimeExpirySealsResultsEvenWithSurvivingBossOrLateProjectiles()
        {
            using var session = Create(); session.AdvanceTo(2000000);
            var result = session.Result;
            Assert.That(result.ElapsedMilliseconds, Is.EqualTo(900000)); Assert.That(result.Boss, Is.EqualTo(BossPhase.Active));
            Assert.That(session.ReportBossDefeated(1), Is.False); Assert.That(session.ReportContractCompleted("late", 1, 100), Is.False);
            Assert.That(session.ReportDeath(Life(session), 5), Is.False); Assert.That(session.Abort(), Is.False);
            session.AdvanceTo(2000001); Assert.That(session.Result, Is.SameAs(result));
            Assert.That(session.DrainEvents().Count(e => e.Kind == FlowEventKind.Finished), Is.EqualTo(1));
        }
        [Test] public void BossKilledOneTenthSecondBeforeDeadlineOnlyAllowsRemainingTime()
        {
            using var session = Create(); session.AdvanceTo(899900); session.SetPresence(Life(session), true, true);
            session.ReportBossDefeated(1); session.AdvanceTo(900000);
            Assert.That(Squad(session).Score, Is.EqualTo(80.02m)); Assert.That(Squad(session).OccupancyMilliseconds, Is.EqualTo(100));
        }
        [Test] public void DeathAndTaskFactsAreIdempotentAndFriendlyOrSelfKillsNeverAward()
        {
            using var session = Create(); var life = Life(session);
            Assert.That(session.ReportDeath(life, 5), Is.True); Assert.That(session.ReportDeath(life, 5), Is.False);
            Assert.That(Squad(session, 2).Score, Is.EqualTo(10));
            Assert.That(session.ReportDeath(Life(session, 2), 3), Is.True); Assert.That(session.ReportDeath(Life(session, 3), 3), Is.True);
            Assert.That(Squad(session).Score, Is.Zero);
            Assert.That(session.ReportContractCompleted("cargo-1", 1, 35), Is.True);
            Assert.That(session.ReportContractCompleted("cargo-1", 2, 99), Is.False);
            Assert.That(Squad(session).Score, Is.EqualTo(35));
        }
        [Test] public void DeathBudgetUsesActualGapFloorsAndDoesNotChangeAfterLaterScoring()
        {
            using var session = Create(); session.ReportContractCompleted("a", 2, 23.9m);
            session.ReportDeath(Life(session)); Assert.That(Player(session).Budget, Is.EqualTo(65));
            session.ReportContractCompleted("b", 2, 1000); Assert.That(Player(session).Budget, Is.EqualTo(65));
            session.ReportDeath(Life(session, 2)); Assert.That(Player(session, 2).Budget, Is.EqualTo(120));
        }
        [Test] public void SettlementIsExplicitAndCountdownStartsAtDeathEvenIfSettlementIsSlow()
        {
            using var session = Create(); var life = Life(session); session.ReportDeath(life);
            session.AdvanceTo(30000); Assert.That(Player(session).Phase, Is.EqualTo(LifePhase.DeathSettlement));
            Assert.That(session.BeginInsertion(life, out _), Is.False);
            Assert.That(session.CompleteDeathSettlement(life), Is.True);
            Assert.That(Player(session).Phase, Is.EqualTo(LifePhase.AwaitingLandingPoint));
            Assert.That(Player(session).Capabilities, Is.EqualTo(ParticipantCapabilities.SelectLanding));
        }
        [Test] public void PreparationDeadlineDisablesPurchaseAndSupportWhileWaitingForLanding()
        {
            using var session = Create(); var life = Life(session); session.ReportDeath(life); session.CompleteDeathSettlement(life);
            session.AdvanceTo(24999); Assert.That(Player(session).Capabilities.HasFlag(ParticipantCapabilities.AirSupport), Is.True);
            Assert.That(session.BeginInsertion(life, out _), Is.False);
            session.AdvanceTo(25000); Assert.That(Player(session).Capabilities, Is.EqualTo(ParticipantCapabilities.SelectLanding));
            session.AdvanceTo(100000); Assert.That(Player(session).Budget, Is.EqualTo(60));
        }
        [Test] public void InsertionReservesNewGenerationAndFailedLandingDoesNotRestartBudgetOrTimer()
        {
            using var session = Create(); var old = Life(session); session.ReportDeath(old); session.CompleteDeathSettlement(old); session.AdvanceTo(25000);
            Assert.That(session.BeginInsertion(old, out var inserted), Is.True); Assert.That(inserted.Generation, Is.EqualTo(2));
            Assert.That(session.SetPresence(old, true, true), Is.False); Assert.That(session.ConfirmLanded(old), Is.False);
            Assert.That(session.CancelInsertion(inserted), Is.True); Assert.That(Player(session).Budget, Is.EqualTo(60));
            Assert.That(session.BeginInsertion(inserted, out var retry), Is.True); Assert.That(retry.Generation, Is.EqualTo(3));
            Assert.That(session.ConfirmLanded(inserted), Is.False); Assert.That(session.ConfirmLanded(retry), Is.True);
            Assert.That(Player(session).Capabilities, Is.EqualTo(ParticipantCapabilities.GroundActions));
            Assert.That(Player(session).Budget, Is.Zero); Assert.That(session.ReportDeath(old), Is.False);
        }
        [Test] public void FullSquadWipeDoesNotEliminateOrSubtractScoreAndPosthumousBossCreditWorks()
        {
            using var session = Create(); session.ReportContractCompleted("earlier", 1, 30);
            foreach (var id in Enumerable.Range(1, 4)) { session.ReportDeath(Life(session, id)); session.CompleteDeathSettlement(Life(session, id)); }
            session.AdvanceTo(600000); Assert.That(session.Phase, Is.EqualTo(MatchPhase.ResourceContest));
            Assert.That(session.ReportBossDefeated(1), Is.True); Assert.That(Squad(session).Score, Is.EqualTo(110));
        }
        [Test] public void DisconnectRevokesCapabilitiesWithoutErasingSquadScores()
        {
            using var session = Create(); session.ReportContractCompleted("a", 1, 30); var life = Life(session);
            Assert.That(session.Disconnect(life), Is.True); Assert.That(session.Disconnect(life), Is.False);
            Assert.That(Player(session).Capabilities, Is.EqualTo(ParticipantCapabilities.None));
            Assert.That(Squad(session).Score, Is.EqualTo(30)); Assert.That(session.ConfirmLanded(life), Is.False);
        }
        [Test] public void SnapshotCopiesAndSessionIdentityPreventStaleMutations()
        {
            using var a = Create(); using var b = Create(id: "match-b"); var prior = a.Snapshot;
            a.ReportContractCompleted("x", 1, 50);
            Assert.That(prior.Squads[0].Score, Is.Zero); Assert.That(b.ReportDeath(Life(a)), Is.False);
            a.Dispose(); Assert.That(a.Snapshot.Phase, Is.EqualTo(MatchPhase.Disposed)); Assert.That(a.ReportBossDefeated(1), Is.False);
        }
        [Test] public void ExactScoreThenOccupancyThenBossThenPlayerKillsDetermineTies()
        {
            using var session = Create(); session.ReportContractCompleted("a", 1, .01m);
            Assert.That(Squad(session).Rank, Is.EqualTo(1)); Assert.That(Squad(session, 2).Rank, Is.EqualTo(2));
            session.ReportContractCompleted("b", 2, .01m); Assert.That(Squad(session, 2).Rank, Is.EqualTo(1));
            session.AdvanceTo(600000); session.ReportBossDefeated(null); session.SetPresence(Life(session, 5), true, true); session.AdvanceTo(601000);
            session.ReportContractCompleted("c", 1, .2m);
            Assert.That(Squad(session).Score, Is.EqualTo(Squad(session, 2).Score)); Assert.That(Squad(session, 2).Rank, Is.EqualTo(1));
            Assert.That(Squad(session).Rank, Is.EqualTo(2));
        }
    }
}
