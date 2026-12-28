using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.Combat;
using Kocp.WorldMap.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WorldMap.Tests
{
    public sealed class MapRuntimeTests
    {
        readonly List<Object> cleanup = new List<Object>();
        MapWorld world;
        sealed class Provider : IMapChunkProvider
        {
            public int Made, Released, FailAt = -1;
            public GameObject Create(MapTileDefinition definition, Vector2Int coordinate, Vector3 position, Transform parent)
            {
                if (Made == FailAt) throw new InvalidOperationException("Expected provider failure");
                Made++; var root = new GameObject("Chunk"); root.transform.SetParent(parent); root.transform.position = position; return root;
            }
            public void Release(GameObject chunk) { Released++; Object.DestroyImmediate(chunk); }
        }
        T Track<T>(T value) where T : Object { cleanup.Add(value); return value; }
        [SetUp] public void SetUp()
        {
            var template = Track(new GameObject("Template")); template.SetActive(false);
            var tile = Track(ScriptableObject.CreateInstance<MapTileDefinition>()); tile.Prefab = template;
            var layout = Track(ScriptableObject.CreateInstance<MapLayout>()); layout.Dimensions = new Vector2Int(3,2); layout.Tiles = Enumerable.Repeat(tile,6).ToArray();
            world = Track(new GameObject("World")).AddComponent<MapWorld>(); world.BuildOnStart = false; world.Layout = layout; world.Build(new Provider());
        }
        [TearDown] public void TearDown()
        {
            for (int i = cleanup.Count-1; i >= 0; i--) if (cleanup[i]) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
        }
        MapEntity Entity(Vector3 position)
        {
            var go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube)); go.transform.position = position;
            var entity = go.AddComponent<MapEntity>(); entity.Bind(world); return entity;
        }
        MapReplica Copy(MapEntity source, Vector3 offset)
        { var copy = MapReplica.Create(source, null, offset); Track(copy.gameObject); return copy; }

        [Test] public void RuntimeBuildPlacesTilesAndFailureKeepsPreviousMap()
        {
            Assert.That(world.Chunks.Count, Is.EqualTo(6));
            Assert.That(world.Chunks[5].transform.position, Is.EqualTo(new Vector3(400,0,200)));
            var previous = world.Chunks[0]; var failing = new Provider { FailAt = 2 };
            Assert.Throws<InvalidOperationException>(() => world.Build(failing));
            Assert.That(world.Chunks[0], Is.SameAs(previous)); Assert.That(failing.Released, Is.EqualTo(2));
            world.Build(new Provider()); Assert.That(previous == null, Is.True); Assert.That(world.Entities.Count, Is.EqualTo(6));
        }
        [Test] public void BadLayoutDoesNotDestroyBuiltMap()
        {
            world.Layout.Tiles = Array.Empty<MapTileDefinition>();
            Assert.Throws<InvalidOperationException>(() => world.Build()); Assert.That(world.Chunks.Count, Is.EqualTo(6));
        }
        [Test] public void InteractionTranslatesPointsPreservesVectorsAndDeduplicatesOriginalAndImages()
        {
            var entity = Entity(new Vector3(5,0,5)); var receiver = entity.gameObject.AddComponent<MapTestProbe>();
            var copy = Copy(entity,new Vector3(600,0,400)); var transaction = new MapInteraction();
            var impulse = new Vector3(3,4,5);
            var effect = new MapEffect("damage",25,new Vector3(605,2,405),new Vector3(599,2,399),impulse);
            Assert.That(copy.Apply(effect,transaction), Is.True, $"replica active={copy.isActiveAndEnabled}, source={entity.isActiveAndEnabled}, receiver={receiver.isActiveAndEnabled}");
            Assert.That(entity.Apply(effect,transaction), Is.False); Assert.That(copy.Apply(effect,transaction), Is.False);
            Assert.That(receiver.Hits, Is.EqualTo(1)); Assert.That(receiver.Last.Point, Is.EqualTo(new Vector3(5,2,5)));
            Assert.That(receiver.Last.Origin, Is.EqualTo(new Vector3(-1,2,-1))); Assert.That(receiver.Last.Impulse, Is.EqualTo(impulse));
            Assert.That(copy.Apply(effect,new MapInteraction()), Is.True); Assert.That(receiver.Hits, Is.EqualTo(2));
        }
        [Test] public void CloningNeverAwakensOrRegistersGameplayScripts()
        {
            var entity = Entity(Vector3.zero); entity.gameObject.AddComponent<MapTestProbe>();
            entity.gameObject.AddComponent<DamageableTarget>(); entity.gameObject.AddComponent<MapDamageAdapter>();
            int awake = MapTestProbe.Awakes, enabled = MapTestProbe.Enables, authorities = world.Entities.Count, targets = DamageableTarget.Active.Count;
            var copy = Copy(entity,Vector3.right*600);
            Assert.That(MapTestProbe.Awakes, Is.EqualTo(awake)); Assert.That(MapTestProbe.Enables, Is.EqualTo(enabled));
            Assert.That(world.Entities.Count, Is.EqualTo(authorities)); Assert.That(DamageableTarget.Active.Count, Is.EqualTo(targets));
            Assert.That(copy.GetComponentsInChildren<MonoBehaviour>(true).Select(x=>x.GetType()), Is.EqualTo(new[]{ typeof(MapReplica) }));
        }
        [Test] public void ChildPoseMaterialsVisibilityAndColliderTrackSource()
        {
            var entity = Entity(Vector3.one); var child = GameObject.CreatePrimitive(PrimitiveType.Sphere); child.transform.SetParent(entity.transform);
            var copy = Copy(entity,Vector3.right*600); child.transform.localPosition = new Vector3(2,3,4);
            child.transform.localRotation = Quaternion.Euler(10,20,30);
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor",Color.magenta); child.GetComponent<Renderer>().SetPropertyBlock(block);
            child.GetComponent<SphereCollider>().radius = 2; copy.Synchronize();
            var duplicate = copy.transform.GetChild(0);
            Assert.That(duplicate.localPosition, Is.EqualTo(child.transform.localPosition)); Assert.That(Quaternion.Angle(duplicate.localRotation,child.transform.localRotation), Is.LessThan(.001f));
            duplicate.GetComponent<Renderer>().GetPropertyBlock(block); Assert.That(block.GetColor("_BaseColor"),Is.EqualTo(Color.magenta));
            Assert.That(duplicate.GetComponent<SphereCollider>().radius, Is.EqualTo(2));
            child.SetActive(false); copy.Synchronize(); Assert.That(duplicate.gameObject.activeSelf, Is.False);
        }
        [Test] public void NestedEntitiesHaveExactlyOneOwnerAndDoNotAppearInsideParentReplica()
        {
            var parent = Entity(Vector3.zero); var child = Entity(Vector3.one); child.transform.SetParent(parent.transform);
            var copy = Copy(parent,Vector3.right*600); Assert.That(copy.transform.childCount, Is.Zero);
        }
        [Test] public void WorldParticlesAndLinePositionsAreTranslatedOnce()
        {
            var entity = Entity(new Vector3(4,0,5)); var ps = entity.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var data = new[]{ new ParticleSystem.Particle { position = new Vector3(7,2,8), startLifetime = 10, remainingLifetime = 5, startSize = 1, startColor = Color.yellow } };
            ps.Play(false); ps.Pause(false); ps.SetParticles(data,1); Assert.That(ps.particleCount,Is.EqualTo(1));
            var lineObject = new GameObject("Line"); lineObject.transform.SetParent(entity.transform); var line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = 2; line.SetPositions(new[]{ new Vector3(1,2,3),new Vector3(4,5,6) });
            var copy = Copy(entity,Vector3.right*600); Assert.That(copy.GetComponent<ParticleSystem>().GetParticles(data),Is.EqualTo(1));
            Assert.That(data[0].position, Is.EqualTo(new Vector3(607,2,8)));
            Assert.That(copy.GetComponentInChildren<LineRenderer>().GetPosition(0), Is.EqualTo(new Vector3(601,2,3)));
            entity.Translate(Vector3.left*600); ps.GetParticles(data); Assert.That(data[0].position, Is.EqualTo(new Vector3(-593,2,8)));
        }
        [Test] public void WrapPreservesRigidbodyVelocityRotationAndCameraRelativePosition()
        {
            var entity = Entity(new Vector3(601,3,402)); var body = entity.gameObject.AddComponent<Rigidbody>(); body.useGravity = false;
            body.linearVelocity = new Vector3(5,2,7); body.angularVelocity = Vector3.up; entity.transform.rotation = Quaternion.Euler(0,42,0);
            var camera = Track(new GameObject("Camera")); camera.transform.position = entity.transform.position + new Vector3(0,30,-20);
            camera.AddComponent<MapCameraAnchor>().Bind(entity);
            var relative = camera.transform.position - entity.transform.position; var rotation = entity.transform.rotation;
            var offset = entity.WrapNow();
            Assert.That(offset, Is.EqualTo(new Vector3(-600,0,-400))); Assert.That(body.position, Is.EqualTo(new Vector3(1,3,2)));
            Assert.That(body.linearVelocity, Is.EqualTo(new Vector3(5,2,7))); Assert.That(body.angularVelocity, Is.EqualTo(Vector3.up));
            Assert.That(entity.transform.rotation, Is.EqualTo(rotation)); Assert.That(camera.transform.position - entity.transform.position, Is.EqualTo(relative));
        }
        [Test] public void ProxyColliderCanBeRaycastAndRoutesToExistingCombatState()
        {
            var entity = Entity(new Vector3(2,1,100)); var health = entity.gameObject.AddComponent<DamageableTarget>(); health.ResetTarget(); entity.gameObject.AddComponent<MapDamageAdapter>();
            var copy = Copy(entity,Vector3.right*600); Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(590,1,100),Vector3.right,out var hit,20), Is.True);
            var endpoint = MapInteractions.Find(hit.collider); Assert.That(endpoint, Is.SameAs(copy));
            Assert.That(endpoint.Apply(new MapEffect("damage",25,hit.point,new Vector3(590,1,100)),new MapInteraction()), Is.True);
            Assert.That(health.Health, Is.EqualTo(health.MaximumHealth-25)); Assert.That(health.HitCount, Is.EqualTo(1));
        }
        [Test] public void RefreshHandlesCornersHierarchyChangesDisableAndDestroyWithoutOrphans()
        {
            var entity = Entity(new Vector3(5,0,5));
            var observer = Track(new GameObject("Observer")); observer.transform.position = new Vector3(599,0,399);
            var system = Track(new GameObject("Replicas")).AddComponent<MapReplicaSystem>(); system.World = world; system.Observer = observer.transform; system.ViewRadius = 20;
            system.Refresh(); var copy = system.Replicas.Single(r=>r.Authority==entity);
            Assert.That(copy.Offset, Is.EqualTo(new Vector3(600,0,400)));
            var child = new GameObject("New visual"); child.transform.SetParent(entity.transform); entity.InvalidatePresentation(); system.Refresh();
            Assert.That(copy == null, Is.True); Assert.That(system.Replicas.Single(r=>r.Authority==entity).transform.childCount, Is.EqualTo(1));
            entity.gameObject.SetActive(false); system.Refresh(); Assert.That(system.Replicas.Any(r=>r.Authority==entity), Is.False);
            entity.gameObject.SetActive(true); system.Refresh(); Assert.That(system.Replicas.Any(r=>r.Authority==entity), Is.True);
            Object.DestroyImmediate(entity.gameObject); system.Refresh(); Assert.That(system.Replicas.Any(r=>!r.Authority), Is.False);
            system.Clear(); Assert.That(system.ReplicaCount, Is.Zero);
        }

        MapReplicaSystem ContactSystem(MapEntity observer, bool withCamera = true)
        {
            var system = Track(new GameObject("Contact replicas")).AddComponent<MapReplicaSystem>();
            system.World = world; system.IncludeContactObservers = true; system.SimulationRadius = 10; system.ViewRadius = 8;
            if (withCamera)
            {
                system.Observer = Track(new GameObject("Remote view")).transform;
                system.Observer.position = new Vector3(300, 0, 200);
            }
            return system;
        }

        [Test] public void WrappingPickupDoesNotRequestContactImagesButExplicitObserverDoes()
        {
            var target = Entity(new Vector3(5, 1, 100));
            var pickup = Entity(new Vector3(599, 1, 100));
            var system = ContactSystem(pickup);
            system.Refresh();
            Assert.That(system.ContactObserverCount, Is.Zero);
            Assert.That(system.ReplicaCount, Is.Zero, "A wrapping pickup must not create a simulation neighborhood.");
            pickup.WrapPosition = false; pickup.RequiresContactReplicas = true;
            system.RefreshContacts();
            Assert.That(system.ContactObserverCount, Is.EqualTo(1), "Contact demand is independent of wrapping.");
            Assert.That(system.Replicas.Any(r => r.Authority == target && !r.HasPresentation), Is.True);
            pickup.RequiresContactReplicas = false; system.RefreshContacts();
            Assert.That(system.ReplicaCount, Is.Zero);
            Physics.SyncTransforms();
            Assert.That(world.RaycastAll(new Vector3(601, 1, 100), Vector3.right, 10, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => h.collider == target.GetComponent<Collider>()), Is.True, "Periodic queries do not require proxies.");
        }

        [Test] public void ContactOnlyImagesContainOnlyCollisionHierarchyAndResolveTheOriginal()
        {
            var target = Entity(new Vector3(5, 1, 100)); target.gameObject.AddComponent<MapTestProbe>();
            var decoration = GameObject.CreatePrimitive(PrimitiveType.Sphere); decoration.transform.SetParent(target.transform);
            Object.DestroyImmediate(decoration.GetComponent<Collider>());
            decoration.AddComponent<Light>(); decoration.AddComponent<AudioSource>();
            var pawn = Entity(new Vector3(599, 1, 100)); pawn.RequiresContactReplicas = true;
            var system = ContactSystem(pawn, false); system.RefreshContacts();
            var copy = system.Replicas.Single(r => r.Authority == target);
            Assert.That(copy.HasPresentation, Is.False);
            Assert.That(target.Images, Is.Empty, "Contact-only proxies must not enter presentation/vision image lists.");
            Assert.That(copy.transform.childCount, Is.Zero, "Decorative transforms are not needed for native contacts.");
            Assert.That(copy.GetComponentsInChildren<Renderer>(true), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<Light>(true), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<AudioSource>(true), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
            Assert.That(copy.GetComponents<MonoBehaviour>().Select(x => x.GetType()), Is.EqualTo(new[] { typeof(MapReplica) }));
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(601, 1, 100), Vector3.right, out var hit, 10), Is.True);
            Assert.That(MapInteractions.Find(hit.collider), Is.SameAs(copy));
            Assert.That(Kocp.Spatial.WorldSpace.Source(hit.collider.transform), Is.SameAs(target.transform));
            Assert.That(copy.Apply(new MapEffect("contact", 1, hit.point, new Vector3(601, 1, 100)), new MapInteraction()), Is.True);
            Assert.That(target.GetComponent<MapTestProbe>().Hits, Is.EqualTo(1));
        }

        [Test] public void HeadlessRefreshKeepsContactImagesWithoutCreatingVisualImages()
        {
            var target = Entity(new Vector3(5, 1, 100)); target.DynamicPresentation = false;
            var pawn = Entity(new Vector3(599, 1, 100)); pawn.RequiresContactReplicas = true;
            var system = ContactSystem(pawn); system.Observer.position = pawn.transform.position;
            system.PresentationEnabled = false;
            system.PreloadStatic(new[] { target }); system.Refresh(); system.RefreshContacts();
            Assert.That(system.Replicas.Any(copy => copy.Authority == target), Is.True);
            Assert.That(system.Replicas.All(copy => !copy.HasPresentation), Is.True);
            Assert.That(target.Images, Is.Empty);
            system.PresentationEnabled = true; system.Refresh();
            Assert.That(system.Replicas.Any(copy => copy.HasPresentation), Is.True);
        }

        [Test] public void PhysicsRefreshUpdatesContactShapesWithoutReplayingPresentation()
        {
            var target = Entity(new Vector3(5, 1, 100)); var probe = target.gameObject.AddComponent<MapTestProbe>();
            var pawn = Entity(new Vector3(599, 1, 100)); pawn.RequiresContactReplicas = true;
            var system = ContactSystem(pawn); system.Observer.position = pawn.transform.position; system.Refresh();
            var copy = system.Replicas.Single(r => r.Authority == target); int updates = probe.PresentationUpdates;
            target.transform.position += Vector3.right;
            target.GetComponent<BoxCollider>().size = new Vector3(2, 3, 4);
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", Color.magenta);
            target.GetComponent<Renderer>().SetPropertyBlock(block);
            system.RefreshContacts(); system.RefreshContacts();
            Assert.That(copy.transform.position, Is.EqualTo(target.transform.position + Vector3.right * 600));
            Assert.That(copy.GetComponent<BoxCollider>().size, Is.EqualTo(new Vector3(2, 3, 4)));
            Assert.That(probe.PresentationUpdates, Is.EqualTo(updates));
            copy.GetComponent<Renderer>().GetPropertyBlock(block); Assert.That(block.GetColor("_BaseColor"), Is.Not.EqualTo(Color.magenta));
            system.Refresh();
            Assert.That(probe.PresentationUpdates, Is.EqualTo(updates + 1));
            copy.GetComponent<Renderer>().GetPropertyBlock(block); Assert.That(block.GetColor("_BaseColor"), Is.EqualTo(Color.magenta));
        }

        [Test] public void OneImageChangesPurposeWithoutDuplicateEndpointsOrStaleVisualRegistration()
        {
            var target = Entity(new Vector3(5, 1, 100));
            var pawn = Entity(new Vector3(599, 1, 100)); pawn.RequiresContactReplicas = true;
            var system = ContactSystem(pawn); system.Refresh();
            var contact = system.Replicas.Single(r => r.Authority == target); Assert.That(contact.HasPresentation, Is.False);
            system.Observer.position = pawn.transform.position; system.Refresh();
            var visual = system.Replicas.Single(r => r.Authority == target);
            Assert.That(contact.gameObject.activeSelf, Is.False); Assert.That(visual.HasPresentation, Is.True);
            Assert.That(target.Images.Single(), Is.SameAs(visual.transform));
            system.Observer.position = new Vector3(300, 0, 200); system.Refresh();
            Assert.That(visual.gameObject.activeSelf, Is.False); Assert.That(target.Images.Count(), Is.Zero);
            Assert.That(system.Replicas.Single(r => r.Authority == target).HasPresentation, Is.False);
            target.gameObject.SetActive(false);
            // Runtime callbacks are not driven in this EditMode fixture; test the explicit refresh contract.
            system.RefreshContacts();
            Assert.That(system.Replicas.Any(r => r.Authority == target), Is.False);
        }

        [Test] public void DormantCopiesAreReusedWithoutGhostCollidersAndInvalidationRebuildsThem()
        {
            var source = Entity(new Vector3(5, 1, 100)); source.DynamicPresentation = false;
            var observer = Track(new GameObject("Observer")); observer.transform.position = new Vector3(599, 1, 100);
            var system = Track(new GameObject("Replicas")).AddComponent<MapReplicaSystem>();
            system.World = world; system.Observer = observer.transform; system.ViewRadius = 10; system.PrewarmPerRefresh = 0;
            system.Refresh(); var original = system.Replicas.Single(r => r.Authority == source);
            observer.transform.position = new Vector3(300, 1, 100); system.Refresh();
            Assert.That(original.gameObject.activeInHierarchy, Is.False);
            Assert.That(source.Images, Is.Empty);
            Physics.SyncTransforms();
            Assert.That(Physics.OverlapSphere(new Vector3(605, 1, 100), 1).Any(c => c.GetComponentInParent<MapReplica>()), Is.False);
            observer.transform.position = new Vector3(599, 1, 100); system.Refresh();
            Assert.That(system.Replicas.Single(r => r.Authority == source), Is.SameAs(original));
            Assert.That(original.gameObject.activeInHierarchy, Is.True);
            observer.transform.position = new Vector3(300, 1, 100); system.Refresh();
            source.InvalidatePresentation(); system.Refresh(); Assert.That(original == null, Is.True);
            observer.transform.position = new Vector3(599, 1, 100); system.Refresh();
            Assert.That(system.Replicas.Single(r => r.Authority == source).SourceVersion, Is.EqualTo(source.PresentationVersion));
            system.CacheCapacity = 0; observer.transform.position = new Vector3(300, 1, 100); system.Refresh();
            Assert.That(system.CachedCount, Is.Zero);
        }

        [Test] public void PrewarmedSameSideGeometrySurvivesWrappingWithoutConstructingAnotherSnapshot()
        {
            var source = Entity(new Vector3(597, 1, 100)); source.WrapPosition = false; source.DynamicPresentation = false;
            var observer = Entity(new Vector3(599, 1, 100));
            var system = Track(new GameObject("Replicas")).AddComponent<MapReplicaSystem>();
            system.World = world; system.Observer = observer.transform; system.ViewRadius = 10;
            for (int i = 0; i < 20; i++) system.Refresh();
            int created = system.CreatedCount; system.PrewarmPerRefresh = 0;
            observer.Translate(Vector3.right * 2); observer.WrapNow(); system.Refresh();
            var image = system.Replicas.Single(r => r.Authority == source);
            Assert.That(image.transform.position.x, Is.EqualTo(-3).Within(.001f));
            Assert.That(system.CreatedCount, Is.EqualTo(created));
            Assert.That(system.ReusedCount, Is.GreaterThan(0));
            source.gameObject.SetActive(false); system.Refresh();
            Assert.That(system.Replicas.Any(r => r.Authority == source), Is.False);
            system.Clear(); Assert.That(system.CachedCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StaticCacheRetargetsGeometryAndWorldSpaceLinesToAnotherPeriodicOffset(bool withLine)
        {
            var source = Entity(new Vector3(5, 1, 100)); source.DynamicPresentation = false; source.WrapPosition = false;
            if (withLine)
            {
                var child = new GameObject("World line"); child.transform.SetParent(source.transform, false);
                var line = child.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.positionCount = 2;
                line.SetPositions(new[] { source.transform.position, source.transform.position + Vector3.right });
            }
            var observer = Track(new GameObject("Observer")); observer.transform.position = new Vector3(599, 1, 100);
            var system = Track(new GameObject("Replicas")).AddComponent<MapReplicaSystem>();
            system.World = world; system.Observer = observer.transform; system.ViewRadius = 10; system.PrewarmPerRefresh = 0;
            system.Refresh(); var first = system.Replicas.Single(r => r.Authority == source); int created = system.CreatedCount;
            observer.transform.position = new Vector3(-599, 1, 100); system.Refresh(); Physics.SyncTransforms();
            var reused = system.Replicas.Single(r => r.Authority == source);
            Assert.That(reused, Is.SameAs(first)); Assert.That(system.CreatedCount, Is.EqualTo(created));
            Assert.That(reused.GetComponent<Collider>().bounds.center.x, Is.EqualTo(-595).Within(.001f));
            if (withLine) Assert.That(reused.GetComponentInChildren<LineRenderer>().GetPosition(0).x, Is.EqualTo(-595).Within(.001f));
        }

        [Test] public void CameraFrustumIncludesDistantVisibleImagesBeyondObserverRadius()
        {
            var source = Entity(new Vector3(5, 1, 170));
            var observer = Track(new GameObject("Observer")); observer.transform.position = new Vector3(599, 1, 100);
            var camera = Track(new GameObject("Camera")).AddComponent<Camera>();
            camera.transform.position = observer.transform.position; camera.transform.rotation = Quaternion.identity;
            camera.nearClipPlane = .1f; camera.farClipPlane = 100; camera.fieldOfView = 60; camera.aspect = 1;
            var system = Track(new GameObject("Replicas")).AddComponent<MapReplicaSystem>();
            system.World = world; system.Observer = observer.transform; system.ViewRadius = 10; system.PrewarmPerRefresh = 0;
            system.Refresh(); Assert.That(system.Replicas.Any(r => r.Authority == source), Is.False);
            system.View = camera; system.Refresh();
            var copy = system.Replicas.Single(r => r.Authority == source);
            Assert.That(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), copy.GetComponent<Renderer>().bounds), Is.True);
            camera.transform.rotation = Quaternion.Euler(0, 180, 0); system.Refresh();
            Assert.That(system.Replicas.Any(r => r.Authority == source), Is.False);
        }

        [Test] public void ContactNeighborhoodFollowsRagdollAnchorAndMapRebuildReleasesIt()
        {
            var target = Entity(new Vector3(5, 1, 100));
            var pawn = Entity(new Vector3(300, 1, 100)); pawn.RequiresContactReplicas = true;
            var anchor = Track(new GameObject("Physical body")).transform; anchor.position = new Vector3(599, 1, 100);
            pawn.WrapAnchor = anchor;
            var system = ContactSystem(pawn, false); system.RefreshContacts();
            Assert.That(system.Replicas.Any(r => r.Authority == target), Is.True);
            anchor.position = pawn.transform.position; system.RefreshContacts();
            Assert.That(system.ReplicaCount, Is.Zero);
            anchor.position = new Vector3(599, 1, 100); system.RefreshContacts();
            Assert.That(system.ReplicaCount, Is.GreaterThan(0));
            world.Build(new Provider());
            Assert.That(system.ReplicaCount, Is.Zero, "Topology rebuild must immediately invalidate both purposes.");
        }

        [Test] public void NativeControllerIsBlockedByContactImageOutsideTheCamera()
        {
            var target = Entity(new Vector3(5, 1, 100)); target.GetComponent<BoxCollider>().size = new Vector3(1, 4, 4);
            var pawn = Track(new GameObject("Native mover")).AddComponent<MapEntity>();
            pawn.transform.position = new Vector3(599, 1, 100); pawn.RequiresContactReplicas = true; pawn.Bind(world);
            var capsule = pawn.gameObject.AddComponent<CharacterController>(); capsule.radius = .4f; capsule.height = 2;
            var system = ContactSystem(pawn); system.RefreshContacts(); Physics.SyncTransforms();
            capsule.Move(Vector3.right * 10);
            Assert.That(pawn.transform.position.x, Is.InRange(600, 604.2f), "Native movement must hit the image wall before wrapping.");
            pawn.WrapNow(); Assert.That(pawn.transform.position.x, Is.LessThan(4.3f));
        }
    }
}
