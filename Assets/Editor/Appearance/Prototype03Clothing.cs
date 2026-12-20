using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kocp.Appearance.Editor
{
    // Clothes and coverage are authored from the same face labels on the new body.
    // All projection, seam construction and weight transfer are editor-only.
    internal sealed class Prototype03Clothing
    {
        readonly Mesh source;
        readonly Vector3[] p, n;
        readonly BoneWeight[] w;
        readonly int[] triangles, regions;
        readonly int[] welded;
        readonly Dictionary<int, Vector3> directions = new Dictionary<int, Vector3>();
        readonly string[] bones;
        public Prototype03Clothing(Mesh body, string[] boneNames)
        {
            source = body; bones = boneNames; p = body.vertices; n = body.normals; w = body.boneWeights;
            triangles = body.triangles; regions = new int[triangles.Length / 3]; welded = new int[p.Length];
            var weld = new Dictionary<Vector3, int>();
            for (int i = 0; i < p.Length; i++)
            {
                if (!weld.TryGetValue(p[i], out int id)) { id = weld.Count; weld[p[i]] = id; directions[id] = Vector3.zero; }
                welded[i] = id; directions[id] += n[i];
            }
            foreach (var id in directions.Keys.ToArray()) directions[id] = directions[id].normalized;
            for (int face = 0; face < regions.Length; face++)
            {
                var a = p[triangles[face * 3]]; var b = p[triangles[face * 3 + 1]]; var c = p[triangles[face * 3 + 2]];
                var center = (a + b + c) / 3;
                float minX = Mathf.Min(Mathf.Abs(a.x), Mathf.Min(Mathf.Abs(b.x), Mathf.Abs(c.x)));
                if (center.y > 1.34f && Mathf.Abs(center.x) > .195f)
                    regions[face] = (int)(minX >= .7549f ? SurfaceRegion.Skin : Mathf.Abs(center.x) < .36f ? SurfaceRegion.ShortSleeve : SurfaceRegion.LongSleeve);
                else regions[face] = (int)(center.y > 1.731f ? SurfaceRegion.Hair : center.y >= 1.515f ? SurfaceRegion.Skin :
                    center.y >= 1.075f ? SurfaceRegion.Torso : center.y > .865f ? SurfaceRegion.Waist :
                    center.y > .565f ? SurfaceRegion.Thigh : center.y > .26f ? SurfaceRegion.Calf : center.y > .125f ? SurfaceRegion.Ankle : SurfaceRegion.Foot);
            }
        }

        public Mesh Body()
        {
            var g = new AppearanceGeometry(source.bindposes, Enum.GetValues(typeof(SurfaceRegion)).Length);
            for (int face = 0; face < regions.Length; face++)
            {
                int a = triangles[face * 3], b = triangles[face * 3 + 1], c = triangles[face * 3 + 2];
                g.Triangle(p[a], p[b], p[c], w[a], w[b], w[c], regions[face], n[a], n[b], n[c], IsArm(regions[face]));
            }
            var result = g.Finish("Body03_MetricRegions");
            AppearanceBlendShapes.Copy(source, result, triangles);
            return result;
        }

        static bool IsArm(int region) => region == (int)SurfaceRegion.ShortSleeve || region == (int)SurfaceRegion.LongSleeve;

        public Mesh Shell(string name, int mask, float offset, bool footwear = false)
        {
            var g = new AppearanceGeometry(source.bindposes);
            var edges = new Dictionary<(int, int), (int a, int b, int count)>();
            Vector3 Point(int i, float distance)
            {
                var result = p[i] + directions[welded[i]] * distance;
                if (footwear) result.y = Mathf.Max(.001f, result.y);
                return result;
            }
            for (int face = 0; face < regions.Length; face++)
            {
                if ((mask & (1 << regions[face])) == 0) continue;
                int a = triangles[face * 3], b = triangles[face * 3 + 1], c = triangles[face * 3 + 2];
                g.Triangle(Point(a, offset), Point(b, offset), Point(c, offset), w[a], w[b], w[c], 0, n[a], n[b], n[c], IsArm(regions[face]));
                Edge(a, b); Edge(b, c); Edge(c, a);
            }
            foreach (var edge in edges.Values)
            {
                if (edge.count != 1) continue;
                int a = edge.a, b = edge.b;
                Vector3 outerA = Point(a, offset), outerB = Point(b, offset);
                // Overlap the exposed body by 1 mm at openings; visible shell has 3–6 mm thickness.
                Vector3 innerA = Point(a, -.001f), innerB = Point(b, -.001f);
                g.Triangle(outerB, outerA, innerA, w[b], w[a], w[a]);
                g.Triangle(outerB, innerA, innerB, w[b], w[a], w[b]);
            }
            return g.Finish(name);
            void Edge(int a, int b)
            {
                int x = welded[a], y = welded[b]; var key = x < y ? (x, y) : (y, x);
                if (edges.TryGetValue(key, out var edge)) edges[key] = (edge.a, edge.b, edge.count + 1);
                else edges[key] = (a, b, 1);
            }
        }

        public Mesh Shoes(int mask)
        {
            var shell = Shell("Shoe03_Surface", mask, .004f, true);
            var g = new AppearanceGeometry(source.bindposes, 2) { CurrentGroup = 1 };
            foreach (int sign in new[] { -1, 1 })
            {
                int foot = Array.IndexOf(bones, "Foot_" + (sign > 0 ? "L" : "R"));
                int toe = Array.IndexOf(bones, "Toes_" + (sign > 0 ? "L" : "R"));
                BoneWeight Weight(Vector3 position)
                {
                    float t = Mathf.Clamp01((position.z - .12f) / .08f);
                    return new BoneWeight { boneIndex0 = foot, weight0 = 1 - t, boneIndex1 = toe, weight1 = t };
                }
                g.BeveledBox(new Vector3(sign * .112f, .013f, .075f), new Vector3(.108f, .022f, .26f), .005f, Weight);
            }
            var sole = g.Finish("Shoe03_Soles");
            var result = Merge("Shoes03", shell, sole);
            UnityEngine.Object.DestroyImmediate(shell); UnityEngine.Object.DestroyImmediate(sole);
            return result;
        }

        public Mesh Merge(string name, params Mesh[] meshes)
        {
            int groups = 1;
            foreach (var mesh in meshes) groups = Math.Max(groups, mesh.subMeshCount);
            var g = new AppearanceGeometry(source.bindposes, groups);
            foreach (var mesh in meshes)
            {
                var vertices = mesh.vertices; var normals = mesh.normals; var skin = mesh.boneWeights;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var indices = mesh.GetTriangles(sub);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        bool arm = Mathf.Abs((vertices[a].x + vertices[b].x + vertices[c].x) / 3) > .20f && (vertices[a].y + vertices[b].y + vertices[c].y) / 3 > 1.3f;
                        g.Triangle(vertices[a], vertices[b], vertices[c], skin[a], skin[b], skin[c], sub, normals[a], normals[b], normals[c], arm);
                    }
                }
            }
            return g.Finish(name);
        }

        public Mesh Headwear(Mesh generated, bool helmet)
        {
            // Refit the existing procedural recipe around its wearing plane, not its object origin.
            var vertices = generated.vertices; var uv = generated.uv;
            var pivot = new Vector3(0, helmet ? 1.675f : 1.724f, -.008f);
            const float scale = .80f;
            for (int i = 0; i < vertices.Length; i++) { vertices[i] = pivot + (vertices[i] - pivot) * scale; uv[i] *= scale; }
            generated.vertices = vertices; generated.uv = uv; generated.RecalculateBounds();
            generated.name = helmet ? "Helmet03" : "Cap03";
            AppearanceGeometry.ValidateMetricUV(generated);
            return generated;
        }
    }
}
