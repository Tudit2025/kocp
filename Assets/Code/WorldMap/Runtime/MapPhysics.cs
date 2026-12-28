using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>Queries translated canonical geometry, independent of visible replicas.</summary>
    public static class MapPhysics
    {
        public static IEnumerable<Kocp.Spatial.SpatialCollider> OverlapBox(MapWorld world, Vector3 center, Vector3 halfExtents, int mask, QueryTriggerInteraction triggers)
        {
            if (!MapTopology.Finite(center) || !MapTopology.Finite(halfExtents) || halfExtents.x < 0 || halfExtents.y < 0 || halfExtents.z < 0) yield break;
            foreach (var image in Images(world, new Bounds(center, halfExtents * 2)))
            {
                Vector3 offset = world.Topology?.ImageOffset(image) ?? Vector3.zero;
                foreach (var collider in Physics.OverlapBox(center - offset, halfExtents, Quaternion.identity, mask, triggers))
                    if (Canonical(world, collider)) yield return new Kocp.Spatial.SpatialCollider(collider, offset);
            }
        }
        public static IEnumerable<Kocp.Spatial.SpatialCollider> OverlapSphere(MapWorld world, Vector3 center, float radius, int mask, QueryTriggerInteraction triggers)
        {
            if (!MapTopology.Finite(center) || !float.IsFinite(radius) || radius < 0) yield break;
            foreach (var image in Images(world, new Bounds(center, Vector3.one * radius * 2)))
            {
                Vector3 offset = world.Topology?.ImageOffset(image) ?? Vector3.zero;
                foreach (var collider in Physics.OverlapSphere(center - offset, radius, mask, triggers))
                    if (Canonical(world, collider)) yield return new Kocp.Spatial.SpatialCollider(collider, offset);
            }
        }
        public static IEnumerable<RaycastHit> RaycastAll(MapWorld world, Vector3 origin, Vector3 direction,
            float distance, int mask, QueryTriggerInteraction triggers)
        {
            if (!MapTopology.Finite(origin) || !MapTopology.Finite(direction) || !float.IsFinite(distance) || distance <= 0) yield break;
            direction.Normalize();
            if (direction.sqrMagnitude < .5f) yield break;
            var window = new Bounds(origin, Vector3.zero); window.Encapsulate(origin + direction * distance);
            // Include collider overhang beyond the canonical rectangle. Splitting exactly at a seam would
            // start inside a straddling wall and Unity raycasts would miss its entrance surface.
            foreach (var image in Images(world, window))
            {
                Vector3 offset = world.Topology.ImageOffset(image);
                foreach (var contact in Physics.RaycastAll(origin - offset, direction, distance, mask, triggers))
                {
                    if (!Canonical(world, contact.collider)) continue;
                    var hit = contact; hit.point += offset; yield return hit;
                }
            }
        }
        public static IEnumerable<RaycastHit> SphereCastAll(MapWorld world, Vector3 origin, float radius, Vector3 direction,
            float distance, int mask, QueryTriggerInteraction triggers)
        {
            if (!MapTopology.Finite(origin) || !MapTopology.Finite(direction) || !float.IsFinite(radius) || radius <= 0 ||
                !float.IsFinite(distance) || distance <= 0) yield break;
            direction.Normalize();
            if (direction.sqrMagnitude < .5f) yield break;
            var window = new Bounds(origin, Vector3.one * radius * 2);
            window.Encapsulate(new Bounds(origin + direction * distance, Vector3.one * radius * 2));
            foreach (var image in Images(world, window))
            {
                Vector3 offset = world.Topology.ImageOffset(image);
                foreach (var contact in Physics.SphereCastAll(origin - offset, radius, direction, distance, mask, triggers))
                {
                    if (!Canonical(world, contact.collider)) continue;
                    var hit = contact; hit.point += offset; yield return hit;
                }
            }
        }
        static List<Vector2Int> Images(MapWorld world, Bounds window)
        {
            var images = new List<Vector2Int>();
            if (world.Topology != null) world.Topology.ImagesOverlapping(world.CollisionBounds, window, images);
            images.Add(Vector2Int.zero); return images;
        }
        static bool Canonical(MapWorld world, Collider collider)
        {
            if (collider.GetComponentInParent<MapReplica>()) return false;
            var entity = collider.GetComponentInParent<MapEntity>();
            return entity && entity.isActiveAndEnabled && entity.World == world;
        }
    }
}
