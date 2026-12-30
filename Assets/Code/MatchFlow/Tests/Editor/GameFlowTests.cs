using System;
using NUnit.Framework;

namespace Kocp.MatchFlow.Tests
{
    public sealed class GameFlowTests
    {
        sealed class Scope : IMatchScope
        {
            public MatchSession Session { get; } = MatchSessionTests.Create(false);
            public int Disposals;
            public void Dispose() { Disposals++; Session.Dispose(); }
        }
        [Test] public void FrontendLoadingRunningResultsRestartAndLeaveHaveOneScopeOwner()
        {
            using var flow = new GameFlowController(); var first = new Scope();
            long token = flow.BeginLoading(); Assert.That(flow.Phase, Is.EqualTo(ApplicationPhase.Loading));
            Assert.That(flow.CompleteLoading(token, first), Is.True);
            first.Session.AdvanceTo(900000); flow.Synchronize();
            Assert.That(flow.Phase, Is.EqualTo(ApplicationPhase.Results)); Assert.That(flow.Results, Is.SameAs(first.Session.Result));
            var next = new Scope(); token = flow.BeginLoading(); Assert.That(first.Disposals, Is.EqualTo(1));
            flow.CompleteLoading(token, next); long leave = flow.BeginLeaving();
            Assert.That(next.Disposals, Is.EqualTo(1)); Assert.That(flow.Session, Is.Null);
            Assert.That(flow.CompleteLeaving(leave - 1), Is.False); Assert.That(flow.CompleteLeaving(leave), Is.True);
            Assert.That(flow.Phase, Is.EqualTo(ApplicationPhase.Frontend)); Assert.That(flow.Results, Is.Null);
        }
        [Test] public void CancelledLoadRejectsLateCompletionAndDisposesItWithoutStarting()
        {
            using var flow = new GameFlowController(); long old = flow.BeginLoading(); long leave = flow.BeginLeaving(); flow.CompleteLeaving(leave);
            long current = flow.BeginLoading(); var stale = new Scope();
            Assert.That(flow.CompleteLoading(old, stale), Is.False); Assert.That(stale.Disposals, Is.EqualTo(1));
            Assert.That(flow.Phase, Is.EqualTo(ApplicationPhase.Loading)); var valid = new Scope();
            Assert.That(flow.CompleteLoading(current, valid), Is.True);
            Assert.That(flow.CompleteLoading(current, valid), Is.False); Assert.That(valid.Disposals, Is.Zero);
        }
        [Test] public void FailedReadinessReleasesScopeAndAllowsRetry()
        {
            using var flow = new GameFlowController(); var scope = new Scope(); scope.Session.SetReady(16, false);
            long token = flow.BeginLoading(); Assert.Throws<InvalidOperationException>(() => flow.CompleteLoading(token, scope));
            Assert.That(scope.Disposals, Is.EqualTo(1)); Assert.That(flow.Phase, Is.EqualTo(ApplicationPhase.Frontend));
            Assert.That(flow.LastError, Is.Not.Empty); Assert.That(flow.CompleteLoading(flow.BeginLoading(), new Scope()), Is.True);
        }
        [Test] public void DuplicateStartAndStaleFailureCannotReplaceAnActiveSession()
        {
            using var flow = new GameFlowController(); var scope = new Scope(); long token = flow.BeginLoading();
            flow.CompleteLoading(token, scope); Assert.Throws<InvalidOperationException>(() => flow.BeginLoading());
            Assert.That(flow.FailLoading(token, "late failure"), Is.False); Assert.That(flow.Session, Is.SameAs(scope.Session));
            flow.Dispose(); flow.Dispose(); Assert.That(scope.Disposals, Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => flow.BeginLoading());
        }
    }
}
