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
            if (dirty || meshSize != size || !horizontal || !vertical)
            {
                Release(horizontal); Release(vertical);
                horizontal = CreateStrip(size.x, true, Height, HeightVariation, LateralWave, SegmentLength, Seed);
                vertical = CreateStrip(size.y, false, Height, HeightVariation, LateralWave, SegmentLength, Seed + 1);
                meshSize = size; dirty = false;
            }
            var origin = topology != null ? topology.Origin : World.transform.position;
            properties ??= new MaterialPropertyBlock();
            properties.SetVector(PeriodId, new Vector4(size.x, size.y, 0, 0));
            properties.SetVector(OriginId, origin);
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            if (!Application.isPlaying)
            {
                // A single closed perimeter in the saved scene view.
                DrawStrip(horizontal, origin, camera);
                DrawStrip(horizontal, origin + new Vector3(0, 0, size.y), camera);
                DrawStrip(vertical, origin, camera);
                DrawStrip(vertical, origin + new Vector3(size.x, 0, 0), camera);
                return;
            }
            // Each lattice edge is owned once. Repeating a four-sided ring would draw
            // every transparent seam twice, causing overlapping refraction surfaces.
            var local = camera.transform.position - origin;
            int x0 = Mathf.FloorToInt((local.x - ImageRadius) / size.x);
            int x1 = Mathf.CeilToInt((local.x + ImageRadius) / size.x);
            int z0 = Mathf.FloorToInt((local.z - ImageRadius) / size.y);
            int z1 = Mathf.CeilToInt((local.z + ImageRadius) / size.y);
            for (int z = z0; z <= z1; z++) for (int x = x0; x < x1; x++)
                DrawStrip(horizontal, origin + new Vector3(x * size.x, 0, z * size.y), camera);
            for (int x = x0; x <= x1; x++) for (int z = z0; z < z1; z++)
                DrawStrip(vertical, origin + new Vector3(x * size.x, 0, z * size.y), camera);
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
