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
        bool Blocks(Collider collider) => collider && !Kocp.Spatial.WorldSpace.BelongsTo(collider.transform, IgnoreRoot) &&
            !Kocp.Spatial.WorldSpace.BelongsTo(collider.transform, TargetRoot);

        public bool ContainsEye(Vector3 eye)
        {
            if (Kocp.Spatial.SightVolumes.Trace(IgnoreRoot ? IgnoreRoot : TargetRoot, eye, Vector3.forward, .001f) == 0) return true;
            // Also called immediately before firing: a wall moved this frame must already block sight.
            Physics.SyncTransforms();
            var observer = IgnoreRoot ? IgnoreRoot : TargetRoot;
            if (Kocp.Spatial.WorldSpace.Space(observer) != null)
            {
                foreach (var contact in Kocp.Spatial.WorldSpace.OverlapSphere(observer, eye, .001f, Layers, QueryTriggerInteraction.Ignore))
                    if (Blocks(contact.Collider) && Solid(contact.Collider) && (contact.ClosestPoint(eye) - eye).sqrMagnitude < .00000001f) return true;
                return false;
            }
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(eye, .001f, overlaps, Layers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                if (!Blocks(collider)) continue;
                if (!Solid(collider)) continue;
                if ((collider.ClosestPoint(eye) - eye).sqrMagnitude < .00000001f) return true;
            }
            return false;
        }
        static bool Solid(Collider collider) => collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider ||
            collider is CharacterController || collider is MeshCollider mesh && mesh.convex;
        public float Trace(Vector3 eye, Vector3 direction, float distance)
        {
            var observer = IgnoreRoot ? IgnoreRoot : TargetRoot;
            distance = Kocp.Spatial.SightVolumes.Trace(observer, eye, direction, distance);
            if (Kocp.Spatial.WorldSpace.Space(observer) != null)
            {
                float reach = distance;
                foreach (var hit in Kocp.Spatial.WorldSpace.RaycastAll(observer, eye, direction, distance, Layers))
                    if (Blocks(hit.collider)) reach = Mathf.Min(reach, hit.distance);
                return reach;
            }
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
