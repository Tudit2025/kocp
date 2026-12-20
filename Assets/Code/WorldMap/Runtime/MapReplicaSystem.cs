using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Kocp.WorldMap
{
    [DefaultExecutionOrder(20000)]
    public sealed class MapReplicaSystem : MonoBehaviour
    {
        public MapWorld World;
        public Transform Observer;
        [FormerlySerializedAs("IncludeDynamicObservers")]
        [Tooltip("Maintain native collision images near entities explicitly requiring them. Wrapping alone does not opt in.")]
        public bool IncludeContactObservers;
        [Min(1), Tooltip("Contact half-extent: cover body size, movement between refreshes and native ground probes.")]
        public float SimulationRadius = 8;
        [Min(1), Tooltip("Presentation XZ half-extent, including camera visibility, shadows and VFX. Independent of query range.")]
        public float ViewRadius = 160;
        /// <summary>Custom presentation factory. Contact-only images use the built-in collider snapshot.</summary>
        public IMapReplicaFactory Factory { get; set; }
        readonly Dictionary<(MapEntity, Vector2Int), MapReplica> replicas = new Dictionary<(MapEntity, Vector2Int), MapReplica>();
        readonly HashSet<(MapEntity, Vector2Int)> presentation = new HashSet<(MapEntity, Vector2Int)>();
        readonly HashSet<(MapEntity, Vector2Int)> contacts = new HashSet<(MapEntity, Vector2Int)>();
        readonly List<(MapEntity, Vector2Int)> obsolete = new List<(MapEntity, Vector2Int)>();
        readonly List<Vector2Int> images = new List<Vector2Int>();
        readonly List<Bounds> contactWindows = new List<Bounds>();
        MapWorld subscribed;
        MapTopology topology;
        Transform container;
        public int ReplicaCount => replicas.Count;
        public int ContactObserverCount => contactWindows.Count;
        public IEnumerable<MapReplica> Replicas => replicas.Values;

        void LateUpdate() { Refresh(); }
        void FixedUpdate() { RefreshContacts(); }

        /// <summary>Evaluate presentation after gameplay/animation, and prepare contact poses after movement.</summary>
        public void Refresh()
        {
            if (!Prepare()) return;
            presentation.Clear(); contacts.Clear(); CollectContactWindows();
            float radius = Mathf.Max(1, ViewRadius);
            var window = Observer ? new Bounds(Observer.position, new Vector3(radius * 2, 1, radius * 2)) : default;
            foreach (var source in World.Entities)
            {
                if (!source || !source.isActiveAndEnabled) continue;
                source.ReplicaBounds(out var bounds, out var contactBounds, out bool hasContacts);
                if (Observer) AddImages(source, bounds, window, presentation);
                if (hasContacts) foreach (var contact in contactWindows) AddImages(source, contactBounds, contact, contacts);
            }
            foreach (var key in presentation) Require(key, true).Synchronize();
            foreach (var key in contacts)
                if (!presentation.Contains(key)) Require(key, false).SynchronizePhysics();
            ReleaseObsolete();
        }

        /// <summary>Before native physics: refresh contact membership/poses without evaluating presentation again.</summary>
        public void RefreshContacts()
        {
            if (!Prepare()) return;
            contacts.Clear(); CollectContactWindows();
            if (contactWindows.Count > 0) foreach (var source in World.Entities)
            {
                if (!source || !source.isActiveAndEnabled) continue;
                source.ReplicaBounds(out _, out var bounds, out bool hasContacts);
                if (hasContacts) foreach (var contact in contactWindows) AddImages(source, bounds, contact, contacts);
            }
            foreach (var key in contacts) Require(key, presentation.Contains(key)).SynchronizePhysics();
            // Presentation membership belongs to LateUpdate; a physics tick must not discard a visible image.
            ReleaseObsolete();
        }

        bool Prepare()
        {
            if (subscribed != World)
            {
                Unsubscribe(); Clear(); subscribed = World;
                if (subscribed) { subscribed.EntityRemoved += Remove; subscribed.Rebuilt += Clear; }
            }
            if (!World || !World.isActiveAndEnabled || World.Topology == null) { Clear(); return false; }
            if (topology != World.Topology) { Clear(); topology = World.Topology; }
            if (!container)
            {
                container = new GameObject("Map images (presentation and native contacts)").transform;
                container.SetParent(transform, false);
            }
            return true;
        }

        void CollectContactWindows()
        {
            contactWindows.Clear();
            if (!IncludeContactObservers) return;
            var size = new Vector3(Mathf.Max(1, SimulationRadius) * 2, 1, Mathf.Max(1, SimulationRadius) * 2);
            foreach (var entity in World.Entities)
                if (entity && entity.isActiveAndEnabled && entity.RequiresContactReplicas)
                    contactWindows.Add(new Bounds(entity.ContactPosition, size));
        }

        void AddImages(MapEntity source, Bounds bounds, Bounds window, HashSet<(MapEntity, Vector2Int)> needed)
        {
            topology.ImagesOverlapping(bounds, window, images);
            foreach (var image in images) needed.Add((source, image));
        }

        MapReplica Require((MapEntity, Vector2Int) key, bool visible)
        {
            var source = key.Item1;
            if (replicas.TryGetValue(key, out var replica) && replica &&
                (replica.SourceVersion != source.PresentationVersion || replica.HasPresentation != visible))
            { replica.Release(); replicas.Remove(key); replica = null; }
            if (!replica)
            {
                Vector3 offset = topology.ImageOffset(key.Item2);
                replica = visible && Factory != null ? Factory.Create(source, container, offset) : MapReplica.Create(source, container, offset, visible);
                replicas[key] = replica;
            }
            return replica;
        }

        void ReleaseObsolete()
        {
            obsolete.Clear();
            foreach (var entry in replicas)
                if (!presentation.Contains(entry.Key) && !contacts.Contains(entry.Key)) obsolete.Add(entry.Key);
            foreach (var key in obsolete) Release(key);
        }
        void Release((MapEntity, Vector2Int) key)
        {
            if (replicas.TryGetValue(key, out var replica) && replica) replica.Release();
            replicas.Remove(key); presentation.Remove(key); contacts.Remove(key);
        }
        void Remove(MapEntity entity)
        {
            obsolete.Clear();
            foreach (var entry in replicas) if (entry.Key.Item1 == entity) obsolete.Add(entry.Key);
            foreach (var key in obsolete) Release(key);
        }
        public void Clear()
        {
            foreach (var replica in replicas.Values) if (replica) replica.Release();
            replicas.Clear(); presentation.Clear(); contacts.Clear(); contactWindows.Clear(); topology = null;
        }
        void Unsubscribe()
        {
            if (subscribed) { subscribed.EntityRemoved -= Remove; subscribed.Rebuilt -= Clear; }
            subscribed = null;
        }
        void OnDisable() { Unsubscribe(); Clear(); }
        void OnDestroy() { if (container) MapObjects.Release(container.gameObject); }
    }
}
