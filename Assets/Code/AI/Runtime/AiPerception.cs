using UnityEngine;
using Kocp.Vision;
using Kocp.Spatial;

namespace Kocp.AI
{
    [DisallowMultipleComponent]
    public sealed class AiPerception : MonoBehaviour
    {
        public float ViewDistance = HorizontalFieldOfView.MaximumDistance, ViewAngle = HorizontalFieldOfView.DefaultAngle, ScanInterval = .15f, MemorySeconds = 8;
        [Range(0, 2), Tooltip("Scales the base/player front and rear view distances. 0 disables sight, 1 matches the player. Preserved during player vision sync.")]
        public float ViewDistanceRatio = .9f;
        float DistanceRatio => float.IsFinite(ViewDistanceRatio) ? Mathf.Clamp(ViewDistanceRatio, 0, 2) : .9f;
        public float EffectiveViewDistance => Mathf.Min(HorizontalFieldOfView.MaximumDistance, HorizontalFieldOfView.LimitDistance(ViewDistance) * DistanceRatio);
        [Range(0, HorizontalFieldOfView.MaximumDistance)] public float RearViewDistance = HorizontalFieldOfView.DefaultRearDistance;
        public float EffectiveRearViewDistance => Mathf.Min(EffectiveViewDistance, Mathf.Max(0, RearViewDistance) * DistanceRatio);
        [Min(0)] public float EyeHeight = HorizontalFieldOfView.DefaultEyeHeight;
        public LayerMask OcclusionMask = Physics.DefaultRaycastLayers;
        public Vector3 VisionEye => actor != null ? actor.Position + Vector3.up * EyeHeight : transform.position;
        public IAiActor Target { get; private set; }
        public bool Visible { get; private set; }
        Vector3 lastSeenPosition, lastSeenAim, cluePosition;
        public Vector3 LastSeenPosition { get => Near(lastSeenPosition); private set => lastSeenPosition = value; }
        public Vector3 LastSeenAim { get => Near(lastSeenAim); private set => lastSeenAim = value; }
        public float LastSeenTime { get; private set; } = float.NegativeInfinity;
        public Vector3 CluePosition { get => Near(cluePosition); private set => cluePosition = value; }
        public float ClueTime { get; private set; } = float.NegativeInfinity;
        IAiActor actor;
        Vector3 Near(Vector3 point) => WorldSpace.Nearest(actor?.Root, point);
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
            => CanSee(target, out visiblePoint, out _);
        public bool CanSee(IAiActor target, out Vector3 visiblePoint, out AiAimRegion region)
        {
            visiblePoint = default; region = AiAimRegion.Body;
            if (target == null || !target.Available || !target.Alive || actor == null || !AiWorld.Hostile(actor, target)) return false;
            if (!WorldSpace.SharesSpace(actor.Root, target.Root)) return false;
            if (CanSeePoint(Near(target.AimPoint), target.Root)) { visiblePoint = Near(target.AimPoint); return true; }
            if (CanSeePoint(Near(target.Eye), target.Root)) { visiblePoint = Near(target.Eye); region = AiAimRegion.Head; return true; }
            return false;
        }
        public bool CanSeePoint(Vector3 point, Transform targetRoot = null)
        {
            point = Near(point);
            if (!isActiveAndEnabled || actor == null || !actor.Available || !actor.Alive ||
                !HorizontalFieldOfView.Contains(actor.Position, actor.Root.forward, ViewAngle, EffectiveViewDistance, point, out _, EffectiveRearViewDistance)) return false;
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
                float d = (Near(other.Position) - actor.Position).sqrMagnitude * (other == Target ? .7f : 1);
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
            if (noise.Source != null && !WorldSpace.SharesSpace(actor.Root, noise.Source.Root)) return;
            Vector3 position = Near(noise.Position);
            float radius = noise.Radius;
            if ((position - actor.Position).sqrMagnitude > radius * radius) return;
            if (!AiVisibility.Clear(actor.Eye, position, actor.Root, noise.Source?.Root, OcclusionMask)) radius *= .55f;
            if ((position - actor.Position).sqrMagnitude > radius * radius) return;
            // Hearing does not acquire a target identity or keep following the source transform.
            CluePosition = position; ClueTime = noise.Time;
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
            for (int i = 0; i <= 96; i++)
            {
                float bearing = (i / 96f - .5f) * 360;
                Vector3 direction = Quaternion.AngleAxis(bearing, Vector3.up) * forward;
                float reach = HorizontalFieldOfView.ReachAtAngle(bearing, ViewAngle, EffectiveViewDistance, EffectiveRearViewDistance);
                Vector3 point = eye + direction * (reach > 0 ? query.Trace(eye, direction, reach) : 0);
                if (i > 0) Gizmos.DrawLine(previous, point);
                previous = point;
            }
        }
    }
}
