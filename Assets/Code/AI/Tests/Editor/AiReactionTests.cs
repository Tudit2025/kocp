using NUnit.Framework;
using UnityEngine;

namespace Kocp.AI.Tests
{
    public sealed class AiReactionTests
    {
        readonly object target = new object();
        static AiReactionSettings Fixed() => new AiReactionSettings {
            VariationSeconds = 0, PeripheralExtraSeconds = 0, SuppressedExtraSeconds = 0
        };
        void Step(AiReactionController reaction, float dt, object identity = null, float bearing = 0, float suppression = 1)
            => reaction.Tick(dt, identity ?? target, .6f, bearing, suppression);

        [Test]
        public void AcquisitionWaitsOnceAndDoesNotRestartOnEveryObservation()
        {
            var reaction = new AiReactionController(Fixed(), 123);
            Step(reaction, 0);
            Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.Acquisition));
            Assert.That(reaction.VisualDelay, Is.EqualTo(.6f).Within(.001f));
            Step(reaction, .5f); Assert.That(reaction.VisualReady, Is.False);
            Step(reaction, .125f); Assert.That(reaction.VisualReady, Is.True);
            for (int i = 0; i < 60; i++) { Step(reaction, .1f); Assert.That(reaction.VisualReady, Is.True); }
        }

        [Test]
        public void RecognizedTargetsUseDistinctReacquisitionAndSwitchDelays()
        {
            var reaction = new AiReactionController(Fixed(), 123);
            Step(reaction, 0); Step(reaction, 1);
            reaction.Tick(.01f, null, .6f, 0, 1);
            Assert.That(reaction.VisualReady, Is.False, "Losing sight revokes readiness immediately.");
            Step(reaction, .1f);
            Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.Reacquisition));
            Assert.That(reaction.VisualRemaining, Is.EqualTo(.45f).Within(.001f));
            Step(reaction, .4f); Assert.That(reaction.VisualReady, Is.False);
            Step(reaction, .1f); Assert.That(reaction.VisualReady, Is.True);
            var other = new object(); Step(reaction, 0, other);
            Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.TargetSwitch));
            Assert.That(reaction.VisualRemaining, Is.EqualTo(.55f).Within(.001f));
            Step(reaction, .5f, other); Assert.That(reaction.VisualReady, Is.False);
            Step(reaction, .1f, other); Assert.That(reaction.VisualReady, Is.True);
        }

        [Test]
        public void GlimpsesDoNotBankReactionProgressOrBecomeRecognizedTargets()
        {
            var reaction = new AiReactionController(Fixed(), 123);
            for (int i = 0; i < 10; i++)
            {
                Step(reaction, 0); Step(reaction, .5f); Assert.That(reaction.VisualReady, Is.False);
                reaction.Tick(.05f, null, .6f, 0, 1);
            }
            Step(reaction, 0);
            Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.Acquisition));
            Assert.That(reaction.VisualRemaining, Is.EqualTo(.6f).Within(.001f));
        }

        [Test]
        public void ExpiredRecognitionAndLifecycleResetRequireFullAcquisition()
        {
            var reaction = new AiReactionController(Fixed(), 123);
            Step(reaction, 0); Step(reaction, 1); reaction.Tick(5, null, .6f, 0, 1); Step(reaction, 0);
            Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.Acquisition));
            Step(reaction, 1); reaction.Reset();
            Assert.That(reaction.VisualReady, Is.False); Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.None));
            Step(reaction, 0); Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.Acquisition));
        }

        [Test]
        public void BearingAndSuppressionAreSampledAtTheStartOfTheReaction()
        {
            var settings = new AiReactionSettings { VariationSeconds = 0 };
            var reaction = new AiReactionController(settings, 123);
            Step(reaction, 0, bearing: 90, suppression: .5f);
            Assert.That(reaction.VisualDelay, Is.EqualTo(.6f + .15f + .2f).Within(.001f));
            Step(reaction, .5f);
            Assert.That(reaction.VisualRemaining, Is.EqualTo(.45f).Within(.001f), "Turning or recovering must not reroll the current event.");
        }

        [Test]
        public void VariationIsBoundedReproducibleAndDifferentForEachSeed()
        {
            var settings = new AiReactionSettings();
            var a = new AiReactionController(settings, 123); var b = new AiReactionController(settings, 123);
            var other = new AiReactionController(settings, 456); int different = 0; float min = 1, max = 0;
            for (int i = 0; i < 100; i++)
            {
                a.Reset(); b.Reset(); other.Reset(); Step(a, 0); Step(b, 0); Step(other, 0);
                Assert.That(a.VisualDelay, Is.InRange(.45f, .75f)); Assert.That(a.VisualDelay, Is.EqualTo(b.VisualDelay));
                min = Mathf.Min(min, a.VisualDelay); max = Mathf.Max(max, a.VisualDelay);
                if (Mathf.Abs(a.VisualDelay - other.VisualDelay) > .01f) different++;
            }
            Assert.That(different, Is.GreaterThan(80)); Assert.That(max - min, Is.GreaterThan(.25f));
        }

        [Test]
        public void ContinuousGunfireCannotRestartHearingForeverAndNeverAuthorizesVisualFire()
        {
            var reaction = new AiReactionController(Fixed(), 123);
            reaction.Tick(0, null, .6f, 0, 1, true, 0);
            for (int i = 1; i <= 4; i++)
            {
                reaction.Tick(.1f, null, .6f, 0, 1, true, i);
                Assert.That(reaction.HearingReady, Is.False);
            }
            reaction.Tick(.1f, null, .6f, 0, 1, true, 5);
            Assert.That(reaction.HearingReady, Is.True); Assert.That(reaction.AcceptedClueTime, Is.EqualTo(5));
            Assert.That(reaction.VisualReady, Is.False); Assert.That(reaction.VisualKind, Is.EqualTo(AiVisualReaction.None));
            reaction.Tick(.1f, null, .6f, 0, 1, true, 6);
            Assert.That(reaction.AcceptedClueTime, Is.EqualTo(5), "A new clue is not actionable until its reaction completes.");
            reaction.Tick(.5f, null, .6f, 0, 1, true, 6);
            Assert.That(reaction.AcceptedClueTime, Is.EqualTo(6));
            reaction.Tick(0, null, .6f, 0, 1);
            Assert.That(reaction.HearingReady, Is.False);
        }

        [Test]
        public void CoverReactionWaitsForSustainedThreatAndCanBeCancelled()
        {
            var reaction = new AiReactionController(Fixed(), 123);
            reaction.Tick(0, null, .6f, 0, 1, threatened: true);
            reaction.Tick(.25f, null, .6f, 0, 1, threatened: true); Assert.That(reaction.ThreatReady, Is.False);
            reaction.Tick(.125f, null, .6f, 0, 1, threatened: true); Assert.That(reaction.ThreatReady, Is.True);
            reaction.Tick(2, null, .6f, 0, 1, threatened: true); Assert.That(reaction.ThreatReady, Is.True);
            reaction.Tick(0, null, .6f, 0, 1); Assert.That(reaction.ThreatReady, Is.False);
            reaction.Tick(0, null, .6f, 0, 1, threatened: true);
            Assert.That(reaction.ThreatRemaining, Is.EqualTo(.35f).Within(.001f));
            reaction.Reset(); Assert.That(reaction.ThreatReady, Is.False); Assert.That(reaction.ThreatRemaining, Is.Zero);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void RecognitionUsesElapsedTimeAcrossFrameRates(int rate)
        {
            var reaction = new AiReactionController(Fixed(), 123); Step(reaction, 0);
            int frames = 0;
            while (!reaction.VisualReady && frames < rate * 2) { Step(reaction, 1f / rate); frames++; }
            Assert.That(frames / (float)rate, Is.InRange(.6f, .6f + 1f / rate + .0001f));
        }

        [Test]
        public void ZeroDelaysCanBeUsedForReviewsAndInvalidDeltaTimeIsRejected()
        {
            var settings = Fixed(); settings.HearingSeconds = settings.ThreatSeconds = 0;
            var reaction = new AiReactionController(settings, 123);
            reaction.Tick(0, target, 0, 0, 1, true, 1, true);
            Assert.That(reaction.VisualReady && reaction.HearingReady && reaction.ThreatReady, Is.True);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => reaction.Tick(float.NaN, target, 0, 0, 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => reaction.Tick(-1, target, 0, 0, 1));
        }
    }
}
