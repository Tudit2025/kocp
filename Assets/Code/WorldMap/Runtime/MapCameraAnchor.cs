using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>Attach to an external camera/rig. Smooth-camera history can subscribe to MapEntity.Wrapped as well.</summary>
    public sealed class MapCameraAnchor : MonoBehaviour
    {
        public MapEntity Target;
        MapEntity subscribed;
        void OnEnable() { Bind(Target); }
        public void Bind(MapEntity value)
        {
            if (subscribed) subscribed.Wrapped -= Shift;
            Target = subscribed = value;
            if (subscribed && isActiveAndEnabled) subscribed.Wrapped += Shift;
        }
        void Shift(Vector3 delta) { if (!transform.IsChildOf(Target.transform)) transform.position += delta; }
        void OnDisable() { if (subscribed) subscribed.Wrapped -= Shift; subscribed = null; }
    }
}
