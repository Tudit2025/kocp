using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class TransformPoseWriter : ICharacterPoseSink
    {
        readonly HumanoidRigBinding rig;
        readonly ITwoBoneSolver solver;
        readonly HandShapeBinding[] handShapes;
        WeaponRig weapon;
        public void SetWeapon(WeaponRig value) => weapon = value;
        public float MaximumLimbError { get; private set; }
        public TransformPoseWriter(HumanoidRigBinding rig, ITwoBoneSolver solver, WeaponRig weapon = null)
        {
            this.rig = rig; this.solver = solver; this.weapon = weapon;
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
            RestoreBones(); MaximumLimbError = 0;
            BoundBone hips = rig[BoneId.Hips];
            hips.Transform.position += frame.Rotation * (pose.HipsOffset * frame.Scale);
            Rotate(BoneId.Hips, pose.HipsRotation); Rotate(BoneId.Spine, pose.SpineRotation);
            Rotate(BoneId.Chest, pose.ChestRotation); Rotate(BoneId.Neck, pose.NeckRotation); Rotate(BoneId.Head, pose.HeadRotation);
            Rotate(BoneId.LeftShoulder, pose.LeftShoulderRotation); Rotate(BoneId.RightShoulder, pose.RightShoulderRotation);
            Solve(BoneId.LeftUpperLeg, BoneId.LeftLowerLeg, BoneId.LeftFoot, pose.LeftFoot);
            Solve(BoneId.RightUpperLeg, BoneId.RightLowerLeg, BoneId.RightFoot, pose.RightFoot);
            Rotate(BoneId.LeftToes, pose.LeftToesRotation); Rotate(BoneId.RightToes, pose.RightToesRotation);
            Solve(BoneId.LeftUpperArm, BoneId.LeftLowerArm, BoneId.LeftHand, pose.LeftHand);
            Solve(BoneId.RightUpperArm, BoneId.RightLowerArm, BoneId.RightHand, pose.RightHand);
            foreach (var shape in handShapes) shape.Apply(pose.LeftHand.Curl, pose.RightHand.Curl);
            if (weapon) weapon.Apply(pose.WeaponPose, pose.WeaponVisible);
        }
        void Rotate(BoneId id, Quaternion delta)
        {
            if (!rig.HasBone(id)) return;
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
            if (tipId == BoneId.LeftHand || tipId == BoneId.RightHand) OrientHand(midId, tipId, target.Rotation);
            else tip.rotation = target.Rotation * rig[tipId].ModelRotation;
            MaximumLimbError = Mathf.Max(MaximumLimbError, Vector3.Distance(tip.position, target.Position));
        }
        void OrientHand(BoneId midId, BoneId handId, Quaternion grip)
        {
            BoundBone hand = rig[handId], lower = rig[midId];
            Transform wrist = hand.Transform, forearm = lower.Transform;
            Vector3 bindDirection = (hand.ModelPosition - lower.ModelPosition).normalized;
            Vector3 bindNormal = Vector3.ProjectOnPlane(Vector3.up, bindDirection);
            if (bindNormal.sqrMagnitude < .001f) bindNormal = Vector3.ProjectOnPlane(Vector3.forward, bindDirection);
            Quaternion bindFrame = Quaternion.LookRotation(bindDirection, bindNormal);
            Quaternion calibration = Quaternion.Inverse(bindFrame) * hand.ModelRotation;
            Quaternion natural = forearm.rotation * hand.LocalRotation * Quaternion.Inverse(calibration);
            Vector3 axis = (wrist.position - forearm.position).normalized;
            Vector3 forward = Vector3.RotateTowards(axis, grip * Vector3.forward, 65 * Mathf.Deg2Rad, 0);
            Vector3 normal = Vector3.ProjectOnPlane(grip * Vector3.up, forward);
            if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(natural * Vector3.up, forward);
            Quaternion constrained = Quaternion.LookRotation(forward, normal);
            Vector3 from = Vector3.ProjectOnPlane(natural * Vector3.up, axis), to = Vector3.ProjectOnPlane(constrained * Vector3.up, axis);
            // Share pronation/supination with the forearm; rotating around this axis preserves the IK endpoint.
            if (from.sqrMagnitude > .001f && to.sqrMagnitude > .001f)
                forearm.rotation = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -150, 150) * .7f, axis) * forearm.rotation;
            wrist.rotation = constrained * calibration;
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
