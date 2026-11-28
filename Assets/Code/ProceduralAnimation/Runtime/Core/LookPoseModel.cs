using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class LookPoseModel
    {
        float yaw, pitch;
        public float TorsoYaw { get; private set; }
        public float TorsoPitch { get; private set; }
        public float TurnRequest { get; private set; }
        public void Tick(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, MotionContext motion,
            SecondaryMotionModel secondary, InteractionModel interaction, AnimationSettings settings, CharacterPose previousPose, float dt)
        {
            Vector3 direction = motion.LocalVelocity.sqrMagnitude > .05f ? motion.LocalVelocity.normalized : Vector3.forward;
            // Locomotion attention is restrained during backward movement and strafing.
            float targetYaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -25, 25) * motion.Movement + secondary.IdleYaw;
            float targetPitch = secondary.IdlePitch;
            Vector3 origin = frame.Point(PoseComposer.UpperPoint(m.Head, m, previousPose));
            void Attend(Vector3 point, float weight)
            {
                Vector3 local = frame.LocalVector(point - origin);
                if (local.sqrMagnitude < .0001f) return;
                float y = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float p = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
                targetYaw = Mathf.LerpAngle(targetYaw, y, weight); targetPitch = Mathf.Lerp(targetPitch, p, weight);
            }
            Attend(input.LookPoint, input.LookWeight);
            float ready = Mathf.Max(input.Aim, input.Weapon * (1 - input.Sprint * motion.Movement));
            Attend(input.AimPoint, ready * (1 - input.LookWeight));
            if (interaction.Active) Attend(interaction.Target.position, interaction.AttentionWeight);
            targetYaw = Mathf.DeltaAngle(0, targetYaw);
            TurnRequest = Mathf.Abs(targetYaw) > 65 ? targetYaw - Mathf.Sign(targetYaw) * 45 : 0;
            float torsoWeight = Mathf.Max(Mathf.Max(ready, input.LookWeight * .35f), interaction.BodyWeight * .5f);
            TorsoYaw = AnimationMath.Damp(TorsoYaw, Mathf.Clamp(targetYaw, -settings.MaximumYaw, settings.MaximumYaw) * torsoWeight,
                Mathf.Lerp(settings.Details.TorsoResponse, settings.AimResponse, input.Aim), dt);
            TorsoPitch = AnimationMath.Damp(TorsoPitch, Mathf.Clamp(targetPitch, -settings.MaximumPitch, settings.MaximumPitch) * ready * .65f,
                settings.Details.TorsoResponse, dt);
            yaw = AnimationMath.Damp(yaw, Mathf.Clamp(targetYaw, -110, 110), settings.Details.HeadResponse, dt);
            pitch = AnimationMath.Damp(pitch, Mathf.Clamp(targetPitch, -45, 45), settings.Details.HeadResponse, dt);
        }
        public void Apply(SkeletonMetrics m, MotionContext motion, DetailSettings settings, CharacterPose pose)
        {
            Quaternion chest = PoseComposer.ChestRotation(pose);
            Vector3 localForward = Quaternion.Inverse(chest) * (Quaternion.Euler(pitch, yaw, 0) * Vector3.forward);
            float residualYaw = Mathf.Clamp(Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg, -settings.MaximumHeadYaw, settings.MaximumHeadYaw);
            float residualPitch = Mathf.Clamp(-Mathf.Atan2(localForward.y, new Vector2(localForward.x, localForward.z).magnitude) * Mathf.Rad2Deg,
                -settings.MaximumHeadPitch, settings.MaximumHeadPitch);
            // Counter chest roll as well as pitch; distribute one residual rotation, not two full look rotations.
            Quaternion relative = Quaternion.Inverse(chest) * Quaternion.Euler(pitch, yaw, 0);
            float roll = Mathf.Clamp(Mathf.DeltaAngle(0, relative.eulerAngles.z), -20, 20);
            Quaternion target = Quaternion.Euler(residualPitch, residualYaw, roll);
            target = Quaternion.Slerp(Quaternion.identity, target, motion.DetailWeight);
            pose.NeckRotation = m.HasNeck ? Quaternion.Slerp(Quaternion.identity, target, settings.NeckShare) : Quaternion.identity;
            pose.HeadRotation = Quaternion.Inverse(pose.NeckRotation) * target;
            pose.SuggestedTurnDegrees = TurnRequest;
        }
        public void Reset() { yaw = pitch = TorsoYaw = TorsoPitch = TurnRequest = 0; }
    }
}
