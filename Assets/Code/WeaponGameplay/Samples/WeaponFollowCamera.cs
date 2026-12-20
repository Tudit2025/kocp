using UnityEngine;
using Kocp.PlayerControl;

namespace Kocp.WeaponGameplay.Samples
{
    [DefaultExecutionOrder(-400)]
    [RequireComponent(typeof(Camera))]
    public sealed class WeaponFollowCamera:MonoBehaviour
    {
        public Transform Target;
        public float Pitch=75,Yaw;
        [Range(PerspectiveCameraBoom.MinimumLength, PerspectiveCameraBoom.MaximumLength)] public float Distance=15;
        public float ScrollMetersPerNotch = 1f;
        [Min(0)] public float OrbitDegreesPerSecond = 90f;
        [Min(.001f)] public float OrbitDampingTime = .15f;
        float orbitVelocity;
        public const float BaseViewDistance = 15;
        public static float AimViewAngle(float multiplier) => 2 * Mathf.Atan(Mathf.Tan(60 * Mathf.Deg2Rad) / multiplier) * Mathf.Rad2Deg;
        public static float AimOffsetDistance(float multiplier) => BaseViewDistance * (multiplier - 1);
        public float EffectiveViewMultiplier => Target && Target.TryGetComponent<WeaponGameInput>(out var input) && input.IsPrecisionAiming && !input.Weapons.IsReloading && !input.Weapons.Holstered
            ? input.Weapons.State.Definition.viewDistanceMultiplier : 1;
        void Update()
        {
            if (!Target) return;
            PerspectiveCameraBoom.StepOrbit(ref Yaw, ref orbitVelocity, PerspectiveCameraBoom.ReadOrbit(), OrbitDegreesPerSecond, OrbitDampingTime, Time.unscaledDeltaTime);
            PerspectiveCameraBoom.Scroll(ref Distance, PerspectiveCameraBoom.ReadScroll(), ScrollMetersPerNotch, this);
            ApplyCamera();
        }
        void LateUpdate() => ApplyCamera();
        void OnDisable() => orbitVelocity = 0;
        void ApplyCamera()
        {
            if(!Target)return;Quaternion q=Quaternion.Euler(Pitch,Yaw,0);
            Distance = PerspectiveCameraBoom.ClampLength(Distance);
            if (TryGetComponent<Camera>(out var camera))
            {
                Vector3 direction = Target.forward;
                if (Target.TryGetComponent<WeaponGameInput>(out var input))
                {
                    var aim = Vector3.ProjectOnPlane(input.Weapons.InputAimPoint - Target.position, Vector3.up);
                    if (aim.sqrMagnitude > .001f) direction = aim.normalized;
                }
                PerspectiveCameraBoom.Apply(camera, Target.position + Vector3.up * .6f + direction * AimOffsetDistance(EffectiveViewMultiplier), q, Distance);
            }
        }
    }
}
