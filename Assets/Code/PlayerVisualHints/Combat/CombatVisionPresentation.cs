using System.Collections.Generic;
using Kocp.Combat;
using Kocp.PlayerVisualHints.Vision;
using Kocp.Vision;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Combat
{
    // Presentation only. Never disables actors, colliders, AI, animation or damage receivers.
    [DisallowMultipleComponent]
    public sealed class CombatVisionPresentation : MonoBehaviour
    {
        public ScreenSpaceVisionHint Vision { get; private set; }
        readonly PhysicsVisionQuery query = new PhysicsVisionQuery();
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly Dictionary<Renderer, bool> suppressed = new Dictionary<Renderer, bool>();
        readonly HashSet<Renderer> touched = new HashSet<Renderer>();
        readonly List<Renderer> restore = new List<Renderer>();
        readonly HashSet<DamageableTarget> visible = new HashSet<DamageableTarget>();

        public void Bind(ScreenSpaceVisionHint vision)
        {
            if (Vision == vision) return;
            if (Vision) { Vision.Updated -= Present; Vision.Hidden -= Restore; }
            Restore(); Vision = vision;
            if (Vision && isActiveAndEnabled) { Vision.Updated += Present; Vision.Hidden += Restore; }
        }
        public bool IsVisible(DamageableTarget target) => !Vision || !Vision.IsShowing || visible.Contains(target);
        public bool CanSeeNow(DamageableTarget target)
        {
            if (!target) return false;
            if (!Vision || !Vision.isActiveAndEnabled || !Vision.IgnoreRoot) return true;
            var affiliation = target.GetComponentInParent<ICombatAffiliation>();
            var root = affiliation is Component component ? component.transform : target.transform;
            Vector3 feet = Vision.IgnoreRoot.position;
            return CanSee(target, root, feet, Vision.IgnoreRoot.forward, feet + Vector3.up * Vision.EyeHeight,
                Vision.ViewAngle, Vision.DistanceAt(feet), Vision.RearViewDistance);
        }

        void Present(PlayerVisionModel model)
        {
            if (!isActiveAndEnabled) return;
            touched.Clear(); visible.Clear(); Vision.Highlights.Clear();
            query.IgnoreRoot = Vision.IgnoreRoot; query.Layers = Vision.OccluderLayers;
            var owner = Vision.IgnoreRoot ? Vision.IgnoreRoot.GetComponentInParent<ICombatAffiliation>() : null;
            foreach (var target in DamageableTarget.Active)
            {
                if (!target) continue;
                var affiliation = target.GetComponentInParent<ICombatAffiliation>();
                var root = affiliation is Component component ? component.transform : target.transform;
                if (Vision.IgnoreRoot && (target.transform.IsChildOf(Vision.IgnoreRoot) || Vision.IgnoreRoot.IsChildOf(root)))
                { visible.Add(target); continue; }
                bool friendly = owner != null && affiliation != null && owner.Team >= 0 && owner.Team == affiliation.Team;
                bool seen = CanSee(target, root, model);
                if (seen) visible.Add(target);
                root.GetComponentsInChildren(true, renderers);
                var spatial = WorldSpace.Component<ISpatialEntity>(root);
                if (spatial != null) foreach (var image in spatial.Images)
                    if (image && image.gameObject.activeInHierarchy) renderers.AddRange(image.GetComponentsInChildren<Renderer>(true));
                foreach (var renderer in renderers)
                {
                    touched.Add(renderer);
                    if (!seen)
                    {
                        if (!suppressed.ContainsKey(renderer)) suppressed.Add(renderer, renderer.forceRenderingOff);
                        renderer.forceRenderingOff = true;
                        continue;
                    }
                    RestoreRenderer(renderer);
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff) continue;
                    Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                        renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    if (mesh) Vision.Highlights.Add(new VisionHighlight(renderer, mesh.subMeshCount, friendly));
                }
            }
            // Despawns, disabled targets, equipment removal and player switching cannot leave stale suppression.
            restore.Clear();
            foreach (var pair in suppressed) if (!pair.Key || !touched.Contains(pair.Key)) restore.Add(pair.Key);
            foreach (var renderer in restore) RestoreRenderer(renderer);
        }

        public bool CanSee(DamageableTarget target, Transform root, PlayerVisionModel model)
        {
            if (!target || !root || model.NormalizedDistances.Count == 0) return false;
            return CanSee(target, root, model.Feet, model.Forward, model.Eye, model.Angle, model.Distance, model.RearDistance);
        }
        bool CanSee(DamageableTarget target, Transform root, Vector3 feet, Vector3 forward, Vector3 eye, float angle, float distance, float rearDistance)
        {
            if (Vision.IgnoreRoot && !WorldSpace.SharesSpace(Vision.IgnoreRoot, root)) return false;
            var translation = WorldSpace.Nearest(Vision.IgnoreRoot, feet, root.position) - root.position;
            var offset = Vector3.ProjectOnPlane(root.position + translation - feet, Vector3.up);
            if (offset.sqrMagnitude > distance * distance) return false;
            query.IgnoreRoot = Vision.IgnoreRoot; query.TargetRoot = root; query.Layers = Vision.OccluderLayers;
            if (query.ContainsEye(eye)) return false;
            // Multiple actual body points let a head/shoulder peeking around cover keep the actor visible.
            Vector3 side = Vector3.Cross(Vector3.up, offset).normalized;
            for (int zone = 0; zone < target.Zones.Length; zone++)
            {
                Vector3 center = target.ZoneCenter(zone) + translation;
                float radius = target.Zones[zone].SphereRadius * .7f;
                if (PointVisible(center, feet, forward, eye, angle, distance, rearDistance) ||
                    PointVisible(center + side * radius, feet, forward, eye, angle, distance, rearDistance) ||
                    PointVisible(center - side * radius, feet, forward, eye, angle, distance, rearDistance)) return true;
            }
            return false;
        }
        bool PointVisible(Vector3 point, Vector3 feet, Vector3 forward, Vector3 eye, float angle, float distance, float rearDistance)
        {
            if (!HorizontalFieldOfView.Contains(feet, forward, angle, distance, point, out _, rearDistance)) return false;
            // Use the same horizontal shadow as the hatch, excluding the target's own colliders.
            return Clear(eye, new Vector3(point.x, eye.y, point.z)) && Clear(eye, point);
        }
        bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from; float distance = delta.magnitude;
            return distance < .00001f || query.Trace(from, delta / distance, distance) >= distance;
        }
        void RestoreRenderer(Renderer renderer)
        {
            if (!suppressed.TryGetValue(renderer, out bool previous)) return;
            if (renderer) renderer.forceRenderingOff = previous;
            suppressed.Remove(renderer);
        }
        void Restore()
        {
            foreach (var pair in suppressed) if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            suppressed.Clear(); visible.Clear();
            if (Vision) Vision.Highlights.Clear();
        }
        void OnEnable() { if (Vision) { Vision.Updated += Present; Vision.Hidden += Restore; } }
        void OnDisable()
        {
            if (Vision) { Vision.Updated -= Present; Vision.Hidden -= Restore; }
            Restore();
        }
    }
}
