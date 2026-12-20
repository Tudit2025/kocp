using System;
using System.Collections.Generic;
using UnityEngine;
using Kocp.Vision;

namespace Kocp.PlayerVisualHints.Vision
{
    /// <summary>Replaceable visibility query; knows nothing about the HUD, camera or player controller.</summary>
    public interface IPlayerVisionOcclusion
    {
        bool ContainsEye(Vector3 eye);
        float Trace(Vector3 eye, Vector3 direction, float distance);
    }

    /// <summary>A horizontal field of view, sampled at eye height and projected onto the feet plane.</summary>
    public sealed class PlayerVisionModel
    {
        public const float SampleAngle = 360;
        public Vector3 Feet { get; private set; }
        public Vector3 Forward { get; private set; }
        public Vector3 Eye { get; private set; }
        public float Angle { get; private set; }
        public float Distance { get; private set; }
        public float RearDistance { get; private set; }
        public IReadOnlyList<float> NormalizedDistances => samples;
        internal float[] samples = Array.Empty<float>();

        public void Rebuild(PlayerVisualState state, float angle, float eyeHeight, float distance, int rayCount,
            IPlayerVisionOcclusion occlusion, float rearDistance = HorizontalFieldOfView.DefaultRearDistance, float distanceMultiplier = 1)
        {
            if (!state.IsValid || !float.IsFinite(angle) || angle <= 0 || angle > 360 ||
                !float.IsFinite(eyeHeight) || eyeHeight < 0 || !float.IsFinite(distance) || distance <= 0 || rayCount < 3 ||
                !float.IsFinite(rearDistance) || rearDistance < 0)
                throw new ArgumentException("Invalid player vision settings.");
            if (occlusion == null) throw new ArgumentNullException(nameof(occlusion));
            Feet = state.FeetPosition;
            Forward = HorizontalFieldOfView.Forward(state.Forward);
            Eye = Feet + Vector3.up * eyeHeight;
            if (!float.IsFinite(distanceMultiplier) || distanceMultiplier < 1 || distanceMultiplier > 10) throw new ArgumentOutOfRangeException(nameof(distanceMultiplier));
            distance = HorizontalFieldOfView.LimitDistance(distance) * distanceMultiplier;
            Angle = angle; Distance = distance;
            RearDistance = Mathf.Min(rearDistance, distance);
            if (samples.Length != rayCount) samples = new float[rayCount];
            if (occlusion.ContainsEye(Eye)) { Array.Clear(samples, 0, samples.Length); return; }
            for (int i = 0; i < rayCount; i++)
            {
                float bearing = (i / (float)(rayCount - 1) - .5f) * SampleAngle;
                var direction = Quaternion.AngleAxis(bearing, Vector3.up) * Forward;
                float reach = HorizontalFieldOfView.ReachAtAngle(bearing, angle, distance, RearDistance);
                float hit = reach > 0 ? occlusion.Trace(Eye, direction, reach) : 0;
                samples[i] = float.IsFinite(hit) ? Mathf.Clamp(hit, 0, reach) / distance : 0;
            }
        }

        // Same conservative adjacent-sample rule as the UI shader: do not interpolate across a wall edge.
        public bool IsVisible(Vector3 world)
        {
            if (samples.Length < 3) return false;
            if (!HorizontalFieldOfView.Contains(Feet, Forward, Angle, Distance, world, out float angle, RearDistance)) return false;
            var delta = Vector3.ProjectOnPlane(world - Feet, Vector3.up);
            float index = Mathf.Clamp01(angle / SampleAngle + .5f) * (samples.Length - 1);
            int lower = Mathf.FloorToInt(index), upper = Mathf.Min(lower + 1, samples.Length - 1);
            float reach = Mathf.Min(samples[lower], samples[upper]) * Distance;
            return reach > 0 && delta.sqrMagnitude <= reach * reach;
        }
    }
}
