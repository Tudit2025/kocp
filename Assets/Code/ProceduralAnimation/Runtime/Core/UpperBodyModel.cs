using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Interaction overrides one hand, grips override free arms. No bone writes.</summary>
    public sealed class UpperBodyModel
    {
        readonly ArmPoseModel arms = new ArmPoseModel();
        readonly WeaponPoseModel weapon = new WeaponPoseModel();
        float weaponWeight;
        public void Reset() { weaponWeight = 0; arms.Reset(); weapon.Reset(); }
        public void Evaluate(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, AnimationSettings settings,
            WeaponGripData grips, MotionContext motion, GaitPlanner gait, RecoilModel recoil, InteractionModel interaction,
            float dt, CharacterPose pose)
        {
            weaponWeight = AnimationMath.Damp(weaponWeight, input.Weapon, settings.WeaponBlendResponse, dt);
            arms.Evaluate(frame, input, m, settings.Details, motion, gait, recoil, interaction, weaponWeight, dt, pose, out var left, out var right);
            weapon.Evaluate(frame, input, m, settings, motion, gait, recoil, dt, pose);
            pose.WeaponVisible = weaponWeight > .01f;
            left = AnimationMath.Blend(left, Grip(grips.LeftPosition, grips.LeftRotation, left.Hint, pose.WeaponPose, m.Size * frame.Scale), weaponWeight);
            right = AnimationMath.Blend(right, Grip(grips.RightPosition, grips.RightRotation, right.Hint, pose.WeaponPose, m.Size * frame.Scale), weaponWeight);
            if (interaction.Active)
            {
                bool isLeft = interaction.Hand == HandSide.Left;
                LimbTarget from = isLeft ? left : right;
                Pose target = interaction.Target;
                Vector3 arc = interaction.ApproachOffset * Mathf.Sin(interaction.Weight * Mathf.PI) * motion.DetailWeight;
                LimbTarget result = AnimationMath.Blend(from, new LimbTarget(target.position, target.rotation, from.Hint), interaction.Weight);
                result = new LimbTarget(result.Position + arc, result.Rotation, result.Hint);
                if (isLeft) left = result; else right = result;
            }
            pose.LeftHand = left; pose.RightHand = right;
        }
        static LimbTarget Grip(Vector3 point, Quaternion rotation, Vector3 hint, Pose weapon, float scale) =>
            new LimbTarget(weapon.position + weapon.rotation * (point * scale), weapon.rotation * rotation, hint);
    }
}
