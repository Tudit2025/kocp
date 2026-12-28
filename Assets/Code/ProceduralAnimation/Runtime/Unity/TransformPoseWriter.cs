using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class TransformPoseWriter : ICharacterPoseSink
    {
        readonly HumanoidRigBinding rig;
        readonly ITwoBoneSolver solver;
        readonly HandShapeBinding[] handShapes;
        readonly LimbBinding leftLeg, rightLeg, leftArm, rightArm;
        float maximumLimbErrorSquared;
        WeaponRig weapon;
        public void SetWeapon(WeaponRig value) => weapon = value;
        public float MaximumLimbError { get; private set; }
        public TransformPoseWriter(HumanoidRigBinding rig, ITwoBoneSolver solver, WeaponRig weapon = null)
        {
            this.rig = rig; this.solver = solver; this.weapon = weapon;
            leftLeg = new LimbBinding(rig, BoneId.LeftUpperLeg, BoneId.LeftLowerLeg, BoneId.LeftFoot);
            rightLeg = new LimbBinding(rig, BoneId.RightUpperLeg, BoneId.RightLowerLeg, BoneId.RightFoot);
            leftArm = new LimbBinding(rig, BoneId.LeftUpperArm, BoneId.LeftLowerArm, BoneId.LeftHand);
            rightArm = new LimbBinding(rig, BoneId.RightUpperArm, BoneId.RightLowerArm, BoneId.RightHand);
            var skins = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            handShapes = new HandShapeBinding[skins.Length];
            for (int i = 0; i < skins.Length; i++) handShapes[i] = new HandShapeBinding(skins[i]);
        }

        public void RestorePose()
        {
            RestoreBones();
            foreach (var shape in handShapes) shape.Apply(0, 0);
        }
        void RestoreBones()
        {
            foreach (BoundBone bone in rig.Bones)
                if (bone != null && bone.Transform) bone.Transform.SetLocalPositionAndRotation(bone.LocalPosition, bone.LocalRotation);
        }
        public void ApplyPose(CharacterFrame frame, CharacterPose pose)
        {
            RestoreBones(); maximumLimbErrorSquared = 0;
            BoundBone hips = rig[BoneId.Hips];
            hips.Transform.position += frame.Rotation * (pose.HipsOffset * frame.Scale);
            Rotate(BoneId.Hips, pose.HipsRotation); Rotate(BoneId.Spine, pose.SpineRotation);
            Rotate(BoneId.Chest, pose.ChestRotation); Rotate(BoneId.Neck, pose.NeckRotation); Rotate(BoneId.Head, pose.HeadRotation);
            Rotate(BoneId.LeftShoulder, pose.LeftShoulderRotation); Rotate(BoneId.RightShoulder, pose.RightShoulderRotation);
            Solve(leftLeg, pose.LeftFoot);
            Solve(rightLeg, pose.RightFoot);
            Rotate(BoneId.LeftToes, pose.LeftToesRotation); Rotate(BoneId.RightToes, pose.RightToesRotation);
            Solve(leftArm, pose.LeftHand);
            Solve(rightArm, pose.RightHand);
            MaximumLimbError = Mathf.Sqrt(maximumLimbErrorSquared);
            foreach (var shape in handShapes) shape.Apply(pose.LeftHand.Curl, pose.RightHand.Curl);
            if (weapon) weapon.Apply(pose.WeaponPose, pose.WeaponVisible);
        }
        void Rotate(BoneId id, Quaternion delta)
        {
            if (!rig.HasBone(id)) return;
            BoundBone bone = rig[id];
            bone.Transform.localRotation = Quaternion.Inverse(bone.ParentModelRotation) * delta * bone.ParentModelRotation * bone.LocalRotation;
        }
        void Solve(LimbBinding limb, LimbTarget target)
        {
            Transform root = limb.Root, mid = limb.Mid, tip = limb.Tip.Transform;
            root.GetPositionAndRotation(out Vector3 origin, out Quaternion rotation);
            Vector3 joint = mid.position, end = tip.position;
            TwoBoneSolution result = solver.Solve(origin, Vector3.Distance(origin, joint),
                Vector3.Distance(joint, end), target.Position, target.Hint, end - origin);
            root.rotation = Quaternion.FromToRotation(joint - origin, result.Joint - origin) * rotation;
            // Read again after rotating the parent: these are now the actual transformed positions.
            mid.GetPositionAndRotation(out joint, out rotation);
            mid.rotation = Quaternion.FromToRotation(tip.position - joint, result.Tip - joint) * rotation;
            if (limb.IsHand) OrientHand(limb, target.Rotation);
            else tip.rotation = target.Rotation * limb.Tip.ModelRotation;
            maximumLimbErrorSquared = Mathf.Max(maximumLimbErrorSquared, (tip.position - target.Position).sqrMagnitude);
        }
        static void OrientHand(LimbBinding limb, Quaternion grip)
        {
            Transform wrist = limb.Tip.Transform, forearm = limb.Mid;
            forearm.GetPositionAndRotation(out Vector3 origin, out Quaternion rotation);
            Quaternion natural = rotation * limb.Tip.LocalRotation * limb.InverseCalibration;
            Vector3 axis = (wrist.position - origin).normalized;
            Vector3 forward = Vector3.RotateTowards(axis, grip * Vector3.forward, 65 * Mathf.Deg2Rad, 0);
            Vector3 normal = Vector3.ProjectOnPlane(grip * Vector3.up, forward);
            if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(natural * Vector3.up, forward);
            Quaternion constrained = Quaternion.LookRotation(forward, normal);
            Vector3 from = Vector3.ProjectOnPlane(natural * Vector3.up, axis), to = Vector3.ProjectOnPlane(constrained * Vector3.up, axis);
            // Share pronation/supination with the forearm; rotating around this axis preserves the IK endpoint.
            if (from.sqrMagnitude > .001f && to.sqrMagnitude > .001f)
                forearm.rotation = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -150, 150) * .7f, axis) * rotation;
            wrist.rotation = constrained * limb.Calibration;
        }
        // Bind-pose data lives as long as this writer, just like the controller's SkeletonMetrics.
        // Recreate both after rebinding/recapturing a rig. World lengths remain measured per pose.
        readonly struct LimbBinding
        {
            public readonly Transform Root, Mid;
            public readonly BoundBone Tip;
            public readonly bool IsHand;
            public readonly Quaternion Calibration, InverseCalibration;
            public LimbBinding(HumanoidRigBinding rig, BoneId root, BoneId mid, BoneId tip)
            {
                Root = rig[root].Transform; Mid = rig[mid].Transform; Tip = rig[tip];
                IsHand = tip == BoneId.LeftHand || tip == BoneId.RightHand;
                Calibration = IsHand ? rig.HandCalibration(tip == BoneId.LeftHand ? HandSide.Left : HandSide.Right) : Quaternion.identity;
                InverseCalibration = Quaternion.Inverse(Calibration);
            }
        }
        // Shape weights belong to each renderer; shared mesh assets are never modified at runtime.
        sealed class HandShapeBinding
        {
            readonly SkinnedMeshRenderer renderer;
            Mesh mesh;
            int left = -1, right = -1;
            public HandShapeBinding(SkinnedMeshRenderer renderer) { this.renderer = renderer; }
            public void Apply(float l, float r)
            {
                if (!renderer) return;
                if (mesh != renderer.sharedMesh)
                {
                    mesh = renderer.sharedMesh;
                    left = mesh ? mesh.GetBlendShapeIndex(HandShapeChannels.LeftCurl) : -1;
                    right = mesh ? mesh.GetBlendShapeIndex(HandShapeChannels.RightCurl) : -1;
                }
                if (left >= 0) renderer.SetBlendShapeWeight(left, Mathf.Clamp01(l) * 100);
                if (right >= 0) renderer.SetBlendShapeWeight(right, Mathf.Clamp01(r) * 100);
            }
        }
    }
}
