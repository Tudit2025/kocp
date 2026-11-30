using System;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Trajectory
{
    public sealed class PhysicsThrowPreviewCollision : IThrowPreviewCollision
    {
        public Transform IgnoreRoot;
        Collider[] overlaps = new Collider[16];
        RaycastHit[] hits = new RaycastHit[16];
        int flightMask;
        bool Blocks(Collider collider) => collider && (!IgnoreRoot || !collider.transform.IsChildOf(IgnoreRoot));

        public bool CanRelease(PlayerThrowPreviewState launch)
        {
            Physics.SyncTransforms(); flightMask = launch.CollisionMask;
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(launch.Origin, launch.Radius, overlaps,
                launch.ReleaseMask, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; i++) if (Blocks(overlaps[i])) return false;
            return !Sweep(launch.ReleaseCheckOrigin, launch.Origin, launch.Radius, launch.ReleaseMask, out _);
        }

        public bool Sweep(Vector3 start, Vector3 end, float radius, out ThrowPreviewHit hit) =>
            Sweep(start, end, radius, flightMask, out hit);

        bool Sweep(Vector3 start, Vector3 end, float radius, int mask, out ThrowPreviewHit hit)
        {
            hit = default; Vector3 delta = end - start; float length = delta.magnitude;
            if (length <= .000001f) return false;
            Vector3 direction = delta / length;
            int count;
            while ((count = Physics.SphereCastNonAlloc(start, radius, direction, hits, length,
                mask, QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            int nearest = -1; float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
                if (Blocks(hits[i].collider) && hits[i].distance < distance) { nearest = i; distance = hits[i].distance; }
            if (nearest < 0) return false;
            var impact = hits[nearest];
            hit = new ThrowPreviewHit(start + direction * impact.distance, impact.point, impact.normal, impact.distance);
            return true;
        }
    }
}
