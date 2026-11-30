using System;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Vision
{
    public sealed class PhysicsVisionOcclusion : IPlayerVisionOcclusion
    {
        public LayerMask Layers = Physics.DefaultRaycastLayers;
        public Transform IgnoreRoot;
        RaycastHit[] hits = new RaycastHit[16];
        Collider[] overlaps = new Collider[16];

        bool Blocks(Collider collider) => collider && (!IgnoreRoot || !collider.transform.IsChildOf(IgnoreRoot));

        public bool ContainsEye(Vector3 eye)
        {
            // Moving colliders must affect this frame, even when no FixedUpdate has run yet.
            Physics.SyncTransforms();
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(eye, .001f, overlaps, Layers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                if (!Blocks(collider)) continue;
                // ClosestPoint supports primitive and convex mesh colliders. An open mesh has no solid interior.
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
    }
}
