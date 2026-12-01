using UnityEngine;
using Kocp.Vision;

namespace Kocp.AI
{
    [DisallowMultipleComponent]
    public sealed class AiPerception : MonoBehaviour
    {
        public float ViewDistance = 22, ViewAngle = HorizontalFieldOfView.DefaultAngle, ScanInterval = .15f, MemorySeconds = 8;
        [Min(0)] public float EyeHeight = HorizontalFieldOfView.DefaultEyeHeight;
        public LayerMask OcclusionMask = Physics.DefaultRaycastLayers;
        public Vector3 VisionEye => actor != null ? actor.Position + Vector3.up * EyeHeight : transform.position;
        public IAiActor Target { get; private set; }
        public bool Visible { get; private set; }
        public Vector3 LastSeenPosition { get; private set; }
        public Vector3 LastSeenAim { get; private set; }
        public float LastSeenTime { get; private set; } = float.NegativeInfinity;
        public Vector3 CluePosition { get; private set; }
        public float ClueTime { get; private set; } = float.NegativeInfinity;
        IAiActor actor;
        float nextScan;
        void OnEnable() { AiWorld.Noise += Hear; }
        void OnDisable() { AiWorld.Noise -= Hear; ClearMemory(); }
        public void Bind(IAiActor value) { actor = value; ClearMemory(); }
        public void ClearMemory()
        {
            Target = null; Visible = false; nextScan = 0;
            LastSeenTime = ClueTime = float.NegativeInfinity;
        }
        public bool HasMemory(float now) => now - LastSeenTime < MemorySeconds;
        public bool HasClue(float now) => now - ClueTime < MemorySeconds;
        public bool CanSee(IAiActor target, out Vector3 visiblePoint)
        {
            visiblePoint = default;
            if (target == null || !target.Available || !target.Alive || actor == null || !AiWorld.Hostile(actor, target)) return false;
            if (CanSeePoint(target.AimPoint, target.Root)) { visiblePoint = target.AimPoint; return true; }
            if (CanSeePoint(target.Eye, target.Root)) { visiblePoint = target.Eye; return true; }
            return false;
        }
        public bool CanSeePoint(Vector3 point, Transform targetRoot = null)
        {
            if (!isActiveAndEnabled || actor == null || !actor.Available || !actor.Alive ||
                !HorizontalFieldOfView.Contains(actor.Position, actor.Root.forward, ViewAngle, ViewDistance, point, out _)) return false;
            // Same horizontal eye-height shadow as the player overlay, plus actual eye-to-body exposure.
            Vector3 projected = new Vector3(point.x, VisionEye.y, point.z);
            return AiVisibility.Clear(VisionEye, projected, actor.Root, targetRoot, OcclusionMask) &&
                AiVisibility.Clear(actor.Eye, point, actor.Root, targetRoot, OcclusionMask);
        }
        public bool CanFireAt(IAiActor target, Vector3 actualAim)
        {
            // Never use Visible or LastSeenAim here: both may predate this frame's movement/animation.
            return CanSee(target, out _) && CanSeePoint(actualAim, target.Root) &&
                AiVisibility.Clear(actor.Muzzle, actualAim, actor.Root, target.Root, OcclusionMask);
        }
        public void Tick(float now, bool force = false)
        {
            if (actor == null || !actor.Available || !actor.Alive) { Visible = false; return; }
            if (!force && now < nextScan) return;
            nextScan = now + Mathf.Max(.03f, ScanInterval);
            Visible = false;
            IAiActor best = null; Vector3 aim = default; float score = float.PositiveInfinity;
            foreach (var other in AiWorld.Actors)
            {
                if (!CanSee(other, out var point)) continue;
                float d = (other.Position - actor.Position).sqrMagnitude * (other == Target ? .7f : 1);
                if (d >= score) continue;
                best = other; aim = point; score = d;
            }
            if (best != null)
            {
                Target = best; Visible = true; LastSeenPosition = best.Position;
                LastSeenAim = aim; LastSeenTime = now;
            }
            else if (!HasMemory(now)) Target = null;
        }
        public void Hear(AiNoise noise)
        {
            if (actor == null || !actor.Available || !actor.Alive || noise.Source == actor) return;
            if (noise.Source != null && !AiWorld.Hostile(actor, noise.Source)) return;
            float radius = noise.Radius;
            if ((noise.Position - actor.Position).sqrMagnitude > radius * radius) return;
            if (!AiVisibility.Clear(actor.Eye, noise.Position, actor.Root, noise.Source?.Root, OcclusionMask)) radius *= .55f;
            if ((noise.Position - actor.Position).sqrMagnitude > radius * radius) return;
            // Hearing does not acquire a target identity or keep following the source transform.
            CluePosition = noise.Position; ClueTime = noise.Time;
        }
        void OnDrawGizmosSelected()
        {
            Vector3 feet = actor != null && actor.Available ? actor.Position : transform.position;
            Vector3 forward = HorizontalFieldOfView.Forward(actor != null && actor.Available ? actor.Root.forward : transform.forward);
            Vector3 eye = feet + Vector3.up * EyeHeight;
            Transform root = actor != null && actor.Available ? actor.Root : transform;
            var query = new PhysicsVisionQuery { IgnoreRoot = root, Layers = OcclusionMask };
            if (query.ContainsEye(eye)) return;
            Gizmos.color = new Color(1, .75f, .15f, .7f);
            Vector3 previous = eye;
            for (int i = 0; i <= 48; i++)
            {
                Vector3 direction = Quaternion.AngleAxis((i / 48f - .5f) * ViewAngle, Vector3.up) * forward;
                Vector3 point = eye + direction * query.Trace(eye, direction, Mathf.Max(0, ViewDistance));
                Gizmos.DrawLine(previous, point); previous = point;
            }
            Gizmos.DrawLine(previous, eye);
        }
    }
}
