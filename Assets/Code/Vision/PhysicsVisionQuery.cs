using System;
using UnityEngine;

namespace Kocp.Vision
{
    public sealed class PhysicsVisionQuery
    {
        public LayerMask Layers = Physics.DefaultRaycastLayers;
        public Transform IgnoreRoot, TargetRoot;
        RaycastHit[] hits = new RaycastHit[16];
        Collider[] overlaps = new Collider[16];
        bool Blocks(Collider collider) => collider && (!IgnoreRoot || !collider.transform.IsChildOf(IgnoreRoot)) &&
            (!TargetRoot || !collider.transform.IsChildOf(TargetRoot));

        public bool ContainsEye(Vector3 eye)
        {
            // Also called immediately before firing: a wall moved this frame must already block sight.
            Physics.SyncTransforms();
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(eye, .001f, overlaps, Layers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                if (!Blocks(collider)) continue;
                if (!(collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider ||
                    collider is CharacterController || collider is MeshCollider mesh && mesh.convex)) continue;
                if ((collider.ClosestPoint(eye) - eye).sqrMagnitude < .00000001f) return true;
            }
            return false;
        }
        public float Trace(Vector3 eye, Vector3 direction, float distance)
        {
            int count;
            while ((count = Physics.RaycastNonAlloc(eye, direction, hits, distance, Layers, QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            float nearest = distance;
            for (int i = 0; i < count; i++) if (Blocks(hits[i].collider)) nearest = Mathf.Min(nearest, hits[i].distance);
            return nearest;
        }
        public bool Clear(Vector3 from, Vector3 to)
        {
            if (ContainsEye(from)) return false;
            var delta = to - from;
            float distance = delta.magnitude;
            return float.IsFinite(distance) && (distance < .00001f || Trace(from, delta / distance, distance) >= distance);
        }
    }
}
