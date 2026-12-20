using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Spatial
{
    // Optical volumes do not participate in collision queries or stop bullets.
    public static class SightVolumes
    {
        public sealed class Volume
        {
            public Vector3 Center;
            public float Radius;
            public IWorldSpace Space;
        }
        static readonly List<Volume> volumes = new List<Volume>();
        public static void Add(Volume value) { if (!volumes.Contains(value)) volumes.Add(value); }
        public static void Remove(Volume value) => volumes.Remove(value);
        public static float Trace(Transform observer, Vector3 origin, Vector3 direction, float distance)
        {
            var space = WorldSpace.Space(observer); float nearest = distance;
            foreach (var volume in volumes)
            {
                if (volume.Space != space) continue;
                Vector3 center = space?.Nearest(origin, volume.Center) ?? volume.Center;
                Vector3 delta = origin - center;
                float c = delta.sqrMagnitude - volume.Radius * volume.Radius;
                if (c <= 0) return 0;
                float b = Vector3.Dot(delta, direction), discriminant = b * b - c;
                if (b >= 0 || discriminant < 0) continue;
                nearest = Mathf.Min(nearest, Mathf.Max(0, -b - Mathf.Sqrt(discriminant)));
            }
            return nearest;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => volumes.Clear();
    }
}
