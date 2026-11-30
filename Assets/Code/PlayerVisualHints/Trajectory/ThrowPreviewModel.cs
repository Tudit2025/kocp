using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Trajectory
{
    public readonly struct ThrowPreviewHit
    {
        public readonly Vector3 Center, Point, Normal;
        public readonly float Distance;
        public ThrowPreviewHit(Vector3 center, Vector3 point, Vector3 normal, float distance)
        { Center = center; Point = point; Normal = normal; Distance = distance; }
    }

    public interface IThrowPreviewCollision
    {
        bool CanRelease(PlayerThrowPreviewState launch);
        bool Sweep(Vector3 start, Vector3 end, float radius, out ThrowPreviewHit hit);
    }

    /// <summary>The sole projectile-preview predictor. Never spawns, simulates the world, or consumes stock.</summary>
    public sealed class ThrowPreviewModel
    {
        readonly List<Vector3> points = new List<Vector3>(256);
        public IReadOnlyList<Vector3> Points => points;
        public bool ReleaseBlocked { get; private set; }
        public bool HasImpact { get; private set; }
        public ThrowPreviewHit Impact { get; private set; }
        public float FlightTime { get; private set; }

        public void Clear()
        { points.Clear(); ReleaseBlocked = HasImpact = false; Impact = default; FlightTime = 0; }

        public void Predict(PlayerThrowPreviewState launch, IThrowPreviewCollision collision, float step, int maxSteps = 512)
        {
            Clear();
            if (!launch.IsValid) return;
            if (collision == null) throw new ArgumentNullException(nameof(collision));
            if (!float.IsFinite(step) || step <= 0 || maxSteps < 1) throw new ArgumentOutOfRangeException(nameof(step));
            if (!collision.CanRelease(launch)) { ReleaseBlocked = true; return; }
            Vector3 position = launch.Origin, velocity = launch.Velocity;
            points.Add(position);
            for (int i = 0; i < maxSteps && FlightTime < launch.Lifetime; i++)
            {
                float dt = Mathf.Min(step, launch.Lifetime - FlightTime);
                // The supported Rigidbody projectile uses zero drag and gravity-before-position integration.
                velocity += launch.Gravity * dt;
                Vector3 next = position + velocity * dt;
                float length = Vector3.Distance(position, next);
                if (length > .000001f && collision.Sweep(position, next, launch.Radius, out var hit))
                {
                    points.Add(hit.Center); HasImpact = true; Impact = hit;
                    FlightTime += dt * Mathf.Clamp01(hit.Distance / length);
                    return;
                }
                if (length > .000001f) points.Add(next);
                position = next; FlightTime += dt;
            }
            // No collision before fuse expiry / the sample budget: deliberately no invented landing marker.
        }
    }
}
