using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    [DefaultExecutionOrder(20000)]
    public sealed class MapReplicaSystem : MonoBehaviour
    {
        public MapWorld World;
        public Transform Observer;
        [Min(1), Tooltip("XZ half-extent covering camera visibility AND interaction reach, including shadows/VFX.")]
        public float ViewRadius = 160;
        public IMapReplicaFactory Factory { get; set; }
        readonly Dictionary<(MapEntity, Vector2Int), MapReplica> replicas = new Dictionary<(MapEntity, Vector2Int), MapReplica>();
        readonly HashSet<(MapEntity, Vector2Int)> needed = new HashSet<(MapEntity, Vector2Int)>();
        readonly List<(MapEntity, Vector2Int)> obsolete = new List<(MapEntity, Vector2Int)>();
        readonly List<Vector2Int> images = new List<Vector2Int>();
        MapWorld subscribed;
        Transform container;
        public int ReplicaCount => replicas.Count;
        public IEnumerable<MapReplica> Replicas => replicas.Values;

        void LateUpdate() { Refresh(); }
        void FixedUpdate() { Refresh(); }
        public void Refresh()
        {
            if (subscribed != World)
            {
                Clear();
                if (subscribed) subscribed.EntityRemoved -= Remove;
                subscribed = World;
                if (subscribed) subscribed.EntityRemoved += Remove;
            }
            if (!World || World.Topology == null || !Observer) { Clear(); return; }
            if (!container)
            {
                container = new GameObject("Map images (presentation and interaction proxies)").transform;
                container.SetParent(transform, false);
            }
            var window = new Bounds(Observer.position, new Vector3(Mathf.Max(1, ViewRadius) * 2, 1, Mathf.Max(1, ViewRadius) * 2));
            needed.Clear();
            foreach (var source in World.Entities)
            {
                if (!source || !source.isActiveAndEnabled) continue;
                World.Topology.ImagesOverlapping(source.PresentationBounds(), window, images);
                foreach (var image in images)
                {
                    var key = (source, image); needed.Add(key);
                    if (replicas.TryGetValue(key, out var replica) && replica && replica.SourceVersion != source.PresentationVersion)
                    { MapObjects.Release(replica.gameObject); replicas.Remove(key); replica = null; }
                    if (!replica)
                    {
                        Vector3 offset = World.Topology.ImageOffset(image);
                        replica = Factory != null ? Factory.Create(source, container, offset) : MapReplica.Create(source, container, offset);
                        replicas[key] = replica;
                    }
                    replica.Synchronize();
                }
            }
            obsolete.Clear();
            foreach (var entry in replicas) if (!needed.Contains(entry.Key)) obsolete.Add(entry.Key);
            foreach (var key in obsolete) { if (replicas[key]) MapObjects.Release(replicas[key].gameObject); replicas.Remove(key); }
        }
        void Remove(MapEntity entity)
        {
            obsolete.Clear();
            foreach (var entry in replicas) if (entry.Key.Item1 == entity) obsolete.Add(entry.Key);
            foreach (var key in obsolete) { if (replicas[key]) MapObjects.Release(replicas[key].gameObject); replicas.Remove(key); }
        }
        public void Clear()
        {
            foreach (var replica in replicas.Values) if (replica) MapObjects.Release(replica.gameObject);
            replicas.Clear();
        }
        void OnDisable()
        {
            Clear();
            if (subscribed) subscribed.EntityRemoved -= Remove;
            subscribed = null;
        }
        void OnDestroy() { if (container) MapObjects.Release(container.gameObject); }
    }
}
