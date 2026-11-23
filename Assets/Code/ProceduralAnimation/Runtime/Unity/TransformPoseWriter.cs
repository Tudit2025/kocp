using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class TransformPoseWriter : ICharacterPoseSink
    {
        readonly HumanoidRigBinding rig;
        readonly ITwoBoneSolver solver;
        readonly WeaponRig weapon;
        public float MaximumLimbError { get; private set; }
        public TransformPoseWriter(HumanoidRigBinding rig, ITwoBoneSolver solver, WeaponRig weapon = null)
        { this.rig = rig; this.solver = solver; this.weapon = weapon; }

        public void RestorePose()
        {
            foreach (BoundBone bone in rig.Bones)
                bone.Transform.SetLocalPositionAndRotation(bone.LocalPosition, bone.LocalRotation);
        }
        public void ApplyPose(CharacterFrame frame, CharacterPose pose)
        {
            RestorePose(); MaximumLimbError = 0;
            BoundBone hips = rig[BoneId.Hips];
            hips.Transform.position += frame.Rotation * (pose.HipsOffset * frame.Scale);
            Rotate(BoneId.Hips, pose.HipsRotation); Rotate(BoneId.Spine, pose.SpineRotation);
            Rotate(BoneId.Chest, pose.ChestRotation); Rotate(BoneId.Head, pose.HeadRotation);
            Solve(BoneId.LeftUpperLeg, BoneId.LeftLowerLeg, BoneId.LeftFoot, pose.LeftFoot);
            Solve(BoneId.RightUpperLeg, BoneId.RightLowerLeg, BoneId.RightFoot, pose.RightFoot);
            Solve(BoneId.LeftUpperArm, BoneId.LeftLowerArm, BoneId.LeftHand, pose.LeftHand);
            Solve(BoneId.RightUpperArm, BoneId.RightLowerArm, BoneId.RightHand, pose.RightHand);
            if (weapon) weapon.Apply(pose.WeaponPose, pose.WeaponVisible);
        }
        void Rotate(BoneId id, Quaternion delta)
        {
            BoundBone bone = rig[id];
            bone.Transform.localRotation = Quaternion.Inverse(bone.ParentModelRotation) * delta * bone.ParentModelRotation * bone.LocalRotation;
        }
        void Solve(BoneId rootId, BoneId midId, BoneId tipId, LimbTarget target)
        {
            Transform root = rig[rootId].Transform, mid = rig[midId].Transform, tip = rig[tipId].Transform;
            TwoBoneSolution result = solver.Solve(root.position, Vector3.Distance(root.position, mid.position),
                Vector3.Distance(mid.position, tip.position), target.Position, target.Hint, tip.position - root.position);
            root.rotation = Quaternion.FromToRotation(mid.position - root.position, result.Joint - root.position) * root.rotation;
            mid.rotation = Quaternion.FromToRotation(tip.position - mid.position, result.Tip - mid.position) * mid.rotation;
            tip.rotation = target.Rotation * rig[tipId].ModelRotation;
            MaximumLimbError = Mathf.Max(MaximumLimbError, Vector3.Distance(tip.position, target.Position));
        }
    }
}
