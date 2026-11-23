using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public enum InteractionPhase { None, Reach, Hold, Return }

    public sealed class InteractionModel
    {
        InteractionRequest request;
        float elapsed, returnStart = 1;
        public InteractionPhase Phase { get; private set; }
        public float Weight { get; private set; }
        public HandSide Hand => request.Hand;
        public Pose Target => request.Target;
        public bool Active => Phase != InteractionPhase.None;
        public event Action Contact;
        public event Action Completed;

        public bool Begin(InteractionRequest value)
        {
            if (Active) return false;
            if (!AnimationMath.Finite(value.Target.position) || !AnimationMath.Finite(value.Target.rotation) ||
                !float.IsFinite(value.ReachTime) || !float.IsFinite(value.HoldTime) || !float.IsFinite(value.ReturnTime) ||
                value.ReachTime <= 0 || value.ReturnTime <= 0 || value.HoldTime < 0)
                throw new ArgumentException("Invalid interaction request.");
            request = value; elapsed = 0; Weight = 0; returnStart = 1; Phase = InteractionPhase.Reach;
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
            if (!Active || Phase == InteractionPhase.Return) return;
            returnStart = Weight; elapsed = 0; Phase = InteractionPhase.Return;
        }
        public void Tick(float dt)
        {
            // Consume time across phase boundaries so short holds and low frame rates still fire exactly once.
            for (int i = 0; Active && i < 4; i++)
            {
                float duration = Phase == InteractionPhase.Reach ? request.ReachTime :
                    Phase == InteractionPhase.Hold ? request.HoldTime : request.ReturnTime;
                float consumed = Mathf.Min(dt, Mathf.Max(0, duration - elapsed));
                elapsed += consumed; dt -= consumed;
                float t = duration > 0 ? elapsed / duration : 1;
                Weight = Phase == InteractionPhase.Reach ? AnimationMath.Smooth(t) :
                    Phase == InteractionPhase.Hold ? 1 : returnStart * (1 - AnimationMath.Smooth(t));
                if (elapsed < duration) break;
                elapsed = 0;
                if (Phase == InteractionPhase.Reach) { Phase = InteractionPhase.Hold; Contact?.Invoke(); }
                else if (Phase == InteractionPhase.Hold) { Phase = InteractionPhase.Return; returnStart = Weight; }
                else { Phase = InteractionPhase.None; Weight = 0; Completed?.Invoke(); }
                if (dt <= 0 && Phase != InteractionPhase.Hold) break;
            }
        }
        public void Reset() { Phase = InteractionPhase.None; Weight = elapsed = 0; }
    }
}
