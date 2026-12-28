using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.WeaponAssets;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    // This test assembly cannot reference the character, animation or input assemblies.
    public sealed class WeaponSystemTests
    {
        readonly List<Object> cleanup = new List<Object>();
        sealed class ShotWorld : IWeaponShotWorld
        {
            public int Calls;
            public WeaponFireContext Context;
            public GunplayShot Resolve(WeaponFireContext context)
            {
                Calls++; Context = context;
                return GunplayResolver.Resolve(context.Definition, context.Origin, context.Cursor,
                    context.BloomDegrees, context.Suppression, Array.Empty<DamageableTarget>(), null, context.Seed, stanceSpreadDegrees: context.StanceSpreadDegrees,
                    spreadRandom: context.SpreadRandom);
            }
        }

        WeaponDefinition Definition()
        {
            var definition = ScriptableObject.CreateInstance<WeaponDefinition>(); cleanup.Add(definition);
            var profile = ScriptableObject.CreateInstance<WeaponAssetProfile>(); cleanup.Add(profile);
            profile.feedStyle = FeedStyle.Magazine;
            profile.reloadStages = new[]
            {
                new ReloadStageSetting { name = "Detach", eventName = "DetachMagazine", seconds = .1f, eventTimeNormalized = .5f, interruptible = true },
                new ReloadStageSetting { name = "Insert", eventName = "InsertMagazine", seconds = .2f, eventTimeNormalized = .5f, interruptible = false },
                new ReloadStageSetting { name = "Cycle", eventName = "CycleAction", seconds = .1f, eventTimeNormalized = .5f, interruptible = true }
            };
            definition.animationProfile = profile; definition.id = "test"; definition.fireMode = WeaponFireMode.Automatic;
            return definition;
        }

        static void Press(WeaponSystem system, bool sprint = false)
        { system.SetCommand(true, true, sprint, Vector3.forward * 5); system.Tick(0); }
        static bool Fire(WeaponSystem system, IWeaponShotWorld world, bool permitted = true)
            => system.ProcessFire(world, Vector3.zero, Vector3.zero, .8f, 42, permitted);

        [TearDown] public void Cleanup()
        { foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear(); }

        [Test]
        public void ShotgunSnapshotsPreShotAngleAndCommitsOneShellWithoutCharacter()
        {
            var definition = Definition(); definition.pellets = 7; definition.bloomPerShotDegrees = .15f;
            var system = new WeaponSystem(new[] { definition }); var world = new ShotWorld();
            int shots = 0, resolutions = 0;
            system.ShotFired += _ => shots++;
            system.GunplayResolved += _ => resolutions++;
            Press(system); Assert.That(Fire(system, world), Is.True);
            Assert.That(world.Context.BloomDegrees, Is.Zero);
            Assert.That(world.Context.StanceSpreadDegrees, Is.EqualTo(2.64f).Within(.00001f));
            Assert.That(system.LastShot.SpreadHalfAngleDegrees, Is.EqualTo(4.048f).Within(.00001f));
            Assert.That(system.LastShot.Pellets.Length, Is.EqualTo(7));
            Assert.That(system.State.BloomDegrees, Is.EqualTo(.15f));
            Assert.That(system.State.RecoilOffset.magnitude, Is.EqualTo(WeaponRecoilMath.AimKickDistance(definition.recoilPerShot,
                1 - definition.SpreadFraction(system.LastShot.SpreadHalfAngleDegrees))).Within(.00001f));
            Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity - 1));
            Assert.That(shots, Is.EqualTo(1)); Assert.That(resolutions, Is.EqualTo(1));
        }

        [Test]
        public void AngularDispersionUsesPreShotAccuracyWithoutMovingTheCursor()
        {
            var definition = Definition(); definition.pellets = 7;
            var system = new WeaponSystem(new[] { definition }); var world = new ShotWorld();
            Vector3 cursor = Vector3.forward * 10;
            system.SetCommand(false, false, false, cursor, aiming: true); system.Tick(3);
            system.SetCommand(true, true, false, cursor, aiming: true); system.Tick(0);
            Assert.That(system.ProcessFire(world, Vector3.zero, Vector3.zero), Is.True);
            Assert.That(system.LastShot.SpreadHalfAngleDegrees, Is.EqualTo(WeaponSpreadMath.MinimumHalfAngleDegrees));
            foreach (var pellet in system.LastShot.Pellets)
            {
                Assert.That(pellet.AngularOffsetDegrees.magnitude, Is.LessThanOrEqualTo(WeaponSpreadMath.MinimumHalfAngleDegrees));
                Assert.That(Vector3.Angle(pellet.NominalDirection, pellet.Direction), Is.LessThanOrEqualTo(WeaponSpreadMath.MinimumHalfAngleDegrees + .01f));
            }
            Assert.That(system.LastShot.Cursor, Is.EqualTo(cursor)); Assert.That(system.InputAimPoint, Is.EqualTo(cursor));
            Assert.That(system.State.BloomDegrees, Is.EqualTo(definition.bloomPerShotDegrees));
        }

        [TestCase("permission")][TestCase("sprint")][TestCase("holster")]
        [TestCase("recovery")][TestCase("empty")][TestCase("reload")][TestCase("cooldown")]
        public void RejectedShotsCannotReachWorldOrEmitFeedback(string gate)
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition }); var world = new ShotWorld();
            if (gate == "empty") for (int i = 0; i < definition.capacity; i++) system.State.TryFire(i, true);
            if (gate == "reload" || gate == "cooldown") system.State.TryFire(0, true);
            if (gate == "reload") Assert.That(system.RequestReload(), Is.True);
            if (gate == "holster") system.ToggleHolster();
            if (gate == "recovery") system.ActionReady = () => false;
            int rounds = system.State.Rounds, shots = 0; system.ShotFired += _ => shots++;
            Press(system, gate == "sprint");
            Assert.That(Fire(system, world, gate != "permission"), Is.False);
            Assert.That(world.Calls, Is.Zero); Assert.That(shots, Is.Zero);
            Assert.That(system.State.Rounds, Is.EqualTo(rounds)); Assert.That(system.State.BloomDegrees, Is.Zero);
        }

        [Test]
        public void SemiAutomaticRequiresReleaseAndNewPressWhileAutomaticFollowsCooldown()
        {
            var definition = Definition(); definition.fireMode = WeaponFireMode.SemiAutomatic;
            var system = new WeaponSystem(new[] { definition }); var world = new ShotWorld();
            Press(system); Assert.That(Fire(system, world), Is.True);
            system.Tick(1); Assert.That(Fire(system, world), Is.False);
            Press(system); Assert.That(Fire(system, world), Is.False);
            system.SetCommand(false, false, false, Vector3.forward * 5); system.Tick(0);
            Press(system); Assert.That(Fire(system, world), Is.True);
            definition.fireMode = WeaponFireMode.Automatic;
            Assert.That(Fire(system, world), Is.False);
            system.Tick(definition.secondsPerShot); Assert.That(Fire(system, world), Is.True);
        }

        [Test]
        public void ManualCycleAndCooldownBothHaveToFinish()
        {
            var definition = Definition(); definition.manualCycle = true; definition.cycleSeconds = .55f;
            var system = new WeaponSystem(new[] { definition }); var world = new ShotWorld();
            Press(system); Assert.That(Fire(system, world), Is.True);
            system.Tick(.2f); Assert.That(Fire(system, world), Is.False);
            system.Tick(.36f); Assert.That(system.State.NeedsCycle, Is.False); Assert.That(Fire(system, world), Is.True);
        }

        [Test]
        public void SwitchingPreservesAmmoAndRecoversEachWeaponsBloomAndRecoil()
        {
            var definition = Definition(); definition.spreadRecoveryRate = .0625f;
            var system = new WeaponSystem(new[] { definition, definition }); var other = new WeaponSystem(new[] { definition });
            Press(system); Fire(system, new ShotWorld()); system.RequestEquip(1); system.Tick(.5f);
            Assert.That(system.State.BloomDegrees, Is.Zero); Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity));
            system.RequestEquip(0); system.Tick(.5f);
            float response=definition.spreadRecoveryRate;
            Assert.That(system.State.BloomDegrees, Is.EqualTo(definition.bloomPerShotDegrees*Mathf.Exp(-response*1f)).Within(.00001f));
            Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity - 1));
            Assert.That(other.State.Rounds, Is.EqualTo(definition.capacity)); Assert.That(other.State.BloomDegrees, Is.Zero);
            system.Tick(200); Assert.That(system.State.BloomDegrees, Is.Zero); Assert.That(system.State.RecoilOffset, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void SwitchWaitsForCommittedReloadAndHostRecovery()
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition, definition });
            system.State.TryFire(0, true); int total = system.State.Rounds + system.State.Reserve;
            Assert.That(system.RequestReload(), Is.True); system.Tick(.1f);
            Assert.That(system.State.MagazineInstalled, Is.False);
            bool ready = true; system.ActionReady = () => ready; system.ReloadFinished += _ => ready = false;
            system.RequestEquip(1); Assert.That(system.CurrentIndex, Is.Zero);
            system.Tick(1); Assert.That(system.CurrentIndex, Is.Zero);
            Assert.That(system.State.Rounds + system.State.Reserve, Is.EqualTo(total));
            Assert.That(system.State.MagazineInstalled, Is.True);
            ready = true; system.Tick(0); Assert.That(system.IsSwitching, Is.True);
            system.Tick(.5f); Assert.That(system.CurrentIndex, Is.EqualTo(1));
        }

        [Test]
        public void SuspendPreservesDetachedMagazineAndResumeDoesNotDuplicateAmmo()
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition });
            system.State.TryFire(0, true); int total = system.State.Rounds + system.State.Reserve;
            system.RequestReload(); system.Tick(.06f); system.Suspend();
            Assert.That(system.State.MagazineInstalled, Is.False); Assert.That(system.IsReloading, Is.False);
            Assert.That(system.RequestReload(), Is.True); system.Tick(1);
            Assert.That(system.State.MagazineInstalled, Is.True);
            Assert.That(system.State.Rounds + system.State.Reserve, Is.EqualTo(total));
            Assert.That(Fire(system, new ShotWorld()), Is.False, "Suspension clears held fire");
        }

        [Test]
        public void ReentrantFeedbackCannotFireAnotherShot()
        {
            var system = new WeaponSystem(new[] { Definition() }); var world = new ShotWorld();
            system.ShotFired += _ => { system.Tick(1); Assert.That(Fire(system, world), Is.False); };
            Press(system); Assert.That(Fire(system, world), Is.True); Assert.That(world.Calls, Is.EqualTo(1));
        }

        [Test]
        public void FasterBloomRemainsCappedAndFrameIndependent()
        {
            var definition = Definition();
            Assert.That(definition.bloomPerShotDegrees, Is.EqualTo(.7425f));
            var a = new WeaponState(definition); var b = new WeaponState(definition);
            for (int i = 0; i < 100; i++) { a.AddGunplayImpulse(Vector3.forward); b.AddGunplayImpulse(Vector3.forward); }
            Assert.That(a.SpreadHalfAngleDegrees, Is.EqualTo(definition.maxHalfAngleDegrees).Within(.00001f));
            for (int i = 0; i < 60; i++) a.RecoverGunplay(1f / 60);
            b.RecoverGunplay(1);
            Assert.That(a.BloomDegrees, Is.EqualTo(b.BloomDegrees).Within(.00001f));
            Assert.That(a.RecoilOffset.magnitude, Is.EqualTo(b.RecoilOffset.magnitude).Within(.00001f));
        }

        [Test]
        public void ShippedDefinitionsDoubleSpreadAndPreservePerWeaponRecoveryTime()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");
            Assert.That(Array.FindAll(catalog.weapons,d=>d.slot==WeaponSlot.Primary).Length, Is.EqualTo(12));
            foreach (var d in catalog.weapons)
            {
                Assert.That(d.gunplayVersion, Is.EqualTo(6), d.id);
                Assert.That(d.aimedHalfAngleDegrees, Is.EqualTo(.44f * 2), d.id);
                Assert.That(d.unaimedHalfAngleDegrees, Is.EqualTo(1.76f * 2), d.id);
                Assert.That(d.maxHalfAngleDegrees, Is.EqualTo(3.08f * 2), d.id);
                bool shotgun = d.id == "bm4" || d.id == "m500";
                bool precision = d.id == "sr25sr93j1" || d.id == "sscm";
                bool primary = d.slot == WeaponSlot.Primary;
                float oldBase = primary ? (shotgun ? .78f : precision ? 1.26f : .96f) :
                    d.id == "glock18" ? .9f : d.slot == WeaponSlot.Secondary ? .97f : .98f;
                float oldBloom = primary ? (shotgun ? .30f : precision ? .36f : .135f) : d.id == "glock18" ? .08f : .1f;
                float oldRecovery = primary ? (shotgun ? .60f : .88f) : 1.1f;
                Assert.That(d.bloomPerShotDegrees, Is.EqualTo(oldBloom * 5.28f / oldBase).Within(.00001f), d.id);
                Assert.That(d.spreadRecoveryRate, Is.EqualTo(6 * oldRecovery / oldBase).Within(.00001f), d.id);
            }
        }

        [Test]
        public void WalkingAndUnaimedShareBaselineAndImprovementRequiresRecovery()
        {
            var system = new WeaponSystem(new[] { Definition() });
            var state = system.State; Vector3 point = Vector3.forward * 10;
            float low = state.Definition.unaimedHalfAngleDegrees;
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true, moving: true);
            system.Tick(1);
            Assert.That(state.AccuracyState, Is.EqualTo(WeaponAccuracyState.Unaimed));
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true);
            Assert.That(state.StanceHalfAngleDegrees, Is.EqualTo(state.Definition.aimedHalfAngleDegrees));
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f), "Pressing aim must not grant instant accuracy");
            system.Tick(.25f);
            float response=state.Definition.spreadRecoveryRate;
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(state.StanceHalfAngleDegrees-(state.StanceHalfAngleDegrees-low)*Mathf.Exp(-response*.25f)).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true);
            system.Tick(1);
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(state.Definition.aimedHalfAngleDegrees).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true, moving: true);
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f), "Starting movement worsens accuracy immediately");
            system.SetCommand(false, false, false, point);
            Assert.That(state.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f));
        }

        [TestCase(30)][TestCase(60)][TestCase(120)]
        public void BloomAndStateTransitionShareOneRecoveryBudgetAtEveryFrameRate(int fps)
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition });
            for (int i = 0; i < 3; i++) system.State.AddGunplayImpulse(Vector3.up);
            float before = system.State.SpreadHalfAngleDegrees;
            system.SetCommand(false, false, false, Vector3.forward, aiming: true);
            for (int i = 0; i < fps; i++) system.Tick(.7f / fps);
            float response=definition.spreadRecoveryRate;
            Assert.That(system.State.SpreadHalfAngleDegrees, Is.EqualTo(definition.aimedHalfAngleDegrees-(definition.aimedHalfAngleDegrees-before)*Mathf.Exp(-response*.7f)).Within(.00001f));
            var world = new ShotWorld();
            system.SetCommand(true, true, false, Vector3.forward, aiming: true); system.Tick(0);
            float beforeShot = system.SpreadHalfAngleDegrees(.8f);
            Assert.That(Fire(system, world), Is.True);
            Assert.That(system.LastShot.SpreadHalfAngleDegrees, Is.EqualTo(beforeShot).Within(.00001f));
            Assert.That(world.Context.BloomDegrees + world.Context.StanceSpreadDegrees, Is.EqualTo((beforeShot - definition.maxHalfAngleDegrees * .2f) / .8f - definition.aimedHalfAngleDegrees).Within(.00001f));
        }

        [Test]
        public void ReleasingAimKeepsShotBloomAndSwitchingCannotBypassStateRecovery()
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition, definition });
            system.SetCommand(false, false, false, Vector3.forward, aiming: true); system.Tick(2);
            system.State.AddGunplayImpulse(Vector3.up);
            float bloom = system.State.BloomDegrees;
            system.SetCommand(false, false, false, Vector3.forward);
            float low = definition.unaimedHalfAngleDegrees;
            Assert.That(system.State.BloomDegrees, Is.EqualTo(bloom));
            Assert.That(system.State.SpreadHalfAngleDegrees, Is.EqualTo(low + bloom).Within(.00001f));
            system.SetCommand(false, false, false, Vector3.forward, aiming: true);
            // Slow recovery keeps debt above the normal settled-accuracy threshold during both transitions.
            definition.spreadRecoveryRate = 1;
            system.RequestEquip(1); system.Tick(.5f);
            Assert.That(system.State.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f));
            system.RequestEquip(0); system.Tick(.5f);
            Assert.That(system.State.SpreadHalfAngleDegrees, Is.EqualTo(low + bloom * Mathf.Exp(-definition.spreadRecoveryRate)).Within(.00001f));
            definition.spreadRecoveryRate = 6;
            system.ToggleHolster(); system.Tick(2); system.ToggleHolster();
            Assert.That(system.State.SpreadHalfAngleDegrees, Is.EqualTo(low).Within(.00001f), "Holstering cannot pre-recover aimed accuracy");
        }

        [TestCase(30)][TestCase(60)][TestCase(120)]
        public void SwitchHasOneHandoffAndBlocksFireReloadAndActionsUntilRaised(int fps)
        {
            var definition = Definition();
            using var system = new WeaponSystem(new[] { definition, definition });
            var world = new ShotWorld(); int changes = 0;
            system.EquippedChanged += _ => changes++;
            int total = system.State.Rounds + system.State.Reserve;
            system.RequestEquip(1);
            Assert.That(system.CurrentIndex, Is.Zero);
            Assert.That(system.SwitchPoseWeight, Is.Zero);
            int guard = 0;
            while (system.IsSwitching && guard++ < fps * 2)
            {
                Assert.That(system.CanBeginAction, Is.False);
                Assert.That(system.RequestReload(), Is.False);
                Press(system); Assert.That(Fire(system, world), Is.False);
                system.RequestEquip(1); // Repeated input must not restart the transition.
                system.Tick(1f / fps);
            }
            Assert.That(system.IsSwitching, Is.False);
            Assert.That(system.CurrentIndex, Is.EqualTo(1));
            Assert.That(changes, Is.EqualTo(1)); Assert.That(world.Calls, Is.Zero);
            Assert.That(system.SwitchPoseWeight, Is.Zero);
            Assert.That(system.StateAt(0).Rounds + system.StateAt(0).Reserve, Is.EqualTo(total));
            Assert.That(system.CanBeginAction, Is.True);
            Press(system); Assert.That(Fire(system, world), Is.True);
        }

        [TestCase(false)][TestCase(true)]
        public void SuspendCancelsSwitchWithoutRevertingCommittedEquipment(bool afterHandoff)
        {
            using var system = new WeaponSystem(new[] { Definition(), Definition() });
            system.RequestEquip(1);
            system.Tick(afterHandoff ? .2f : .05f);
            int current = system.CurrentIndex;
            system.Suspend(); system.Tick(10);
            Assert.That(system.CurrentIndex, Is.EqualTo(current));
            Assert.That(current, Is.EqualTo(afterHandoff ? 1 : 0));
            Assert.That(system.IsActionBusy, Is.False);
            Assert.That(system.SwitchPoseWeight, Is.Zero);
        }

        [Test]
        public void LongFrameCrossesBothSwitchPhasesExactlyOnce()
        {
            using var system = new WeaponSystem(new[] { Definition(), Definition() });
            int changes = 0; system.EquippedChanged += _ => changes++;
            system.RequestEquip(-1); system.RequestEquip(0);
            Assert.That(system.IsSwitching, Is.False);
            system.RequestEquip(1); system.Tick(10); system.Tick(10);
            Assert.That(changes, Is.EqualTo(1)); Assert.That(system.CurrentIndex, Is.EqualTo(1));
            Assert.That(system.IsSwitching, Is.False);
        }

        DamageableTarget Target()
        {
            var targetObject = new GameObject("Standalone target"); cleanup.Add(targetObject);
            targetObject.transform.position = Vector3.forward * 5;
            var target = targetObject.AddComponent<DamageableTarget>();
            foreach (var zone in target.Zones) { zone.LocalCenter = Vector3.zero; zone.InnerRadius = 0; zone.OuterRadius = 1; }
            target.ResetTarget();
            return target;
        }

        [Test]
        public void PhysicsAdapterRespectsCoverAndTargetPoliciesWithoutAnimator()
        {
            var target = Target(); var definition = Definition();
            var world = new PhysicsWeaponShotWorld { Targets = new[] { target }, HitMask = 1 << 31 };
            var context = new WeaponFireContext(definition, Vector3.zero, Vector3.zero, target.transform.position, 0, 1, 42);
            Assert.That(world.Resolve(context).Hits, Is.EqualTo(1)); target.ResetTarget();
            world.Shooter = target; Assert.That(world.Resolve(context).Hits, Is.Zero); world.Shooter = null;
            world.ShooterRoot = target.transform; Assert.That(world.Resolve(context).Hits, Is.Zero); world.ShooterRoot = null;
            world.TargetFilter = _ => false; Assert.That(world.Resolve(context).Hits, Is.Zero); world.TargetFilter = null;
            world.TargetPointFilter = (_, point) => false; Assert.That(world.Resolve(context).Hits, Is.Zero); world.TargetPointFilter = null;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(wall);
            wall.layer = 31;
            wall.transform.position = Vector3.forward * 2; wall.transform.localScale = new Vector3(5, 5, .2f); Physics.SyncTransforms();
            var shot = world.Resolve(context);
            Assert.That(shot.Hits, Is.Zero); Assert.That(shot.Threats, Is.Empty); Assert.That(shot.Pellets[0].End.z, Is.LessThan(2));
            wall.transform.localScale = new Vector3(.01f, .01f, .2f); Physics.SyncTransforms();
            Assert.That(world.Resolve(context).Hits, Is.EqualTo(1), "The dispersed ray passes beside the small cover");
        }

        [Test]
        public void BlockedBarrelConsumesShotButCannotDamageOrSuppress()
        {
            var target = Target(); var definition = Definition();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(wall);
            wall.layer = 31;
            wall.transform.position = Vector3.forward * .5f; wall.transform.localScale = new Vector3(5, 5, .2f); Physics.SyncTransforms();
            var system = new WeaponSystem(new[] { definition }); Press(system);
            var world = new PhysicsWeaponShotWorld { Targets = new[] { target }, HitMask = 1 << 31 };
            Assert.That(system.ProcessFire(world, Vector3.forward, Vector3.zero), Is.True);
            Assert.That(system.LastShot.Blocked, Is.True); Assert.That(system.LastShot.Hits, Is.Zero);
            Assert.That(system.LastShot.Threats, Is.Empty); Assert.That(target.HitCount, Is.Zero);
            Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity - 1));
        }
    }
}
