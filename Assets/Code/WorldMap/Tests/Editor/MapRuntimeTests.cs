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
    }
}
