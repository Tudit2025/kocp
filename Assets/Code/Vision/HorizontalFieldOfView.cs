using UnityEngine;

namespace Kocp.Vision
{
    // Geometry shared by perception and the player's visibility overlay; no actor or UI dependency.
    public static class HorizontalFieldOfView
    {
        public const float DefaultAngle = 120, DefaultEyeHeight = 1.6f, MaximumDistance = 15, DefaultRearDistance = 2;
        // Zero and old serialized unlimited settings use the gameplay limit, never the camera extent.
        public static float LimitDistance(float distance) => float.IsFinite(distance) && distance > 0
            ? Mathf.Min(distance, MaximumDistance) : MaximumDistance;
        public static Vector3 Forward(Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            return forward.sqrMagnitude < .001f ? Vector3.forward : forward;
        }
        // Round the fan's heel with a short-radius disc. Offset flanks meet that disc tangentially,
        // giving a flipper shape rather than a second rear cone or a sharp sector/circle join.
        public static float ReachAtAngle(float signedAngle, float angle, float distance, float rearDistance = DefaultRearDistance)
        {
            if (!float.IsFinite(signedAngle) || !float.IsFinite(angle) || angle <= 0 || angle > 360 ||
                !float.IsFinite(distance) || distance <= 0 || !float.IsFinite(rearDistance) || rearDistance < 0) return 0;
            // Callers resolve the effective distance, including weapon aim magnification.
            rearDistance = Mathf.Min(rearDistance, distance);
            float outside = Mathf.Abs(Mathf.DeltaAngle(0, signedAngle)) - angle * .5f;
            if (outside <= .0001f) return distance;
            if (rearDistance == 0) return 0;
            // Past the tangent the closest point of the original fan is the player's position.
            return Mathf.Min(distance, rearDistance / Mathf.Sin(Mathf.Min(outside, 90) * Mathf.Deg2Rad));
        }
        public static bool Contains(Vector3 feet, Vector3 forward, float angle, float distance, Vector3 world,
            out float signedAngle, float rearDistance = DefaultRearDistance)
        {
            forward = Forward(forward);
            var delta = Vector3.ProjectOnPlane(world - feet, Vector3.up);
            signedAngle = Mathf.Atan2(Vector3.Dot(delta, Vector3.Cross(Vector3.up, forward)),
                Vector3.Dot(delta, forward)) * Mathf.Rad2Deg;
            float reach = ReachAtAngle(signedAngle, angle, distance, rearDistance);
            return reach > 0 && delta.sqrMagnitude <= reach * reach;
        }
    }
}
