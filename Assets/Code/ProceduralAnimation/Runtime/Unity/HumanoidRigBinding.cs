using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public enum BoneId { Hips, Spine, Chest, Head, LeftUpperArm, LeftLowerArm, LeftHand,
        RightUpperArm, RightLowerArm, RightHand, LeftUpperLeg, LeftLowerLeg, LeftFoot,
        RightUpperLeg, RightLowerLeg, RightFoot, Count }

    [Serializable]
    public sealed class BoundBone
    {
        public Transform Transform;
        [HideInInspector] public Vector3 LocalPosition, ModelPosition;
        [HideInInspector] public Quaternion LocalRotation, ModelRotation, ParentModelRotation;
    }

    /// <summary>Serialized semantic bindings; runtime logic never searches bone names.</summary>
    public sealed class HumanoidRigBinding : MonoBehaviour
    {
        public Animator Animator;
        public BoundBone[] Bones = new BoundBone[(int)BoneId.Count];
        [SerializeField, HideInInspector] bool captured;
        static readonly HumanBodyBones[] human = { HumanBodyBones.Hips, HumanBodyBones.Spine,
            HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg,
            HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
        public BoundBone this[BoneId id] => Bones[(int)id];
        public CharacterFrame Frame => new CharacterFrame(transform.position, transform.rotation, transform.lossyScale.x);

        [ContextMenu("Map Humanoid and Capture Bind Pose (T Pose)")]
        public void MapAndCapture()
        {
            if (!Animator) Animator = GetComponent<Animator>();
            if (!Animator || !Animator.isHuman) throw new InvalidOperationException("A valid Humanoid Avatar is required for automatic mapping; manual bindings also work.");
            Bones = new BoundBone[(int)BoneId.Count];
            for (int i = 0; i < Bones.Length; i++) Bones[i] = new BoundBone { Transform = Animator.GetBoneTransform(human[i]) };
            CaptureBindPose();
        }

        [ContextMenu("Capture Manually Bound Rest Pose")]
        public void CaptureBindPose()
        {
            ValidateReferences();
            Quaternion inverse = Quaternion.Inverse(transform.rotation);
            foreach (BoundBone bone in Bones)
            {
                bone.LocalPosition = bone.Transform.localPosition;
                bone.LocalRotation = bone.Transform.localRotation;
                bone.ModelPosition = transform.InverseTransformPoint(bone.Transform.position);
                bone.ModelRotation = inverse * bone.Transform.rotation;
                bone.ParentModelRotation = inverse * bone.Transform.parent.rotation;
            }
            captured = true;
        }

        public SkeletonMetrics CreateMetrics()
        {
            ValidateReferences();
            if (!captured) throw new InvalidOperationException("Capture the rig's rest pose before enabling procedural animation.");
            Vector3 P(BoneId id) => this[id].ModelPosition;
            float Length(BoneId root, BoneId mid, BoneId end) => Vector3.Distance(P(root), P(mid)) + Vector3.Distance(P(mid), P(end));
            return new SkeletonMetrics(P(BoneId.Hips), P(BoneId.Spine), P(BoneId.Chest), P(BoneId.Head),
                P(BoneId.LeftUpperArm), P(BoneId.RightUpperArm), P(BoneId.LeftUpperLeg), P(BoneId.RightUpperLeg),
                P(BoneId.LeftFoot), P(BoneId.RightFoot), Length(BoneId.LeftUpperArm, BoneId.LeftLowerArm, BoneId.LeftHand),
                Length(BoneId.RightUpperArm, BoneId.RightLowerArm, BoneId.RightHand),
                Length(BoneId.LeftUpperLeg, BoneId.LeftLowerLeg, BoneId.LeftFoot),
                Length(BoneId.RightUpperLeg, BoneId.RightLowerLeg, BoneId.RightFoot));
        }
        void ValidateReferences()
        {
            Vector3 scale = transform.lossyScale;
            if (scale.x <= 0 || Mathf.Abs(scale.x - scale.y) > .001f || Mathf.Abs(scale.x - scale.z) > .001f)
                throw new InvalidOperationException("The rig requires a positive uniform world scale.");
            if (Bones == null || Bones.Length != (int)BoneId.Count) throw new InvalidOperationException("Incomplete bone bindings.");
            for (int i = 0; i < Bones.Length; i++)
                if (Bones[i] == null || !Bones[i].Transform || !Bones[i].Transform.IsChildOf(transform))
                    throw new InvalidOperationException("Missing or external bone: " + (BoneId)i);
            Chain(BoneId.LeftUpperArm, BoneId.LeftLowerArm, BoneId.LeftHand);
            Chain(BoneId.RightUpperArm, BoneId.RightLowerArm, BoneId.RightHand);
            Chain(BoneId.LeftUpperLeg, BoneId.LeftLowerLeg, BoneId.LeftFoot);
            Chain(BoneId.RightUpperLeg, BoneId.RightLowerLeg, BoneId.RightFoot);
        }
        void Chain(BoneId root, BoneId mid, BoneId end)
        {
            if (this[mid].Transform.parent != this[root].Transform || this[end].Transform.parent != this[mid].Transform)
                throw new InvalidOperationException("Two-bone IK requires a direct three-joint chain: " + root);
        }
    }
}
