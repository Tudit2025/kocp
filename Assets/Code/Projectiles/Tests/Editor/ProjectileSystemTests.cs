using System;
using System.Collections;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.Throwables;
using Kocp.WeaponGameplay;
using Kocp.WorldMap;
using Kocp.PlayerVisualHints.Projectiles;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Tests
{
    public sealed class ProjectileEffectProbe : MonoBehaviour, IThrowableEffect
    {
        public int Count;
        public void Execute(ThrowableDetonation context) => Count++;
    }
    public sealed class ProjectileSystemTests
    {
        readonly List<Object> objects = new List<Object>();
        GameObject Create(string name, Vector3 position = default)
        { var value = new GameObject(name); value.transform.position = position; objects.Add(value); return value; }
        ProjectileProfile Profile(ProjectileTrigger trigger = ProjectileTrigger.Contact)
        {
            var profile = ScriptableObject.CreateInstance<ProjectileProfile>(); objects.Add(profile);
            profile.Motion = ProjectileMotionKind.Straight; return profile;
        }
        WeaponDefinition Definition(WeaponDelivery delivery = WeaponDelivery.Rocket)
        {
            var value = ScriptableObject.CreateInstance<WeaponDefinition>(); objects.Add(value);
            value.delivery = delivery; value.projectileSpeed = 100; value.damage = 50; value.blastRadius = 3;
            value.projectileProfile = Profile(); var payload = ScriptableObject.CreateInstance<ProjectilePayload>(); objects.Add(payload); payload.Damage = 50; payload.Radius = 3; value.projectileProfile.Payload = payload; return value;
        }
        GameWeaponController Owner()
        { var value = Create("Owner").AddComponent<GameWeaponController>(); value.enabled = false; return value; }
        DamageableTarget Target(Vector3 position)
        {
            var go = Create("Target", position); go.AddComponent<BoxCollider>();
            var target = go.AddComponent<DamageableTarget>(); target.MaximumHealth = 500; target.MaximumArmor = 0;
            foreach (var zone in target.Zones) zone.LocalCenter = Vector3.zero;
            target.ResetTarget(); return target;
        }
        [SetUp] public void Empty() { if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); }
        [TearDown] public void Cleanup()
        {
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]); objects.Clear();
            foreach (var world in Object.FindObjectsByType<WeaponProjectileWorld>(FindObjectsSortMode.None)) Object.DestroyImmediate(world.gameObject);
            if (ProjectileVisualWorld.Current) Object.DestroyImmediate(ProjectileVisualWorld.Current.gameObject);
            if (ProjectileSimulation.Current) Object.DestroyImmediate(ProjectileSimulation.Current.gameObject);
            if (Kocp.Projectiles.Combat.ProjectileEffectWorld.Current) Object.DestroyImmediate(Kocp.Projectiles.Combat.ProjectileEffectWorld.Current.gameObject);
            if (WeaponParticleWorld.Current) Object.DestroyImmediate(WeaponParticleWorld.Current.gameObject);
        }
        [UnityTearDown] public IEnumerator ExitPlay() { if (Application.isPlaying) yield return new ExitPlayMode(); }

        [Test] public void TimerIgnoresContactAndDetonatesOnce()
        {
            var fuse = new ProjectileFuse(); fuse.Arm(ProjectileTrigger.Timer, .5f, 8);
            Assert.That(fuse.Contact(), Is.False); Assert.That(fuse.Advance(.25f), Is.EqualTo(ProjectileResolution.None));
            Assert.That(fuse.Advance(.25f), Is.EqualTo(ProjectileResolution.Detonate));
            Assert.That(fuse.Advance(5), Is.EqualTo(ProjectileResolution.None)); Assert.That(fuse.Contact(), Is.False);
        }
        [Test] public void ContactOnlyDoesNotExplodeAtFuseOrSafetyExpiry()
        {
            var fuse = new ProjectileFuse(); fuse.Arm(ProjectileTrigger.Contact, .1f, 2);
            Assert.That(fuse.Advance(.5f), Is.EqualTo(ProjectileResolution.None));
            Assert.That(fuse.Advance(2), Is.EqualTo(ProjectileResolution.Expire)); Assert.That(fuse.Resolve(), Is.False);
        }
        [Test] public void ArmingDelayCombinedTriggerAndReuseHaveOneResolution()
        {
            var fuse = new ProjectileFuse(); fuse.Arm(ProjectileTrigger.Timer | ProjectileTrigger.Contact, 2, 4, .2f);
            Assert.That(fuse.Contact(), Is.False); fuse.Advance(.2f); Assert.That(fuse.Contact(), Is.True);
            Assert.That(fuse.Advance(3), Is.EqualTo(ProjectileResolution.None));
            fuse.Arm(ProjectileTrigger.Timer, .4f, 1); Assert.That(fuse.Remaining, Is.EqualTo(.4f));
            Assert.That(fuse.Advance(.4f), Is.EqualTo(ProjectileResolution.Detonate));
        }
        [TestCase(float.NaN)] [TestCase(-1f)] [TestCase(float.PositiveInfinity)]
        public void InvalidTimeCannotCorruptFuse(float time)
        { var fuse = new ProjectileFuse(); fuse.Arm(ProjectileTrigger.Timer, 1, 2); Assert.Throws<ArgumentOutOfRangeException>(() => fuse.Advance(time)); Assert.That(fuse.Remaining, Is.EqualTo(1)); }
        [Test] public void InstanceSettingsRejectTimerBeyondSafetyLifetime()
        { var settings = ProjectileLaunchSettings.Timed(); settings.FuseSeconds = 9; Assert.Throws<ArgumentException>(() => settings.Validate()); }
        [Test] public void BallisticAndStraightMotionsRespectTheirGravity()
        {
            Vector3 origin = Vector3.up, target = new Vector3(3, 0, 10);
            Vector3 velocity = ProjectileMotion.BallisticVelocity(origin, target, 1, .7f);
            Vector3 end = ProjectileMotion.Step(ref velocity, origin, target, ProjectileMotionKind.Ballistic, .7f, 1, 1);
            Assert.That(Vector3.Distance(end, target), Is.LessThan(.0001f));
            velocity = Vector3.forward * 10;
            end = ProjectileMotion.Step(ref velocity, origin, target, ProjectileMotionKind.Straight, 10, 1, 1);
            Assert.That(end.y, Is.EqualTo(1)); Assert.That(velocity, Is.EqualTo(Vector3.forward * 10));
        }
        [Test] public void GuidanceHasBoundedTurnAndConstantSpeed()
        {
            Vector3 velocity = Vector3.forward * 30;
            ProjectileMotion.Step(ref velocity, Vector3.zero, Vector3.right * 10, ProjectileMotionKind.Guided, 0, 90, .1f);
            Assert.That(velocity.magnitude, Is.EqualTo(30).Within(.001f));
            Assert.That(Vector3.Angle(Vector3.forward, velocity), Is.EqualTo(9).Within(.01f));
        }
        [Test] public void RadiusSweepCatchesGrazingThinWallAndIgnoresOwner()
        {
            var owner = Create("Owner"); owner.AddComponent<BoxCollider>();
            var wall = Create("Wall", new Vector3(.18f, 0, 4)); wall.AddComponent<BoxCollider>().size = new Vector3(.1f, 2, .01f);
            Physics.SyncTransforms();
            Assert.That(new Kocp.Spatial.SphereCollisionQuery().Sweep(owner.transform, Vector3.zero, Vector3.forward * 20, .15f, ~0, out var hit), Is.True);
            Assert.That(hit.collider.gameObject, Is.EqualTo(wall));
        }
        [Test] public void SweepCrossesMapSeamUsingCanonicalGeometry()
        {
            var world = Create("Map").AddComponent<MapWorld>(); world.BuildOnStart = false; world.UseSceneBounds = true; world.SceneSize = new Vector2(20, 20); world.Build();
            var owner = Create("Owner", new Vector3(19, 1, 10)); owner.AddComponent<MapEntity>().Bind(world);
            var wall = Create("Canonical wall", new Vector3(1, 1, 10)); wall.AddComponent<BoxCollider>().size = new Vector3(.1f, 3, 3); wall.AddComponent<MapEntity>().Bind(world);
            Physics.SyncTransforms();
            Assert.That(new Kocp.Spatial.SphereCollisionQuery().Sweep(owner.transform, owner.transform.position, new Vector3(23, 1, 10), .1f, ~0, out var hit), Is.True);
            Assert.That(hit.collider.gameObject, Is.EqualTo(wall)); Assert.That(hit.point.x, Is.EqualTo(20.95f).Within(.02f));
        }
        [Test] public void RocketDoesNotDetonateAtCursorAndExpiresWithoutDamage()
        {
            var owner = Owner(); var definition = Definition(); definition.projectileLaunch.MaximumLifetime = 1;
            var world = WeaponProjectileWorld.Ensure(); world.Launch(owner, new WeaponFireContext(definition, Vector3.up, Vector3.up, new Vector3(0, 1, 2), 0, 1, 1));
            world.Tick(.4f); Assert.That(world.ActiveCount, Is.EqualTo(1)); Assert.That(world.ImpactCount, Is.Zero);
            world.Tick(2); Assert.That(world.ActiveCount, Is.Zero); Assert.That(world.ImpactCount, Is.Zero);
        }
        [UnityTest] public IEnumerator HighSpeedContactResolvesOneDamageAndWallOccludesBlast()
        {
            yield return new EnterPlayMode();
            var owner = Owner(); var definition = Definition();
            var target = Target(new Vector3(0, 1, 4)); target.gameObject.AddComponent<SphereCollider>();
            var protectedTarget = Target(new Vector3(1.5f, 1, 4));
            var cover = Create("Cover", new Vector3(.75f, 1, 4)); cover.AddComponent<BoxCollider>().size = new Vector3(.1f, 3, 3);
            Physics.SyncTransforms(); var world = WeaponProjectileWorld.Ensure();
            world.Launch(owner, new WeaponFireContext(definition, Vector3.up, Vector3.up, target.transform.position, 0, 1, 1));
            Assert.That(target.HitCount, Is.Zero); world.Tick(.5f); world.Tick(.5f);
            Assert.That(target.HitCount, Is.EqualTo(1), "Direct target"); Assert.That(world.ImpactCount, Is.EqualTo(1), "One detonation"); Assert.That(protectedTarget.HitCount, Is.Zero, "Cover shields blast");
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator OccupiedMuzzleCannotLaunchThroughSolidCover()
        {
            yield return new EnterPlayMode();
            var owner = Owner(); var definition = Definition();
            var wall = Create("Muzzle cover", Vector3.up); wall.AddComponent<BoxCollider>(); Physics.SyncTransforms();
            var world = WeaponProjectileWorld.Ensure();
            var result = world.Launch(owner, new WeaponFireContext(definition, Vector3.up, Vector3.up, new Vector3(0, 1, 5), 0, 1, 1));
            Assert.That(result.Blocked, Is.True); Assert.That(world.ActiveCount, Is.Zero); Assert.That(world.ImpactCount, Is.EqualTo(1));
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator BoltHitsImmediatelyWithoutRadialDamage()
        {
            yield return new EnterPlayMode();
            var owner = Owner(); var definition = Definition(WeaponDelivery.Bolt); definition.projectileProfile.Payload.Damage = 0; definition.projectileProfile.Payload.Kind = ProjectileEffectKind.Direct;
            var target = Target(new Vector3(0, 1, 4)); var nearby = Target(new Vector3(1.1f, 1, 4)); Physics.SyncTransforms();
            var world = WeaponProjectileWorld.Ensure(); world.Launch(owner, new WeaponFireContext(definition, Vector3.up, Vector3.up, target.transform.position, 0, 1, 1));
            Assert.That(world.ActiveCount, Is.Zero); Assert.That(target.HitCount, Is.EqualTo(1)); Assert.That(nearby.HitCount, Is.Zero);
            yield return new ExitPlayMode();
        }
        [Test] public void BoundedWeaponPoolRejectsCapacityAndReusesExpiredSlots()
        {
            var owner = Owner(); var definition = Definition(); definition.projectileLaunch.MaximumLifetime = .5f;
            var world = WeaponProjectileWorld.Ensure(); var context = new WeaponFireContext(definition, Vector3.up, Vector3.up, Vector3.forward * 10, 0, 1, 1);
            for (int i = 0; i < 32; i++) world.Launch(owner, context);
            Assert.That(world.CanLaunch, Is.False); Assert.Throws<InvalidOperationException>(() => world.Launch(owner, context));
            world.Tick(1); Assert.That(world.CanLaunch, Is.True); world.Launch(owner, context); Assert.That(world.ActiveCount, Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator RigidbodyContactAndTimedBounceUseActualPhysics()
        {
            yield return new EnterPlayMode();
            var ground = Create("Ground", Vector3.down * .1f); ground.AddComponent<BoxCollider>().size = new Vector3(20, .2f, 20);
            var contact = Create("Contact", new Vector3(-2, 1, 0)).AddComponent<ThrowableProjectile>();
            var timed = Create("Timed", new Vector3(2, 1, 0)).AddComponent<ThrowableProjectile>();
            contact.Profile = Profile(); contact.UseInstanceSettings = true; contact.TriggerSettings = ProjectileLaunchSettings.Contact(); timed.Profile = Profile(); timed.FuseSeconds = .5f;
            var a = contact.gameObject.AddComponent<ProjectileEffectProbe>(); var b = timed.gameObject.AddComponent<ProjectileEffectProbe>();
            contact.Launch(new ThrowLaunch(null, contact.transform.position, Vector3.down * 30), p => p.gameObject.SetActive(false));
            timed.Launch(new ThrowLaunch(null, timed.transform.position, Vector3.down * 30), p => p.gameObject.SetActive(false));
            var previous = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script;
            try
            {
                Physics.SyncTransforms(); for (int i = 0; i < 8; i++) { contact.Tick(.02f); timed.Tick(.02f); Physics.Simulate(.02f); }
                Assert.That(a.Count, Is.EqualTo(1)); Assert.That(b.Count, Is.Zero); Assert.That(timed.Armed, Is.True);
                timed.Tick(.5f); Assert.That(b.Count, Is.EqualTo(1)); Assert.That(timed.Detonate(), Is.False);
            }
            finally { Physics.simulationMode = previous; }
            yield return new ExitPlayMode();
        }
        [Test] public void ThrowablePoolReusesInstanceAndRejectsWithoutSpending()
        {
            var prefab = Create("Prefab", Vector3.one * 100).AddComponent<ThrowableProjectile>(); prefab.gameObject.SetActive(false);
            var spawner = Create("Spawner").AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = prefab; spawner.Capacity = 1;
            ThrowableProjectile first = null, last = null; spawner.Spawned += p => { if (!first) first = p; last = p; };
            var launch = new ThrowLaunch(null, Vector3.up * 5, Vector3.forward);
            Assert.That(spawner.TrySpawn(launch), Is.True); Assert.That(spawner.TrySpawn(launch), Is.False);
            first.Detonate(); Assert.That(spawner.TrySpawn(launch), Is.True); Assert.That(last, Is.SameAs(first)); Assert.That(spawner.PooledCount, Is.EqualTo(1));
            Assert.That(last.RemainingFuse, Is.EqualTo(prefab.FuseSeconds));
        }
        [Test] public void WarningProjectionRejectsBehindCameraAndOffScreen()
        {
            var camera = Create("Camera").AddComponent<Camera>(); camera.pixelRect = new Rect(0, 0, 800, 600);
            Assert.That(ProjectileWarningOverlay.TryProject(camera, Vector3.forward * 5, out _), Is.True);
            Assert.That(ProjectileWarningOverlay.TryProject(camera, Vector3.back * 5, out _), Is.False);
            Assert.That(ProjectileWarningOverlay.TryProject(camera, new Vector3(100, 0, 5), out _), Is.False);
        }
        [UnityTest] public IEnumerator DestroyingThrowerKeepsReleasedGrenadeAliveUntilFuseResolves()
        {
            yield return new EnterPlayMode();
            var prefab = Create("Prefab", Vector3.one * 100).AddComponent<ThrowableProjectile>(); prefab.gameObject.SetActive(false);
            var spawner = Create("Thrower").AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = prefab;
            Assert.That(spawner.TrySpawn(new ThrowLaunch(spawner.gameObject, Vector3.up * 3, Vector3.forward)), Is.True);
            var released = Object.FindFirstObjectByType<ThrowableProjectile>();
            Object.DestroyImmediate(spawner.gameObject);
            Assert.That(released && released.Armed, Is.True, "Thrower destruction must not erase a live grenade");
            released.Tick(released.RemainingFuse + .01f);
            yield return null; // Runtime Destroy completes at the end of the frame.
            Assert.That(released == null, Is.True, "An orphaned projectile destroys itself instead of leaking an inactive pool object");
            yield return new ExitPlayMode();
        }
        [Test] public void AuthoredLibraryUsesLicensedTexturesAndNonloopingExplosions()
        {
            var catalog = ProjectileCatalog.Load(); Assert.That(catalog, Is.Not.Null);
            foreach (var profile in new[] { catalog.TimedGrenade, catalog.ContactGrenade, catalog.Rocket, catalog.GuidedRocket, catalog.Bolt })
            {
                profile.Validate(); Assert.That(profile.BodyPrefab, Is.Not.Null); Assert.That(profile.TrailPrefab, Is.Not.Null);
                Assert.That(profile.VisualSource, Does.Contain("Kenney"));
                foreach (var renderer in profile.TrailPrefab.GetComponentsInChildren<ParticleSystemRenderer>())
                    if (renderer.enabled) Assert.That(AssetDatabase.GetAssetPath(renderer.sharedMaterial.GetTexture("_BaseMap")), Does.StartWith("Assets/Art/ThirdParty/KenneyParticlePack/"));
                if (profile.ExplosionPrefab) foreach (var ps in profile.ExplosionPrefab.GetComponentsInChildren<ParticleSystem>()) Assert.That(ps.main.loop, Is.False);
            }
        }
        [Test] public void ImpactLeavesTrailAliveAndReusedSlotStartsClean()
        {
            var catalog = ProjectileCatalog.Load(); var world = ProjectileVisualWorld.Ensure();
            var visual = world.Begin(catalog.Rocket, null, Vector3.zero, Vector3.forward, 3);
            var system = world.GetComponentInChildren<ParticleSystem>(); system.Simulate(.2f, true, false, false);
            world.End(visual, true, Vector3.up); Assert.That(visual.Active, Is.False); Assert.That(world.ActiveBurstCount, Is.EqualTo(1));
            Assert.That(system.IsAlive(true), Is.True, "Detached smoke must drain after impact");
            foreach (var ps in world.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var reused = world.Begin(catalog.Rocket, null, Vector3.one * 10, Vector3.left, 3);
            Assert.That(reused, Is.SameAs(visual)); Assert.That(reused.Position, Is.EqualTo(Vector3.one * 10));
        }
    }
}
