using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class WeaponPoseModel
    {
        float carry, yaw, pitch;
        bool initialized;
        Vector3 inertia;
        public void Evaluate(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, AnimationSettings settings,
            MotionContext motion, GaitPlanner gait, RecoilModel recoil, float dt, CharacterPose pose)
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
            float targetYaw = aimYaw * input.Aim + (d.CarryYaw * carry - Mathf.Clamp(motion.YawRate * d.WeaponInertia, -5, 5)) * (1 - input.Aim * .9f) * detail;
            float targetPitch = Mathf.Lerp(Mathf.Lerp(settings.ReadyPitch, d.CarryPitch, carry * detail), aimPitch, input.Aim);
            if (!initialized) { yaw = targetYaw; pitch = targetPitch; initialized = true; }
            float response = Mathf.Lerp(12, 35, input.Aim);
            yaw = AnimationMath.Damp(yaw, targetYaw, response, dt); pitch = AnimationMath.Damp(pitch, targetPitch, response, dt);
            Quaternion rotation = frame.Rotation * Quaternion.Euler(pitch - recoil.Angle, yaw, d.CarryRoll * carry * detail);
            anchor -= rotation * Vector3.forward * (recoil.Distance * m.Size * frame.Scale);
            pose.WeaponPose = new Pose(anchor, rotation);
        }
        public void Reset() { initialized = false; carry = yaw = pitch = 0; inertia = Vector3.zero; }
    }
}
