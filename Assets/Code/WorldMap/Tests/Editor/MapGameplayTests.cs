using System.Collections;
using System.Linq;
using Kocp.AI;
using Kocp.AI.Characters;
using Kocp.AI.ParkDemo;
using Kocp.Combat;
using Kocp.Spatial;
using Kocp.Throwables;
using Kocp.Throwables.Combat;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.WorldMap.Tests
{
    public sealed class MapGameplayTests
    {
        MapWorld world;
        WeaponDefinition weapon;
        [SetUp] public void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            world = new GameObject("World").AddComponent<MapWorld>();
            world.UseSceneBounds = true; world.SceneSize = new Vector2(20, 20); world.Build();
        }
        [TearDown] public void Cleanup()
        {
            if (weapon) Object.DestroyImmediate(weapon);
            if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        MapEntity Entity(string name, Vector3 point)
        {
            var entity = new GameObject(name).AddComponent<MapEntity>();
            entity.transform.position = point; entity.Bind(world); return entity;
        }
        DamageableTarget Target(Vector3 point)
        {
            var entity = Entity("Target", point);
            var collider = entity.gameObject.AddComponent<SphereCollider>(); collider.radius = .3f;
            var target = entity.gameObject.AddComponent<DamageableTarget>();
            target.MaximumHealth = 1000; target.MaximumArmor = 0;
            foreach (var zone in target.Zones) { zone.LocalCenter = Vector3.zero; zone.InnerRadius = .1f; zone.OuterRadius = .8f; zone.DamageMultiplier = 1; }
            target.ResetTarget(); return target;
        }
        void Wall(Vector3 point)
        {
            var wall = Entity("Wall", point); wall.WrapPosition = false;
            wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(.4f, 6, 6);
            Physics.SyncTransforms();
        }
        GunplayShot Fire(Transform shooter, DamageableTarget target, int pellets = 1)
        {
            weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.range = 10; weapon.damage = 10; weapon.pellets = pellets;
            weapon.pelletSpacingDegrees = 0; weapon.impactImpulsePerDamage = 1;
            Physics.SyncTransforms();
            return new PhysicsWeaponShotWorld { ShooterRoot = shooter, Targets = new[] { target } }.Resolve(
                new WeaponFireContext(weapon, shooter.position, shooter.position,
                    WorldSpace.Nearest(shooter, target.transform.position), 0, 1, 17, spreadRandom: () => 0));
        }
        [Test] public void GunAndPelletsAcrossSeamHitOneAuthorityAndTranslateImpactBack()
        {
            var shooter = Entity("Shooter", new Vector3(19, 1, 10));
            var target = Target(new Vector3(1, 1, 10));
            var copy = MapReplica.Create(target.GetComponent<MapEntity>(), null, Vector3.right * 20);
            var shot = Fire(shooter.transform, target, 7);
            Assert.That(shot.Hits, Is.EqualTo(7)); Assert.That(target.HitCount, Is.EqualTo(7));
            Assert.That(shot.Threats.Count, Is.EqualTo(1));
            Assert.That(shot.Pellets.All(p => p.Target == target && p.Candidates.Count == 1), Is.True);
            Assert.That(target.LastHit.Impact.Value.Point.x, Is.EqualTo(1).Within(.001f));
            Assert.That(target.LastHit.Impact.Value.Impulse.x, Is.GreaterThan(0));
            Assert.That(copy.GetComponent<DamageableTarget>(), Is.Null);
            Assert.That(WorldSpace.Component<DamageableTarget>(copy.transform), Is.SameAs(target));
        }
        [Test] public void CrossSeamCoverBlocksGunWithoutAnyPresentationCopies()
        {
            var shooter = Entity("Shooter", new Vector3(19, 1, 10));
            var target = Target(new Vector3(2, 1, 10)); Wall(new Vector3(.7f, 1, 10));
            var shot = Fire(shooter.transform, target);
            Assert.That(shot.Hits, Is.Zero); Assert.That(target.HitCount, Is.Zero);
            Assert.That(shot.Pellets[0].End.x, Is.EqualTo(20.5f).Within(.002f));
        }
        [Test] public void DeploymentBoxFindsCanonicalObstacleAcrossSeamWithoutReplicas()
        {
            var owner=Entity("Deployer",new Vector3(19,1,10)); Wall(new Vector3(.7f,1,10));
            var hits=WorldSpace.OverlapBox(owner.transform,new Vector3(20,1,10),Vector3.one,~0,QueryTriggerInteraction.Ignore).ToArray();
            Assert.That(hits.Length,Is.EqualTo(1));
            Assert.That(hits[0].Collider.name,Is.EqualTo("Wall"));
            Assert.That(hits[0].Offset,Is.EqualTo(Vector3.right*20));
            Assert.That(WorldSpace.OverlapBox(owner.transform,new Vector3(19,1,10),Vector3.one*.1f,~0,QueryTriggerInteraction.Ignore),Is.Empty);
        }
        [TestCase(19, 1, 20.5f)] [TestCase(0, -1, -19.1f)]
        public void PeriodicRaysKeepImageHitPointsAndDistances(float start, float direction, float expected)
        {
            Wall(new Vector3(.7f, 1, 10));
            var hit = world.RaycastAll(new Vector3(start, 1, 10), Vector3.right * direction, 42, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance).First();
            Assert.That(hit.point.x, Is.EqualTo(expected).Within(.002f));
            Assert.That(hit.distance, Is.EqualTo(Mathf.Abs(expected - start)).Within(.002f));
        }
        [Test] public void AnotherWorldCannotBecomeAWeaponCandidate()
        {
            var shooter = Entity("Shooter", new Vector3(19, 1, 10)); var target = Target(new Vector3(1, 1, 10));
            var other = new GameObject("Other world").AddComponent<MapWorld>(); other.UseSceneBounds = true; other.Build();
            target.GetComponent<MapEntity>().Bind(other);
            Assert.That(Fire(shooter.transform, target).Hits, Is.Zero);
        }
        [Test] public void WallStraddlingTheSeamIsHitBeforeTheRayCrossesIt()
        {
            Wall(new Vector3(0, 1, 10));
            var hit = world.RaycastAll(new Vector3(19, 1, 10), Vector3.right, 2, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).First();
            Assert.That(hit.point.x, Is.EqualTo(19.8f).Within(.001f));
            Assert.That(hit.distance, Is.EqualTo(.8f).Within(.001f));
        }
        [Test] public void EyeInsideStraddlingWallIsBlockedWithoutCopies()
        {
            Wall(new Vector3(0, 1, 10));
            var actor = Entity("Observer", new Vector3(19.95f, 1, 10));
            var query = new Kocp.Vision.PhysicsVisionQuery { IgnoreRoot = actor.transform };
            Assert.That(query.ContainsEye(actor.transform.position), Is.True);
            Assert.That(query.Clear(actor.transform.position, actor.transform.position + Vector3.right), Is.False);
        }
        [TestCase(false)] [TestCase(true)] public void BlastUsesNearestColliderOnceAndExcludesOwnerImages(bool withoutImages)
        {
            var target = Target(new Vector3(1, 1, 10)); target.gameObject.AddComponent<ThrowableDamageAdapter>();
            target.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .4f;
            if (!withoutImages) MapReplica.Create(target.GetComponent<MapEntity>(), null, Vector3.right * 20);
            var blast = new GameObject("Blast").AddComponent<RadialDamageEffect>(); blast.Radius = 25;
            if (withoutImages) blast.gameObject.AddComponent<MapEntity>().Bind(world);
            blast.MaximumDamage = 100; blast.RequireLineOfSight = false;
            Physics.SyncTransforms(); blast.Execute(new ThrowableDetonation(null, new Vector3(19, 1, 10)));
            Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(target.LastHit.HealthDamage, Is.GreaterThan(90));
            Assert.That(target.LastHit.Impact.Value.Point.x, Is.LessThan(2));
            target.ResetTarget(); blast.Execute(new ThrowableDetonation(target.gameObject, new Vector3(19, 1, 10)));
            Assert.That(target.HitCount, Is.Zero);
        }
        [Test] public void AuthoredRectangularBoundsPreserveCornerOvershoot()
        {
            var topology = new MapTopology(Vector2Int.one, new Vector3(-38, 0, -32), new Vector2(76, 64));
            Assert.That(topology.Wrap(new Vector3(39.5f, 3, 34)), Is.EqualTo(new Vector3(-36.5f, 3, -30)));
            Assert.That(new MapTopology(Vector2Int.one).Width, Is.EqualTo(200));
        }

        [Test] public void ThrowPreviewFindsCrossSeamCoverWithoutPresentationReplicas()
        {
            var owner = Entity("Thrower", new Vector3(19, 1, 10));
            owner.gameObject.AddComponent<SphereCollider>().radius = .3f;
            Wall(new Vector3(.7f, 1, 10));
            var collision = new Kocp.PlayerVisualHints.Trajectory.PhysicsThrowPreviewCollision { IgnoreRoot = owner.transform };
            var launch = new Kocp.PlayerVisualHints.PlayerThrowPreviewState(owner.transform.position, Vector3.right * 10,
                Vector3.zero, .1f, 1);
            var model = new Kocp.PlayerVisualHints.Trajectory.ThrowPreviewModel();
            model.Predict(launch, collision, .02f);
            Assert.That(model.ReleaseBlocked, Is.False, "The owner's own collider must be excluded.");
            Assert.That(model.HasImpact, Is.True);
            Assert.That(model.Impact.Center.x, Is.EqualTo(20.4f).Within(.003f));
            Assert.That(model.Impact.Point.x, Is.EqualTo(20.5f).Within(.003f));
        }

        [TestCase(false)] [TestCase(true)]
        public void PreviewAndSpawnRejectTheSameOccupiedOrWallCrossingReleaseAcrossSeam(bool occupied)
        {
            var owner = Entity("Thrower", new Vector3(19, 1, 10)); Wall(new Vector3(.7f, 1, 10));
            Vector3 position = new Vector3(occupied ? 20.7f : 21.5f, 1, 10);
            var prefab = new GameObject("Projectile template").AddComponent<ThrowableProjectile>(); prefab.gameObject.SetActive(false);
            var spawner = owner.gameObject.AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = prefab;
            Assert.That(spawner.TryGetLaunchParameters(out var parameters), Is.True);
            var preview = new Kocp.PlayerVisualHints.PlayerThrowPreviewState(position, Vector3.right,
                parameters.Gravity, parameters.Radius, parameters.Lifetime, owner.transform.position, parameters.CollisionMask, parameters.ReleaseMask);
            var collision = new Kocp.PlayerVisualHints.Trajectory.PhysicsThrowPreviewCollision { IgnoreRoot = owner.transform };
            Assert.That(collision.CanRelease(preview), Is.False);
            var inventory = new ThrowSession(1, 1);
            Assert.That(inventory.TryThrow(() => spawner.TrySpawn(new ThrowLaunch(owner.gameObject, position, Vector3.right))), Is.False);
            Assert.That(inventory.Remaining, Is.EqualTo(1)); Assert.That(spawner.PooledCount, Is.Zero);
        }
    }

    public sealed class MapProjectileTests
    {
        [UnityTest] public IEnumerator SpawnerBindsOneProjectileAndWrappingPreservesVelocityAndFuse()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            VerifySpawnerBinding();
            yield return new ExitPlayMode();
        }

        static void VerifySpawnerBinding()
        {
            var activeWorld = new GameObject("Projectile world").AddComponent<MapWorld>();
            activeWorld.UseSceneBounds = true; activeWorld.SceneSize = new Vector2(20, 20); activeWorld.Build();
            var prefab = new GameObject("Projectile prefab").AddComponent<ThrowableProjectile>(); prefab.gameObject.SetActive(false);
            var spawner = new GameObject("Spawner").AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = prefab;
            var binding = spawner.gameObject.AddComponent<Kocp.WorldMap.Gameplay.MapThrowableBinding>(); binding.World = activeWorld;
            var velocity = new Vector3(8, 2, 3);
            IWorldSpace observedSpace = null;
            System.Action<Kocp.Projectiles.ProjectileInstance> observer = p => observedSpace = p.Space;
            Kocp.Projectiles.ProjectileInstance.Spawned += observer;
            try
            {
                Assert.That(spawner.TrySpawn(new ThrowLaunch(null, new Vector3(21, 4, -1), velocity)), Is.True);
                var projectile = Object.FindFirstObjectByType<ThrowableProjectile>();
                var entity = projectile.GetComponent<MapEntity>(); Assert.That(entity.World, Is.SameAs(activeWorld));
                Assert.That(entity.RequiresContactReplicas, Is.True, "Native Rigidbody flight must retain collision images.");
                var wall = new GameObject("Offscreen contact wall").AddComponent<MapEntity>();
                wall.transform.position = new Vector3(19, 4, 19); wall.WrapPosition = false; wall.Bind(activeWorld);
                wall.gameObject.AddComponent<BoxCollider>();
                var replicas = new GameObject("Offscreen contacts").AddComponent<MapReplicaSystem>();
                replicas.World = activeWorld; replicas.IncludeContactObservers = true; replicas.RefreshContacts();
                Assert.That(replicas.Replicas.Any(r => r.Authority == wall && !r.HasPresentation), Is.True);
                wall.gameObject.SetActive(false);
                Assert.That(replicas.Replicas.Any(r => r.Authority == wall), Is.False, "Native contact endpoints detach immediately on source disable in play mode.");
                Assert.That(projectile.transform.position, Is.EqualTo(new Vector3(1, 4, 19)));
                Assert.That(projectile.GetComponent<Rigidbody>().linearVelocity, Is.EqualTo(velocity));
                Assert.That(projectile.RemainingFuse, Is.EqualTo(prefab.FuseSeconds)); Assert.That(projectile.Armed, Is.True);
                Assert.That(observedSpace, Is.SameAs(activeWorld), "Space must be available to observers before the post-spawn map binding.");
                Assert.That(projectile.Instance.Space, Is.SameAs(activeWorld));
                projectile.Detonate();
                var otherWorld = new GameObject("Other projectile world").AddComponent<MapWorld>();
                otherWorld.UseSceneBounds = true; otherWorld.SceneSize = new Vector2(40, 40); otherWorld.Build();
                binding.World = otherWorld;
                Assert.That(spawner.TrySpawn(new ThrowLaunch(null, new Vector3(5, 4, 5), velocity)), Is.True);
                Assert.That(spawner.PooledCount, Is.EqualTo(1));
                Assert.That(projectile.Instance.Space, Is.SameAs(otherWorld), "A pooled projectile must not retain its previous map.");
                Assert.That(observedSpace, Is.SameAs(otherWorld));
                binding.enabled = false;
                Assert.That(spawner.SpaceProvider, Is.Null, "Disabling the adapter must release its provider.");
            }
            finally { Kocp.Projectiles.ProjectileInstance.Spawned -= observer; }
        }
        [UnityTearDown] public IEnumerator FinishPlay()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }

    public sealed class ParkWorldMapTests
    {
        const string Scene = "Assets/Scenes/ParkPrototype03.unity";
        [Test] public void SavedParkUsesOriginalContentAndContinuousNavigationAcrossEverySeam()
        {
            EditorSceneManager.OpenScene(Scene);
            var setup = Object.FindFirstObjectByType<MapScene>(); Assert.That(setup, Is.Not.Null);
            Assert.That(setup.Actors.Length, Is.EqualTo(4)); Assert.That(setup.StaticContent.Length, Is.GreaterThan(20));
            Assert.That(GameObject.Find("08 Play area bounds"), Is.Null);
            foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                float boundary = direction.x != 0 ? 38 : 32;
                var from = direction * (boundary - 2); var to = direction * (boundary + 2);
                Assert.That(NavMesh.SamplePosition(from, out var a, 1, NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(to, out var b, 1, NavMesh.AllAreas), Is.True);
                var path = new NavMeshPath();
                Assert.That(NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
                float length = 0; for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i-1], path.corners[i]);
                Assert.That(length, Is.LessThan(6), "Seam route must be continuous and local.");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [UnityTest] public IEnumerator ActualParkWrapsMovementCameraAndAiAndRetainsOneCombatRegistry()
        {
            EditorSceneManager.OpenScene(Scene); yield return new EnterPlayMode();
            yield return VerifyPlay(); yield return new ExitPlayMode();
        }
        static IEnumerator VerifyPlay()
        {
            Time.captureDeltaTime = 1f / 60; yield return null; yield return null;
            var setup = Object.FindFirstObjectByType<MapScene>();
            var demo = Object.FindFirstObjectByType<ParkPrototype03Demo>(); var player = demo.Review.Player;
            Assert.That(setup.Replicas.IncludeContactObservers, Is.True, "Existing scene observer settings must migrate.");
            Assert.That(setup.Replicas.ContactObserverCount, Is.EqualTo(4), "Pickups are not native contact observers.");
            foreach (var brain in demo.Encounter.Guards) brain.enabled = false;
            player.ControlsEnabled = false;
            var entity = player.GetComponent<MapEntity>(); var motor = player.Motor;
            var capsule = player.GetComponent<CharacterController>();
            capsule.enabled = false; player.transform.position = new Vector3(37, .1f, 0); capsule.enabled = true;
            motor.SetCommand(Vector3.right, Vector3.right, true, false);
            int before = entity.WrapCount;
            for (int i = 0; i < 120 && entity.WrapCount == before; i++) yield return null;
            Assert.That(entity.WrapCount, Is.GreaterThan(before)); Assert.That(player.transform.position.x, Is.LessThan(-36));
            Assert.That(motor.Velocity.x, Is.GreaterThan(0)); Assert.That(player.transform.position.y, Is.GreaterThan(-.3f));
            motor.Stop(); yield return null;
            Assert.That(Vector3.Distance(demo.Review.View.transform.position, player.transform.position), Is.LessThan(17));
            Assert.That(DamageableTarget.Active.Count, Is.EqualTo(4)); Assert.That(AiWorld.Actors.Count, Is.EqualTo(4));
            Assert.That(setup.Replicas.ReplicaCount, Is.GreaterThan(0));
            Assert.That(setup.Replicas.Replicas.All(r => !r.GetComponent<GameWeaponController>() && !r.GetComponent<AiBrain>()), Is.True);
            Capture(setup.View);
            Assert.That(demo.Review.GrassField.LastImageDrawCalls, Is.GreaterThan(0), "GPU grass must also be drawn across the seam.");

            var guard = demo.Encounter.Guards[0]; var adapter = (CharacterAiAdapter)guard.ActorSource;
            var guardEntity = guard.GetComponent<MapEntity>(); var guardCapsule = guard.GetComponent<CharacterController>();
            guardCapsule.enabled = false; guard.transform.position = new Vector3(37.5f, .1f, 0); guardCapsule.enabled = true;
            guard.transform.rotation = Quaternion.LookRotation(Vector3.right);
            var perception = guard.GetComponent<AiPerception>(); perception.Bind(adapter);
            Assert.That(perception.CanSee(player.GetComponent<CharacterAiAdapter>(), out var visible), Is.True);
            Assert.That(visible.x, Is.GreaterThan(38), "Sight must return the visible image next to the observer.");
            // Clear the exit: the player standing immediately across the seam must still block an AI capsule.
            capsule.enabled = false; player.transform.position += Vector3.forward * 10; capsule.enabled = true;
            setup.Replicas.Refresh(); Physics.SyncTransforms();
            adapter.TakeControl(); var navigation = guard.GetComponent<AiNavigation>(); navigation.Bind(adapter);
            navigation.Relocate(Vector3.zero);
            Assert.That(navigation.MoveTo(new Vector3(-36, .1f, 0), Time.time), Is.True);
            before = guardEntity.WrapCount;
            for (int i = 0; i < 180 && guardEntity.WrapCount == before; i++)
            {
                var movement = navigation.Steering(Time.time, false, false);
                adapter.Command(movement, Vector3.right, false, false, guard.transform.position + Vector3.right * 5, false, false);
                yield return null;
            }
            Assert.That(guardEntity.WrapCount, Is.GreaterThan(before), $"AI motor must cross the seam: position={guard.transform.position}, status={navigation.Status}, velocity={adapter.Velocity}.");
            Assert.That(navigation.Agent.isOnNavMesh, Is.True);
            adapter.Weapons.Combatant.ApplyHit(HitZone.UpperChest, 10000, 5, Vector3.right);
            Assert.That(guardEntity.WrapAnchor, Is.Not.Null, "A corpse must wrap around its physical body rather than its old standing root.");
            demo.Encounter.ResetEncounter(); yield return null;
            Assert.That(DamageableTarget.Active.Count, Is.EqualTo(4));
        }
        static void Capture(Camera camera)
        {
            var previous = RenderTexture.active; var target = camera.targetTexture;
            var render = new RenderTexture(1280, 720, 24); var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = render; camera.Render(); RenderTexture.active = render;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
                var directory = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/WorldMapIntegration"));
                System.IO.Directory.CreateDirectory(directory); System.IO.File.WriteAllBytes(directory + "/ParkSeam.png", image.EncodeToPNG());
            }
            finally { camera.targetTexture = target; RenderTexture.active = previous; Object.DestroyImmediate(image); Object.DestroyImmediate(render); }
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.captureDeltaTime = 0;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }
}
