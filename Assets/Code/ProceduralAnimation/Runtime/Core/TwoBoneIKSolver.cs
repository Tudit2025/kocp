using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public readonly struct TwoBoneSolution
    {
        public readonly Vector3 Joint, Tip;
        public readonly bool ReachClamped;
        public TwoBoneSolution(Vector3 joint, Vector3 tip, bool clamped)
        { Joint = joint; Tip = tip; ReachClamped = clamped; }
    }

    /// <summary>Analytic two-bone IK; independent of Transform, bone names, animation clips and physics.</summary>
    public sealed class TwoBoneIKSolver : ITwoBoneSolver
    {
        public TwoBoneSolution Solve(Vector3 origin, float firstLength, float secondLength,
            Vector3 target, Vector3 hint, Vector3 fallbackDirection)
        {
            if (!AnimationMath.Finite(origin) || !AnimationMath.Finite(target) || !AnimationMath.Finite(hint) || !AnimationMath.Finite(fallbackDirection) ||
                !float.IsFinite(firstLength) || !float.IsFinite(secondLength) || firstLength <= 0 || secondLength <= 0)
                throw new ArgumentException("IK requires finite positions and positive lengths.");
            float epsilon = (firstLength + secondLength) * .0001f;
            Vector3 delta = target - origin;
            float requested = delta.magnitude;
            Vector3 direction = requested > epsilon ? delta / requested :
                (fallbackDirection.sqrMagnitude > .0001f ? fallbackDirection.normalized : Vector3.down);
            float distance = Mathf.Clamp(requested, Mathf.Abs(firstLength - secondLength) + epsilon,
                firstLength + secondLength - epsilon);
            Vector3 bend = Vector3.ProjectOnPlane(hint - origin, direction);
            if (bend.sqrMagnitude < epsilon * epsilon)
                bend = Vector3.ProjectOnPlane(Mathf.Abs(direction.y) < .9f ? Vector3.up : Vector3.forward, direction);
            bend.Normalize();
            float along = (firstLength * firstLength - secondLength * secondLength + distance * distance) / (2 * distance);
            float height = Mathf.Sqrt(Mathf.Max(0, firstLength * firstLength - along * along));
            return new TwoBoneSolution(origin + direction * along + bend * height,
                origin + direction * distance, Mathf.Abs(requested - distance) > epsilon * .5f);
        }
    }
}
