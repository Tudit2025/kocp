using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    // Closed geometric litter; every face uses an existing library material.
    // Dimensions are authored in metres, then translated to a centred ground pivot.
    public static class ScenePropDebris
    {
        sealed class Shell
        {
            public string material;
            public string faceMaterial;
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<int> triangles = new List<int>();
            public readonly List<string> faceMaterials = new List<string>();
            public void Tri(int a, int b, int c) { if (a != b && b != c && c != a) { triangles.AddRange(new[] { a, b, c }); faceMaterials.Add(faceMaterial ?? material); } }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        }

        sealed class Model
        {
            readonly List<Shell> shells = new List<Shell>();
            public void Add(Shell shell, Vector3 offset = default, Vector3 euler = default)
            {
                Quaternion rotation = Quaternion.Euler(euler);
                for (int i = 0; i < shell.vertices.Count; i++) shell.vertices[i] = offset + rotation * shell.vertices[i];
                var edges = new Dictionary<(int, int), (int count, int winding)>();
                double volume = 0;
                for (int i = 0; i < shell.triangles.Count; i += 3)
                {
                    int a = shell.triangles[i], b = shell.triangles[i + 1], c = shell.triangles[i + 2];
                    Vector3 x = shell.vertices[a], y = shell.vertices[b], z = shell.vertices[c];
                    if (Vector3.Cross(y - x, z - x).sqrMagnitude < 1e-18f) throw new InvalidOperationException("Degenerate debris face: " + shell.material);
                    volume += Vector3.Dot(x, Vector3.Cross(y, z)) / 6.0;
                    foreach (var pair in new[] { (a, b), (b, c), (c, a) })
                    {
                        var key = (Math.Min(pair.Item1, pair.Item2), Math.Max(pair.Item1, pair.Item2));
                        edges.TryGetValue(key, out var value);
                        edges[key] = (value.count + 1, value.winding + (pair.Item1 < pair.Item2 ? 1 : -1));
                    }
                }
                if (edges.Values.Any(e => e.count != 2 || e.winding != 0)) throw new InvalidOperationException("Open or inconsistent debris shell: " + shell.material);
                if (Math.Abs(volume) < 1e-13) throw new InvalidOperationException("Zero-volume debris shell: " + shell.material);
                if (volume < 0)
                    for (int i = 0; i < shell.triangles.Count; i += 3)
                    { int swap = shell.triangles[i + 1]; shell.triangles[i + 1] = shell.triangles[i + 2]; shell.triangles[i + 2] = swap; }
                shells.Add(shell);
            }
            public void Emit(ScenePropGeometry geometry)
            {
                Vector3 min = shells[0].vertices[0], max = min;
                foreach (Vector3 p in shells.SelectMany(s => s.vertices)) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                Vector3 pivot = new Vector3((min.x + max.x) * .5f, min.y, (min.z + max.z) * .5f);
                foreach (Shell shell in shells)
                    foreach (string material in shell.faceMaterials.Distinct())
                    {
                        int[] indices = Enumerable.Range(0, shell.faceMaterials.Count).Where(i => shell.faceMaterials[i] == material)
                            .SelectMany(i => shell.triangles.Skip(i * 3).Take(3)).ToArray();
                        geometry.Raw(shell.vertices.Select(p => p - pivot).ToArray(), indices, material, false);
                    }
            }
        }

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static float Noise(int x, int z, int seed) => Mathf.Sin(x * 5.31f + z * 9.17f + seed * 1.73f);

        // Folded sheet with separate front/back surfaces and a stitched perimeter.
        static Shell Sheet(float width, float depth, int nx, int nz, float thickness, float fold, int seed, string material)
        {
            var s = new Shell { material = material };
            for (int side = 0; side < 2; side++)
                for (int z = 0; z <= nz; z++) for (int x = 0; x <= nx; x++)
                {
                    float u = x / (float)nx, v = z / (float)nz;
                    float px = (u - .5f) * width, pz = (v - .5f) * depth;
                    if (x == 0 || x == nx) px += width * .055f * Noise(x, z, seed);
                    if (z == 0 || z == nz) pz += depth * .065f * Noise(z, x, seed + 2);
                    float y = fold * (.35f + .14f * Noise(x, z, seed) + .65f * Mathf.Abs(u - .48f) + .12f * Mathf.Sin(v * Mathf.PI));
                    s.vertices.Add(P(px, y + (side == 0 ? thickness : 0), pz));
                }
            int count = (nx + 1) * (nz + 1);
            for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + 1, d = a + nx + 1, c = d + 1;
                s.Quad(a, d, c, b); s.Quad(a + count, b + count, c + count, d + count);
            }
            var border = new List<int>();
            for (int x = 0; x <= nx; x++) border.Add(x);
            for (int z = 1; z <= nz; z++) border.Add(z * (nx + 1) + nx);
            for (int x = nx - 1; x >= 0; x--) border.Add(nz * (nx + 1) + x);
            for (int z = nz - 1; z > 0; z--) border.Add(z * (nx + 1));
            for (int i = 0; i < border.Count; i++)
            { int a = border[i], b = border[(i + 1) % border.Count]; s.Quad(a, b, b + count, a + count); }
            return s;
        }

        static Shell Lump(Vector3 size, int seed, string material, int segments = 12, int rings = 5)
        {
            var s = new Shell { material = material };
            s.vertices.Add(P(0, size.y * .5f, 0));
            for (int j = 1; j < rings; j++) for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments + (j % 2) * .13f, theta = j * Mathf.PI / rings;
                float radius = 1 + .19f * Noise(i, j, seed);
                s.vertices.Add(Vector3.Scale(P(Mathf.Sin(theta) * Mathf.Cos(a), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(a)), size) * (.5f * radius));
            }
            int bottom = s.vertices.Count; s.vertices.Add(P(.03f * size.x, -size.y * .5f, 0));
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                s.Tri(0, 1 + i, 1 + next);
                for (int j = 0; j < rings - 2; j++)
                { int a = 1 + j * segments + i, b = 1 + j * segments + next; s.Quad(a, a + segments, b + segments, b); }
                int start = 1 + (rings - 2) * segments;
                s.Tri(bottom, start + next, start + i);
            }
            return s;
        }

        // Radial profile includes centre vertices for real closed bottoms and hollow mouths.
        static Shell Lathe(Vector2[] profile, int segments, string material, Func<Vector3, int, int, Vector3> deform = null, Func<int, string> bandMaterial = null)
        {
            var s = new Shell { material = material }; var starts = new List<int>();
            for (int j = 0; j < profile.Length; j++)
            {
                starts.Add(s.vertices.Count);
                int count = profile[j].x == 0 ? 1 : segments;
                for (int i = 0; i < count; i++)
                {
                    float a = i * Mathf.PI * 2 / segments;
                    Vector3 point = P(profile[j].x * Mathf.Cos(a), profile[j].y, profile[j].x * Mathf.Sin(a));
                    s.vertices.Add(deform == null ? point : deform(point, j, i));
                }
            }
            int Id(int ring, int side) => starts[ring] + (profile[ring].x == 0 ? 0 : side % segments);
            for (int j = 0; j < profile.Length - 1; j++)
            {
                s.faceMaterial = bandMaterial == null ? material : bandMaterial(j);
                for (int i = 0; i < segments; i++) s.Quad(Id(j, i), Id(j + 1, i), Id(j + 1, i + 1), Id(j, i + 1));
            }
            return s;
        }

        static Shell Tube(Vector3[] path, float radius, string material, bool loop = false, int sides = 6)
        {
            var s = new Shell { material = material };
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 previous = path[loop ? (i + path.Length - 1) % path.Length : Math.Max(0, i - 1)];
                Vector3 next = path[loop ? (i + 1) % path.Length : Math.Min(path.Length - 1, i + 1)];
                Vector3 tangent = (next - previous).normalized;
                Vector3 u = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > .95f ? Vector3.right : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(tangent, u).normalized;
                for (int j = 0; j < sides; j++)
                { float a = j * Mathf.PI * 2 / sides; s.vertices.Add(path[i] + radius * (Mathf.Cos(a) * u + Mathf.Sin(a) * v)); }
            }
            for (int i = 0; i < (loop ? path.Length : path.Length - 1); i++) for (int j = 0; j < sides; j++)
            { int k = (i + 1) % path.Length, q = (j + 1) % sides; s.Quad(i * sides + j, k * sides + j, k * sides + q, i * sides + q); }
            if (!loop)
            {
                int start = s.vertices.Count; s.vertices.Add(path[0]); int end = s.vertices.Count; s.vertices.Add(path[path.Length - 1]);
                for (int j = 0; j < sides; j++) { int q = (j + 1) % sides; s.Tri(start, j, q); s.Tri(end, (path.Length - 1) * sides + q, (path.Length - 1) * sides + j); }
            }
            return s;
        }

        static Vector3[] Loop(float rx, float rz, float y, int count, int seed = 0)
        {
            return Enumerable.Range(0, count).Select(i =>
            { float a = i * Mathf.PI * 2 / count; return P(rx * Mathf.Cos(a) * (1 + .05f * Mathf.Sin(3 * a + seed)), y + .002f * Mathf.Sin(a * 2), rz * Mathf.Sin(a)); }).ToArray();
        }

        public static void Build(ScenePropGeometry geometry, string id, string variant)
        {
            var model = new Model();
            switch (id)
            {
                case "debris_paper": Paper(model, variant); break;
                case "debris_soft": Soft(model, variant); break;
                case "debris_container": Container(model, variant); break;
                case "debris_wood": Wood(model, variant); break;
                case "debris_metal": Metal(model, variant); break;
                case "debris_residue": Residue(model, variant); break;
                default: throw new ArgumentException("Unknown debris asset " + id);
            }
            model.Emit(geometry);
        }

        static void Paper(Model m, string v)
        {
            if (v == "FlatA" || v == "FlatB")
                m.Add(Sheet(v == "FlatA" ? .22f : .16f, v == "FlatA" ? .16f : .25f, 4, 3, .0008f, v == "FlatA" ? .009f : .019f, v == "FlatA" ? 11 : 27, "Cloth_Ivory"));
            else if (v == "Cardboard")
            {
                m.Add(Sheet(.38f, .29f, 5, 4, .004f, .026f, 44, "Tactical_Sand"));
                m.Add(Sheet(.10f, .12f, 2, 2, .003f, .004f, 4, "Tactical_Sand"), P(.17f, .049f, .045f), P(0, 5, 32));
            }
            else if (v == "CrumpledA" || v == "CrumpledB")
            {
                bool a = v == "CrumpledA";
                m.Add(Lump(a ? P(.11f, .08f, .10f) : P(.14f, .065f, .105f), a ? 17 : 32, "Cloth_Ivory", 10, 5));
                m.Add(Sheet(.045f, .055f, 2, 2, .0008f, .012f, 16, "Cloth_Ivory"), P(.03f, .021f, .015f), P(12, 25, -42));
            }
            else throw new ArgumentException(v);
        }

        static void Soft(Model m, string v)
        {
            if (v == "BagIvory" || v == "BagBlack")
            {
                string material = v == "BagIvory" ? "Polymer_Ivory" : "Polymer_Black";
                m.Add(Sheet(.23f, .25f, 5, 5, .0015f, .025f, v == "BagIvory" ? 73 : 94, material));
                foreach (float x in new[] { -.070f, .070f })
                {
                    var path = Loop(.030f, .065f, .022f, 18).Select(p => p + P(x, 0, .133f)).ToArray();
                    m.Add(Tube(path, .007f, material, true, 4));
                }
            }
            else if (v == "Wrapper")
            {
                m.Add(Sheet(.14f, .105f, 4, 4, .0012f, .013f, 39, "Polymer_Olive"));
                m.Add(Sheet(.018f, .104f, 1, 4, .0012f, .007f, 23, "Polymer_Ivory"), P(-.070f, .008f, 0), P(0, 0, 17));
                m.Add(Sheet(.017f, .103f, 1, 4, .0012f, .008f, 53, "Polymer_Ivory"), P(.067f, .008f, 0), P(0, 0, -12));
            }
            else if (v == "Rag")
            {
                m.Add(Sheet(.29f, .24f, 5, 5, .003f, .042f, 17, "Cloth_Grey"));
                for (int i = 0; i < 5; i++)
                    m.Add(Sheet(.012f, .045f, 1, 2, .0015f, .008f, i + 3, "Cloth_Grey"), P(-.10f + i * .044f, .026f, -.13f), P(0, i * 7 - 14, 0));
            }
            else throw new ArgumentException(v);
        }

        static Vector2 R(float radius, float y) => new Vector2(radius, y);
        static void Container(Model m, string v)
        {
            if (v == "CanRed" || v == "CanSilver")
            {
                bool red = v == "CanRed"; float h = red ? .108f : .073f;
                Vector3 angle = P(0, 0, red ? 82 : 69);
                var profile = new[] { R(0, 0), R(.029f, 0), R(.033f, .005f), R(.032f, .013f), R(.032f, h * .32f), R(.034f, h * .48f), R(.030f, h * .65f), R(.031f, h - .012f), R(.032f, h - .004f), R(.029f, h), R(0, h) };
                Vector3 Deform(Vector3 p, int j, int i)
                {
                    float a = Mathf.Atan2(p.z, p.x), pinch = Mathf.Sin(Mathf.PI * Mathf.Clamp01(p.y / h));
                    p.x *= 1 - .58f * pinch * Mathf.Max(0, Mathf.Cos(a - (red ? .3f : 1.2f)));
                    p.z *= (red ? .84f : .61f) - .17f * pinch;
                    p.x += .003f * pinch;
                    p.y += .004f * pinch * Mathf.Sin(a * 3 + .7f);
                    return p;
                }
                string body = red ? "PaintedMetal_Red" : "Metal_Silver";
                m.Add(Lathe(profile, 24, body, Deform, band => band <= 1 || band >= profile.Length - 3 ? "Metal_Silver" : body), default, angle);
                // Rolled rims and a real raised ring pull, with no printed logo.
                foreach (float y in new[] { .002f, h - .002f }) m.Add(Tube(Loop(.0305f, .0305f, y, 24).Select((p, i) => Deform(p, 0, i)).ToArray(), .0017f, "Metal_Silver", true), default, angle);
                m.Add(Tube(Loop(.0075f, .012f, h + .002f, 16).Select((p, i) => Deform(p, 0, i)).ToArray(), .0016f, "Metal_Silver", true), default, angle);
            }
            else if (v == "BottleIvory" || v == "BottleOlive")
            {
                string body = v == "BottleIvory" ? "Polymer_Ivory" : "Polymer_Olive";
                Vector3 angle = P(0, 0, 90);
                var profile = new[] { R(0, 0), R(.025f, 0), R(.032f, .008f), R(.032f, .018f), R(.030f, .024f), R(.032f, .030f), R(.031f, .062f), R(.029f, .069f), R(.031f, .077f), R(.031f, .12f), R(.029f, .14f), R(.024f, .157f), R(.013f, .176f), R(.012f, .19f), R(0, .19f) };
                m.Add(Lathe(profile, 24, body, (p, j, i) =>
                { float dent = Mathf.Sin(Mathf.PI * Mathf.Clamp01((p.y - .03f) / .12f)); p.z *= 1 - .26f * dent; p.x += .003f * dent * Mathf.Sin(i * .6f); return p; }), default, angle);
                m.Add(Lathe(new[] { R(0, .189f), R(.014f, .189f), R(.015f, .192f), R(.015f, .202f), R(.013f, .205f), R(0, .205f) }, 24, "Polymer_Black"), default, angle);
            }
            else if (v == "Cup")
            {
                var profile = new[] { R(0, 0), R(.025f, 0), R(.026f, .004f), R(.041f, .086f), R(.039f, .087f), R(.023f, .007f), R(0, .007f) };
                m.Add(Lathe(profile, 24, "Cloth_Ivory", (p, j, i) =>
                { p.x *= .78f; if (j == 3 || j == 4) p.y -= i > 5 && i < 10 ? .016f : .003f * Mathf.Sin(i); return p; }), default, P(14, 0, 76));
            }
            else throw new ArgumentException(v);
        }

        static void Wood(Model m, string v)
        {
            if (v == "PlankA" || v == "PlankB")
            {
                bool a = v == "PlankA";
                m.Add(Sheet(a ? .42f : .31f, a ? .085f : .12f, 6, 2, .018f, .004f, a ? 17 : 37, a ? "Wood_Natural" : "Wood_Dark"));
                m.Add(Sheet(.09f, .024f, 3, 1, .008f, .007f, 41, "Wood_Natural"), P(a ? .195f : .14f, .010f, .017f), P(0, 13, 0));
            }
            else if (v == "Splinters")
            {
                for (int i = 0; i < 6; i++)
                    m.Add(Sheet(.065f + .007f * i, .009f + .002f * (i % 3), 3, 1, .003f, .005f, i + 9, i % 2 == 0 ? "Wood_Natural" : "Wood_Dark"),
                        P(.075f * Mathf.Sin(i * 3), .004f * (i % 2), .065f * Mathf.Cos(i * 2)), P(0, i * 41, 0));
            }
            else throw new ArgumentException(v);
        }

        static void Metal(Model m, string v)
        {
            if (v == "Sheet") m.Add(Sheet(.24f, .17f, 4, 3, .0028f, .034f, 22, "Metal_Gunmetal"));
            else if (v == "Ring")
                m.Add(Tube(Loop(.068f, .046f, .006f, 28, 7).Select((p, i) => p + P(0, .009f * Mathf.Sin(i * Mathf.PI / 14), 0)).ToArray(), .004f, "Metal_Gunmetal", true, 8));
            else if (v == "Wire")
            {
                var path = Enumerable.Range(0, 44).Select(i =>
                { float a = i * .29f; return P(.085f * Mathf.Cos(a) * (1 - i * .009f), .012f + i * .00055f + .006f * Mathf.Sin(a * 2), .055f * Mathf.Sin(a)); }).ToArray();
                m.Add(Tube(path, .0035f, "Rubber_HardBlack"));
                Vector3 end = path[path.Length - 1], direction = (end - path[path.Length - 2]).normalized;
                m.Add(Tube(new[] { end, end + direction * .012f }, .0015f, "Metal_Bronze"));
            }
            else throw new ArgumentException(v);
        }

        static Shell Deposit(float width, float depth, float height, int seed, string material, int n = 18)
        {
            var s = new Shell { material = material };
            s.vertices.Add(P(0, height, 0)); s.vertices.Add(P(0, 0, 0));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n, r = 1 + .19f * Noise(i, 0, seed);
                s.vertices.Add(P(Mathf.Cos(a) * width * .5f * r, height * .18f, Mathf.Sin(a) * depth * .5f * r));
                s.vertices.Add(P(Mathf.Cos(a) * width * .5f * r, 0, Mathf.Sin(a) * depth * .5f * r));
            }
            for (int i = 0; i < n; i++)
            { int a = 2 + i * 2, b = 2 + ((i + 1) % n) * 2; s.Tri(0, b, a); s.Tri(1, a + 1, b + 1); s.Quad(a, b, b + 1, a + 1); }
            return s;
        }

        static void Residue(Model m, string v)
        {
            string material; int seed;
            switch (v)
            {
                case "Dust": material = "Soil_Gravel"; seed = 61; break;
                case "Mud": material = "Soil_Earth"; seed = 82; break;
                case "DarkSpill": material = "Asphalt_Dark"; seed = 43; break;
                case "Grit": material = "Soil_Gravel"; seed = 99; break;
                default: throw new ArgumentException(v);
            }
            if (v == "Dust")
            {
                for (int i = 0; i < 15; i++)
                {
                    float a = i * 2.399f, r = .016f + i * .009f, size = .025f + .005f * (i % 4);
                    m.Add(Deposit(size * 1.35f, size, .0015f, seed + i, i % 4 == 0 ? "Soil_Sand" : material, 8), P(r * Mathf.Cos(a), 0, r * Mathf.Sin(a) * .7f));
                }
                return;
            }
            if (v != "Grit") m.Add(Deposit(.30f, .22f, v == "Mud" ? .008f : .0035f, seed, material));
            int count = v == "Grit" ? 13 : 7;
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.399f + seed, radius = .06f + .014f * i;
                float size = .017f + .004f * (i % 4);
                if (v == "Grit") m.Add(Lump(P(size, size * .32f, size * .7f), i + seed, i % 3 == 0 ? "Stone_Rough" : material, 6, 3), P(radius * Mathf.Cos(a), size * .16f, radius * Mathf.Sin(a) * .6f));
                else m.Add(Deposit(size * 1.3f, size, .002f, i + seed, material), P(radius * Mathf.Cos(a), 0, radius * Mathf.Sin(a) * .7f));
            }
        }
    }
}
