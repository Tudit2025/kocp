using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kocp.Appearance
{
    // A live-outfit cache: identical outfits share a mesh; the last owner releases it.
    // No unbounded cache of every outfit the player has ever tried on.
    public static class AppearanceMeshCache
    {
        public sealed class Entry
        {
            public Mesh Mesh { get; internal set; }
            public Material[] Materials { get; internal set; }
            public int References { get; internal set; }
            internal string Key;
        }
        static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        public static int Count => entries.Count;

        public static string Key(AppearanceCatalog catalog, AppearanceSelection value)
        {
            var s = new StringBuilder().Append(catalog.GetInstanceID()).Append('|').Append(value.skin).Append('|').Append(value.hair);
            if (catalog.bodyProfile) s.Append('|').Append(catalog.bodyProfile.bodyId).Append(':').Append(catalog.bodyProfile.revision);
            if (catalog.surfaceLibrary) s.Append("|surface:").Append(catalog.surfaceLibrary.GetInstanceID()).Append(':').Append(catalog.surfaceLibrary.revision);
            void Add(ItemSelection item) => s.Append('|').Append(item.id.Length).Append(':').Append(item.id).Append(':').Append(item.color).Append(':').Append(item.footwearColor)
                .Append(':').Append((item.surface ?? "").Length).Append(':').Append(item.surface ?? "");
            Add(value.upper); Add(value.lower); Add(value.head);
            var sorted = (ItemSelection[])value.additions.Clone();
            Array.Sort(sorted, (a, b) => string.CompareOrdinal(a.id, b.id));
            foreach (var item in sorted) Add(item);
            return s.ToString();
        }

        public static Entry Acquire(AppearanceCatalog catalog, AppearanceSelection selection)
        {
            catalog.CheckSelection(selection);
            string key = Key(catalog, selection);
            if (!entries.TryGetValue(key, out var entry))
            {
                entry = Build(catalog, selection); entry.Key = key; entries.Add(key, entry);
            }
            entry.References++;
            return entry;
        }

        public static void Release(Entry entry)
        {
            if (entry == null || !entries.TryGetValue(entry.Key, out var active) || active != entry) return;
            if (--entry.References > 0) return;
            entries.Remove(entry.Key);
            if (Application.isPlaying) UnityEngine.Object.Destroy(entry.Mesh);
            else UnityEngine.Object.DestroyImmediate(entry.Mesh);
        }

        static Entry Build(AppearanceCatalog catalog, AppearanceSelection value)
        {
            var vertices = new List<Vector3>(); var normals = new List<Vector3>();
            var uvs = new List<Vector2>(); var tangents = new List<Vector4>(); var weights = new List<BoneWeight>();
            var restPositions = new List<Vector3>(); var restNormals = new List<Vector3>(); var surfaces = new List<Vector2>();
            var bodyVertices = new List<int>();
            var materials = new List<Material>(); var triangles = new List<List<int>>();
            int Bucket(Material m)
            {
                int index = materials.IndexOf(m);
                if (index < 0) { index = materials.Count; materials.Add(m); triangles.Add(new List<int>()); }
                return index;
            }
            void Append(Mesh mesh, Func<int, Material> resolve)
            {
                var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var t = mesh.tangents; var w = mesh.boneWeights;
                var rp = new List<Vector3>(); var rn = new List<Vector3>(); mesh.GetUVs(1, rp); mesh.GetUVs(2, rn);
                if (p.Length != n.Length || p.Length != uv.Length || p.Length != t.Length || p.Length != w.Length)
                    throw new InvalidOperationException("Appearance mesh is missing normals, metric UVs, tangents or skin weights.");
                // Remove unused vertices as well as hidden faces, and preserve existing seams.
                var map = new int[p.Length]; Array.Fill(map, -1);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    Material material = resolve(sub); if (!material) continue;
                    var indices = mesh.GetTriangles(sub); if (indices.Length == 0) continue;
                    if (catalog.surfaceLibrary) Array.Fill(map, -1); // Surface IDs are per corner at material seams.
                    Vector2 surface = catalog.surfaceLibrary ? catalog.surfaceLibrary.Coordinates(material) : Vector2.zero;
                    var dest = triangles[Bucket(catalog.surfaceLibrary ? catalog.surfaceLibrary.sharedMaterial : material)];
                    foreach (int source in indices)
                    {
                        if (map[source] < 0)
                        {
                            map[source] = vertices.Count; vertices.Add(p[source]); normals.Add(n[source]);
                            uvs.Add(uv[source]); tangents.Add(t[source]); weights.Add(w[source]);
                            restPositions.Add(rp.Count == p.Length ? rp[source] : p[source]);
                            restNormals.Add(rn.Count == p.Length ? rn[source] : n[source]); surfaces.Add(surface);
                            bodyVertices.Add(mesh == catalog.body ? source : -1);
                        }
                        dest.Add(map[source]);
                    }
                }
            }
            var choices = new List<ItemSelection> { value.upper, value.lower, value.head };
            var extras = (ItemSelection[])value.additions.Clone(); Array.Sort(extras, (a, b) => string.CompareOrdinal(a.id, b.id));
            choices.AddRange(extras);
            int hidden = 0;
            foreach (var choice in choices) hidden |= catalog.Find(choice.id).hiddenRegions;
            Append(catalog.body, region =>
            {
                int mask = 1 << region; if ((hidden & mask) != 0) return null;
                Material m = region == (int)SurfaceRegion.Hair ? catalog.hairMaterials[value.hair] : catalog.skinMaterials[value.skin];
                foreach (var choice in choices)
                {
                    var item = catalog.Find(choice.id);
                    if ((item.coloredRegions & mask) != 0) m = item.materials[choice.color];
                    if ((item.footwearRegions & mask) != 0) m = item.footwearMaterials[choice.footwearColor];
                }
                return m;
            });
            foreach (var choice in choices)
            {
                var item = catalog.Find(choice.id);
                var fitted = item.ResolveMesh(value);
                if (fitted) Append(fitted, sub => item.ResolveMaterial(sub, choice.color, false, choice.surface));
                if (item.footwearMesh) Append(item.footwearMesh, sub => item.ResolveMaterial(sub, choice.footwearColor, true));
            }
            var output = new Mesh { name = "Appearance (shared live outfit)", hideFlags = HideFlags.DontSave,
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            try
            {
                output.SetVertices(vertices); output.SetNormals(normals); output.SetUVs(0, uvs); output.SetTangents(tangents);
                output.SetUVs(1, restPositions); output.SetUVs(2, restNormals); output.SetUVs(3, surfaces);
                output.boneWeights = weights.ToArray(); output.bindposes = catalog.body.bindposes;
                output.subMeshCount = materials.Count;
                for (int i = 0; i < triangles.Count; i++) output.SetTriangles(triangles[i], i, false);
                AppearanceBlendShapes.Copy(catalog.body, output, bodyVertices.ToArray());
                output.bounds = catalog.bounds;
                return new Entry { Mesh = output, Materials = materials.ToArray() };
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(output); throw;
            }
        }
    }
}
