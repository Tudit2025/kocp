using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public enum InteractionPhase { None, Reach, Hold, Return, Prepare }

    public sealed class InteractionModel
    {
        InteractionRequest request;
        float elapsed, returnStart = 1;
        float bodyReturnStart;
        float totalElapsed;
        public float Progress => Active ? Mathf.Clamp01(totalElapsed / (request.PrepareTime + request.ReachTime + request.HoldTime + request.ReturnTime)) : 0;
        public bool Cancelled { get; private set; }
        Pose returnTarget;
        public InteractionPhase Phase { get; private set; }
        public float Weight { get; private set; }
        public HandSide Hand => request.Hand;
        public float Curl => request.Curl;
        public Pose Target
        {
            get
            {
                if (Phase == InteractionPhase.Return) return returnTarget;
                Pose target = request.Target;
                if (Phase == InteractionPhase.Hold && request.HoldTime > 0)
                    target.position += target.rotation * request.ContactOffset * AnimationMath.Smooth(elapsed / request.HoldTime);
                return target;
            }
        }
        public Vector3 ApproachOffset => request.Target.rotation * request.ApproachOffset;
        public float BodyWeight { get; private set; }
        public float AttentionWeight => Active ? Mathf.Clamp01(BodyWeight * 3) : 0;
        public bool Active => Phase != InteractionPhase.None;
        public event Action Contact;
        public event Action Completed;

        public bool Begin(InteractionRequest value)
        {
            if (Active) return false;
            if (!AnimationMath.Finite(value.Target.position) || !AnimationMath.Finite(value.Target.rotation) ||
                !float.IsFinite(value.ReachTime) || !float.IsFinite(value.HoldTime) || !float.IsFinite(value.ReturnTime) || !float.IsFinite(value.PrepareTime) ||
                !AnimationMath.Finite(value.ApproachOffset) || !AnimationMath.Finite(value.ContactOffset) || !float.IsFinite(value.Curl) || value.Curl < 0 || value.Curl > 1 ||
                value.ReachTime <= 0 || value.ReturnTime <= 0 || value.HoldTime < 0 || value.PrepareTime < 0)
                throw new ArgumentException("Invalid interaction request.");
            request = value; elapsed = totalElapsed = 0; Weight = BodyWeight = 0; returnStart = 1; Cancelled = false;
            Phase = value.PrepareTime > 0 ? InteractionPhase.Prepare : InteractionPhase.Reach;
            return true;
        }
        public void SetTarget(Pose target)
        {
            if (!AnimationMath.Finite(target.position) || !AnimationMath.Finite(target.rotation))
                throw new ArgumentException("Invalid interaction target.");
            request.Target = target;
        }
        public void Cancel()
        {
            if (!Active) return;
            Cancelled = true;
            if (Phase == InteractionPhase.Return) return;
            returnStart = Weight; bodyReturnStart = BodyWeight; returnTarget = Target; elapsed = 0; Phase = InteractionPhase.Return;
        }
        public void Tick(float dt)
        {
            // Consume time across phase boundaries so short holds and low frame rates still fire exactly once.
            for (int i = 0; Active && i < 6; i++)
            {
                float duration = Phase == InteractionPhase.Prepare ? request.PrepareTime : Phase == InteractionPhase.Reach ? request.ReachTime :
                    Phase == InteractionPhase.Hold ? request.HoldTime : request.ReturnTime;
                float consumed = Mathf.Min(dt, Mathf.Max(0, duration - elapsed));
                elapsed += consumed; totalElapsed += consumed; dt -= consumed;
                float t = duration > 0 ? elapsed / duration : 1;
                Weight = Phase == InteractionPhase.Prepare ? 0 : Phase == InteractionPhase.Reach ? AnimationMath.Smooth(t) :
                    Phase == InteractionPhase.Hold ? 1 : returnStart * (1 - AnimationMath.Smooth(t));
                BodyWeight = Phase == InteractionPhase.Prepare ? AnimationMath.Smooth(t) * .35f :
                    Phase == InteractionPhase.Reach ? Mathf.Lerp(.35f, 1, Weight) :
                    Phase == InteractionPhase.Hold ? 1 : bodyReturnStart * (1 - AnimationMath.Smooth(t));
                if (elapsed < duration) break;
                Pose finalTarget = Target;
                elapsed = 0;
                if (Phase == InteractionPhase.Prepare) Phase = InteractionPhase.Reach;
                else if (Phase == InteractionPhase.Reach) { Phase = InteractionPhase.Hold; Contact?.Invoke(); }
                else if (Phase == InteractionPhase.Hold) { returnTarget = finalTarget; Phase = InteractionPhase.Return; returnStart = Weight; bodyReturnStart = BodyWeight; }
                else { Phase = InteractionPhase.None; Weight = BodyWeight = 0; Completed?.Invoke(); }
                if (dt <= 0 && Phase != InteractionPhase.Hold) break;
            }
        }
        public void Reset() { Phase = InteractionPhase.None; Weight = BodyWeight = elapsed = 0; }
    }
}
