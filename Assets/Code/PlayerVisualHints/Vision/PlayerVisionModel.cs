using System;
using System.Collections.Generic;
using UnityEngine;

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
        public Vector3 Feet { get; private set; }
        public Vector3 Forward { get; private set; }
        public Vector3 Eye { get; private set; }
        public float Angle { get; private set; }
        public float Distance { get; private set; }
        public IReadOnlyList<float> NormalizedDistances => samples;
        internal float[] samples = Array.Empty<float>();

        public void Rebuild(PlayerVisualState state, float angle, float eyeHeight, float distance, int rayCount,
            IPlayerVisionOcclusion occlusion)
        {
            if (!state.IsValid || !float.IsFinite(angle) || angle <= 0 || angle > 360 ||
                !float.IsFinite(eyeHeight) || eyeHeight < 0 || !float.IsFinite(distance) || distance <= 0 || rayCount < 3)
                throw new ArgumentException("Invalid player vision settings.");
            if (occlusion == null) throw new ArgumentNullException(nameof(occlusion));
            Feet = state.FeetPosition;
            Forward = Vector3.ProjectOnPlane(state.Forward, Vector3.up).normalized;
            if (Forward.sqrMagnitude < .001f) Forward = Vector3.forward;
            Eye = Feet + Vector3.up * eyeHeight;
            Angle = angle; Distance = distance;
            if (samples.Length != rayCount) samples = new float[rayCount];
            if (occlusion.ContainsEye(Eye)) { Array.Clear(samples, 0, samples.Length); return; }
            for (int i = 0; i < rayCount; i++)
            {
                var direction = Quaternion.AngleAxis((i / (float)(rayCount - 1) - .5f) * angle, Vector3.up) * Forward;
                float hit = occlusion.Trace(Eye, direction, distance);
                samples[i] = float.IsFinite(hit) ? Mathf.Clamp01(hit / distance) : 0;
            }
        }

        // Same conservative adjacent-sample rule as the UI shader: do not interpolate across a wall edge.
        public bool IsVisible(Vector3 world)
        {
            if (samples.Length < 3) return false;
            var delta = Vector3.ProjectOnPlane(world - Feet, Vector3.up);
            float angle = Mathf.Atan2(Vector3.Dot(delta, Vector3.Cross(Vector3.up, Forward)),
                Vector3.Dot(delta, Forward)) * Mathf.Rad2Deg;
            if (Mathf.Abs(angle) > Angle * .5f + .0001f) return false;
            float index = Mathf.Clamp01(angle / Angle + .5f) * (samples.Length - 1);
            int lower = Mathf.FloorToInt(index), upper = Mathf.Min(lower + 1, samples.Length - 1);
            float reach = Mathf.Min(samples[lower], samples[upper]) * Distance;
            return reach > 0 && delta.sqrMagnitude <= reach * reach;
        }
    }
}
