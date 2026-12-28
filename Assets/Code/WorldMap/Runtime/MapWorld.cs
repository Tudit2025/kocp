using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>Owns topology, chunk lifetime and explicit entity registration, independent of presentation and input.</summary>
    public sealed class MapWorld : MonoBehaviour, Kocp.Spatial.IWorldSpace
    {
        public MapLayout Layout;
        public bool BuildOnStart = true;
        [Tooltip("Use already authored scene geometry instead of instantiating a tile layout.")]
        public bool UseSceneBounds;
        public Vector2 SceneSize = new Vector2(200, 200);
        readonly List<GameObject> chunks = new List<GameObject>();
        readonly List<MapEntity> entities = new List<MapEntity>();
        IMapChunkProvider provider;
        Bounds collisionBounds;
        int collisionBoundsFrame = -1;
        internal Bounds CollisionBounds
        {
            get
            {
                if (Application.isPlaying && collisionBoundsFrame == Time.frameCount) return collisionBounds;
                collisionBounds = Topology == null ? new Bounds(transform.position, Vector3.zero) :
                    new Bounds(Topology.Origin + new Vector3(Topology.Width, 0, Topology.Depth) * .5f, new Vector3(Topology.Width, 1, Topology.Depth));
                foreach (var entity in entities) if (entity)
                    foreach (var collider in entity.GetComponentsInChildren<Collider>())
                        if (collider.enabled) collisionBounds.Encapsulate(collider.bounds);
                collisionBoundsFrame = Time.frameCount; return collisionBounds;
            }
        }
        internal void InvalidateSpatialBounds() { collisionBoundsFrame = -1; }
        public MapTopology Topology { get; private set; }
        public IReadOnlyList<GameObject> Chunks => chunks;
        public IReadOnlyList<MapEntity> Entities => entities;
        public event Action<MapEntity> EntityRemoved;
        public event Action Rebuilt;
        public Vector3 Nearest(Vector3 observer, Vector3 point) => Topology?.NearestImage(observer, point) ?? point;
        public IEnumerable<RaycastHit> RaycastAll(Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers) =>
            Topology == null ? Physics.RaycastAll(origin, direction, distance, mask, triggers) : MapPhysics.RaycastAll(this, origin, direction, distance, mask, triggers);
        public IEnumerable<Kocp.Spatial.SpatialCollider> OverlapSphere(Vector3 center, float radius, int mask, QueryTriggerInteraction triggers) =>
            MapPhysics.OverlapSphere(this, center, radius, mask, triggers);
        public IEnumerable<Kocp.Spatial.SpatialCollider> OverlapBox(Vector3 center, Vector3 halfExtents, int mask, QueryTriggerInteraction triggers) =>
            MapPhysics.OverlapBox(this, center, halfExtents, mask, triggers);
        public IEnumerable<RaycastHit> SphereCastAll(Vector3 origin, float radius, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers) =>
            Topology == null ? Physics.SphereCastAll(origin, radius, direction, distance, mask, triggers) :
            MapPhysics.SphereCastAll(this, origin, radius, direction, distance, mask, triggers);

        void Start() { if (BuildOnStart && Topology == null) Build(); }
        public void Build(IMapChunkProvider chunkProvider = null)
        {
            if (!UseSceneBounds)
            {
                if (!Layout) throw new InvalidOperationException("Assign a map layout before building.");
                Layout.Validate();
            }
            if (transform.rotation != Quaternion.identity || (transform.lossyScale - Vector3.one).sqrMagnitude > .000001f)
                throw new InvalidOperationException("MapWorld supports translation only; rotation and scale must be identity.");
            var topology = UseSceneBounds && (!Layout || !Layout.MatchesSize(SceneSize))
                ? new MapTopology(Vector2Int.one, transform.position, SceneSize)
                : Layout.CreateTopology(transform.position);
            if (UseSceneBounds) { ClearChunks(); Topology = topology; InvalidateSpatialBounds(); Rebuilt?.Invoke(); return; }
            var nextProvider = chunkProvider ?? new PrefabChunks();
            var next = new List<GameObject>();
            try
            {
                for (int z = 0; z < Layout.Dimensions.y; z++)
                for (int x = 0; x < Layout.Dimensions.x; x++)
                {
                    var coordinate = new Vector2Int(x, z);
                    var chunk = nextProvider.Create(Layout.GetTile(coordinate), coordinate, topology.TileOrigin(coordinate), transform);
                    if (!chunk) throw new InvalidOperationException("Chunk provider returned no instance.");
                    next.Add(chunk);
                }
            }
            catch { foreach (var chunk in next) nextProvider.Release(chunk); throw; }
            ClearChunks(); provider = nextProvider; Topology = topology; chunks.AddRange(next);
            foreach (var chunk in chunks)
            {
                var root = chunk.GetComponent<MapEntity>();
                if (!root) root = chunk.AddComponent<MapEntity>();
                root.WrapPosition = false;
                foreach (var entity in chunk.GetComponentsInChildren<MapEntity>(true)) entity.Bind(this);
            }
            Rebuilt?.Invoke();
        }

        internal void Register(MapEntity entity) { if (!entities.Contains(entity)) { entities.Add(entity); InvalidateSpatialBounds(); } }
        internal void Unregister(MapEntity entity) { if (entities.Remove(entity)) { InvalidateSpatialBounds(); EntityRemoved?.Invoke(entity); } }
        void ClearChunks()
        {
            foreach (var chunk in chunks)
            {
                if (!chunk) continue;
                foreach (var entity in chunk.GetComponentsInChildren<MapEntity>(true)) entity.Bind(null);
                provider.Release(chunk);
            }
            chunks.Clear();
        }
        void OnDestroy() { ClearChunks(); }

        sealed class PrefabChunks : IMapChunkProvider
        {
            public GameObject Create(MapTileDefinition definition, Vector2Int coordinate, Vector3 position, Transform parent)
            {
                var value = Instantiate(definition.Prefab, position, Quaternion.identity, parent);
                value.name = $"Tile {coordinate.x},{coordinate.y} ({definition.Id})";
                return value;
            }
            public void Release(GameObject chunk) => MapObjects.Release(chunk);
        }
    }
}
