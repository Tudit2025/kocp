using UnityEngine;

namespace Kocp.Vision
{
    // Geometry shared by perception and the player's visibility overlay; no actor or UI dependency.
    public static class HorizontalFieldOfView
    {
        public const float DefaultAngle = 120, DefaultEyeHeight = 1.6f;
        public static Vector3 Forward(Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            return forward.sqrMagnitude < .001f ? Vector3.forward : forward;
        }
        public static bool Contains(Vector3 feet, Vector3 forward, float angle, float distance, Vector3 world, out float signedAngle)
        {
            forward = Forward(forward);
            var delta = Vector3.ProjectOnPlane(world - feet, Vector3.up);
            signedAngle = Mathf.Atan2(Vector3.Dot(delta, Vector3.Cross(Vector3.up, forward)),
                Vector3.Dot(delta, forward)) * Mathf.Rad2Deg;
            return float.IsFinite(angle) && angle > 0 && angle <= 360 && float.IsFinite(distance) && distance > 0 &&
                Mathf.Abs(signedAngle) <= angle * .5f + .0001f && delta.sqrMagnitude <= distance * distance;
        }
    }
}
