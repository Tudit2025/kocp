using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kocp.WorldMap
{
    /// <summary>Render-only periodic seam curtains. No entities, colliders or navigation geometry.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MapBoundaryVisual : MonoBehaviour
    {
        public MapWorld World;
        public Material Material;
        [Min(.1f)] public float Height = .55f;
        [Range(0, .4f)] public float HeightVariation = .17f;
        [Range(0, .2f)] public float LateralWave = .07f;
        [Tooltip("Relative to the map origin; slightly buried to meet the ground.")]
        public float GroundOffset = -.035f;
        [Min(.1f)] public float SegmentLength = .22f;
        public int Seed = 7319;
        [Min(1)] public float ImageRadius = 55;
        Mesh horizontal, vertical;
        Vector2 meshSize;
        bool dirty = true;
        readonly Plane[] planes = new Plane[6];
        readonly Vector3[] corners = new Vector3[4];
        readonly List<(Vector3 origin, bool alongX)> edges = new List<(Vector3, bool)>();
        MaterialPropertyBlock properties;
        static readonly int PeriodId = Shader.PropertyToID("_WorldPeriod");
        static readonly int OriginId = Shader.PropertyToID("_WorldOrigin");

        void OnEnable() { dirty = true; RenderPipelineManager.beginCameraRendering += Draw; }
        void OnValidate() { dirty = true; }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Release(horizontal); Release(vertical); horizontal = vertical = null;
        }
        static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        public void Rebuild() { dirty = true; }

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (!World || !World.isActiveAndEnabled || !Material || !isActiveAndEnabled ||
                camera.cameraType == CameraType.Preview || (camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            var topology = Application.isPlaying ? World.Topology : null;
            var size = topology != null ? new Vector2(topology.Width, topology.Depth) : World.UseSceneBounds ? World.SceneSize : World.Layout ?
                new Vector2(World.Layout.Dimensions.x, World.Layout.Dimensions.y) * MapTopology.TileSize : Vector2.zero;
            if (size.x <= 0 || size.y <= 0) return;
            var cell = CellSize(size);
            var strip = new Vector2(cell.x, IsStaggered(size) ? cell.y * .5f : cell.y);
            if (dirty || meshSize != strip || !horizontal || !vertical)
            {
                Release(horizontal); Release(vertical);
                horizontal = CreateStrip(cell.x, true, Height, HeightVariation, LateralWave, SegmentLength, Seed);
                vertical = CreateStrip(strip.y, false, Height, HeightVariation, LateralWave, SegmentLength, Seed + 1);
                meshSize = strip; dirty = false;
            }
            var origin = topology != null ? topology.Origin : World.transform.position;
            properties ??= new MaterialPropertyBlock();
            properties.SetVector(PeriodId, new Vector4(size.x, size.y, 0, 0));
            properties.SetVector(OriginId, origin);
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            var local = camera.transform.position - origin;
            var window = new Bounds(local, new Vector3(ImageRadius * 2, 0, ImageRadius * 2));
            if (Application.isPlaying)
                for (int face = 0; face < 2; face++)
                {
                    camera.CalculateFrustumCorners(new Rect(0, 0, 1, 1), face == 0 ? camera.nearClipPlane : camera.farClipPlane,
                        Camera.MonoOrStereoscopicEye.Mono, corners);
                    foreach (var corner in corners) window.Encapsulate(camera.transform.TransformPoint(corner) - origin);
                }
            CollectEdges(size, Rect.MinMaxRect(window.min.x, window.min.z, window.max.x, window.max.z), Application.isPlaying, edges);
            foreach (var edge in edges) DrawStrip(edge.alongX ? horizontal : vertical, origin + edge.origin, camera);
        }

        /// <summary>Authored layouts use 200 m tiles; arbitrary scene rectangles retain their own perimeter.</summary>
        public Vector2 CellSize(Vector2 size)
        {
            if (World && World.Layout)
            {
                var dimensions = World.Layout.Dimensions;
                var layoutSize = new Vector2(dimensions.x, dimensions.y) * MapTopology.TileSize;
                if (dimensions.x > 0 && dimensions.y > 0 && (layoutSize - size).sqrMagnitude < .001f)
                    return Vector2.one * MapTopology.TileSize;
            }
            return size;
        }

        bool IsStaggered(Vector2 size) => World && World.Layout && World.Layout.StaggeredColumns && World.Layout.MatchesSize(size);

        /// <summary>Map-local edge origins, each shared tile edge exactly once. Runtime extends the lattice across wraps.</summary>
        public void CollectEdges(Vector2 size, Rect window, bool periodic, List<(Vector3 origin, bool alongX)> result)
        {
            result.Clear();
            if (size.x <= 0 || size.y <= 0) return;
            var cell = CellSize(size);
            if (IsStaggered(size)) { CollectStaggeredEdges(size, window, periodic, cell, result); return; }
            int x0 = periodic ? Mathf.FloorToInt(window.xMin / cell.x) : 0;
            int z0 = periodic ? Mathf.FloorToInt(window.yMin / cell.y) : 0;
            int x1 = periodic ? Mathf.CeilToInt(window.xMax / cell.x) : Mathf.RoundToInt(size.x / cell.x);
            int z1 = periodic ? Mathf.CeilToInt(window.yMax / cell.y) : Mathf.RoundToInt(size.y / cell.y);
            // Separate lattice axes prevent double refraction on shared edges; no four-sided rings per tile.
            for (int z = z0; z <= z1; z++) for (int x = x0; x < x1; x++)
                result.Add((new Vector3(x * cell.x, 0, z * cell.y), true));
            for (int x = x0; x <= x1; x++) for (int z = z0; z < z1; z++)
                result.Add((new Vector3(x * cell.x, 0, z * cell.y), false));
        }
        static void CollectStaggeredEdges(Vector2 size, Rect window, bool periodic, Vector2 cell, List<(Vector3 origin, bool alongX)> result)
        {
            float half = cell.y * .5f;
            int columns = Mathf.RoundToInt(size.x / cell.x), rows = Mathf.RoundToInt(size.y / cell.y);
            int x0 = periodic ? Mathf.FloorToInt(window.xMin / cell.x) : 0;
            int x1 = periodic ? Mathf.CeilToInt(window.xMax / cell.x) : columns;
            for (int x = x0; x < x1; x++)
            {
                float offset = (x & 1) != 0 ? half : 0;
                int z0 = periodic ? Mathf.FloorToInt((window.yMin - offset) / cell.y) : 0;
                int z1 = periodic ? Mathf.CeilToInt((window.yMax - offset) / cell.y) : rows;
                for (int z = z0; z <= z1; z++) result.Add((new Vector3(x * cell.x, 0, z * cell.y + offset), true));
            }
            // Split shared vertical sides at the half-tile T junctions, keeping one owner per segment.
            for (int x = x0; x <= x1; x++)
            {
                int bottom = x == 0 ? 0 : x == columns ? ((columns - 1) & 1) : 0;
                int top = rows * 2 + (x == 0 ? 0 : x == columns ? ((columns - 1) & 1) : 1);
                int z0 = periodic ? Mathf.FloorToInt(window.yMin / half) : bottom;
                int z1 = periodic ? Mathf.CeilToInt(window.yMax / half) : top;
                for (int z = z0; z < z1; z++) result.Add((new Vector3(x * cell.x, 0, z * half), false));
            }
        }
        void DrawStrip(Mesh mesh, Vector3 origin, Camera camera)
        {
            origin.y += GroundOffset;
            var bounds = mesh.bounds; bounds.center += origin;
            if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return;
            var parameters = new RenderParams(Material) { camera = camera, layer = gameObject.layer,
                worldBounds = bounds, matProps = properties, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
            Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.Translate(origin));
        }

        public static Mesh CreateStrip(float length, bool alongX, float height, float variation,
            float lateral, float step, int seed)
        {
            int count = Mathf.Clamp(Mathf.CeilToInt(length / Mathf.Max(.1f, step)), 2, 16000);
            var vertices = new Vector3[(count + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[count * 6];
            var random = new System.Random(seed);
            float p = (float)random.NextDouble() * Mathf.PI * 2;
            float q = (float)random.NextDouble() * Mathf.PI * 2;
            float r = (float)random.NextDouble() * Mathf.PI * 2;
            variation = Mathf.Clamp(variation, 0, Mathf.Max(0, height - .1f));
            for (int i = 0; i <= count; i++)
            {
                float distance = length * i / count;
                // Flat endpoints join both axes and every repeated image exactly.
                float envelope = Mathf.SmoothStep(0, 1, Mathf.Min(distance, length - distance) / 1.2f);
                float wave = .55f * Mathf.Sin(distance * 1.37f + p) + .3f * Mathf.Sin(distance * 2.71f + q)
                    + .15f * Mathf.Sin(distance * 4.63f + r);
                float top = Mathf.Max(.1f, height) + variation * wave * envelope;
                float bend = lateral * Mathf.Sin(distance * 1.83f + q) * envelope;
                vertices[i * 2] = alongX ? new Vector3(distance, 0, 0) : new Vector3(0, 0, distance);
                vertices[i * 2 + 1] = alongX ? new Vector3(distance, top, bend) : new Vector3(bend, top, distance);
                uv[i * 2] = new Vector2(distance, 0); uv[i * 2 + 1] = new Vector2(distance, 1);
                if (i == count) continue;
                int index = i * 6, v = i * 2;
                triangles[index] = v; triangles[index + 1] = v + 1; triangles[index + 2] = v + 2;
                triangles[index + 3] = v + 2; triangles[index + 4] = v + 1; triangles[index + 5] = v + 3;
            }
            var mesh = new Mesh { name = alongX ? "Boundary wave X" : "Boundary wave Z", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
