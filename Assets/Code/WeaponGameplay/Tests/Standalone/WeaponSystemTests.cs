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
                    context.Bloom, context.Suppression, Array.Empty<DamageableTarget>(), null, context.Seed, stanceLoss: context.StanceLoss);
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
        public void ShotgunSnapshotsOldAccuracyAndCommitsOneShellWithoutCharacter()
        {
            var definition = Definition(); definition.pellets = 7; definition.bloomPerShot = .15f;
            var system = new WeaponSystem(new[] { definition }); var world = new ShotWorld();
            int shots = 0, resolutions = 0;
            system.ShotFired += _ => shots++;
            system.GunplayResolved += _ => resolutions++;
            Press(system); Assert.That(Fire(system, world), Is.True);
            Assert.That(world.Context.Bloom, Is.Zero);
            Assert.That(world.Context.StanceLoss, Is.EqualTo(.32f).Within(.00001f));
            Assert.That(system.LastShot.Accuracy, Is.EqualTo(.384f).Within(.00001f));
            Assert.That(system.LastShot.Pellets.Length, Is.EqualTo(7));
            Assert.That(system.State.Bloom, Is.EqualTo(.15f));
            Assert.That(system.State.RecoilOffset.magnitude, Is.EqualTo(definition.recoilPerShot).Within(.00001f));
            Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity - 1));
            Assert.That(shots, Is.EqualTo(1)); Assert.That(resolutions, Is.EqualTo(1));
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
            Assert.That(system.State.Rounds, Is.EqualTo(rounds)); Assert.That(system.State.Bloom, Is.Zero);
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
            var definition = Definition(); definition.bloomRecovery = .01f;
            var system = new WeaponSystem(new[] { definition, definition }); var other = new WeaponSystem(new[] { definition });
            Press(system); Fire(system, new ShotWorld()); system.RequestEquip(1); system.Tick(.1f);
            Assert.That(system.State.Bloom, Is.Zero); Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity));
            system.RequestEquip(0);
            Assert.That(system.State.Bloom, Is.EqualTo(definition.bloomPerShot - .001f).Within(.00001f));
            Assert.That(system.State.Rounds, Is.EqualTo(definition.capacity - 1));
            Assert.That(other.State.Rounds, Is.EqualTo(definition.capacity)); Assert.That(other.State.Bloom, Is.Zero);
            system.Tick(20); Assert.That(system.State.Bloom, Is.Zero); Assert.That(system.State.RecoilOffset, Is.EqualTo(Vector3.zero));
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
            ready = true; system.Tick(0); Assert.That(system.CurrentIndex, Is.EqualTo(1));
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
            Assert.That(definition.bloomPerShot, Is.EqualTo(.0675f));
            var a = new WeaponState(definition); var b = new WeaponState(definition);
            for (int i = 0; i < 100; i++) { a.AddGunplayImpulse(Vector3.forward); b.AddGunplayImpulse(Vector3.forward); }
            Assert.That(a.AccuracyLoss, Is.EqualTo(definition.baseAccuracy));
            for (int i = 0; i < 60; i++) a.RecoverGunplay(1f / 60);
            b.RecoverGunplay(1);
            Assert.That(a.Bloom, Is.EqualTo(b.Bloom).Within(.00001f));
            Assert.That(a.RecoilOffset.magnitude, Is.EqualTo(b.RecoilOffset.magnitude).Within(.00001f));
        }

        [Test]
        public void ShippedDefinitionsUseDoubleRecoveryAndSharedMovingUnaimedBaseline()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");
            Assert.That(catalog.weapons.Length, Is.EqualTo(12));
            foreach (var definition in catalog.weapons)
            {
                bool shotgun = definition.id == "bm4" || definition.id == "m500";
                bool precision = definition.id == "sr25sr93j1" || definition.id == "sscm";
                Assert.That(definition.gunplayVersion, Is.EqualTo(3), definition.id);
                Assert.That(definition.bloomPerShot, Is.EqualTo(shotgun ? .15f : precision ? .18f : .0675f).Within(.00001f), definition.id);
                Assert.That(definition.bloomRecovery, Is.EqualTo(shotgun ? .30f : .44f), definition.id);
                Assert.That(definition.unaimedAccuracyMultiplier, Is.EqualTo(.6f), definition.id);
            }
        }

        [Test]
        public void WalkingAndUnaimedShareBaselineAndImprovementRequiresRecovery()
        {
            var system = new WeaponSystem(new[] { Definition() });
            var state = system.State; Vector3 point = Vector3.forward * 10;
            float low = state.Definition.baseAccuracy * state.Definition.unaimedAccuracyMultiplier;
            Assert.That(state.Accuracy, Is.EqualTo(low).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true, moving: true);
            system.Tick(1);
            Assert.That(state.AccuracyState, Is.EqualTo(WeaponAccuracyState.Unaimed));
            Assert.That(state.Accuracy, Is.EqualTo(low).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true);
            Assert.That(state.AccuracyBaseline, Is.EqualTo(state.Definition.baseAccuracy));
            Assert.That(state.Accuracy, Is.EqualTo(low).Within(.00001f), "Pressing aim must not grant instant accuracy");
            system.Tick(.25f);
            Assert.That(state.Accuracy, Is.EqualTo(low + .11f).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true);
            system.Tick(1);
            Assert.That(state.Accuracy, Is.EqualTo(state.Definition.baseAccuracy).Within(.00001f));
            system.SetCommand(false, false, false, point, aiming: true, moving: true);
            Assert.That(state.Accuracy, Is.EqualTo(low).Within(.00001f), "Starting movement worsens accuracy immediately");
            system.SetCommand(false, false, false, point);
            Assert.That(state.Accuracy, Is.EqualTo(low).Within(.00001f));
        }

        [TestCase(30)][TestCase(60)][TestCase(120)]
        public void BloomAndStateTransitionShareOneRecoveryBudgetAtEveryFrameRate(int fps)
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition });
            for (int i = 0; i < 3; i++) system.State.AddGunplayImpulse(Vector3.up);
            float before = system.State.Accuracy;
            system.SetCommand(false, false, false, Vector3.forward, aiming: true);
            for (int i = 0; i < fps; i++) system.Tick(.7f / fps);
            Assert.That(system.State.Accuracy, Is.EqualTo(before + definition.bloomRecovery * .7f).Within(.00001f));
            var world = new ShotWorld();
            system.SetCommand(true, true, false, Vector3.forward, aiming: true); system.Tick(0);
            float beforeShot = system.CurrentAccuracy(.8f);
            Assert.That(Fire(system, world), Is.True);
            Assert.That(system.LastShot.Accuracy, Is.EqualTo(beforeShot).Within(.00001f));
            Assert.That(world.Context.AccuracyLoss, Is.EqualTo(definition.baseAccuracy - beforeShot / .8f).Within(.00001f));
        }

        [Test]
        public void ReleasingAimKeepsShotBloomAndSwitchingCannotBypassStateRecovery()
        {
            var definition = Definition(); var system = new WeaponSystem(new[] { definition, definition });
            system.SetCommand(false, false, false, Vector3.forward, aiming: true); system.Tick(2);
            system.State.AddGunplayImpulse(Vector3.up);
            float bloom = system.State.Bloom;
            system.SetCommand(false, false, false, Vector3.forward);
            float low = definition.baseAccuracy * definition.unaimedAccuracyMultiplier;
            Assert.That(system.State.Bloom, Is.EqualTo(bloom));
            Assert.That(system.State.Accuracy, Is.EqualTo(low - bloom).Within(.00001f));
            system.SetCommand(false, false, false, Vector3.forward, aiming: true);
            system.RequestEquip(1);
            Assert.That(system.State.Accuracy, Is.EqualTo(low).Within(.00001f));
            system.RequestEquip(0);
            Assert.That(system.State.Accuracy, Is.EqualTo(low - bloom).Within(.00001f));
            system.ToggleHolster(); system.Tick(2); system.ToggleHolster();
            Assert.That(system.State.Accuracy, Is.EqualTo(low).Within(.00001f), "Holstering cannot pre-recover aimed accuracy");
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
            var target = Target(); var definition = Definition(); definition.baseAccuracy = 10;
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
            Assert.That(world.Resolve(context).Hits, Is.EqualTo(1), "An exposed silhouette sample permits AA");
        }

        [Test]
        public void BlockedBarrelConsumesShotButCannotDamageOrSuppress()
        {
            var target = Target(); var definition = Definition(); definition.baseAccuracy = 10;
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
