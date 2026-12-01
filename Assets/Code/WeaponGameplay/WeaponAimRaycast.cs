using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public static class WeaponAimRaycast
    {
        // Include characters and scenery, but never the shooter's own colliders.
        public static Vector3 Resolve(Ray ray, float distance, LayerMask mask, Transform ignoreRoot = null)
        {
            float nearest = distance;
            Vector3 point = ray.GetPoint(distance);
            foreach (var hit in Physics.RaycastAll(ray, distance, mask, QueryTriggerInteraction.Ignore))
            {
                if ((ignoreRoot && hit.collider.transform.IsChildOf(ignoreRoot)) || hit.distance >= nearest) continue;
                nearest = hit.distance; point = hit.point;
            }
            return point;
        }
    }
}
