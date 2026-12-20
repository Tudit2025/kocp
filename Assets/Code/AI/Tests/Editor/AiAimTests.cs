using Kocp.Combat;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kocp.AI.Tests
{
    public sealed class AiAimTests
    {
        static readonly Vector3 Origin = new Vector3(0, 1.36f, 0);
        static readonly Vector3 Centre = Origin + Vector3.forward * 10;
        readonly object target = new object();
        static AiAimSettings Precise() => new AiAimSettings { ErrorMetres = 0, ErrorDegrees = 0 };
        static AiAimController Make(AiAimSettings settings, uint seed = 12345)
        { var aim = new AiAimController(settings, seed); aim.Reset(Centre); return aim; }
        void Step(AiAimController aim, int frames, Vector3 point, object identity = null, AiAimRegion region = AiAimRegion.Body,
            float moving = 0, float suppression = 1)
        {
            for (int i = 0; i < frames; i++)
                aim.Tick(1f / 60, identity ?? target, region, point, Origin, Vector3.forward, .6f, moving, suppression);
        }

        [Test]
        public void AcquisitionAndSwitchingTargetsRequireAFullReaction()
        {
            var aim = Make(Precise());
            Step(aim, 35, Centre); Assert.That(aim.Ready, Is.False);
            Step(aim, 4, Centre); Assert.That(aim.Ready, Is.True);
            var other = new object();
            Step(aim, 35, Centre, other); Assert.That(aim.Ready, Is.False);
            Step(aim, 4, Centre, other); Assert.That(aim.Ready, Is.True);
        }

        [Test]
        public void HiddenTargetsCannotUpdateAimAndReappearanceRequiresReaction()
        {
            var aim = Make(Precise()); Step(aim, 120, Centre);
            Vector3 remembered = aim.Point;
            for (int i = 0; i < 120; i++)
                aim.Tick(1f / 60, null, AiAimRegion.Body, Centre + Vector3.right * i, Origin, Vector3.forward, .6f, 0, 1);
            Assert.That(aim.Ready, Is.False); Assert.That(aim.Point, Is.EqualTo(remembered));
            Step(aim, 35, Centre); Assert.That(aim.Ready, Is.False);
            Step(aim, 5, Centre); Assert.That(aim.Ready, Is.True);
        }

        [Test]
        public void ChestToHeadSwitchDoesNotSnapAndRequiresExtraDwell()
        {
            var aim = Make(Precise()); Step(aim, 120, Centre);
            Vector3 head = Centre + Vector3.up * .4f;
            Step(aim, 8, head, region: AiAimRegion.Head);
            Assert.That(aim.Point.y, Is.EqualTo(Centre.y).Within(.0001f));
            Assert.That(aim.Ready, Is.False);
            Step(aim, 28, head, region: AiAimRegion.Head); Assert.That(aim.Ready, Is.False);
            Step(aim, 8, head, region: AiAimRegion.Head); Assert.That(aim.Ready, Is.True);
        }

        [Test]
        public void SuddenMovementIsObservedLateAndTrackingDoesNotTeleport()
        {
            var aim = Make(Precise()); Step(aim, 120, Centre);
            Vector3 moved = Centre + Vector3.right * 2;
            Step(aim, 8, moved); Assert.That(aim.Point.x, Is.EqualTo(0).Within(.0001f));
            Step(aim, 15, moved); Assert.That(aim.Point.x, Is.InRange(.1f, 1.8f));
            Step(aim, 120, moved); Assert.That(Vector3.Distance(aim.Point, moved), Is.LessThan(.01f));
        }

        [Test]
        public void LimitedPredictionLearnsVisibleMotionButReactsLateToReversal()
        {
            var settings = Precise(); var noLead = Precise(); noLead.PredictionSeconds = 0;
            var aim = Make(settings); var trailing = Make(noLead);
            Vector3 point = Centre;
            for (int i = 0; i < 180; i++)
            { point = Centre + Vector3.right * i / 30f; Step(aim, 1, point); Step(trailing, 1, point); }
            Assert.That(Vector3.Distance(aim.Point, point), Is.LessThan(Vector3.Distance(trailing.Point, point) * .65f));
            float beforeTurn = aim.Point.x;
            for (int i = 0; i < 8; i++) Step(aim, 1, point - Vector3.right * i / 30f);
            Assert.That(aim.Point.x, Is.GreaterThan(beforeTurn), "The reversal is not yet visible to the delayed aiming motor.");
        }

        [Test]
        public void TurnRateAndAlignmentPreventShootingBeforeTheGunTurns()
        {
            var settings = Precise(); settings.TurnDegreesPerSecond = 20; settings.TrackingSeconds = .01f;
            var aim = Make(settings);
            Step(aim, 60, Origin + Vector3.right * 10);
            Assert.That(Vector3.Angle(aim.Point - Origin, Vector3.forward), Is.LessThanOrEqualTo(20.1f));
            Assert.That(aim.Ready, Is.False);
            Step(aim, 300, Origin + Vector3.right * 10); Assert.That(aim.Ready, Is.True);
        }

        [Test]
        public void ErrorIsPersistentSmoothAndIndependentForEachSeed()
        {
            var a = Make(new AiAimSettings(), 12345); var b = Make(new AiAimSettings(), 67890);
            Step(a, 180, Centre); Step(b, 180, Centre);
            float total = 0, difference = 0, maximumStep = 0;
            for (int i = 0; i < 600; i++)
            {
                Vector3 previous = a.Point; Step(a, 1, Centre); Step(b, 1, Centre);
                total += Vector3.Distance(a.Point, Centre); difference += Vector3.Distance(a.Point, b.Point);
                maximumStep = Mathf.Max(maximumStep, Vector3.Distance(previous, a.Point));
            }
            Assert.That(total / 600, Is.GreaterThan(.07f));
            Assert.That(difference / 600, Is.GreaterThan(.08f));
            Assert.That(maximumStep, Is.LessThan(.04f), "Aim should drift smoothly instead of rolling random offsets every frame.");
        }

        [Test]
        public void MovingAndSuppressedShootersHaveLargerAimError()
        {
            var steady = Make(new AiAimSettings()); var stressed = Make(new AiAimSettings());
            float normalError = 0, stressedError = 0;
            for (int i = 0; i < 600; i++)
            {
                Step(steady, 1, Centre); Step(stressed, 1, Centre, moving: 1, suppression: .4f);
                if (i > 120) { normalError += Vector3.Distance(steady.Point, Centre); stressedError += Vector3.Distance(stressed.Point, Centre); }
            }
            Assert.That(stressedError, Is.GreaterThan(normalError * 1.7f));
        }

        [Test]
        public void RebasePreservesDelayedObservationsAndAim()
        {
            var a = Make(Precise()); var b = Make(Precise()); Step(a, 100, Centre); Step(b, 100, Centre);
            Vector3 translation = new Vector3(1000, 0, -1000); b.Translate(translation);
            for (int i = 0; i < 60; i++)
            {
                Vector3 point = Centre + Vector3.right * i * .03f;
                Step(a, 1, point);
                b.Tick(1f / 60, target, AiAimRegion.Body, point + translation, Origin + translation, Vector3.forward, .6f, 0, 1);
            }
            Assert.That(Vector3.Distance(a.Point, b.Point - translation), Is.LessThan(.002f));
            Assert.That(a.Ready, Is.EqualTo(b.Ready));
        }

        [Test]
        public void TrackingIsConsistentAcrossFrameRates()
        {
            Vector3 Run(int rate)
            {
                var aim = Make(new AiAimSettings());
                for (int i = 0; i < rate * 8; i++)
                    aim.Tick(1f / rate, target, AiAimRegion.Body, Centre, Origin, Vector3.forward, .6f, 0, 1);
                return aim.Point;
            }
            Assert.That(Vector3.Distance(Run(30), Run(120)), Is.LessThan(.03f));
        }

        [Test]
        public void ResetRevokesFireAndOldObservations()
        {
            var aim = Make(Precise()); Step(aim, 120, Centre); Assert.That(aim.Ready, Is.True);
            aim.Reset(Centre - Vector3.right); Assert.That(aim.Ready, Is.False);
            Step(aim, 8, Centre); Assert.That(aim.Point.x, Is.EqualTo(-1).Within(.0001f));
            Step(aim, 32, Centre); Assert.That(aim.Ready, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DefaultAimReducesTenMetreHitRateThroughTheRealDamageResolver(bool strafing)
        {
            var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_hka.asset");
            var go = new GameObject("Aim balance target");
            try
            {
                go.transform.position = Vector3.forward * 10;
                var victim = go.AddComponent<DamageableTarget>();
                var targets = new[] { victim };
                // Keep the original AI balance benchmark on its fixed target. Replay the same
                // shots against the current, wider acquisition radii to isolate the effect of r1.
                var reference = new GameObject("Reference aim target").AddComponent<DamageableTarget>();
                reference.transform.SetParent(go.transform, false);
                var previousRadii = new[] { .16f, .24f, .23f, .25f };
                for (int i = 0; i < previousRadii.Length; i++) reference.Zones[i].OuterRadius = previousRadii[i];
                var referenceTargets = new[] { reference };
                int shots = 0, hits = 0, perfectHits = 0, referenceHits = 0, referencePerfect = 0;
                for (uint seed = 1; seed <= 12; seed++)
                {
                    var aim = Make(new AiAimSettings(), seed * 2654435761u);
                    for (int frame = 0; frame < 1800; frame++)
                    {
                        go.transform.position = new Vector3(strafing ? Mathf.Sin(frame / 60f * .8f) * 3 : 0, 0, 10);
                        Step(aim, 1, victim.ZoneCenter(1));
                        if (frame < 120 || frame % 12 != 0 || !aim.Ready) continue;
                        uint shotSeed = seed * 2891336453u + (uint)(frame / 12 + 1) * 747796405u;
                        victim.ResetTarget();
                        hits += GunplayResolver.Resolve(definition, Origin, aim.Point, 0, 1, targets, null, shotSeed).Hits;
                        victim.ResetTarget();
                        perfectHits += GunplayResolver.Resolve(definition, Origin, victim.ZoneCenter(1), 0, 1, targets, null, shotSeed).Hits;
                        reference.ResetTarget();
                        referenceHits += GunplayResolver.Resolve(definition, Origin, aim.Point, 0, 1, referenceTargets, null, shotSeed).Hits;
                        reference.ResetTarget();
                        referencePerfect += GunplayResolver.Resolve(definition, Origin, reference.ZoneCenter(1), 0, 1, referenceTargets, null, shotSeed).Hits;
                        shots++;
                    }
                }
                float rate = (float)hits / shots, perfect = (float)perfectHits / shots;
                float referenceRate = (float)referenceHits / shots;
                TestContext.Out.WriteLine($"10m {(strafing ? "strafing" : "stationary")}, {shots} shots, centred {perfect:P1}, AI {rate:P1}, previous radii AI {referenceRate:P1}");
                Assert.That(shots, Is.GreaterThan(1500));
                Assert.That(referenceRate, Is.InRange(.1f, .65f));
                Assert.That(referenceRate, Is.LessThan((float)referencePerfect / shots * .7f));
                Assert.That(rate, Is.GreaterThan(referenceRate).And.LessThan(perfect));
                Assert.That(perfect, Is.LessThan(1), "The new spread also affects centred shots");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
