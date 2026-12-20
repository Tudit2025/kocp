using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Dispersion is a cone half-angle in degrees. Only presentation projects it into pixels.
    public static class WeaponSpreadMath
    {
        public const float MinimumHalfAngleDegrees = .88f, MaximumHalfAngleDegrees = 6.16f;

        public static float HalfAngleDegrees(WeaponDefinition weapon, float stanceSpreadDegrees, float bloomDegrees, float stability)
        {
            float angle = Mathf.Clamp(weapon.aimedHalfAngleDegrees + stanceSpreadDegrees + bloomDegrees,
                weapon.aimedHalfAngleDegrees, weapon.maxHalfAngleDegrees);
            return Mathf.Lerp(angle, weapon.maxHalfAngleDegrees, 1 - stability);
        }
        // Uniform area in angular-offset space: x rotates toward shot-right, y toward shot-up.
        public static Vector2 SampleAngularOffset(Func<float> random, float halfAngleDegrees)
        {
            float radius = Mathf.Sqrt(random()) * halfAngleDegrees, angle = random() * Mathf.PI * 2;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        public static Vector3 RotateDirection(Vector3 nominalDirection, Vector2 angularOffsetDegrees)
        {
            Vector3 forward = nominalDirection.sqrMagnitude > .000001f ? nominalDirection.normalized : Vector3.forward;
            float angle = angularOffsetDegrees.magnitude;
            if (angle <= .000001f) return forward;
            Vector3 up = GunplayMath.ShotUp(forward), right = Vector3.Cross(up, forward);
            Vector3 tangent = (right * angularOffsetDegrees.x + up * angularOffsetDegrees.y) / angle;
            return (Quaternion.AngleAxis(angle, Vector3.Cross(forward, tangent)) * forward).normalized;
        }
    }
}
