using System.Collections.Generic;
using Kocp.Combat;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kocp.AI.Tests
{
    public sealed class AiShootingTests
    {
        readonly object target = new object();
        void Step(AiShootingController controller, float dt, bool ready = true, bool moving = false,
            float suppression = 1, float distance = 10, object identity = null, AiAimRegion region = AiAimRegion.Body)
            => controller.Tick(dt, identity ?? target, region, ready, moving, suppression, distance, .5f, .5f);

        [Test]
        public void MixedOpeningFiresUnaimedThenPreparesBeforeAnAimedBurst()
        {
            var settings = new AiShootingSettings { UnaimedBurstChance = 0, AimPreparationSeconds = .25f };
            var control = new AiShootingController(settings, 123);
            Step(control, 0);
            Assert.That(control.Fire, Is.True); Assert.That(control.Aiming, Is.False);
            Step(control, .5f);
            Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.Pause)); Assert.That(control.CompletedBursts, Is.EqualTo(1));
            Step(control, .5f);
            Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.PreparingAim));
            Assert.That(control.Fire, Is.False); Assert.That(control.Aiming, Is.True);
            Step(control, .125f); Assert.That(control.Fire, Is.False);
            Step(control, .125f); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.AimedBurst));
        }

        [TestCase(AiShootingMode.UnaimedOnly, 0f, false)]
        [TestCase(AiShootingMode.PreferAimed, 1f, true)]
        [TestCase(AiShootingMode.Mixed, 0f, true)]
        [TestCase(AiShootingMode.Mixed, 1f, false)]
        public void ModesAndProbabilityEndpointsControlEveryEligibleBurst(AiShootingMode mode, float chance, bool precise)
        {
            var control = new AiShootingController(new AiShootingSettings {
                Mode = mode, UnaimedBurstChance = chance, OpeningUnaimedBursts = 0, AimPreparationSeconds = 0
            }, 123);
            for (int i = 0; i < 20; i++)
            {
                Step(control, i == 0 ? 0 : 1);
                Assert.That(control.Fire, Is.True); Assert.That(control.Aiming, Is.EqualTo(precise));
            }
        }

        [Test]
        public void OpeningBurstCountAndMidBurstEditsDoNotRerollEveryFrame()
        {
            var settings = new AiShootingSettings { OpeningUnaimedBursts = 2, UnaimedBurstChance = 1, AimPreparationSeconds = 0 };
            var control = new AiShootingController(settings, 123);
            Step(control, 0); settings.UnaimedBurstChance = 0;
            for (int i = 0; i < 4; i++) { Step(control, .125f); Assert.That(control.Aiming, Is.False); }
            Step(control, .5f); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.UnaimedBurst));
            Step(control, 1); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.AimedBurst));
            settings.UnaimedBurstChance = 1;
            Step(control, .125f); Assert.That(control.Aiming, Is.True, "Changing odds applies to the next burst.");
            Step(control, .875f); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.UnaimedBurst));
        }

        [Test]
        public void MixedDistributionIsStablePerBurstAndUsesAnIndependentSeed()
        {
            var settings = new AiShootingSettings { OpeningUnaimedBursts = 0, AimPreparationSeconds = 0 };
            var a = new AiShootingController(settings, 123); var b = new AiShootingController(settings, 123);
            var other = new AiShootingController(settings, 456);
            int unaimed = 0, differences = 0;
            for (int i = 0; i < 600; i++)
            {
                Step(a, i == 0 ? 0 : 1); Step(b, i == 0 ? 0 : 1); Step(other, i == 0 ? 0 : 1);
                Assert.That(a.Aiming, Is.EqualTo(b.Aiming));
                if (!a.Aiming) unaimed++;
                if (a.Aiming != other.Aiming) differences++;
            }
            Assert.That(unaimed / 600f, Is.InRange(.59f, .71f));
            Assert.That(differences, Is.GreaterThan(150));
        }

        [TestCase(true, 1f, 10f)]
        [TestCase(false, .6f, 10f)]
        [TestCase(false, 1f, 5f)]
        public void MovementSuppressionAndCloseRangeDowngradeWithoutExtendingTheBurst(bool moving, float suppression, float distance)
        {
            var control = new AiShootingController(new AiShootingSettings { Mode = AiShootingMode.PreferAimed, AimPreparationSeconds = 0 }, 123);
            Step(control, .125f); Assert.That(control.Aiming, Is.True);
            Step(control, .125f, moving: moving, suppression: suppression, distance: distance);
            Assert.That(control.Fire, Is.True); Assert.That(control.Aiming, Is.False);
            Step(control, .125f); Assert.That(control.Aiming, Is.False, "Recovering does not upgrade a burst halfway through.");
            Step(control, .125f); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.Pause));
            Step(control, .5f); Assert.That(control.Aiming, Is.True);
        }

        [Test]
        public void InterruptedPreparationFallsBackToUnaimedAndModeCanChangeAtRuntime()
        {
            var settings = new AiShootingSettings { Mode = AiShootingMode.PreferAimed };
            var control = new AiShootingController(settings, 123);
            Step(control, .5f); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.PreparingAim));
            Step(control, 0, moving: true); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.UnaimedBurst));
            settings.Mode = AiShootingMode.UnaimedOnly;
            Step(control, 10); Assert.That(control.Aiming, Is.False);
        }

        [Test]
        public void LostReadinessAndTargetOrRegionChangesRequireANewOpening()
        {
            var control = new AiShootingController(new AiShootingSettings { UnaimedBurstChance = 0, AimPreparationSeconds = 0 }, 123);
            Step(control, 1); Assert.That(control.Aiming, Is.True);
            Step(control, 5, ready: false);
            Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.Idle)); Assert.That(control.CompletedBursts, Is.Zero);
            Assert.That(control.Fire, Is.False); Assert.That(control.Aiming, Is.False);
            Step(control, 0); Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.UnaimedBurst));
            Step(control, 1); Step(control, 0, identity: new object());
            Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.UnaimedBurst));
            Step(control, 1); Step(control, 0, region: AiAimRegion.Head);
            Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.UnaimedBurst));
            control.Reset(); Assert.That(control.Fire, Is.False); Assert.That(control.Aiming, Is.False);
        }

        [Test]
        public void MissingTargetCannotFireEvenWithStaleReadiness()
        {
            var control = new AiShootingController(new AiShootingSettings(), 123);
            Step(control, 0); Assert.That(control.Fire, Is.True);
            control.Tick(1, null, AiAimRegion.Body, true, false, 1, 10, .5f, .5f);
            Assert.That(control.Phase, Is.EqualTo(AiShootingPhase.Idle));
        }

        [Test]
        public void BurstDecisionsAndPreparationAreConsistentAcrossFrameRates()
        {
            List<AiShootingPhase> Run(int rate)
            {
                var control = new AiShootingController(new AiShootingSettings { AimPreparationSeconds = .25f }, 123);
                var result = new List<AiShootingPhase>(); var previous = AiShootingPhase.Idle;
                for (int i = 0; i < (int)(37.125f * rate); i++)
                {
                    Step(control, 1f / rate);
                    if (control.Phase != previous && control.Fire) result.Add(control.Phase);
                    previous = control.Phase;
                }
                return result;
            }
            CollectionAssert.AreEqual(Run(30), Run(120));
        }

        [Test]
        public void RequestsUseRealWeaponPrecisionAndPreparationNeverConsumesAmmunition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_hka.asset");
            string original = EditorJsonUtility.ToJson(definition);
            var settings = new AiShootingSettings { Mode = AiShootingMode.UnaimedOnly };
            var control = new AiShootingController(settings, 123);
            var weapon = new WeaponSystem(new[] { definition }); var world = new RecordingWorld();
            for (int i = 0; i < 8; i++)
            {
                Step(control, .05f); weapon.SetCommand(control.Fire, control.Fire, false, Vector3.forward * 10, control.Aiming);
                weapon.Tick(.05f); weapon.ProcessFire(world, Vector3.zero, Vector3.zero);
            }
            Assert.That(world.Shots.Count, Is.GreaterThan(0));
            foreach (var shot in world.Shots)
                Assert.That(shot.StanceSpreadDegrees, Is.EqualTo(definition.unaimedHalfAngleDegrees - definition.aimedHalfAngleDegrees).Within(.0001f));
            int rounds = weapon.State.Rounds, shots = world.Shots.Count;
            settings.Mode = AiShootingMode.PreferAimed;
            for (int i = 0; i < 18; i++)
            {
                Step(control, .05f); Assert.That(control.Fire, Is.False);
                weapon.SetCommand(control.Fire, control.Fire, false, Vector3.forward * 10, control.Aiming);
                weapon.Tick(.05f); Assert.That(weapon.ProcessFire(world, Vector3.zero, Vector3.zero), Is.False);
            }
            Assert.That(weapon.State.Rounds, Is.EqualTo(rounds)); Assert.That(world.Shots.Count, Is.EqualTo(shots));
            Assert.That(weapon.State.SpreadHalfAngleDegrees, Is.LessThan(definition.aimedHalfAngleDegrees + definition.SpreadSpanDegrees * .05f));
            for (int i = 0; i < 6; i++)
            {
                Step(control, .05f); weapon.SetCommand(control.Fire, control.Fire, false, Vector3.forward * 10, control.Aiming);
                weapon.Tick(.05f); weapon.ProcessFire(world, Vector3.zero, Vector3.zero);
            }
            Assert.That(world.Shots.Count, Is.GreaterThan(shots));
            Assert.That(world.Shots[shots].StanceSpreadDegrees, Is.LessThan(.02f));
            Assert.That(EditorJsonUtility.ToJson(definition), Is.EqualTo(original), "AI never modifies the shared weapon definition.");
        }

        sealed class RecordingWorld : IWeaponShotWorld
        {
            public readonly List<GunplayShot> Shots = new List<GunplayShot>();
            public GunplayShot Resolve(WeaponFireContext context)
            {
                var shot = GunplayResolver.Resolve(context.Definition, context.Origin, context.Cursor,
                    context.BloomDegrees, context.Suppression, System.Array.Empty<DamageableTarget>(), null, context.Seed, stanceSpreadDegrees: context.StanceSpreadDegrees);
                Shots.Add(shot); return shot;
            }
        }
    }
}
