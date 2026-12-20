using Kocp.Spatial;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Trajectory
{
    public sealed class PhysicsThrowPreviewCollision : IThrowPreviewCollision
    {
        public Transform IgnoreRoot;
        readonly SphereCollisionQuery query = new SphereCollisionQuery();
        int flightMask;

        public bool CanRelease(PlayerThrowPreviewState launch)
        {
            Physics.SyncTransforms(); flightMask = launch.CollisionMask;
            return query.CanRelease(IgnoreRoot, launch.ReleaseCheckOrigin, launch.Origin, launch.Radius, launch.ReleaseMask);
        }

        public bool Sweep(Vector3 start, Vector3 end, float radius, out ThrowPreviewHit hit) =>
            Sweep(start, end, radius, flightMask, out hit);

        bool Sweep(Vector3 start, Vector3 end, float radius, int mask, out ThrowPreviewHit hit)
        {
            hit = default; Vector3 delta = end - start; float length = delta.magnitude;
            if (length <= .000001f) return false;
            if (!query.Sweep(IgnoreRoot, start, end, radius, mask, out var impact)) return false;
            hit = new ThrowPreviewHit(start + delta / length * impact.distance, impact.point, impact.normal, impact.distance);
            return true;
        }
    }
}
