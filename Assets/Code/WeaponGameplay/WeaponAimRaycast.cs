using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public static class WeaponAimRaycast
    {
        // Include characters and scenery, but never the shooter's own colliders.
        public static Vector3 Resolve(Ray ray, float distance, LayerMask mask, Transform ignoreRoot = null)
            => TryHit(ray, distance, mask, out var hit, ignoreRoot) ? hit.point : ray.GetPoint(distance);

        public static bool TryHit(Ray ray, float distance, LayerMask mask, out RaycastHit closest, Transform ignoreRoot = null)
        {
            float nearest = distance;
            closest = default; bool found = false;
            foreach (var hit in Kocp.Spatial.WorldSpace.RaycastAll(ignoreRoot, ray.origin, ray.direction, distance, mask))
            {
                if (Kocp.Spatial.WorldSpace.BelongsTo(hit.collider.transform, ignoreRoot) || hit.distance >= nearest) continue;
                nearest = hit.distance; closest = hit; found = true;
            }
            return found;
        }
    }
}
