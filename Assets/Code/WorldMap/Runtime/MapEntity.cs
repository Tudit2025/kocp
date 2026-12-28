using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    [DefaultExecutionOrder(1150), DisallowMultipleComponent]
    public sealed class MapEntity : MonoBehaviour, IMapEndpoint, Kocp.Spatial.ISpatialEntity
    {
        [SerializeField] MapWorld world;
        public bool WrapPosition = true;
        public bool AutomaticWrapping { get; set; } = true;
        [Tooltip("Maintain nearby native collision images for a controller, rigidbody or ragdoll. Periodic queries and pickups do not require this.")]
        public bool RequiresContactReplicas;
        public bool DynamicPresentation = true;
        [NonSerialized] public Transform WrapAnchor;
        Bounds cachedBounds;
        Bounds cachedContactBounds;
        bool cachedHasContacts;
        int cachedBoundsVersion = -1;
        int boundsComponentsVersion = -1;
        readonly List<Renderer> boundsRenderers = new List<Renderer>();
        readonly List<Collider> boundsColliders = new List<Collider>();
        [Min(0)] public float BoundsPadding = 2;
        public MapWorld World => world;
        public Kocp.Spatial.IWorldSpace Space => world && world.isActiveAndEnabled ? world : null;
        readonly List<Transform> images = new List<Transform>();
        public IEnumerable<Transform> Images => images;
        internal void AddImage(Transform image) { if (!images.Contains(image)) images.Add(image); }
        internal void RemoveImage(Transform image) { images.Remove(image); }
        public MapEntity Authority => this;
        public Vector3 ContactPosition => WrapAnchor ? WrapAnchor.position : transform.position;
        public Vector3 Offset => Vector3.zero;
        public int PresentationVersion { get; private set; }
        public event Action<Vector3> Wrapped;
        public int WrapCount { get; private set; }

        public void Bind(MapWorld value)
        {
            if (world == value) { if (world && isActiveAndEnabled) world.Register(this); return; }
            if (world) world.Unregister(this);
            world = value;
            if (world && isActiveAndEnabled) world.Register(this);
        }
        void OnEnable() { if (world) world.Register(this); }
        void OnDisable() { if (world) world.Unregister(this); }
        void LateUpdate() { if (AutomaticWrapping) WrapNow(); }
        void FixedUpdate() { if (AutomaticWrapping) WrapNow(); }

        /// <summary>Call after equipment/hierarchy/component changes; transform, materials and effects synchronize automatically.</summary>
        public void InvalidatePresentation() { PresentationVersion++; if (world) world.InvalidateSpatialBounds(); }
        /// <summary>Invalidate spatial query caches after an external authoritative position correction.</summary>
        public void NotifyPositionChanged() { if (world) world.InvalidateSpatialBounds(); }
        public Vector3 WrapNow()
        {
            if (!WrapPosition || !world || !world.isActiveAndEnabled || world.Topology == null || !isActiveAndEnabled) return Vector3.zero;
            var body = GetComponent<Rigidbody>();
            Vector3 position = WrapAnchor ? WrapAnchor.position : body ? body.position : transform.position;
            Vector3 offset = world.Topology.Wrap(position) - position;
            if (offset.sqrMagnitude < .000001f) return Vector3.zero;
            Translate(offset);
            WrapCount++; Wrapped?.Invoke(offset);
            return offset;
        }

        public void Translate(Vector3 offset)
        {
            if (!MapTopology.Finite(offset)) throw new ArgumentOutOfRangeException(nameof(offset));
            // Disable only the capsule, never the motor; its velocity and input remain intact.
            var controller = GetComponent<CharacterController>();
            bool restore = controller && controller.enabled;
            if (restore) controller.enabled = false;
            var bodies = GetComponentsInChildren<Rigidbody>();
            var positions = new Vector3[bodies.Length];
            for (int i = 0; i < bodies.Length; i++) positions[i] = bodies[i].position + offset;
            transform.position += offset;
            for (int i = 0; i < bodies.Length; i++) bodies[i].position = positions[i];
            if (restore) controller.enabled = true;
            MapVisualSnapshot.TranslateWorldEffects(gameObject, offset);
            if (world) world.InvalidateSpatialBounds();
        }

        public Bounds PresentationBounds()
        {
            ReplicaBounds(out var bounds, out _, out _); return bounds;
        }

        /// <summary>Presentation and native contact extents share one ownership scan; immutable content is cached.</summary>
        public void ReplicaBounds(out Bounds bounds, out Bounds contactBounds, out bool hasContacts)
        {
            if (!DynamicPresentation && cachedBoundsVersion == PresentationVersion)
            { bounds = cachedBounds; contactBounds = cachedContactBounds; hasContacts = cachedHasContacts; return; }
            if (boundsComponentsVersion != PresentationVersion)
            {
                GetComponentsInChildren(true, boundsRenderers);
                GetComponentsInChildren(true, boundsColliders);
                boundsRenderers.RemoveAll(value => value.GetComponentInParent<MapEntity>(true) != this);
                boundsColliders.RemoveAll(value => value.GetComponentInParent<MapEntity>(true) != this);
                boundsComponentsVersion = PresentationVersion;
            }
            bounds = new Bounds(transform.position, Vector3.zero);
            contactBounds = bounds; hasContacts = false;
            foreach (var renderer in boundsRenderers)
                if (renderer && renderer.enabled && renderer.gameObject.activeInHierarchy) bounds.Encapsulate(renderer.bounds);
            foreach (var collider in boundsColliders)
                if (collider && collider.enabled && collider.gameObject.activeInHierarchy)
                {
                    var shape = CurrentColliderBounds(collider);
                    bounds.Encapsulate(shape);
                    if (hasContacts) contactBounds.Encapsulate(shape); else contactBounds = shape;
                    hasContacts = true;
                }
            bounds.Expand(Mathf.Max(0, BoundsPadding) * 2);
            contactBounds.Expand(Mathf.Max(0, BoundsPadding) * 2);
            cachedBounds = bounds; cachedContactBounds = contactBounds; cachedHasContacts = hasContacts;
            cachedBoundsVersion = PresentationVersion;
        }

        // Collider.bounds can still describe the previous physics pose during Update/after wrapping.
        // Use current authored shape/transforms for candidate selection, without globally syncing PhysX per entity.
        static Bounds CurrentColliderBounds(Collider collider)
        {
            var node = collider.transform;
            Bounds local;
            if (collider is BoxCollider box) local = new Bounds(box.center, box.size);
            else if (collider is MeshCollider mesh && mesh.sharedMesh) local = mesh.sharedMesh.bounds;
            else if (collider is TerrainCollider terrain && terrain.terrainData)
                local = new Bounds(terrain.terrainData.size * .5f, terrain.terrainData.size);
            else
            {
                Vector3 center; float radius;
                if (collider is SphereCollider sphere) { center = sphere.center; radius = sphere.radius; }
                else if (collider is CapsuleCollider capsule) { center = capsule.center; radius = Mathf.Max(capsule.radius, capsule.height * .5f); }
                else if (collider is CharacterController controller) { center = controller.center; radius = Mathf.Max(controller.radius, controller.height * .5f); }
                else return collider.bounds;
                var scale = node.lossyScale;
                radius *= Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                // A conservative sphere also covers rotated/nonuniformly scaled capsules.
                return new Bounds(node.TransformPoint(center), Vector3.one * radius * 2);
            }
            var matrix = node.localToWorldMatrix; var e = local.extents;
            var x = matrix.MultiplyVector(Vector3.right * e.x);
            var y = matrix.MultiplyVector(Vector3.up * e.y);
            var z = matrix.MultiplyVector(Vector3.forward * e.z);
            var extents = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(matrix.MultiplyPoint3x4(local.center), extents * 2);
        }

        public bool Apply(MapEffect effect, MapInteraction interaction)
        {
            if (interaction == null) throw new ArgumentNullException(nameof(interaction));
            if (!isActiveAndEnabled || !float.IsFinite(effect.Amount) || !MapTopology.Finite(effect.Point) ||
                !MapTopology.Finite(effect.Origin) || !MapTopology.Finite(effect.Impulse)) return false;
            var components = GetComponents<MonoBehaviour>();
            bool receiverFound = false;
            foreach (var component in components)
                if (component && component.isActiveAndEnabled && component is IMapEffectReceiver) receiverFound = true;
            if (!receiverFound || !interaction.Claim(this)) return false;
            foreach (var component in components)
                if (component && component.isActiveAndEnabled && component is IMapEffectReceiver receiver) receiver.ReceiveMapEffect(effect);
            return true;
        }
    }
}
