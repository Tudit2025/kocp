using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.PlayerControl
{
    public static class PerspectiveCameraBoom
    {
        public const float MinimumLength = 10f, MaximumLength = 15f;

        public static float ClampLength(float length) => Finite(length) ? Mathf.Clamp(length, MinimumLength, MaximumLength) : MaximumLength;

        public static float ReadOrbit()
        {
            var keyboard = Keyboard.current;
            return keyboard == null ? 0 : (keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0);
        }

        public static void StepOrbit(ref float yaw, ref float angularVelocity, float input, float speed, float dampingTime, float deltaTime)
        {
            if (deltaTime <= 0 || !Finite(deltaTime)) return;
            float target = Mathf.Clamp(input, -1, 1) * Mathf.Max(0, speed);
            float damping = Mathf.Max(.001f, dampingTime);
            float decay = Mathf.Exp(-deltaTime / damping);
            // Integrate the damped angular velocity so acceleration and coasting do not depend on frame rate.
            float turn = target * deltaTime + (angularVelocity - target) * damping * (1 - decay);
            angularVelocity = target + (angularVelocity - target) * decay;
            if (target == 0 && Mathf.Abs(angularVelocity) < .001f) angularVelocity = 0;
            yaw = Mathf.Repeat(yaw + turn, 360f);
        }

        public static float ReadScroll()
        {
            if (Mouse.current == null) return 0;
            float delta = Mouse.current.scroll.ReadValue().y;
            // New Input System versions normalize a notch to 1; also support legacy Windows settings.
            bool nativeWindows = InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange
                && (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer);
            return nativeWindows ? delta / 120f : delta;
        }

        public static bool Scroll(ref float length, float notches, float metresPerNotch, Object context)
        {
            if (notches == 0 || !Finite(notches)) return false;
            float next = ClampLength(length) - notches * metresPerNotch;
            if (!Finite(next)) return false;
            length = ClampLength(next);
            Debug.Log("[CameraBoom] Arm length = " + length.ToString("F3", CultureInfo.InvariantCulture) + " m", context);
            return true;
        }

        public static void Apply(Camera camera, Vector3 focus, Quaternion rotation, float length)
        {
            if (!camera) return;
            length = ClampLength(length);
            camera.orthographic = false;
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, Mathf.Abs(length) + 100f);
            camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * length, rotation);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
