using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Reference-pose model-space composition, shared by every target producer.</summary>
    public static class PoseComposer
    {
        public static Quaternion ChestRotation(CharacterPose pose) => pose.HipsRotation * pose.SpineRotation * pose.ChestRotation;
        public static Vector3 UpperPoint(Vector3 point, SkeletonMetrics m, CharacterPose pose)
        {
            Vector3 spine = m.Hips + pose.HipsOffset + pose.HipsRotation * (m.Spine - m.Hips);
            Quaternion spineRotation = pose.HipsRotation * pose.SpineRotation;
            Vector3 chest = spine + spineRotation * (m.Chest - m.Spine);
            return chest + spineRotation * pose.ChestRotation * (point - m.Chest);
        }
        public static Vector3 ArmPoint(HandSide side, Vector3 point, SkeletonMetrics m, CharacterPose pose)
        {
            bool left = side == HandSide.Left;
            Vector3 pivot = left ? m.LeftClavicle : m.RightClavicle;
            Quaternion rotation = left ? pose.LeftShoulderRotation : pose.RightShoulderRotation;
            bool enabled = left ? m.HasLeftShoulder : m.HasRightShoulder;
            return UpperPoint(enabled ? pivot + rotation * (point - pivot) : point, m, pose);
        }
        public static Vector3 ArmOrigin(HandSide side, SkeletonMetrics m, CharacterPose pose) =>
            ArmPoint(side, side == HandSide.Left ? m.LeftShoulder : m.RightShoulder, m, pose);
    }
}
