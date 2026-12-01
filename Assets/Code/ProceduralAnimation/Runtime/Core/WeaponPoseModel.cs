using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class WeaponPoseModel
    {
        float carry, yaw, pitch;
        bool initialized;
        Vector3 inertia;
        public void Evaluate(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, AnimationSettings settings,
            WeaponGripData grips, MotionContext motion, GaitPlanner gait, RecoilModel recoil, float dt, CharacterPose pose)
        {
            DetailSettings d = settings.Details;
            carry = AnimationMath.Damp(carry, input.Sprint * motion.Movement * (1 - input.Aim) * (1 - input.Crouch), 9, dt);
            float detail = motion.DetailWeight;
            Vector3 offset = settings.WeaponOffset + (d.AimOffset * input.Aim + d.CarryOffset * carry) * detail;
            Vector3 lag = -Vector3.ClampMagnitude(motion.LocalAcceleration / m.Size, 8) * .0025f;
            inertia = AnimationMath.Damp(inertia, lag, 9, dt);
            offset += (inertia + new Vector3(gait.Stride * .008f, -gait.LandingImpact * .007f, 0)) * (1 - input.Aim * .9f) * detail;
            Vector3 anchor = frame.Point(PoseComposer.UpperPoint(m.Chest + offset * m.Size, m, pose));
            Vector3 localAim = frame.LocalVector(input.AimPoint - anchor);
            float aimYaw = Mathf.Clamp(Mathf.Atan2(localAim.x, localAim.z) * Mathf.Rad2Deg, -settings.MaximumYaw, settings.MaximumYaw);
            float aimPitch = Mathf.Clamp(-Mathf.Atan2(localAim.y, new Vector2(localAim.x, localAim.z).magnitude) * Mathf.Rad2Deg,
                -settings.MaximumPitch, settings.MaximumPitch);
            float targetYaw = Mathf.Lerp(aimYaw, d.CarryYaw, carry);
            float targetPitch = Mathf.Lerp(Mathf.Lerp(settings.ReadyPitch, aimPitch, input.Aim), d.CarryPitch, carry);
            if (!initialized) { yaw = targetYaw; pitch = targetPitch; initialized = true; }
            float response = Mathf.Lerp(12, 35, input.Aim);
            yaw = AnimationMath.Damp(yaw, targetYaw, response, dt); pitch = AnimationMath.Damp(pitch, targetPitch, response, dt);
            Quaternion rotation = frame.Rotation * Quaternion.Euler(pitch, yaw, d.CarryRoll * carry * detail);
            if (grips.HasStock)
                anchor = Vector3.Lerp(ShoulderContact(frame, m, pose) - rotation * (grips.StockPosition * m.Size * frame.Scale), anchor, carry);
            pose.WeaponPose = new Pose(anchor + rotation * (recoil.Position * m.Size * frame.Scale), rotation * Quaternion.Euler(recoil.Euler));
        }
        public static Vector3 ShoulderContact(CharacterFrame frame, SkeletonMetrics m, CharacterPose pose)
        {
            Vector3 shoulder = m.RightShoulder + new Vector3(-Mathf.Sign(m.RightShoulder.x) * .035f, -.045f, -.02f) * m.Size;
            return frame.Point(PoseComposer.ArmPoint(HandSide.Right, shoulder, m, pose));
        }
        public static Quaternion ReadyRotation(CharacterFrame frame, float downwardPitch, Vector3 aimDirection)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(aimDirection, frame.Up);
            Quaternion facing = horizontal.sqrMagnitude > .0001f ? Quaternion.LookRotation(horizontal, frame.Up) : frame.Rotation;
            return facing * Quaternion.Euler(downwardPitch, 0, 0);
        }
        public void Reset() { initialized = false; carry = yaw = pitch = 0; inertia = Vector3.zero; }
    }
}
