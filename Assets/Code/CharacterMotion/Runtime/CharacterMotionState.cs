using UnityEngine;

namespace Kocp.CharacterMotion
{
    /// <summary>Complete motor-owned state. Contains no network framework or presentation state.</summary>
    [System.Serializable]
    public struct CharacterMotionState
    {
        public Vector3 Position, Velocity, HorizontalVelocity, Movement, Facing;
        public Quaternion Rotation;
        public float VerticalVelocity, Crouch;
        public bool Grounded, Sprint, Duck;

        public bool IsValid => Finite(Position) && Finite(Velocity) && Finite(HorizontalVelocity) &&
            Finite(Movement) && Movement.sqrMagnitude <= 1.001f && Finite(Facing) &&
            float.IsFinite(VerticalVelocity) && float.IsFinite(Crouch) && Crouch >= 0 && Crouch <= 1 &&
            float.IsFinite(Rotation.x) && float.IsFinite(Rotation.y) && float.IsFinite(Rotation.z) &&
            float.IsFinite(Rotation.w) && Quaternion.Dot(Rotation, Rotation) > .0001f &&
            float.IsFinite(Quaternion.Dot(Rotation, Rotation));

        public static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
