using System;
using UnityEngine;

namespace Kocp.Throwables
{
    [CreateAssetMenu(menuName = "KOCP/Throwables/Throw Definition")]
    public sealed class ThrowableDefinition : ScriptableObject
    {
        [Min(0)] public int InitialCount = 6;
        [Min(0)] public float CooldownSeconds = .45f;
        [Min(.01f)] public float ThrowSpeed = 10;
        [Min(0)] public float UpwardSpeed = 4;
        [Range(0, 1)] public float InheritedVelocity = 1;

        public void Validate()
        {
            if (InitialCount < 0 || !FiniteNonnegative(CooldownSeconds) ||
                !float.IsFinite(ThrowSpeed) || ThrowSpeed <= 0 ||
                !FiniteNonnegative(UpwardSpeed) || !FiniteNonnegative(InheritedVelocity) || InheritedVelocity > 1)
                throw new InvalidOperationException("Invalid throwable definition: " + name);
        }
        public Vector3 LaunchVelocity(Vector3 direction, Vector3 inheritedVelocity) =>
            direction.normalized * ThrowSpeed + Vector3.up * UpwardSpeed + inheritedVelocity * InheritedVelocity;
        static bool FiniteNonnegative(float value) => float.IsFinite(value) && value >= 0;
    }
}
