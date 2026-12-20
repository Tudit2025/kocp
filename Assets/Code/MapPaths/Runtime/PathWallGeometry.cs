using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kocp.MapPaths
{
    public static class PathWallGeometry
    {
        public struct Frame
        {
            public Vector3 position, tangent;
            public Frame(Vector3 p, Vector3 t) { position = p; tangent = t; }
        }
        public sealed class Part
        {
            public string name;
            public Mesh mesh;
            public bool trim;
        }
        public sealed class Result : IDisposable
        {
            public readonly List<Part> parts = new List<Part>();
            public readonly List<Vector3> pivots = new List<Vector3>();
            public readonly List<Frame> centerline = new List<Frame>();
            public int reducedRadii;
            public void Dispose()
            {
                foreach (var p in parts) if (p.mesh) UnityEngine.Object.DestroyImmediate(p.mesh);
                parts.Clear();
            }
        }
        const float Epsilon = .00001f;
        static Vector3 Left(Vector3 t) => new Vector3(-t.z, 0, t.x);
        static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static Vector3 Rotate(Vector3 v, float angle) => new Vector3(v.x * Mathf.Cos(angle) - v.z * Mathf.Sin(angle), 0, v.x * Mathf.Sin(angle) + v.z * Mathf.Cos(angle));

        public static Result Build(Vector3[] points, bool closed, PathWallProfile profile, float heightOverride = 0, float horizontalScale = 1)
        {
            if (!profile) throw new ArgumentException("A wall profile is required.");
            float height = heightOverride > 0 ? heightOverride : profile.height;
            float width = profile.width * horizontalScale;
            float copingWidth = (profile.width + 2 * profile.copingOverhang) * horizontalScale;
            float pierRadius = profile.pierRadius * horizontalScale;
            float envelopeWidth = Mathf.Max(copingWidth, width + 2 * Mathf.Max(profile.plinthOverhang, profile.beltOverhang) * horizontalScale);
            if (new[] { heightOverride, height, width, copingWidth, pierRadius, horizontalScale, profile.bendRadius, profile.arcStepDegrees, profile.copingHeight }.Any(v => !Finite(v)) ||
                heightOverride < 0 || horizontalScale <= 0 || width <= 0 || copingWidth < width || profile.copingHeight <= 0 || height <= profile.copingHeight + .05f || profile.arcStepDegrees < 1 || profile.arcStepDegrees > 20 || profile.bendRadius <= 0)
                throw new ArgumentException("Invalid wall dimensions, height or arc sampling step.");
            if (new[] {profile.plinthHeight, profile.plinthOverhang, profile.beltHeight, profile.beltElevation, profile.beltOverhang, profile.edgeBevel}.Any(v => !Finite(v) || v < 0) ||
                profile.plinthHeight >= height - profile.copingHeight || (profile.beltHeight > 0 && (profile.beltElevation <= profile.plinthHeight || profile.beltElevation + profile.beltHeight >= height - profile.copingHeight)))
                throw new ArgumentException("Wall height must accommodate its plinth, belt and coping.");
            Validate(points, closed, envelopeWidth);
            var result = new Result();
            try
            {
                if (profile.corner == PathWallCorner.Rounded)
                {
                    result.centerline.AddRange(Round(points, closed, profile.bendRadius * horizontalScale, envelopeWidth, profile.arcStepDegrees, result));
                    // Sampling can introduce contacts absent from the source polyline.
                    Validate(result.centerline.Select(f => f.position).ToArray(), closed, copingWidth, false);
                    AddLayers(result, "", result.centerline, closed, profile, height, horizontalScale);
                }
                else
                {
                    if (pierRadius <= envelopeWidth * .55f) throw new ArgumentException("Pivot pier radius must exceed half the largest trim width with clearance.");
                    int count = points.Length;
                    var piers = new bool[count];
                    for (int i = 0; i < count; i++)
                    {
                        if (!closed && (i == 0 || i == count - 1)) continue;
                        Vector3 incoming = (points[i] - points[(i + count - 1) % count]).normalized;
                        Vector3 outgoing = (points[(i + 1) % count] - points[i]).normalized;
                        piers[i] = Vector3.Dot(incoming, outgoing) < .99999f;
                        if (!piers[i]) continue;
                        float halfTurnCos = Mathf.Sqrt((1 + Vector3.Dot(incoming, outgoing)) * .5f);
                        if (pierRadius * halfTurnCos <= envelopeWidth * .5f + .008f * horizontalScale)
                            throw new ArgumentException("Corner " + i + " needs a larger pivot pier radius to keep adjoining walls separate.");
                        result.pivots.Add(points[i]);
                        AddPier(result, "Pivot_" + i, points[i], pierRadius, height, profile.copingHeight);
                    }
                    // A slight embed seals the full rectangular end inside the circular shaft.
                    float trim = Mathf.Sqrt(pierRadius * pierRadius - envelopeWidth * envelopeWidth * .25f) - .008f * horizontalScale;
                    int segments = closed ? count : count - 1;
                    for (int i = 0; i < segments; i++)
                    {
                        int j = (i + 1) % count;
                        Vector3 d = (points[j] - points[i]).normalized;
                        float start = piers[i] ? trim : 0, end = piers[j] ? trim : 0;
                        float required = piers[i] && piers[j] ? Mathf.Max(start + end, pierRadius * 2.26f) : start + end;
                        if (Vector3.Distance(points[i], points[j]) <= required + .02f)
                            throw new ArgumentException("Segment " + i + " is too short for the pivot piers.");
                        var frames = new List<Frame> { new Frame(points[i] + d * start, d), new Frame(points[j] - d * end, d) };
                        AddLayers(result, "_" + i, frames, false, profile, height, horizontalScale);
                    }
                }
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        static void Validate(Vector3[] points, bool closed, float width, bool checkTurns = true)
        {
            if (points == null || points.Length < (closed ? 3 : 2)) throw new ArgumentException("Insufficient path vertices.");
            for (int i = 0; i < points.Length; i++)
                if (!Finite(points[i].x) || !Finite(points[i].y) || !Finite(points[i].z) || Mathf.Abs(points[i].y - points[0].y) > .0001f)
                    throw new ArgumentException("Path vertices must be finite and share one elevation.");
            int edges = closed ? points.Length : points.Length - 1;
            for (int i = 0; i < edges; i++)
            {
                Vector3 a = points[i], b = points[(i + 1) % points.Length];
                if (Vector3.Distance(a, b) < .0001f) throw new ArgumentException("Duplicate path vertex at edge " + i);
                if (checkTurns && (closed || i < edges - 1))
                {
                    Vector3 next = points[(i + 2) % points.Length];
                    if (Vector3.Dot((b - a).normalized, (next - b).normalized) < -.985f)
                        throw new ArgumentException("Path reversal at edge " + i + " requires a separate junction.");
                }
                for (int j = i + 2; j < edges; j++)
                {
                    if (closed && i == 0 && j == edges - 1) continue;
                    Vector3 c = points[j], d = points[(j + 1) % points.Length];
                    float abC = Cross(b - a, c - a), abD = Cross(b - a, d - a);
                    float cdA = Cross(d - c, a - c), cdB = Cross(d - c, b - c);
                    bool crosses = abC * abD < 0 && cdA * cdB < 0;
                    float distance = Mathf.Min(PointDistance(a, c, d), PointDistance(b, c, d), PointDistance(c, a, b), PointDistance(d, a, b));
                    // On finely sampled curves nearby edges are expected. Their intersections are not.
                    if (crosses || distance < (checkTurns ? width : Epsilon)) throw new ArgumentException("Path intersects or has insufficient clearance between edges " + i + " and " + j);
                }
            }
        }
        static float PointDistance(Vector3 p, Vector3 a, Vector3 b) => Vector3.Distance(p, a + (b - a) * Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude));

        static List<Frame> Round(Vector3[] points, bool closed, float radius, float width, float stepDegrees, Result report)
        {
            var frames = new List<Frame>();
            for (int i = 0; i < points.Length; i++)
            {
                if (!closed && i == 0) { frames.Add(new Frame(points[i], (points[1] - points[0]).normalized)); continue; }
                if (!closed && i == points.Length - 1) { frames.Add(new Frame(points[i], (points[i] - points[i - 1]).normalized)); continue; }
                Vector3 before = points[(i + points.Length - 1) % points.Length], after = points[(i + 1) % points.Length];
                Vector3 incoming = (points[i] - before).normalized, outgoing = (after - points[i]).normalized;
                float angle = Mathf.Atan2(Cross(incoming, outgoing), Vector3.Dot(incoming, outgoing));
                if (Mathf.Abs(angle) < .0001f) { frames.Add(new Frame(points[i], incoming)); continue; }
                float tan = Mathf.Tan(Mathf.Abs(angle) * .5f);
                float actual = Mathf.Min(radius, .45f * Mathf.Min(Vector3.Distance(before, points[i]), Vector3.Distance(after, points[i])) / tan);
                if (actual <= width * .55f) throw new ArgumentException("Corner " + i + " cannot fit a smooth bend wider than its wall. Increase segment length or use PivotPier.");
                if (actual < radius - Epsilon) report.reducedRadii++;
                Vector3 start = points[i] - incoming * (actual * tan);
                Vector3 center = start + Left(incoming) * (Mathf.Sign(angle) * actual);
                int steps = Mathf.CeilToInt(Mathf.Abs(angle) * Mathf.Rad2Deg / stepDegrees);
                for (int k = 0; k <= steps; k++)
                {
                    float rotation = angle * k / steps;
                    frames.Add(new Frame(center + Rotate(start - center, rotation), Rotate(incoming, rotation)));
                }
            }
            return frames;
        }

        sealed class MeshWriter
        {
            readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> indices = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 na, Vector3 nb)
            {
                int index = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud }); normals.AddRange(new[] { na, nb, nb, na });
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb) > 0) indices.AddRange(new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
                else indices.AddRange(new[] { index, index + 2, index + 1, index, index + 3, index + 2 });
            }
            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents(); return mesh;
            }
        }
        static void AddSweep(Result result, string name, List<Frame> path, bool closed, float width, float bottom, float top, bool trim)
        {
            var writer = new MeshWriter();
            float leftU = 0, rightU = 0;
            int edges = closed ? path.Count : path.Count - 1;
            for (int i = 0; i < edges; i++)
            {
                Frame a = path[i], b = path[(i + 1) % path.Count];
                Vector3 na = Left(a.tangent), nb = Left(b.tangent);
                Vector3 al = a.position + na * width * .5f, ar = a.position - na * width * .5f;
                Vector3 bl = b.position + nb * width * .5f, br = b.position - nb * width * .5f;
                float nextLeft = leftU + Vector3.Distance(al, bl), nextRight = rightU + Vector3.Distance(ar, br);
                Vector3 up0 = Vector3.up * bottom, up1 = Vector3.up * top;
                writer.Quad(al + up0, bl + up0, bl + up1, al + up1, new Vector2(leftU, bottom), new Vector2(nextLeft, bottom), new Vector2(nextLeft, top), new Vector2(leftU, top), na, nb);
                writer.Quad(ar + up0, br + up0, br + up1, ar + up1, new Vector2(rightU, bottom), new Vector2(nextRight, bottom), new Vector2(nextRight, top), new Vector2(rightU, top), -na, -nb);
                writer.Quad(al + up1, bl + up1, br + up1, ar + up1, Planar(al), Planar(bl), Planar(br), Planar(ar), Vector3.up, Vector3.up);
                writer.Quad(al + up0, bl + up0, br + up0, ar + up0, Planar(al), Planar(bl), Planar(br), Planar(ar), Vector3.down, Vector3.down);
                leftU = nextLeft; rightU = nextRight;
            }
            if (!closed)
            {
                foreach (int i in new[] { 0, path.Count - 1 })
                {
                    Frame f = path[i]; Vector3 n = Left(f.tangent), a = f.position + n * width * .5f, b = f.position - n * width * .5f;
                    Vector3 normal = f.tangent * (i == 0 ? -1 : 1);
                    writer.Quad(a + Vector3.up * bottom, b + Vector3.up * bottom, b + Vector3.up * top, a + Vector3.up * top,
                        new Vector2(0, bottom), new Vector2(width, bottom), new Vector2(width, top), new Vector2(0, top), normal, normal);
                }
            }
            result.parts.Add(new Part { name = name, trim = trim, mesh = writer.Finish(name) });
        }
        static Vector2 Planar(Vector3 p) => new Vector2(p.x, p.z);
        static void AddLayers(Result result, string suffix, List<Frame> path, bool closed, PathWallProfile profile, float height, float scale)
        {
            using (var layers = new Result())
            {
                float top = height - profile.copingHeight;
                if (profile.beltHeight > 0)
                {
                    AddSweep(layers, "Lower", path, closed, profile.width * scale, profile.plinthHeight, profile.beltElevation, false);
                    AddSweep(layers, "Upper", path, closed, profile.width * scale, profile.beltElevation + profile.beltHeight, top, false);
                    AddTrim(layers, path, closed, (profile.width + 2 * profile.beltOverhang) * scale, profile.beltElevation, profile.beltElevation + profile.beltHeight, profile.edgeBevel * scale);
                }
                else AddSweep(layers, "Body", path, closed, profile.width * scale, profile.plinthHeight, top, false);
                if (profile.plinthHeight > 0) AddTrim(layers, path, closed, (profile.width + 2 * profile.plinthOverhang) * scale, 0, profile.plinthHeight, profile.edgeBevel * scale);
                AddTrim(layers, path, closed, (profile.width + 2 * profile.copingOverhang) * scale, top, height, profile.edgeBevel * scale);
                foreach (bool trim in new[] { false, true })
                {
                    string name = (trim ? "Coping" : "Wall") + suffix;
                    var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(layers.parts.Where(p => p.trim == trim).Select(p => new CombineInstance { mesh = p.mesh, transform = Matrix4x4.identity }).ToArray(), true, false);
                    mesh.RecalculateBounds(); result.parts.Add(new Part { name = name, trim = trim, mesh = mesh });
                }
            }
        }
        static void AddTrim(Result result, List<Frame> path, bool closed, float width, float bottom, float top, float bevel)
        {
            if (bevel <= 0) { AddSweep(result, "Trim", path, closed, width, bottom, top, true); return; }
            bevel = Mathf.Min(bevel, width * .2f, (top - bottom) * .2f);
            float half = width / 2;
            var section = new[] { new Vector2(-half + bevel, bottom), new Vector2(half - bevel, bottom), new Vector2(half, bottom + bevel), new Vector2(half, top - bevel), new Vector2(half - bevel, top), new Vector2(-half + bevel, top), new Vector2(-half, top - bevel), new Vector2(-half, bottom + bevel) };
            var writer = new MeshWriter(); var distance = new float[8];
            Vector3 At(Frame frame, Vector2 p) => frame.position + Left(frame.tangent) * p.x + Vector3.up * p.y;
            int edges = closed ? path.Count : path.Count - 1;
            for (int i = 0; i < edges; i++)
            {
                Frame a = path[i], b = path[(i + 1) % path.Count]; var next = new float[8];
                for (int j = 0; j < 8; j++) next[j] = distance[j] + Vector3.Distance(At(a, section[j]), At(b, section[j]));
                for (int j = 0; j < 8; j++)
                {
                    int k = (j + 1) % 8; Vector2 delta = section[k] - section[j]; float length = delta.magnitude;
                    Vector3 na = (Left(a.tangent) * delta.y - Vector3.up * delta.x).normalized;
                    Vector3 nb = (Left(b.tangent) * delta.y - Vector3.up * delta.x).normalized;
                    writer.Quad(At(a, section[j]), At(b, section[j]), At(b, section[k]), At(a, section[k]), new Vector2(distance[j], 0), new Vector2(next[j], 0), new Vector2(next[k], length), new Vector2(distance[k], length), na, nb);
                }
                distance = next;
            }
            if (!closed) foreach (int end in new[] { 0, path.Count - 1 })
            {
                var center = new Vector2(0, (bottom + top) / 2); var f = path[end]; Vector3 normal = f.tangent * (end == 0 ? -1 : 1);
                for (int j = 0; j < 8; j += 2)
                {
                    var a = section[j]; var b = section[(j + 1) % 8]; var c = section[(j + 2) % 8];
                    writer.Quad(At(f, center), At(f, a), At(f, b), At(f, c), center, a, b, c, normal, normal);
                }
            }
            result.parts.Add(new Part { name = "Trim", trim = true, mesh = writer.Finish("Trim") });
        }
        static void AddPier(Result result, string name, Vector3 origin, float radius, float height, float coping)
        {
            // A round shaft is the rotation axis; collars make the joint legible from above.
            AddCylinder(result, name + "_Shaft", origin, radius, 0, height, true);
            AddCylinder(result, name + "_Foot", origin, radius * 1.13f, 0, .12f, true);
            AddCylinder(result, name + "_Capital", origin, radius * 1.13f, height - coping * .25f, height + coping * .55f, true);
        }
        static void AddCylinder(Result result, string name, Vector3 origin, float radius, float bottom, float top, bool trim)
        {
            // A narrow bevel ring is modeled at each end. Caps are concentric quads to avoid singular UV triangles.
            var writer = new MeshWriter(); const int count = 32;
            float bevel = Mathf.Min(.025f, (top - bottom) * .2f);
            float[] rs = { radius - bevel, radius, radius, radius - bevel };
            float[] ys = { bottom, bottom + bevel, top - bevel, top };
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < count; i++)
                {
                    float a = i * 2 * Mathf.PI / count, b = (i + 1) * 2 * Mathf.PI / count;
                    Vector3 na = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), nb = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    Vector3 slope = ring == 0 ? Vector3.down : ring == 2 ? Vector3.up : Vector3.zero;
                    writer.Quad(origin + na * rs[ring] + Vector3.up * ys[ring], origin + nb * rs[ring] + Vector3.up * ys[ring], origin + nb * rs[ring + 1] + Vector3.up * ys[ring + 1], origin + na * rs[ring + 1] + Vector3.up * ys[ring + 1],
                        new Vector2(a * radius, ys[ring]), new Vector2(b * radius, ys[ring]), new Vector2(b * radius, ys[ring + 1]), new Vector2(a * radius, ys[ring + 1]), (na + slope).normalized, (nb + slope).normalized);
                }
            // A disk can be partitioned into nondegenerate quads from pairs of rim edges.
            foreach (int end in new[] { 0, 3 })
                for (int i = 0; i < count; i += 2)
                {
                    Vector3 a = origin + Rotate(Vector3.right * rs[end], i * 2 * Mathf.PI / count);
                    Vector3 b = origin + Rotate(Vector3.right * rs[end], (i + 1) * 2 * Mathf.PI / count);
                    Vector3 c = origin + Rotate(Vector3.right * rs[end], (i + 2) * 2 * Mathf.PI / count);
                    Vector3 y = Vector3.up * ys[end], normal = end == 0 ? Vector3.down : Vector3.up;
                    writer.Quad(origin + y, a + y, b + y, c + y, Planar(origin), Planar(a), Planar(b), Planar(c), normal, normal);
                }
            result.parts.Add(new Part { name = name, trim = trim, mesh = writer.Finish(name) });
        }
    }
}
