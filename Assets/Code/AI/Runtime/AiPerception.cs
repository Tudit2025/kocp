using UnityEngine;

namespace Kocp.AI
{
    [DisallowMultipleComponent]
    public sealed class AiPerception : MonoBehaviour
    {
        public float ViewDistance = 22, ViewAngle = 120, ScanInterval = .15f, MemorySeconds = 8;
        public LayerMask OcclusionMask = ~0;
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
            if (actor == null || !actor.Available || target == null || !target.Available || !target.Alive || !AiWorld.Hostile(actor, target)) return false;
            Vector3 delta = target.AimPoint - actor.Eye;
            if (delta.sqrMagnitude > ViewDistance * ViewDistance) return false;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (flat.sqrMagnitude > .01f && Vector3.Dot(actor.Root.forward, flat.normalized) < Mathf.Cos(ViewAngle * .5f * Mathf.Deg2Rad)) return false;
            if (AiVisibility.Clear(actor.Eye, target.AimPoint, actor.Root, target.Root, OcclusionMask)) { visiblePoint = target.AimPoint; return true; }
            if (AiVisibility.Clear(actor.Eye, target.Eye, actor.Root, target.Root, OcclusionMask)) { visiblePoint = target.Eye; return true; }
            return false;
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
    }
}
