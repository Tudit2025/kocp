using UnityEngine;

namespace Kocp.PlayerControl
{
    // Shared by gameplay and designer scenes; multiplier describes total visible length.
    public static class WeaponAimView
    {
        public const float BaseDistance = 15;
        public static float Multiplier(WeaponGameInput input) => input && input.IsPrecisionAiming && input.Weapons && input.Weapons.State != null && !input.Weapons.IsReloading && !input.Weapons.Holstered
            ? input.Weapons.State.Definition.viewDistanceMultiplier : 1;
        public static float Angle(float multiplier) => 2 * Mathf.Atan(Mathf.Tan(60 * Mathf.Deg2Rad) / multiplier) * Mathf.Rad2Deg;
        public static Vector3 Offset(WeaponGameInput input)
        {
            float distance = BaseDistance * (Multiplier(input) - 1);
            if (!input || distance == 0) return Vector3.zero;
            Vector3 direction = Vector3.ProjectOnPlane(input.Weapons.InputAimPoint - input.transform.position, Vector3.up);
            return (direction.sqrMagnitude > .001f ? direction.normalized : input.transform.forward) * distance;
        }
    }
}
