using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    // Pure geometry parameters: no scene state, random global state, material edits or animation dependency.
    public static class ScenePropWeeds
    {
        public const int ShortSeed = 2719;
        public const int ShortBladeCount = 10;

        [Serializable]
        public struct Blade
        {
            public float height, width, thickness, bend, droop, twistDegrees;
            public int sections;
            public Vector3 root;
            public float yawDegrees;
        }

        public static Blade Sample => new Blade
        {
            height = .34f, width = .037f, thickness = .0028f,
            bend = .18f, droop = .10f, twistDegrees = 18, sections = 4,
            root = new Vector3(0, -.008f, 0), yawDegrees = 0
        };

        public static Blade[] ShortBlades(int seed = ShortSeed)
        {
            var random = new System.Random(seed);
            float Next(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            float[] heights = { .34f, .28f, .19f, .31f, .23f, .16f, .29f, .21f, .33f, .18f };
            var blades = new Blade[ShortBladeCount];
            for (int i = 0; i < blades.Length; i++)
            {
                float angle = i * 137.50776f + Next(-22, 22);
                float radius = Next(.018f, .055f);
                float radians = angle * Mathf.Deg2Rad;
                blades[i] = new Blade
                {
                    height = heights[i], width = Next(.026f, .04f), thickness = Next(.002f, .0032f),
                    bend = Next(.11f, .20f), droop = Next(.04f, .20f), twistDegrees = Next(-25, 25),
                    sections = 4, yawDegrees = angle,
                    root = new Vector3(Mathf.Sin(radians) * radius, -.008f, Mathf.Cos(radians) * radius)
                };
            }
            return blades;
        }

        public static void AddSingle(ScenePropGeometry geometry) => AddBlade(geometry, Sample);

        public static void AddShort(ScenePropGeometry geometry)
        {
            foreach (Blade blade in ShortBlades()) AddBlade(geometry, blade);
        }

        public static void AddBlade(ScenePropGeometry geometry, Blade blade)
        {
            CreateBlade(blade, out Vector3[] vertices, out int[] triangles);
            geometry.Raw(vertices, triangles, "Foliage_Green", false);
        }

        public static void CreateBlade(Blade blade, out Vector3[] vertices, out int[] triangles)
        {
            if (blade.height <= 0 || blade.width <= 0 || blade.thickness <= 0 ||
                blade.sections < 2 || blade.sections > 4 || blade.droop < 0 || blade.droop > .5f)
                throw new ArgumentOutOfRangeException(nameof(blade), "Use positive dimensions, 2..4 sections and droop 0..0.5.");

            var points = new List<Vector3>();
            var indices = new List<int>();
            Vector3 p1 = new Vector3(0, blade.height * .62f, blade.bend * .02f);
            Vector3 p2 = new Vector3(0, blade.height * 1.10f, blade.bend * .55f);
            Vector3 tip = new Vector3(0, blade.height * (1 - blade.droop), blade.bend);
            Quaternion rotation = Quaternion.Euler(0, blade.yawDegrees, 0);
            for (int ring = 0; ring < blade.sections; ring++)
            {
                float t = .84f * ring / (blade.sections - 1), u = 1 - t;
                Vector3 center = 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * tip;
                Vector3 tangent = (3 * u * u * p1 + 6 * u * t * (p2 - p1) + 3 * t * t * (tip - p2)).normalized;
                Vector3 right = Quaternion.AngleAxis(blade.twistDegrees * t, tangent) * Vector3.right;
                Vector3 normal = Vector3.Cross(right, tangent).normalized;
                float profile = t < .28f ? Mathf.Lerp(.48f, 1, t / .28f) : Mathf.Lerp(1, .30f, (t - .28f) / .56f);
                float width = blade.width * profile;
                float thickness = blade.thickness * Mathf.Lerp(1, .35f, t);
                points.Add(rotation * (center - right * width * .5f - normal * thickness / 3) + blade.root);
                points.Add(rotation * (center + right * width * .5f - normal * thickness / 3) + blade.root);
                points.Add(rotation * (center + normal * thickness * 2 / 3) + blade.root);
            }
            points.Add(rotation * tip + blade.root);
            indices.AddRange(new[] { 0, 1, 2 }); // Closed underside of the root.
            for (int ring = 0; ring < blade.sections - 1; ring++)
                for (int side = 0; side < 3; side++)
                {
                    int a = ring * 3 + side, b = ring * 3 + (side + 1) % 3;
                    indices.AddRange(new[] { a, a + 3, b + 3, a, b + 3, b });
                }
            int last = (blade.sections - 1) * 3, end = points.Count - 1;
            for (int side = 0; side < 3; side++) indices.AddRange(new[] { last + side, end, last + (side + 1) % 3 });
            vertices = points.ToArray();
            triangles = indices.ToArray();
            ValidateClosedBlade(vertices, triangles);
        }

        // Check actual topology, winding and enclosed volume before any UV seam splitting.
        static void ValidateClosedBlade(Vector3[] vertices, int[] triangles)
        {
            var edges = new Dictionary<(int, int), (int count, int direction)>();
            double volume = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                if (!float.IsFinite(a.sqrMagnitude) || !float.IsFinite(b.sqrMagnitude) || !float.IsFinite(c.sqrMagnitude) ||
                    Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-18f)
                    throw new InvalidOperationException("Invalid or degenerate grass triangle.");
                volume += Vector3.Dot(a - vertices[0], Vector3.Cross(b - vertices[0], c - vertices[0])) / 6.0;
                for (int side = 0; side < 3; side++)
                {
                    int x = triangles[i + side], y = triangles[i + (side + 1) % 3];
                    var key = (Math.Min(x, y), Math.Max(x, y));
                    edges.TryGetValue(key, out var value);
                    edges[key] = (value.count + 1, value.direction + (x < y ? 1 : -1));
                }
            }
            foreach (var edge in edges.Values)
                if (edge.count != 2 || edge.direction != 0) throw new InvalidOperationException("Grass blade is not a consistently wound closed surface.");
            if (volume <= 1e-10) throw new InvalidOperationException("Grass blade must have positive enclosed volume.");
        }
    }
}
