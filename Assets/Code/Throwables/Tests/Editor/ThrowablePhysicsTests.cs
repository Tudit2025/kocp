using Kocp.Combat;
using System.Collections;
using System.Collections.Generic;
using Kocp.Throwables.Combat;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Throwables.Tests
{
    public sealed class RecordingThrowableReceiver : MonoBehaviour, IThrowableHitReceiver
    {
        public int Count;
        public ThrowableHit Last;
        public void ReceiveHit(ThrowableHit hit) { Count++; Last = hit; }
    }
    public sealed class RecordingThrowableEffect : MonoBehaviour, IThrowableEffect
    {
        public int Count;
        public ThrowableDetonation Last;
        public void Execute(ThrowableDetonation context) { Count++; Last = context; }
    }

    public sealed class ThrowablePhysicsTests
    {
        readonly List<Object> objects = new List<Object>();
        GameObject Create(string name, Vector3 position = default)
        { var value = new GameObject(name); value.transform.position = position; objects.Add(value); return value; }
        RecordingThrowableReceiver Target(Vector3 position)
        { var value = Create("Target", position); value.AddComponent<BoxCollider>(); return value.AddComponent<RecordingThrowableReceiver>(); }
        RadialDamageEffect Effect()
        {
            var effect = Create("Blast").AddComponent<RadialDamageEffect>(); effect.Radius = 5; effect.MaximumDamage = 100; return effect;
        }
        ThrowableProjectile Projectile()
        { return Create("Projectile").AddComponent<ThrowableProjectile>(); }
        sealed class Spawner : IThrowableSpawner
        {
            public int Count;
            public bool Accept = true;
            public bool TrySpawn(ThrowLaunch launch) { if (Accept) Count++; return Accept; }
        }
        [SetUp]
        public void EmptyScene()
        { if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        [TearDown]
        public void Cleanup()
        { for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]); objects.Clear(); }
        [UnityTearDown]
        public IEnumerator ExitPlay()
        { if (Application.isPlaying) yield return new ExitPlayMode(); }

        [Test]
        public void FuseAndManualDetonationRunEffectsAndRecycleExactlyOnce()
        {
            var projectile = Projectile(); var effect = projectile.gameObject.AddComponent<RecordingThrowableEffect>();
            var owner = Create("Owner"); int recycled = 0;
            projectile.FuseSeconds = .5f;
            projectile.Launch(new ThrowLaunch(owner, Vector3.up, Vector3.forward * 5), _ => recycled++);
            projectile.Tick(.25f); Assert.That(effect.Count, Is.Zero);
            projectile.Tick(.25f); projectile.Tick(10);
            Assert.That(projectile.Detonate(), Is.False); Assert.That(effect.Count, Is.EqualTo(1)); Assert.That(recycled, Is.EqualTo(1));
            Assert.That(effect.Last.Owner, Is.EqualTo(owner)); Assert.That(effect.Last.Position, Is.EqualTo(Vector3.up));
        }
        [UnityTest]
        public IEnumerator DisableClearsFuseAndOwnerCollisionIgnoresAndRelaunchResetsVelocity()
        {
            yield return new EnterPlayMode();
            yield return null;
            Assert.That(Application.isPlaying, Is.True);
            var owner = Create("Owner"); var ownerCollider = owner.AddComponent<BoxCollider>();
            var projectile = Projectile(); var shell = projectile.GetComponent<SphereCollider>();
            var effect = projectile.gameObject.AddComponent<RecordingThrowableEffect>();
            yield return null;
            projectile.Launch(new ThrowLaunch(owner, Vector3.up * 2, Vector3.forward * 5), _ => { });
            Assert.That(Physics.GetIgnoreCollision(shell, ownerCollider), Is.True);
            projectile.enabled = false;
            Assert.That(Physics.GetIgnoreCollision(shell, ownerCollider), Is.False);
            Assert.That(projectile.Armed, Is.False); projectile.Tick(10); Assert.That(effect.Count, Is.Zero);
            projectile.enabled = true; projectile.Launch(new ThrowLaunch(owner, Vector3.up * 2, Vector3.left * 3), _ => { });
            Assert.That(projectile.GetComponent<Rigidbody>().linearVelocity, Is.EqualTo(Vector3.left * 3));
            Assert.That(projectile.RemainingFuse, Is.EqualTo(projectile.FuseSeconds));
            yield return new ExitPlayMode();
        }
        [Test]
        public void PreexistingCollisionIgnoreIsPreserved()
        {
            var owner = Create("Owner"); var collider = owner.AddComponent<BoxCollider>();
            var projectile = Projectile(); var shell = projectile.GetComponent<SphereCollider>(); Physics.IgnoreCollision(shell, collider, true);
            projectile.Launch(new ThrowLaunch(owner, Vector3.up, Vector3.zero), _ => { }); projectile.Detonate();
            Assert.That(Physics.GetIgnoreCollision(shell, collider), Is.True);
        }
        [Test]
        public void MultipleCollidersReceiveOneClosestFalloffHit()
        {
            var target = Target(new Vector3(0, 0, 3));
            var child = Create("Near collider", new Vector3(0, 0, 2)); child.transform.SetParent(target.transform); child.AddComponent<BoxCollider>();
            var effect = Effect(); Physics.SyncTransforms(); effect.Execute(new ThrowableDetonation(null, Vector3.zero));
            Assert.That(target.Count, Is.EqualTo(1)); Assert.That(target.Last.Damage, Is.EqualTo(70).Within(.01f));
            Assert.That(target.Last.Impulse.Value, Is.EqualTo(effect.MaximumImpulse*.7f).Within(.01f));
        }
        [Test]
        public void OwnerImmuneByDefaultAndOtherTargetReceivesSource()
        {
            var owner = Target(Vector3.zero); var target = Target(Vector3.forward * 2); var effect = Effect();
            effect.RequireLineOfSight = false; Physics.SyncTransforms();
            effect.Execute(new ThrowableDetonation(owner.gameObject, Vector3.zero));
            Assert.That(owner.Count, Is.Zero); Assert.That(target.Count, Is.EqualTo(1)); Assert.That(target.Last.Owner, Is.EqualTo(owner.gameObject));
            effect.DamageOwner = true; effect.Execute(new ThrowableDetonation(owner.gameObject, Vector3.zero)); Assert.That(owner.Count, Is.EqualTo(1));
        }
        [Test]
        public void WallBlocksBlastAndMaskCanExcludeWall()
        {
            var target = Target(Vector3.forward * 3); var wall = Create("Wall", Vector3.forward * 1.5f);
            wall.AddComponent<BoxCollider>().size = new Vector3(3, 3, .2f); wall.layer = 8;
            var effect = Effect(); Physics.SyncTransforms(); effect.Execute(new ThrowableDetonation(null, Vector3.zero));
            Assert.That(target.Count, Is.Zero);
            effect.ObstructionMask = ~(1 << 8); effect.Execute(new ThrowableDetonation(null, Vector3.zero)); Assert.That(target.Count, Is.EqualTo(1));
        }
        [Test]
        public void DisabledReceiverAndOutOfRangeTargetAreIgnored()
        {
            var disabled = Target(Vector3.forward * 2); disabled.enabled = false; var far = Target(Vector3.forward * 20);
            var effect = Effect(); Physics.SyncTransforms(); effect.Execute(new ThrowableDetonation(null, Vector3.zero));
            Assert.That(disabled.Count, Is.Zero); Assert.That(far.Count, Is.Zero);
        }
        [Test]
        public void BlastDoesNotTruncateCrowdsAtFixedBufferCapacity()
        {
            var targets = new List<RecordingThrowableReceiver>();
            for (int i = 0; i < 70; i++) targets.Add(Target(new Vector3((i % 10) * .1f, 0, 1 + (i / 10) * .1f)));
            var effect = Effect(); effect.RequireLineOfSight = false; Physics.SyncTransforms(); effect.Execute(new ThrowableDetonation(null, Vector3.zero));
            foreach (var target in targets) Assert.That(target.Count, Is.EqualTo(1));
        }
        [Test]
        public void AdapterUsesExistingArmorDamageAndHitDirection()
        {
            var value = Create("Combat target"); var target = value.AddComponent<DamageableTarget>();
            target.MaximumArmor = 100; target.ResetTarget(); var adapter = value.AddComponent<ThrowableDamageAdapter>();
            int events = 0; target.Damaged += _ => events++;
            adapter.ReceiveHit(new ThrowableHit(null, Vector3.zero, Vector3.forward, 40));
            Assert.That(target.HitCount, Is.EqualTo(1)); Assert.That(events, Is.EqualTo(1));
            Assert.That(target.Armor, Is.LessThan(100)); Assert.That(target.LastHit.Direction, Is.EqualTo(Vector3.forward));
        }
        [TestCase(90f)] [TestCase(0f)]
        public void BlastImpactReachesFatalCombatEventWithDistanceFalloffAndContactPoint(float impulse)
        {
            var actor=Create("Blast victim",Vector3.forward*3);actor.AddComponent<BoxCollider>();
            var target=actor.AddComponent<DamageableTarget>();target.MaximumHealth=1;target.ResetTarget();
            actor.AddComponent<ThrowableDamageAdapter>();
            var effect=Effect();effect.MaximumImpulse=impulse;int deaths=0;TargetHit lethal=default;
            target.Incapacitated+=hit=>{deaths++;lethal=hit;};
            Physics.SyncTransforms();effect.Execute(new ThrowableDetonation(null,Vector3.zero));
            Assert.That(deaths,Is.EqualTo(1));Assert.That(lethal.Impact.HasValue,Is.True);
            Assert.That(lethal.Impact.Value.Point,Is.EqualTo(Vector3.forward*2.5f));
            Assert.That(Vector3.Distance(lethal.Impact.Value.Impulse,Vector3.forward*(impulse*.5f)),Is.LessThan(.001f));
        }
        [UnityTest]
        public IEnumerator LauncherDisableInvalidAimAndSpawnFailureDoNotSpendSharedDefinition()
        {
            yield return new EnterPlayMode();
            yield return null;
            Assert.That(Application.isPlaying, Is.True);
            var definition = ScriptableObject.CreateInstance<ThrowableDefinition>(); objects.Add(definition);
            var launcher = Create("Launcher").AddComponent<ThrowableLauncher>(); launcher.Definition = definition;
            var spawner = new Spawner(); launcher.BindSpawner(spawner);
            yield return null;
            launcher.enabled = false;
            Assert.That(launcher.TryThrow(Vector3.forward), Is.False);
            launcher.enabled = true;
            Assert.That(launcher.TryThrow(new Vector3(float.NaN, 0, 0)), Is.False);
            spawner.Accept = false; Assert.That(launcher.TryThrow(Vector3.forward), Is.False);
            Assert.That(launcher.Session.Remaining, Is.EqualTo(definition.InitialCount));
            spawner.Accept = true; Assert.That(launcher.TryThrow(Vector3.forward), Is.True);
            Assert.That(spawner.Count, Is.EqualTo(1)); Assert.That(launcher.Session.Remaining, Is.EqualTo(definition.InitialCount - 1));
            Assert.That(definition.InitialCount, Is.EqualTo(6));
            yield return new ExitPlayMode();
        }
        [Test]
        public void OccupiedReleaseAndWallCrossingRejectSpawn()
        {
            var prefab = Projectile(); prefab.transform.position = Vector3.one * 100;
            var spawner = Create("Spawner").AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = prefab;
            var owner = Create("Owner"); var wall = Create("Wall", new Vector3(0, 1, 1)); wall.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            Assert.That(spawner.TrySpawn(new ThrowLaunch(owner, new Vector3(0, 1, 1), Vector3.forward)), Is.False);
            Assert.That(spawner.TrySpawn(new ThrowLaunch(owner, new Vector3(0, 1, 2), Vector3.forward)), Is.False);
        }

        [Test]
        public void FailingSpawnObserverCannotProduceAnUnpaidProjectileOrSkipOtherObservers()
        {
            var prefab = Projectile(); prefab.gameObject.SetActive(false);
            var spawner = Create("Spawner").AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = prefab;
            ThrowableProjectile accepted = null;
            spawner.Spawned += _ => throw new System.InvalidOperationException("broken spawn observer");
            spawner.Spawned += projectile => { accepted = projectile; objects.Add(projectile.gameObject); };
            var session = new ThrowSession(1, .5f);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("broken spawn observer"));
            Assert.That(session.TryThrow(() => spawner.TrySpawn(new ThrowLaunch(null, Vector3.up * 3, Vector3.forward))), Is.True);
            Assert.That(accepted, Is.Not.Null); Assert.That(accepted.Armed, Is.True);
            Assert.That(session.Remaining, Is.Zero); Assert.That(session.CooldownRemaining, Is.EqualTo(.5f));
        }
    }
}
