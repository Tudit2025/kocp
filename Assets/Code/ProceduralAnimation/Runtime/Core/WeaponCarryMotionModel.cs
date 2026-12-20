using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>One phase-driven carry signal shared by built-in and equipped weapon solvers.</summary>
    public sealed class WeaponCarryMotionModel
    {
        Vector3 euler;
        public void Reset() => euler = Vector3.zero;
        public void Evaluate(AnimationInput input, SkeletonMetrics metrics, DetailSettings settings,
            MotionContext motion, GaitPlanner gait, float dt, CharacterPose pose)
        {
            // Two foot contacts per stride; no independent weapon oscillation clock.
            float impactPitch = Mathf.Sin(gait.Phase * Mathf.PI * 4) * settings.CarryStepPitch;
            float accelerationPitch = motion.LocalAcceleration.z / metrics.Size * .18f;
            float turnLag = -motion.YawRate * .012f;
            var target = RunCycle.CarrySwing(gait.Phase) * settings.RunArmSwingWeight +
                new Vector3(Mathf.Clamp(impactPitch + accelerationPitch, -5, 5),
                    Mathf.Clamp(gait.Stride * settings.CarryStepYaw + turnLag, -3, 3), 0);
            euler = AnimationMath.Damp(euler, target, settings.CarryMotionResponse, dt);
            float weight = gait.RunWeight * input.Weapon * (1 - input.Aim) * motion.DetailWeight;
            pose.WeaponCarryEuler = euler * weight;
            pose.RunArmSwing = weight * settings.RunArmSwingWeight;
        }
    }
}
