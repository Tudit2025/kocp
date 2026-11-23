using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kocp.PixelMaterials.Editor
{
    public static class PixelMaterialMetricUV
    {
        // Vector3.normalized treats cross products below 1e-5 as zero. Millimetre-scale
        // bevels are valid surfaces; normalize their area vectors without that cutoff.
        static Vector3 NormalizeSurface(Vector3 value)
        {float length=value.magnitude;return length>1e-12f?value/length:Vector3.zero;}
        /// <summary>UV0 is measured in metres on each triangle, preserving coplanar continuity.</summary>
        public static Mesh Create(Mesh source, Matrix4x4 metricTransform, bool bakeTransform)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var submeshes = new List<int[]>();
            Vector3[] sourceVertices = source.vertices;
            Vector3[] sourceNormals = source.normals;
            Color[] sourceColors = source.colors;
            var sourceUVs = new List<Vector4>[8];
            var additionalUVs = new List<Vector4>[8];
            for (int channel = 1; channel < 8; channel++)
            {
                sourceUVs[channel] = new List<Vector4>();
                source.GetUVs(channel, sourceUVs[channel]);
                additionalUVs[channel] = new List<Vector4>();
            }
            Matrix4x4 normalMatrix = metricTransform.inverse.transpose;
            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                if (source.GetTopology(submesh) != MeshTopology.Triangles)
                    throw new InvalidOperationException("Metric UV conversion requires triangle meshes.");
                int[] indices = source.GetTriangles(submesh), outputIndices = new int[indices.Length];
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = metricTransform.MultiplyPoint3x4(sourceVertices[indices[i]]);
                    Vector3 b = metricTransform.MultiplyPoint3x4(sourceVertices[indices[i + 1]]);
                    Vector3 c = metricTransform.MultiplyPoint3x4(sourceVertices[indices[i + 2]]);
                    Vector3 normal = NormalizeSurface(Vector3.Cross(b - a, c - a));
                    Vector3 reference = Mathf.Abs(normal.y) > .95f ? Vector3.forward : Vector3.up;
                    Vector3 tangent = Vector3.Cross(reference, normal).normalized;
                    Vector3 bitangent = Vector3.Cross(normal, tangent);
                    for (int j = 0; j < 3; j++)
                    {
                        int originalIndex = indices[i + j];
                        Vector3 metric = metricTransform.MultiplyPoint3x4(sourceVertices[originalIndex]);
                        outputIndices[i + j] = vertices.Count;
                        vertices.Add(bakeTransform ? metric : sourceVertices[originalIndex]);
                        Vector3 originalNormal = sourceNormals.Length == sourceVertices.Length ? sourceNormals[originalIndex] : normal;
                        if(originalNormal.sqrMagnitude<1e-12f)originalNormal=normal;
                        normals.Add(bakeTransform ? NormalizeSurface(normalMatrix.MultiplyVector(originalNormal)) : originalNormal);
                        uvs.Add(new Vector2(Vector3.Dot(metric, tangent), Vector3.Dot(metric, bitangent)));
                        if (sourceColors.Length == sourceVertices.Length) colors.Add(sourceColors[originalIndex]);
                        for (int channel = 1; channel < 8; channel++)
                            if (sourceUVs[channel].Count == sourceVertices.Length)
                                additionalUVs[channel].Add(sourceUVs[channel][originalIndex]);
                    }
                    int start = uvs.Count - 3;
                    if (Vector3.Cross(b - a, c - a).sqrMagnitude > 1e-12f &&
                        (Mathf.Abs(Vector2.Distance(uvs[start], uvs[start + 1]) - Vector3.Distance(a, b)) > .001f ||
                         Mathf.Abs(Vector2.Distance(uvs[start + 1], uvs[start + 2]) - Vector3.Distance(b, c)) > .001f))
                        throw new InvalidOperationException("Metric UV length check failed.");
                }
                submeshes.Add(outputIndices);
            }
            Mesh mesh = new Mesh { name = source.name + "_MetricUV", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            if (colors.Count > 0) mesh.SetColors(colors);
            for (int channel = 1; channel < 8; channel++)
                if (additionalUVs[channel].Count > 0) mesh.SetUVs(channel, additionalUVs[channel]);
            mesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh FacetedSphere(float radius, int segments, int rings)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int y = 0; y <= rings; y++)
            for (int x = 0; x <= segments; x++)
            {
                float theta = y * Mathf.PI / rings, phi = x * Mathf.PI * 2 / segments;
                vertices.Add(new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi)) * radius);
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < segments; x++)
            {
                int a = y * (segments + 1) + x, b = a + segments + 1;
                if (y > 0) triangles.AddRange(new[] { a, a + 1, b });
                if (y < rings - 1) triangles.AddRange(new[] { a + 1, b + 1, b });
            }
            // Split before calculating normals to keep visible low-poly facets.
            Mesh seed = new Mesh();
            seed.SetVertices(vertices);
            seed.SetTriangles(triangles, 0);
            Mesh result = Create(seed, Matrix4x4.identity, true);
            result.RecalculateNormals();
            result.RecalculateTangents();
            UnityEngine.Object.DestroyImmediate(seed);
            return result;
        }

        [MenuItem("Tools/KOCP/Pixel Materials/Create Metre UVs for Selected Static Meshes")]
        public static void PrepareSelected()
        {
            string directory = PixelMaterialLibraryBuilder.Output + "/MappedMeshes";
            Directory.CreateDirectory(directory);
            foreach (GameObject obj in Selection.gameObjects)
            foreach (MeshFilter filter in obj.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                if (filter.GetComponent<SkinnedMeshRenderer>()) continue;
                // Only the UV calculation uses world scale. Original geometry and source asset remain intact.
                Mesh mapped = Create(filter.sharedMesh, filter.transform.localToWorldMatrix, false);
                string path = AssetDatabase.GenerateUniqueAssetPath(directory + "/" + filter.sharedMesh.name.Replace('/', '_') + ".asset");
                AssetDatabase.CreateAsset(mapped, path);
                Undo.RecordObject(filter, "Assign metre-based UV mesh");
                filter.sharedMesh = mapped;
                EditorUtility.SetDirty(filter);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Metre UVs generated for selected static meshes. Re-run after scaling; skinned meshes require authored rest-pose UVs.");
        }
    }
}
