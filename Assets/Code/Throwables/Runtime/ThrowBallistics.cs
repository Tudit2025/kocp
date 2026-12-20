using System;
using UnityEngine;

namespace Kocp.Throwables
{
    /// <summary>Constant-speed, low-arc launch solution. Prediction remains owned by PlayerVisualHints.</summary>
    public static class ThrowBallistics
    {
        public const float DefaultRange = 15;

        // v^2 = gR gives a 45-degree maximum range R when release and target have equal height.
        // Solve |delta - gravity*t^2/2|^2 = v^2*t^2 for the smaller positive t^2.
        public static bool TrySolve(Vector3 origin, Vector3 target, Vector3 gravity, float range,
            out Vector3 velocity)
        {
            velocity = default;
            if (!ThrowTrajectory.IsFinite(origin) || !ThrowTrajectory.IsFinite(target) ||
                !ThrowTrajectory.IsFinite(gravity) || !float.IsFinite(range) || range <= 0) return false;
            double g = gravity.magnitude;
            if (g < .000001) return false;
            Vector3 delta = target - origin, up = -gravity / (float)g;
            double squaredDistance = (double)delta.x * delta.x + (double)delta.y * delta.y + (double)delta.z * delta.z;
            if (squaredDistance < 1e-12) return false;
            double speedSquared = g * range;
            double b = speedSquared + (double)delta.x * gravity.x + (double)delta.y * gravity.y + (double)delta.z * gravity.z;
            double discriminant = b * b - g * g * squaredDistance;
            // Allow float roundoff at the equal-height maximum-range boundary.
            if (b <= 0 || discriminant < -1e-6 * speedSquared * speedSquared) return false;
            // Rationalized root avoids subtracting nearly equal numbers for short throws.
            double timeSquared = 2 * squaredDistance / (b + Math.Sqrt(Math.Max(0, discriminant)));
            float time = (float)Math.Sqrt(timeSquared);
            var result = (delta - gravity * (float)(.5 * timeSquared)) / time;
            if (!ThrowTrajectory.IsFinite(result) || Vector3.Dot(result, up) > Math.Sqrt(speedSquared * .5) + .00001)
                return false;
            velocity = result;
            return true;
        }
    }
}
