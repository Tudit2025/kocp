using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Measured two-bone workspace, with a reserve of knee flexion. No Transform or IK writes.</summary>
    public readonly struct LegReach
    {
        public readonly Vector3 Hip;
        public readonly float Length, Radius;
        public LegReach(Vector3 hip, float thigh, float shin, float minimumKneeBend)
        {
            Hip = hip; Length = thigh + shin;
            Radius = Mathf.Sqrt(thigh * thigh + shin * shin + 2 * thigh * shin * Mathf.Cos(minimumKneeBend * Mathf.Deg2Rad));
        }
        public bool Contains(Vector3 ankle, Vector3 hipTravel) => Vector3.Distance(Hip + hipTravel, ankle) <= Radius;
        public Vector3 Limit(Vector3 ankle) => Hip + Vector3.ClampMagnitude(ankle - Hip, Radius);
        public Vector3 LimitOnPlane(Vector3 ankle, Vector3 normal)
        {
            float height = Vector3.Dot(Hip - ankle, normal);
            if (Mathf.Abs(height) >= Radius) return Limit(ankle);
            Vector3 center = Hip - normal * height;
            return center + Vector3.ClampMagnitude(ankle - center, Mathf.Sqrt(Radius * Radius - height * height));
        }
        public Vector3 LimitStep(Vector3 ankle, Vector3 normal, Vector3 travelDirection)
        {
            // Shorten the step along its travel axis, preserving the lateral foot lane.
            Vector3 axis = Vector3.ProjectOnPlane(travelDirection, normal).normalized;
            Vector3 delta = ankle - Hip;
            float along = Vector3.Dot(delta, axis);
            float remaining = Radius * Radius - (delta - axis * along).sqrMagnitude;
            if (remaining <= 0 || axis.sqrMagnitude < .5f) return LimitOnPlane(ankle, normal);
            float extent = Mathf.Sqrt(remaining);
            return ankle + axis * (Mathf.Clamp(along, -extent, extent) - along);
        }
    }
}
