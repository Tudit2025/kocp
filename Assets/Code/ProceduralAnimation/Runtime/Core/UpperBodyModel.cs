using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Interaction overrides one hand, grips override free arms. No bone writes.</summary>
    public sealed class UpperBodyModel
    {
        readonly ArmPoseModel arms = new ArmPoseModel();
        readonly WeaponPoseModel weapon = new WeaponPoseModel();
        float weaponWeight, leftCurl, rightCurl;
        public void Reset() { weaponWeight = leftCurl = rightCurl = 0; arms.Reset(); weapon.Reset(); }
        public void Evaluate(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, AnimationSettings settings,
            WeaponGripData grips, MotionContext motion, GaitPlanner gait, RecoilModel recoil, InteractionModel interaction,
            float dt, CharacterPose pose, bool externalWeaponPose = false)
        {
            weaponWeight = AnimationMath.Damp(weaponWeight, input.Weapon, settings.WeaponBlendResponse, dt);
            arms.Evaluate(frame, input, m, settings.Details, motion, gait, recoil, interaction, weaponWeight, dt, pose, out var left, out var right);
            pose.WeaponVisible = weaponWeight > .01f;
            if (!externalWeaponPose)
            {
                weapon.Evaluate(frame, input, m, settings, grips, motion, gait, recoil, dt, pose);
                left = AnimationMath.Blend(left, Grip(grips.LeftPosition, grips.LeftRotation, left.Hint, pose.WeaponPose, m.Size * frame.Scale, grips.LeftCurl), weaponWeight);
                right = AnimationMath.Blend(right, Grip(grips.RightPosition, grips.RightRotation, right.Hint, pose.WeaponPose, m.Size * frame.Scale, grips.RightCurl), weaponWeight);
            }
            pose.LeftHand = left; pose.RightHand = right;
        }
        public void FinalizeHands(InteractionModel interaction, float detailWeight, float dt, CharacterPose pose)
        {
            if (interaction.Active)
            {
                bool isLeft = interaction.Hand == HandSide.Left;
                LimbTarget from = isLeft ? pose.LeftHand : pose.RightHand;
                Pose target = interaction.Target;
                Vector3 arc = interaction.ApproachOffset * Mathf.Sin(interaction.Weight * Mathf.PI) * detailWeight;
                LimbTarget result = AnimationMath.Blend(from, new LimbTarget(target.position, target.rotation, from.Hint, curl: interaction.Curl), interaction.Weight);
                result = new LimbTarget(result.Position + arc, result.Rotation, result.Hint, curl: result.Curl);
                if (isLeft) pose.LeftHand = result; else pose.RightHand = result;
            }
            // Resolve ownership first, then filter the final hand shape exactly once.
            leftCurl = AnimationMath.Damp(leftCurl, pose.LeftHand.Curl, 14, dt);
            rightCurl = AnimationMath.Damp(rightCurl, pose.RightHand.Curl, 14, dt);
            pose.LeftHand = WithCurl(pose.LeftHand, leftCurl);
            pose.RightHand = WithCurl(pose.RightHand, rightCurl);
        }
        static LimbTarget WithCurl(LimbTarget target, float curl) => new LimbTarget(target.Position, target.Rotation, target.Hint, target.Planted, curl);
        static LimbTarget Grip(Vector3 point, Quaternion rotation, Vector3 hint, Pose weapon, float scale, float curl) =>
            new LimbTarget(weapon.position + weapon.rotation * (point * scale), weapon.rotation * rotation, hint, curl: curl);
    }
}
