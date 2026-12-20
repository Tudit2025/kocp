using System.Collections.Generic;
using Kocp.PlayerVisualHints.Throwables;
using Kocp.Throwables;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class ThrowableVisualSourceTests
    {
        sealed class Aim : IThrowableAimSource
        {
            public bool Available = true;
            public ThrowableAim Value = new ThrowableAim(Vector3.up, Vector3.forward, Vector3.right * 2);
            public bool TryGetThrowAim(out ThrowableAim value) { value = Value; return Available; }
        }
        sealed class Spawner : IThrowableSpawner
        { public int Count; public bool TrySpawn(ThrowLaunch launch) { Count++; return true; } }
        sealed class ConfiguredSpawner : IThrowableSpawner, IThrowableLaunchSource
        {
            public int Count;
            public bool TrySpawn(ThrowLaunch launch) { Count++; return true; }
            public bool TryGetLaunchParameters(out ThrowableLaunchParameters parameters)
            {
                parameters = new ThrowableLaunchParameters(.3f, Vector3.zero, 1 << 20, 1 << 21,
                    Kocp.Projectiles.ProjectileLaunchSettings.Contact(3));
                return true;
            }
        }
        readonly List<Object> objects = new List<Object>();
        GameObject Create(string name) { var obj = new GameObject(name); objects.Add(obj); return obj; }
        ThrowableLauncher Launcher()
        {
            var launcher = Create("Player").AddComponent<ThrowableLauncher>(); launcher.Owner = launcher.gameObject;
            launcher.Definition = ScriptableObject.CreateInstance<ThrowableDefinition>(); objects.Add(launcher.Definition);
            launcher.Definition.InitialCount = 1; launcher.Definition.CooldownSeconds = .4f; launcher.Initialize(); return launcher;
        }
        [TearDown] public void Cleanup()
        { for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]); objects.Clear(); }

        [Test]
        public void ReadsActualLaunchParametersWithoutSpawningOrConsumingAndHidesOnCooldownOrEmpty()
        {
            var launcher = Launcher(); var spawner = new Spawner(); launcher.BindSpawner(spawner);
            var aim = new Aim(); var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(aim);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(source.TryGetVisualState(out var state), Is.True);
                Assert.That(state.ThrowPreview.Value.Origin, Is.EqualTo(aim.Value.Origin));
                Assert.That(state.ThrowPreview.Value.Velocity, Is.EqualTo(launcher.Definition.LaunchVelocity(aim.Value.Direction, aim.Value.InheritedVelocity)));
                Assert.That(state.ThrowPreview.Value.Gravity, Is.EqualTo(Physics.gravity));
            }
            Assert.That(spawner.Count, Is.Zero); Assert.That(launcher.Session.Remaining, Is.EqualTo(1));
            Assert.That(launcher.TryThrow(Vector3.forward), Is.True);
            source.TryGetVisualState(out var cooling); Assert.That(cooling.ThrowPreview.HasValue, Is.False);
            launcher.Tick(1); source.TryGetVisualState(out var empty); Assert.That(empty.ThrowPreview.HasValue, Is.False);
            launcher.Session.Refill(1); source.TryGetVisualState(out var ready); Assert.That(ready.ThrowPreview.HasValue, Is.True);
            aim.Available = false; source.TryGetVisualState(out var hidden); Assert.That(hidden.ThrowPreview.HasValue, Is.False);
        }
        [Test]
        public void PreviewUsesTheSameResolverAndHandOriginAsActualRelease()
        {
            var launcher = Launcher(); launcher.BindSpawner(new Spawner());
            var aim = new Aim();
            launcher.VelocityResolver = (origin, direction, inherited) =>
                ThrowBallistics.TrySolve(origin, Vector3.forward * 15, Physics.gravity, 15, out var velocity) ? velocity : Vector3.zero;
            var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(aim);
            Assert.That(source.TryGetVisualState(out var state), Is.True);
            Assert.That(state.ThrowPreview.HasValue, Is.True);
            ThrowLaunch released = default; launcher.Released += value => released = value;
            Assert.That(launcher.TryThrowFrom(aim.Value.Origin, aim.Value.Direction, aim.Value.InheritedVelocity), Is.True);
            Assert.That(released.Velocity, Is.EqualTo(state.ThrowPreview.Value.Velocity));
            Assert.That(released.Velocity.magnitude, Is.EqualTo(Mathf.Sqrt(Physics.gravity.magnitude * 15)).Within(.001f));
        }

        [Test]
        public void ReadsScaledProjectileColliderFuseAndLayerCollisionRules()
        {
            var launcher = Launcher(); var spawner = launcher.gameObject.AddComponent<RigidbodyThrowableSpawner>(); launcher.SpawnProvider = spawner;
            var prefab = Create("Projectile template"); prefab.SetActive(false); prefab.transform.localScale = new Vector3(.2f, .3f, .4f);
            spawner.Prefab = prefab.AddComponent<ThrowableProjectile>(); spawner.Prefab.FuseSeconds = 1.7f;
            prefab.GetComponent<SphereCollider>().radius = .5f; spawner.ObstructionMask = 1 << 27;
            var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(new Aim());
            source.TryGetVisualState(out var state);
            Assert.That(state.ThrowPreview.Value.Radius, Is.EqualTo(.2f).Within(.0001f));
            Assert.That(state.ThrowPreview.Value.Lifetime, Is.EqualTo(1.7f));
            Assert.That(state.ThrowPreview.Value.ReleaseMask, Is.EqualTo(1 << 27));
            for (int i = 0; i < 32; i++) Assert.That((state.ThrowPreview.Value.CollisionMask & (1 << i)) != 0, Is.EqualTo(!Physics.GetIgnoreLayerCollision(prefab.layer, i)));
            spawner.enabled = false; source.TryGetVisualState(out state); Assert.That(state.ThrowPreview.HasValue, Is.False);
        }

        [Test]
        public void CustomSpawnerProvidesPreviewWithoutARigidbodyOrPrefab()
        {
            var launcher = Launcher(); var spawner = new ConfiguredSpawner(); launcher.BindSpawner(spawner);
            var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(new Aim());
            source.TryGetVisualState(out var state);
            Assert.That(state.ThrowPreview.Value.Radius, Is.EqualTo(.3f));
            Assert.That(state.ThrowPreview.Value.Gravity, Is.EqualTo(Vector3.zero));
            Assert.That(state.ThrowPreview.Value.Lifetime, Is.EqualTo(3));
            Assert.That(state.ThrowPreview.Value.CollisionMask, Is.EqualTo(1 << 20));
            Assert.That(state.ThrowPreview.Value.ReleaseMask, Is.EqualTo(1 << 21));
            Assert.That(spawner.Count, Is.Zero); Assert.That(launcher.Session.Remaining, Is.EqualTo(1));
        }
        [Test]
        public void MissingSpawnerInvalidAimOrDisabledLauncherCannotLeaveAPreview()
        {
            var launcher = Launcher(); var aim = new Aim();
            var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(aim);
            source.TryGetVisualState(out var state); Assert.That(state.ThrowPreview.HasValue, Is.False);
            launcher.BindSpawner(new Spawner()); aim.Value = new ThrowableAim(Vector3.up, Vector3.zero, Vector3.zero);
            source.TryGetVisualState(out state); Assert.That(state.ThrowPreview.HasValue, Is.False);
            aim.Value = new ThrowableAim(Vector3.up, Vector3.forward, Vector3.zero);
            launcher.enabled = false; source.TryGetVisualState(out state); Assert.That(state.ThrowPreview.HasValue, Is.False);
            launcher.enabled = true; source.TryGetVisualState(out state); Assert.That(state.ThrowPreview.HasValue, Is.True);
            var destroyed = launcher.gameObject.AddComponent<RigidbodyThrowableSpawner>(); launcher.BindSpawner(destroyed);
            Object.DestroyImmediate(destroyed);
            Assert.DoesNotThrow(() => source.TryGetVisualState(out _));
            source.TryGetVisualState(out state); Assert.That(state.ThrowPreview.HasValue, Is.False);
            launcher.gameObject.SetActive(false); Assert.That(source.TryGetVisualState(out _), Is.False);
        }

        [TestCase("trigger")] [TestCase("guided")] [TestCase("collider")] [TestCase("angularVelocity")]
        public void InvalidLaunchConfigurationIsRejectedByBothPreviewAndSpawner(string invalid)
        {
            var launcher = Launcher();
            var spawner = launcher.gameObject.AddComponent<RigidbodyThrowableSpawner>(); launcher.BindSpawner(spawner);
            var prefab = Create("Projectile template"); prefab.SetActive(false);
            spawner.Prefab = prefab.AddComponent<ThrowableProjectile>();
            var profile = ScriptableObject.CreateInstance<Kocp.Projectiles.ProjectileProfile>(); objects.Add(profile);
            spawner.Prefab.Profile = profile;
            var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(new Aim());
            source.TryGetVisualState(out var valid); Assert.That(valid.ThrowPreview.HasValue, Is.True);
            switch (invalid)
            {
                case "trigger": spawner.NextTriggerSettings = default(Kocp.Projectiles.ProjectileLaunchSettings); break;
                case "guided": profile.Motion = Kocp.Projectiles.ProjectileMotionKind.Guided; break;
                case "collider": prefab.GetComponent<SphereCollider>().center = Vector3.up; break;
                case "angularVelocity": spawner.Prefab.AngularVelocity = new Vector3(float.NaN, 0, 0); break;
            }
            source.TryGetVisualState(out var rejected);
            Assert.That(rejected.ThrowPreview.HasValue, Is.False);
            Assert.That(launcher.TryThrow(Vector3.forward), Is.False);
            Assert.That(spawner.PooledCount, Is.Zero); Assert.That(launcher.Session.Remaining, Is.EqualTo(1));
        }

        [Test]
        public void InstanceTriggerOverrideIsTheOnlyFuseConfigurationUsedByPreviewAndLaunch()
        {
            var launcher = Launcher();
            var spawner = launcher.gameObject.AddComponent<RigidbodyThrowableSpawner>(); launcher.BindSpawner(spawner);
            var prefab = Create("Projectile template"); prefab.SetActive(false);
            spawner.Prefab = prefab.AddComponent<ThrowableProjectile>();
            spawner.Prefab.FuseSeconds = float.NaN;
            spawner.NextTriggerSettings = Kocp.Projectiles.ProjectileLaunchSettings.Contact(4);
            var source = launcher.gameObject.AddComponent<ThrowablePlayerVisualSource>(); source.Launcher = launcher; source.BindAim(new Aim());
            source.TryGetVisualState(out var state);
            Assert.That(state.ThrowPreview.Value.Lifetime, Is.EqualTo(4));
            ThrowableProjectile accepted = null;
            spawner.Spawned += p => { accepted = p; objects.Add(p.gameObject); };
            Assert.That(launcher.TryThrow(Vector3.forward), Is.True);
            Assert.That(accepted.Instance.Trigger, Is.EqualTo(Kocp.Projectiles.ProjectileTrigger.Contact));
            Assert.That(accepted.Instance.Settings.MaximumLifetime, Is.EqualTo(4));
            Assert.That(accepted.Instance.CollisionMask, Is.EqualTo(state.ThrowPreview.Value.CollisionMask));
            Assert.That(launcher.Session.Remaining, Is.Zero);
        }
    }
}
