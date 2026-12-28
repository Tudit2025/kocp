using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Spatial
{
    // Geometry and identity only. Implementations never own combat, input or AI state.
    public interface IWorldSpace
    {
        Vector3 Nearest(Vector3 observer, Vector3 point);
        IEnumerable<RaycastHit> RaycastAll(Vector3 origin, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers);
        IEnumerable<RaycastHit> SphereCastAll(Vector3 origin, float radius, Vector3 direction, float distance, int mask, QueryTriggerInteraction triggers);
        IEnumerable<SpatialCollider> OverlapSphere(Vector3 center, float radius, int mask, QueryTriggerInteraction triggers);
        IEnumerable<SpatialCollider> OverlapBox(Vector3 center, Vector3 halfExtents, int mask, QueryTriggerInteraction triggers);
    }

    public readonly struct SpatialCollider
    {
        public readonly Collider Collider;
        public readonly Vector3 Offset;
        public SpatialCollider(Collider collider, Vector3 offset) { Collider = collider; Offset = offset; }
        public Vector3 ClosestPoint(Vector3 point) => Collider.ClosestPoint(point - Offset) + Offset;
        public Vector3 ToSource(Vector3 point) => WorldSpace.ToSource(Collider.transform, point - Offset);
    }

    public interface ISpatialEntity
    {
        IWorldSpace Space { get; }
        IEnumerable<Transform> Images { get; }
    }
    public interface ISpatialProxy
    {
        Transform SourceTransform(Transform copy);
        Vector3 Offset { get; }
    }

    public static class WorldSpace
    {
        public static Transform Source(Transform value)
        {
            if (!value) return null;
            var proxy = value.GetComponentInParent<ISpatialProxy>();
            return proxy != null ? proxy.SourceTransform(value) : value;
        }

        public static bool BelongsTo(Transform value, Transform root)
        {
            var source = Source(value);
            return source && root && source.IsChildOf(Source(root));
        }

        public static T Component<T>(Transform value) where T : class => Source(value)?.GetComponentInParent<T>();
        public static IWorldSpace Space(Transform value) => Component<ISpatialEntity>(value)?.Space;
        public static bool SharesSpace(Transform a, Transform b) => ReferenceEquals(Space(a), Space(b));
        public static Vector3 Nearest(Transform observer, Vector3 point) =>
            observer ? Nearest(observer, observer.position, point) : point;
        public static Vector3 Nearest(Transform observer, Vector3 origin, Vector3 point) =>
            Space(observer)?.Nearest(origin, point) ?? point;
        public static Vector3 ToSource(Transform value, Vector3 point) =>
            point - (value ? value.GetComponentInParent<ISpatialProxy>()?.Offset ?? Vector3.zero : Vector3.zero);
        public static IEnumerable<RaycastHit> RaycastAll(Transform observer, Vector3 origin, Vector3 direction, float distance,
            int mask, QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore) =>
            Space(observer)?.RaycastAll(origin, direction, distance, mask, triggers) ?? Physics.RaycastAll(origin, direction, distance, mask, triggers);
        public static IEnumerable<SpatialCollider> OverlapSphere(Transform observer, Vector3 center, float radius, int mask, QueryTriggerInteraction triggers)
        {
            var space = Space(observer);
            if (space != null) { foreach (var hit in space.OverlapSphere(center, radius, mask, triggers)) yield return hit; }
            else foreach (var collider in Physics.OverlapSphere(center, radius, mask, triggers)) yield return new SpatialCollider(collider, Vector3.zero);
        }
        // Axis-aligned deployment/occupancy volume, with the same source identity as other queries.
        public static IEnumerable<SpatialCollider> OverlapBox(Transform observer, Vector3 center, Vector3 halfExtents, int mask, QueryTriggerInteraction triggers)
        {
            var space = Space(observer);
            if (space != null) { foreach (var hit in space.OverlapBox(center, halfExtents, mask, triggers)) yield return hit; }
            else foreach (var collider in Physics.OverlapBox(center, halfExtents, Quaternion.identity, mask, triggers))
                yield return new SpatialCollider(collider, Vector3.zero);
        }
        public static IEnumerable<RaycastHit> SphereCastAll(Transform observer, Vector3 origin, float radius, Vector3 direction,
            float distance, int mask, QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore) =>
            Space(observer)?.SphereCastAll(origin, radius, direction, distance, mask, triggers) ??
            Physics.SphereCastAll(origin, radius, direction, distance, mask, triggers);
    }
}
