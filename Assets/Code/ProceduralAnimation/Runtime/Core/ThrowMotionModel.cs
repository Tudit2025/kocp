using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public enum ThrowPhase { None, Windup, Swing, FollowThrough, Recover }

    [Serializable]
    public sealed class ThrowAnimationSettings
    {
        public float WindupSeconds = .24f, SwingSeconds = .18f, FollowThroughSeconds = .16f, RecoverSeconds = .30f;
        public float WindupYaw = 24, FollowThroughYaw = 26;
        public Vector3 PalmOffset = new Vector3(0, -.015f, .07f);
        public ThrowAnimationSettings CopyValidated()
        {
            var copy = (ThrowAnimationSettings)MemberwiseClone();
            foreach (float value in new[] { WindupSeconds, SwingSeconds, FollowThroughSeconds, RecoverSeconds })
                if (!float.IsFinite(value) || value < .02f) throw new ArgumentException("Throw phases must be finite and at least 0.02 seconds.");
            if (!float.IsFinite(WindupYaw) || WindupYaw < 0 || WindupYaw > 45 || !float.IsFinite(FollowThroughYaw) ||
                FollowThroughYaw < 0 || FollowThroughYaw > 45 || !AnimationMath.Finite(PalmOffset) || PalmOffset.magnitude > .25f)
                throw new ArgumentException("Invalid throw pose settings.");
            return copy;
        }
    }

    public readonly struct ThrowRequest
    {
        public readonly Vector3 Direction;
        public readonly HandSide Hand;
        public ThrowRequest(Vector3 direction, HandSide hand = HandSide.Right)
        {
            if (!AnimationMath.Finite(direction) || direction.sqrMagnitude < .0001f || (hand != HandSide.Left && hand != HandSide.Right))
                throw new ArgumentException("Throw requires a finite direction and a valid hand.");
            Direction = direction.normalized; Hand = hand;
        }
    }

    /// <summary>Only throw clock and skeletal trajectory in the project. No projectiles, Transforms or input.</summary>
    public sealed class ThrowMotionModel
    {
        readonly ThrowAnimationSettings settings;
        ThrowRequest request;
        float elapsed, carriedTime, returnWeight;
        bool released, releasePending, finishedPending, cancelled;
        Sample recoveryStart;
        public ThrowPhase Phase { get; private set; }
        public bool Active => Phase != ThrowPhase.None;
        public float Weight { get; private set; }
        public ThrowRequest Request => request;
        struct Sample
        {
            public Vector3 Hand, Elbow;
            public float Yaw, Pitch, Curl, Swing;
        }
        public ThrowMotionModel(ThrowAnimationSettings settings) { this.settings = settings.CopyValidated(); }
        public bool Begin(ThrowRequest value)
        {
            if (Active || finishedPending) return false;
            // default(ThrowRequest) must not silently produce a throw.
            request = new ThrowRequest(value.Direction, value.Hand);
            elapsed = carriedTime = Weight = 0; released = releasePending = cancelled = false; Phase = ThrowPhase.Windup;
            return true;
        }
        float Duration => Phase == ThrowPhase.Windup ? settings.WindupSeconds : Phase == ThrowPhase.Swing ? settings.SwingSeconds :
            Phase == ThrowPhase.FollowThrough ? settings.FollowThroughSeconds : settings.RecoverSeconds;
        public void Tick(float dt)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentException("Throw time must be finite and nonnegative.");
            if (!Active || releasePending) return;
            dt += carriedTime; carriedTime = 0;
            for (int i = 0; Active && i < 4; i++)
            {
                float duration = Duration, consumed = Mathf.Min(dt, Mathf.Max(0, duration - elapsed));
                elapsed += consumed; dt -= consumed;
                float t = Mathf.Clamp01(elapsed / duration);
                Weight = Phase == ThrowPhase.Windup ? AnimationMath.Smooth(t) : Phase == ThrowPhase.Recover ? returnWeight * (1 - AnimationMath.Smooth(t)) : 1;
                if (elapsed < duration) break;
                if (Phase == ThrowPhase.Swing)
                {
                    // Stop exactly on the release pose. The owner must write IK before consuming the cue.
                    Phase = ThrowPhase.FollowThrough; elapsed = 0; releasePending = true; carriedTime = dt; break;
                }
                if (Phase == ThrowPhase.Windup) Phase = ThrowPhase.Swing;
                else if (Phase == ThrowPhase.FollowThrough) { recoveryStart = CurrentSample(); returnWeight = 1; Phase = ThrowPhase.Recover; }
                else { Phase = ThrowPhase.None; Weight = 0; finishedPending = true; }
                elapsed = 0;
                if (dt <= 0) break;
            }
        }
        public bool ConsumeRelease(out ThrowRequest value)
        {
            value = request;
            if (!releasePending || released || cancelled) return false;
            releasePending = false; released = true; return true;
        }
        public bool ConsumeFinished(out bool wasCancelled)
        { wasCancelled = cancelled; if (!finishedPending) return false; finishedPending = false; return true; }
        public void Cancel(bool immediate = false)
        {
            if (!Active) return;
            cancelled = true; releasePending = false; carriedTime = 0;
            if (immediate) { Phase = ThrowPhase.None; Weight = 0; finishedPending = true; return; }
            if (Phase == ThrowPhase.Recover) return;
            recoveryStart = CurrentSample(); returnWeight = Weight; elapsed = 0; Phase = ThrowPhase.Recover;
        }
        public void Reset()
        { Phase = ThrowPhase.None; Weight = elapsed = carriedTime = 0; released = releasePending = finishedPending = cancelled = false; }
        Sample CurrentSample()
        {
            var windup = new Sample { Hand = new Vector3(.25f,.55f,-.50f), Elbow = new Vector3(.82f,.16f,-.25f), Yaw = settings.WindupYaw, Pitch = -10, Curl = 1 };
            var release = new Sample { Hand = new Vector3(.10f,.20f,.92f), Elbow = new Vector3(.44f,.10f,.48f), Yaw = -settings.FollowThroughYaw * .7f, Pitch = 9, Curl = 0, Swing = 1 };
            var follow = new Sample { Hand = new Vector3(-.35f,-.33f,.65f), Elbow = new Vector3(.20f,-.20f,.45f), Yaw = -settings.FollowThroughYaw, Pitch = 14, Curl = .12f, Swing = 1.25f };
            if (Phase == ThrowPhase.Recover) return recoveryStart;
            if (Phase == ThrowPhase.Windup) return windup;
            float t = Mathf.Clamp01(elapsed / Duration);
            if (Phase == ThrowPhase.Swing)
            {
                float q = AnimationMath.Smooth(t);
                var sample = Blend(windup,release,q);
                // Overhead arc, followed by elbow extension. All coordinates are fractions of measured arm length.
                sample.Hand += Vector3.up * (Mathf.Sin(q * Mathf.PI) * .23f);
                sample.Curl = 1 - AnimationMath.Smooth(Mathf.InverseLerp(.35f,.85f,t));
                return sample;
            }
            return Blend(release,follow,AnimationMath.Smooth(t));
        }
        static Sample Blend(Sample a, Sample b, float t) => new Sample { Hand = Vector3.Lerp(a.Hand,b.Hand,t), Elbow = Vector3.Lerp(a.Elbow,b.Elbow,t),
            Yaw = Mathf.Lerp(a.Yaw,b.Yaw,t), Pitch = Mathf.Lerp(a.Pitch,b.Pitch,t), Curl = Mathf.Lerp(a.Curl,b.Curl,t), Swing = Mathf.Lerp(a.Swing,b.Swing,t) };
        float Side(SkeletonMetrics m) => Mathf.Sign(request.Hand == HandSide.Left ? m.LeftShoulder.x : m.RightShoulder.x);
        public void ApplyAttention(CharacterFrame frame, ref AnimationInput input)
        {
            if (!Active) return;
            input.LookPoint = frame.Position + frame.Up + request.Direction * 10;
            input.LookWeight = Mathf.Max(input.LookWeight, Weight);
        }
        public void ApplyBody(SkeletonMetrics m, CharacterPose pose)
        {
            if (!Active) return;
            var sample = CurrentSample(); float yaw = sample.Yaw * Side(m) * Weight, pitch = sample.Pitch * Weight;
            pose.SpineRotation *= Quaternion.Euler(pitch * .4f, yaw * .35f, 0);
            pose.ChestRotation *= Quaternion.Euler(pitch * .6f, yaw * .65f, 0);
        }
        public void ApplyHands(CharacterFrame frame, SkeletonMetrics m, CharacterPose pose)
        {
            if (!Active) return;
            bool left = request.Hand == HandSide.Left;
            float side = Side(m), length = (left ? m.LeftArmLength : m.RightArmLength) * frame.Scale;
            Vector3 forward = Vector3.ProjectOnPlane(request.Direction, frame.Up).normalized;
            if (forward.sqrMagnitude < .001f) forward = frame.Forward;
            Vector3 lateral = Vector3.Cross(frame.Up, forward) * side;
            Vector3 origin = frame.Point(PoseComposer.ArmOrigin(request.Hand,m,pose));
            var sample = CurrentSample();
            Vector3 Offset(Vector3 p) => (lateral*p.x + frame.Up*p.y + forward*p.z) * length;
            Quaternion windupRotation = Quaternion.LookRotation(frame.Up, forward);
            Quaternion releaseRotation = Quaternion.LookRotation(forward, -frame.Up);
            Quaternion rotation = Quaternion.Slerp(windupRotation, releaseRotation, Mathf.Clamp01(sample.Swing));
            Vector3 point = origin + Vector3.ClampMagnitude(Offset(sample.Hand), length*.96f);
            LimbTarget target = new LimbTarget(point,rotation,origin+Offset(sample.Elbow),curl:sample.Curl);
            if (pose.WeaponVisible)
            {
                Pose old = pose.WeaponPose;
                Quaternion carry = frame.Rotation * Quaternion.Euler(18*Weight,0,side*8*Weight) * Quaternion.Inverse(frame.Rotation);
                pose.WeaponPose = new Pose(old.position + frame.Rotation * new Vector3(-side*.035f,-.10f,-.04f) * (m.Size*frame.Scale*Weight), carry*old.rotation);
                LimbTarget Carry(LimbTarget hand) => new LimbTarget(pose.WeaponPose.position + carry*(hand.Position-old.position),carry*hand.Rotation,hand.Hint,curl:hand.Curl);
                pose.LeftHand = Carry(pose.LeftHand); pose.RightHand = Carry(pose.RightHand);
                // Carry rotation happens after the two-handed hold was constrained. Keep the
                // retained grip reachable for this body's proportions by moving the whole weapon.
                HandSide retained = left ? HandSide.Right : HandSide.Left;
                Vector3 shoulder = frame.Point(PoseComposer.ArmOrigin(retained,m,pose));
                Vector3 grip = left ? pose.RightHand.Position : pose.LeftHand.Position;
                float retainedReach = (left ? m.RightArmLength : m.LeftArmLength)*frame.Scale*.96f;
                Vector3 reach = grip-shoulder;
                Vector3 correction = Vector3.ClampMagnitude(reach,retainedReach)-reach;
                pose.WeaponPose.position += correction;
                LimbTarget Shift(LimbTarget hand) => new LimbTarget(hand.Position+correction,hand.Rotation,hand.Hint,curl:hand.Curl);
                pose.LeftHand = Shift(pose.LeftHand); pose.RightHand = Shift(pose.RightHand);
            }
            else
            {
                HandSide other = left ? HandSide.Right : HandSide.Left;
                Vector3 support = frame.Point(PoseComposer.ArmOrigin(other,m,pose));
                float arm = (left ? m.RightArmLength : m.LeftArmLength)*frame.Scale;
                LimbTarget counter = new LimbTarget(support + (-lateral*.35f + forward*.45f - frame.Up*.4f)*arm,
                    Quaternion.LookRotation(forward,frame.Up),support-lateral*arm,curl:.2f);
                if (left) pose.RightHand = AnimationMath.Blend(pose.RightHand,counter,Weight); else pose.LeftHand = AnimationMath.Blend(pose.LeftHand,counter,Weight);
            }
            if (left) pose.LeftHand = AnimationMath.Blend(pose.LeftHand,target,Weight); else pose.RightHand = AnimationMath.Blend(pose.RightHand,target,Weight);
        }
    }
}
