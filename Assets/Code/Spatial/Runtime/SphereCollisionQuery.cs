using System;
using UnityEngine;

namespace Kocp.Spatial
{
    /// <summary>Reusable sphere queries with the same owner/proxy rules in ordinary and periodic worlds.</summary>
    public sealed class SphereCollisionQuery
    {
        Collider[] overlaps = new Collider[16];
        RaycastHit[] hits = new RaycastHit[16];

        public bool CanRelease(Transform owner, Vector3 anchor, Vector3 position, float radius, int mask, IWorldSpace space = null)
        {
            space = space ?? WorldSpace.Space(owner);
            if (space != null)
            {
                foreach (var contact in space.OverlapSphere(position, radius, mask, QueryTriggerInteraction.Ignore))
                    if (Blocks(contact.Collider, owner)) return false;
            }
            else
            {
                int count;
                while ((count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, mask,
                    QueryTriggerInteraction.Ignore)) == overlaps.Length)
                    Array.Resize(ref overlaps, overlaps.Length * 2);
                for (int i = 0; i < count; i++) if (Blocks(overlaps[i], owner)) return false;
            }
            return !Sweep(owner, anchor, position, radius, mask, out _, space);
        }

        public bool Sweep(Transform owner, Vector3 start, Vector3 end, float radius, int mask,
            out RaycastHit nearest, IWorldSpace space = null)
        {
            nearest = default;
            Vector3 delta = end - start;
            float length = delta.magnitude, best = float.PositiveInfinity;
            if (length <= .000001f) return false;
            Vector3 direction = delta / length;
            space = space ?? WorldSpace.Space(owner);
            if (space != null)
            {
                foreach (var hit in space.SphereCastAll(start, radius, direction, length, mask, QueryTriggerInteraction.Ignore))
                    Select(hit, owner, ref nearest, ref best);
            }
            else
            {
                int count;
                while ((count = Physics.SphereCastNonAlloc(start, radius, direction, hits, length, mask,
                    QueryTriggerInteraction.Ignore)) == hits.Length)
                    Array.Resize(ref hits, hits.Length * 2);
                for (int i = 0; i < count; i++) Select(hits[i], owner, ref nearest, ref best);
            }
            return nearest.collider;
        }

        static bool Blocks(Collider collider, Transform owner) => collider && !WorldSpace.BelongsTo(collider.transform, owner);
        static void Select(RaycastHit hit, Transform owner, ref RaycastHit nearest, ref float best)
        {
            if (!Blocks(hit.collider, owner) || hit.distance >= best) return;
            nearest = hit; best = hit.distance;
        }
    }
}
