using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class UpperBodyModel
    {
        float weaponWeight;
        public void Reset() { weaponWeight = 0; }
        public void Evaluate(CharacterFrame frame, AnimationInput input, SkeletonMetrics metrics, AnimationSettings settings,
            WeaponGripData grips, RecoilModel recoil, InteractionModel interaction, float dt, CharacterPose pose)
        {
            weaponWeight = AnimationMath.Damp(weaponWeight, input.Weapon, settings.WeaponBlendResponse, dt);
            float movement = Mathf.Clamp01(pose.Speed / (1.2f * metrics.Size));
            float swing = Mathf.Sin(pose.GaitPhase * Mathf.PI * 2) * Mathf.Lerp(.10f, .20f, input.Sprint) * movement * metrics.Size;
            LimbTarget left = FreeHand(HandSide.Left, swing, frame, metrics, pose);
            LimbTarget right = FreeHand(HandSide.Right, -swing, frame, metrics, pose);

            Vector3 anchor = frame.Point(BodyPoseModel.UpperPoint(metrics.Chest + settings.WeaponOffset * metrics.Size, metrics, pose));
            Vector3 localAim = frame.LocalVector(input.AimPoint - anchor);
            float yaw = Mathf.Clamp(Mathf.Atan2(localAim.x, localAim.z) * Mathf.Rad2Deg, -settings.MaximumYaw, settings.MaximumYaw);
            float pitch = Mathf.Clamp(-Mathf.Atan2(localAim.y, new Vector2(localAim.x, localAim.z).magnitude) * Mathf.Rad2Deg,
                -settings.MaximumPitch, settings.MaximumPitch);
            Quaternion weaponRotation = frame.Rotation * Quaternion.Euler(Mathf.Lerp(settings.ReadyPitch, pitch, input.Aim) - recoil.Angle,
                yaw * input.Aim, 0);
            anchor -= weaponRotation * Vector3.forward * (recoil.Distance * metrics.Size * frame.Scale);
            pose.WeaponPose = new Pose(anchor, weaponRotation);
            pose.WeaponVisible = weaponWeight > .01f;
            LimbTarget heldLeft = Grip(grips.LeftPosition, grips.LeftRotation, left.Hint, pose.WeaponPose, metrics.Size * frame.Scale);
            LimbTarget heldRight = Grip(grips.RightPosition, grips.RightRotation, right.Hint, pose.WeaponPose, metrics.Size * frame.Scale);
            left = AnimationMath.Blend(left, heldLeft, weaponWeight);
            right = AnimationMath.Blend(right, heldRight, weaponWeight);
            if (interaction.Active)
            {
                bool isLeft = interaction.Hand == HandSide.Left;
                var from = isLeft ? left : right;
                var target = new LimbTarget(interaction.Target.position, interaction.Target.rotation, from.Hint);
                if (isLeft) left = AnimationMath.Blend(from, target, interaction.Weight);
                else right = AnimationMath.Blend(from, target, interaction.Weight);
            }
            pose.LeftHand = left; pose.RightHand = right;
        }
        static LimbTarget FreeHand(HandSide side, float swing, CharacterFrame frame, SkeletonMetrics m, CharacterPose pose)
        {
            bool left = side == HandSide.Left;
            Vector3 shoulder = left ? m.LeftShoulder : m.RightShoulder;
            float sign = Mathf.Sign(shoulder.x), length = left ? m.LeftArmLength : m.RightArmLength;
            Vector3 point = shoulder + new Vector3(sign * .06f * m.Size, -length * .92f, .035f * m.Size + swing);
            Vector3 hint = shoulder + new Vector3(sign * .22f * m.Size, -length * .5f, -.12f * m.Size);
            return new LimbTarget(frame.Point(BodyPoseModel.UpperPoint(point, m, pose)),
                frame.Rotation * Quaternion.Euler(0, 0, -sign * 82),
                frame.Point(BodyPoseModel.UpperPoint(hint, m, pose)));
        }
        static LimbTarget Grip(Vector3 point, Quaternion rotation, Vector3 hint, Pose weapon, float scale) =>
            new LimbTarget(weapon.position + weapon.rotation * (point * scale), weapon.rotation * rotation, hint);
    }
}
