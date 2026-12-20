using UnityEngine;

namespace Kocp.Audio.Footsteps
{
    public sealed class PhysicsFootstepSurfaceResolver : MonoBehaviour, IFootstepSurfaceResolver
    {
        public Transform IgnoreRoot;
        public LayerMask Layers = ~0;
        public FootstepSurfaceKind DefaultSurface = FootstepSurfaceKind.Concrete;
        readonly RaycastHit[] hits = new RaycastHit[32];
        public bool TryResolve(Vector3 position, out FootstepSurfaceKind surface)
        {
            surface = DefaultSurface;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * .35f, Vector3.down, hits, .85f, Layers, QueryTriggerInteraction.Ignore);
            // A truncated hit buffer may omit the nearest floor; skip rather than play a wrong contact.
            if (count == hits.Length) return false;
            float nearest = float.PositiveInfinity; Collider floor = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (Kocp.Spatial.WorldSpace.BelongsTo(hit.transform, IgnoreRoot) || hit.normal.y < .5f || hit.distance >= nearest) continue;
                nearest = hit.distance; floor = hit.collider;
            }
            if (!floor) return false;
            var marker = Kocp.Spatial.WorldSpace.Component<FootstepSurface>(floor.transform);
            if (marker)
            {
                surface = marker.Kind;
                if (marker.Map && marker.Map.TrySample(Kocp.Spatial.WorldSpace.ToSource(floor.transform, position), out var mapped)) surface = mapped;
            }
            return true;
        }
    }
}
