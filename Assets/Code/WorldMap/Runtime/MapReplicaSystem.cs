using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Kocp.WorldMap
{
    [DefaultExecutionOrder(20000)]
    public sealed class MapReplicaSystem : MonoBehaviour
    {
        static readonly Unity.Profiling.ProfilerMarker RefreshMarker = new Unity.Profiling.ProfilerMarker("WorldMap.Replicas.Refresh");
        static readonly Unity.Profiling.ProfilerMarker ContactMarker = new Unity.Profiling.ProfilerMarker("WorldMap.Replicas.Contacts");
        static readonly Unity.Profiling.ProfilerMarker CreateMarker = new Unity.Profiling.ProfilerMarker("WorldMap.Replicas.Create");
        static readonly Unity.Profiling.ProfilerMarker PreloadMarker = new Unity.Profiling.ProfilerMarker("WorldMap.Replicas.Preload");
        public MapWorld World;
        public Transform Observer;
        [Tooltip("Explicit gameplay camera. Its complete frustum supplements the minimum observer window.")]
        public Camera View;
        // Headless hosts still need the native-contact demand set.
        public bool PresentationEnabled { get; set; } = true;
        [Min(0)] public float VisibilityPadding = 8;
        [Min(0)] public int CacheCapacity = 128;
        [Min(0)] public float PrewarmDistance = 40;
        [Min(0)] public int PrewarmPerRefresh = 1;
        readonly List<MapReplica> cache = new List<MapReplica>();
        readonly HashSet<(MapEntity, Vector2Int)> warmPresentation = new HashSet<(MapEntity, Vector2Int)>();
        readonly HashSet<(MapEntity, Vector2Int)> warmContacts = new HashSet<(MapEntity, Vector2Int)>();
        readonly List<(MapEntity source, Bounds visual, Bounds contact, bool hasContacts)> frameBounds = new List<(MapEntity, Bounds, Bounds, bool)>();
        readonly List<Vector3> futureOffsets = new List<Vector3>(8);
        readonly Plane[] planes = new Plane[6];
        readonly Vector3[] corners = new Vector3[4];
        Bounds cameraWindow;
        bool hasCamera, observed;
        Vector3 previousObserver;
        public int CachedCount => cache.Count;
        public int CreatedCount { get; private set; }
        public int ReusedCount { get; private set; }
        public int DestroyedCount { get; private set; }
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
        public void Refresh() { using (RefreshMarker.Auto()) RefreshCore(); }
        void RefreshCore()
        {
            if (!Prepare()) return;
            presentation.Clear(); contacts.Clear(); CollectContactWindows();
            TrimCache(); PrepareCamera(); frameBounds.Clear();
            float radius = Mathf.Max(1, ViewRadius);
            var window = Observer ? new Bounds(Observer.position, new Vector3(radius * 2, 1, radius * 2)) : default;
            foreach (var source in World.Entities)
            {
                if (!source || !source.isActiveAndEnabled) continue;
                source.ReplicaBounds(out var bounds, out var contactBounds, out bool hasContacts);
                frameBounds.Add((source, bounds, contactBounds, hasContacts));
                if (PresentationEnabled && Observer) AddImages(source, bounds, window, presentation);
                if (PresentationEnabled && hasCamera) AddCameraImages(source, bounds, Vector3.zero, presentation);
                if (hasContacts) foreach (var contact in contactWindows) AddImages(source, contactBounds, contact, contacts);
            }
            ReleaseObsolete();
            foreach (var key in presentation) Require(key, true).Synchronize();
            foreach (var key in contacts)
                if (!presentation.Contains(key)) Require(key, false).SynchronizePhysics();
            bool crossed = Observer && observed &&
                (Mathf.Abs(Observer.position.x - previousObserver.x) > topology.Width * .5f ||
                 Mathf.Abs(Observer.position.z - previousObserver.z) > topology.Depth * .5f);
            if (Observer) { previousObserver = Observer.position; observed = true; }
            // The crossing frame only activates already prepared content. Optional work resumes next frame.
            if (!crossed) Prewarm(window);
        }

        /// <summary>Before native physics: refresh contact membership/poses without evaluating presentation again.</summary>
        public void RefreshContacts() { using (ContactMarker.Auto()) RefreshContactsCore(); }
        void RefreshContactsCore()
        {
            if (!Prepare()) return;
            contacts.Clear(); CollectContactWindows();
            if (contactWindows.Count > 0) foreach (var source in World.Entities)
            {
                if (!source || !source.isActiveAndEnabled) continue;
                source.ReplicaBounds(out _, out var bounds, out bool hasContacts);
                if (hasContacts) foreach (var contact in contactWindows) AddImages(source, bounds, contact, contacts);
            }
            // Presentation membership belongs to LateUpdate; a physics tick must not discard a visible image.
            ReleaseObsolete();
            foreach (var key in contacts) Require(key, presentation.Contains(key)).SynchronizePhysics();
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
            {
                if (replica.SourceVersion != source.PresentationVersion) DestroyReplica(replica);
                else Store(replica);
                replicas.Remove(key); replica = null;
            }
            if (!replica)
            {
                var offset = topology.ImageOffset(key.Item2);
                replica = Take(source, offset, visible) ?? Create(source, offset, visible);
                replicas[key] = replica;
            }
            return replica;
        }

        MapReplica Create(MapEntity source, Vector3 offset, bool visible)
        {
            using (CreateMarker.Auto())
            {
                CreatedCount++;
                return visible && Factory != null ? Factory.Create(source, container, offset) : MapReplica.Create(source, container, offset, visible);
            }
        }
        MapReplica Take(MapEntity source, Vector3 offset, bool visible)
        {
            if (Factory != null) return null;
            int candidate = -1;
            for (int i = cache.Count - 1; i >= 0; i--)
            {
                var value = cache[i];
                if (!value || value.Authority != source || value.HasPresentation != visible || value.SourceVersion != source.PresentationVersion) continue;
                if (value.Offset == offset) { candidate = i; break; }
                if (candidate < 0) candidate = i;
            }
            if (candidate < 0) return null;
            var result = cache[candidate]; cache.RemoveAt(candidate); result.Resume(offset); ReusedCount++; return result;
        }
        bool Needed(MapReplica value, HashSet<(MapEntity, Vector2Int)> visual, HashSet<(MapEntity, Vector2Int)> physical)
        {
            var image = new Vector2Int(Mathf.RoundToInt(value.Offset.x / topology.Width), Mathf.RoundToInt(value.Offset.z / topology.Depth));
            return value.HasPresentation ? visual.Contains((value.Authority, image)) : physical.Contains((value.Authority, image));
        }
        /// <summary>Pay the first immutable hierarchy construction during scene initialization, before play starts.
        /// Assets (meshes/materials/TerrainData) remain shared. The bounded cache can reuse these at any periodic offset.</summary>
        public void PreloadStatic(IEnumerable<MapEntity> sources) { using (PreloadMarker.Auto()) PreloadStaticCore(sources); }
        void PreloadStaticCore(IEnumerable<MapEntity> sources)
        {
            if (!Prepare() || CacheCapacity <= 0 || Factory != null) return;
            foreach (var source in sources)
            {
                if (!source || !source.isActiveAndEnabled || source.DynamicPresentation) continue;
                for (int purpose = 0; purpose < 2; purpose++)
                {
                    if (cache.Count >= CacheCapacity) return;
                    bool visible = purpose == 0, exists = false;
                    if (visible && !PresentationEnabled) continue;
                    source.ReplicaBounds(out _, out _, out bool collidable);
                    if (!visible && !collidable) continue;
                    foreach (var copy in cache) if (copy && copy.Authority == source && copy.HasPresentation == visible) { exists = true; break; }
                    if (!exists) foreach (var copy in replicas.Values) if (copy && copy.Authority == source && copy.HasPresentation == visible) { exists = true; break; }
                    if (!exists) Store(Create(source, Vector3.zero, visible));
                }
            }
        }
        void Store(MapReplica value)
        {
            if (!value) return;
            if (CacheCapacity <= 0 || Factory != null || !value.Authority || !value.Authority.isActiveAndEnabled ||
                value.SourceVersion != value.Authority.PresentationVersion) { DestroyReplica(value); return; }
            value.Suspend(); cache.Add(value); TrimCache();
        }
        void DestroyReplica(MapReplica value) { if (value) { DestroyedCount++; value.Release(); } }
        void TrimCache()
        {
            for (int i = cache.Count - 1; i >= 0; i--)
            {
                var value = cache[i];
                if (value && value.Authority && value.Authority.isActiveAndEnabled && value.SourceVersion == value.Authority.PresentationVersion) continue;
                DestroyReplica(value); cache.RemoveAt(i);
            }
            while (cache.Count > Mathf.Max(0, CacheCapacity))
            {
                int evict = 0;
                for (int i = 0; i < cache.Count; i++)
                    if (!Needed(cache[i], presentation, contacts))
                    {
                        evict = i;
                        if (cache[i].Authority.DynamicPresentation) break;
                    }
                DestroyReplica(cache[evict]); cache.RemoveAt(evict);
            }
        }

        void PrepareCamera()
        {
            hasCamera = View && View.isActiveAndEnabled;
            if (!hasCamera) return;
            GeometryUtility.CalculateFrustumPlanes(View, planes);
            cameraWindow = new Bounds(View.transform.position, Vector3.zero);
            for (int face = 0; face < 2; face++)
            {
                float distance = face == 0 ? View.nearClipPlane : View.farClipPlane;
                View.CalculateFrustumCorners(new Rect(0, 0, 1, 1), distance, Camera.MonoOrStereoscopicEye.Mono, corners);
                foreach (var corner in corners) cameraWindow.Encapsulate(View.transform.TransformPoint(corner));
            }
            cameraWindow.Expand(Mathf.Max(0, VisibilityPadding) * 2);
        }
        void AddCameraImages(MapEntity source, Bounds bounds, Vector3 shift, HashSet<(MapEntity, Vector2Int)> needed)
        {
            var window = cameraWindow; window.center += shift;
            topology.ImagesOverlapping(bounds, window, images);
            foreach (var image in images)
            {
                var translated = bounds;
                translated.center += topology.ImageOffset(image) - shift;
                translated.Expand(Mathf.Max(0, VisibilityPadding) * 2);
                if (GeometryUtility.TestPlanesAABB(planes, translated)) needed.Add((source, image));
            }
        }
        void FutureOffsets(Vector3 position)
        {
            futureOffsets.Clear();
            var local = position - topology.Origin;
            float margin = Mathf.Max(0, PrewarmDistance);
            float x = local.x < margin ? topology.Width : local.x > topology.Width - margin ? -topology.Width : 0;
            float z = local.z < margin ? topology.Depth : local.z > topology.Depth - margin ? -topology.Depth : 0;
            if (x != 0) futureOffsets.Add(new Vector3(x, 0, 0));
            if (z != 0) futureOffsets.Add(new Vector3(0, 0, z));
            if (x != 0 && z != 0) futureOffsets.Add(new Vector3(x, 0, z));
        }
        void Prewarm(Bounds window)
        {
            if (CacheCapacity <= 0 || PrewarmPerRefresh <= 0 || PrewarmDistance <= 0 || Factory != null) return;
            warmPresentation.Clear(); warmContacts.Clear();
            if (PresentationEnabled && Observer)
            {
                // Prepare images before their bounds enter the current presentation demand, too.
                var approach = window; approach.Expand(PrewarmDistance * 2);
                foreach (var entry in frameBounds) AddImages(entry.source, entry.visual, approach, warmPresentation);
                FutureOffsets(Observer.position);
                foreach (var shift in futureOffsets)
                {
                    var future = window; future.center += shift;
                    foreach (var entry in frameBounds)
                    {
                        AddImages(entry.source, entry.visual, future, warmPresentation);
                        if (hasCamera) AddCameraImages(entry.source, entry.visual, shift, warmPresentation);
                    }
                }
            }
            foreach (var contact in contactWindows)
            {
                FutureOffsets(contact.center);
                foreach (var shift in futureOffsets)
                {
                    var future = contact; future.center += shift;
                    foreach (var entry in frameBounds)
                        if (entry.hasContacts) AddImages(entry.source, entry.contact, future, warmContacts);
                }
            }
            int budget = PrewarmPerRefresh;
            foreach (var key in warmPresentation) Warm(key, true, ref budget);
            // Physics may request the endpoint before LateUpdate establishes its presentation membership.
            foreach (var key in warmContacts) Warm(key, false, ref budget);
        }
        void Warm((MapEntity, Vector2Int) key, bool visible, ref int budget)
        {
            if (budget <= 0) return;
            if (replicas.TryGetValue(key, out var active) && active && active.HasPresentation == visible) return;
            Vector3 offset = topology.ImageOffset(key.Item2);
            foreach (var value in cache)
                if (value && value.Authority == key.Item1 && value.Offset == offset && value.HasPresentation == visible) return;
            foreach (var value in cache)
                if (value && value.Authority == key.Item1 && value.HasPresentation == visible && !Needed(value, warmPresentation, warmContacts))
                {
                    value.Resume(offset); value.Synchronize(); value.Suspend(); ReusedCount++; budget--; return;
                }
            if (cache.Count >= CacheCapacity)
            {
                int evict = -1;
                for (int i = 0; i < cache.Count; i++)
                {
                    var value = cache[i];
                    if (!Needed(value, warmPresentation, warmContacts) && value.Authority.DynamicPresentation) { evict = i; break; }
                }
                if (evict < 0) return;
                DestroyReplica(cache[evict]); cache.RemoveAt(evict);
            }
            var copy = Create(key.Item1, offset, visible); Store(copy); budget--;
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
            if (replicas.TryGetValue(key, out var replica) && replica) Store(replica);
            replicas.Remove(key); presentation.Remove(key); contacts.Remove(key);
        }
        void Remove(MapEntity entity)
        {
            obsolete.Clear();
            foreach (var entry in replicas) if (entry.Key.Item1 == entity) obsolete.Add(entry.Key);
            foreach (var key in obsolete)
            {
                if (replicas.TryGetValue(key, out var value)) DestroyReplica(value);
                replicas.Remove(key); presentation.Remove(key); contacts.Remove(key);
            }
            for (int i = cache.Count - 1; i >= 0; i--)
                if (!cache[i] || cache[i].Authority == entity) { DestroyReplica(cache[i]); cache.RemoveAt(i); }
        }
        public void Clear()
        {
            foreach (var replica in replicas.Values) DestroyReplica(replica);
            foreach (var replica in cache) DestroyReplica(replica);
            cache.Clear(); warmPresentation.Clear(); warmContacts.Clear(); frameBounds.Clear(); observed = false;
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
