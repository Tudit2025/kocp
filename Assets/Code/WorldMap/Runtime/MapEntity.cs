using System;
using UnityEngine;

namespace Kocp.WorldMap
{
    [DefaultExecutionOrder(10000), DisallowMultipleComponent]
    public sealed class MapEntity : MonoBehaviour, IMapEndpoint
    {
        [SerializeField] MapWorld world;
        public bool WrapPosition = true;
        [Min(0)] public float BoundsPadding = 2;
        public MapWorld World => world;
        public MapEntity Authority => this;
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
        void LateUpdate() { WrapNow(); }
        void FixedUpdate() { WrapNow(); }

        /// <summary>Call after equipment/hierarchy/component changes; transform, materials and effects synchronize automatically.</summary>
        public void InvalidatePresentation() { PresentationVersion++; }
        public Vector3 WrapNow()
        {
            if (!WrapPosition || !world || world.Topology == null || !isActiveAndEnabled) return Vector3.zero;
            var body = GetComponent<Rigidbody>();
            Vector3 position = body ? body.position : transform.position;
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
        }

        public Bounds PresentationBounds()
        {
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                if (renderer.enabled && renderer.GetComponentInParent<MapEntity>() == this) bounds.Encapsulate(renderer.bounds);
            foreach (var collider in GetComponentsInChildren<Collider>())
                if (collider.enabled && collider.GetComponentInParent<MapEntity>() == this) bounds.Encapsulate(collider.bounds);
            bounds.Expand(Mathf.Max(0, BoundsPadding) * 2);
            return bounds;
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
