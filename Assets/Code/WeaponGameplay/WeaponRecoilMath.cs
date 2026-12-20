using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public static class WeaponRecoilMath
    {
        public const float MaximumAimDistance = .08f;
        public const float MaximumAimPixels = 5;
        public const float MaximumCameraPixels = 3;
        public const float CameraDuration = .12f;
        public static float AimKickDistance(float recoil, float accuracyRatio) =>
            Mathf.Min(.06f, Mathf.Max(0, recoil) * .15f * Mathf.Lerp(3, 1, Mathf.Clamp01(accuracyRatio)));
        public static float CameraKickPixels(float recoil) => Mathf.Clamp(recoil * 10, 0, MaximumCameraPixels);
        public static Vector3 AimKick(Vector3 up, Vector3 right, float recoil, float accuracyRatio, uint seed)
        {
            if (up.sqrMagnitude < .0001f) up = Vector3.up;
            up.Normalize();
            if (right.sqrMagnitude < .0001f) right = Vector3.Cross(up, Mathf.Abs(up.z) < .9f ? Vector3.forward : Vector3.right);
            right = Vector3.ProjectOnPlane(right, up).normalized;
            float angle = (new ShotRandom(seed).Next() * 2 - 1) * 40 * Mathf.Deg2Rad;
            return (up * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * AimKickDistance(recoil, accuracyRatio);
        }
        public static Vector2 ClampScreenOffset(Vector2 offset, float viewportHeight) =>
            Vector2.ClampMagnitude(offset, MaximumAimPixels * Mathf.Max(.1f, viewportHeight / 900f));
    }
}
