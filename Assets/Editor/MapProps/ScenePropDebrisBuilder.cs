using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        const string DebrisPreview = Output + "/Preview/Debris";

        [Serializable] public class DebrisPlacement
        {
            public string key, prefab, family;
            public Vector3 size;
            public string[] surfaces = { "Ground", "HorizontalPropSurface" };
            public float footprintRadius, surfaceOffset = .002f, maxSlopeDegrees = 12, weight = 1;
            public Vector2 yawDegrees = new Vector2(0, 360), scaleRange = Vector2.one;
            public bool blocksNavigation, needsCollider, alignUpToSurfaceNormal = true;
        }
        [Serializable] public class DebrisPreset
        {
            public string id;
            public string[] assets;
            public int count;
            public float radius;
        }
        [Serializable] public class DebrisScatterCatalog
        {
            public int version = 1, previewSeed = 61206;
            public string purpose = "Authoring data for map post-processing; no runtime scatter system included";
            public DebrisPlacement[] assets;
            public DebrisPreset[] presets;
        }

        static DebrisPreset[] DebrisPresets() => new[]
        {
            new DebrisPreset { id="SparseStreet", count=7, radius=.58f, assets=new[]{"debris_paper/FlatA","debris_paper/FlatB","debris_soft/Wrapper","debris_container/CanRed","debris_container/BottleIvory"} },
            new DebrisPreset { id="WallCorner", count=10, radius=.46f, assets=new[]{"debris_paper/CrumpledA","debris_paper/Cardboard","debris_soft/BagBlack","debris_container/Cup","debris_paper/FlatB"} },
            new DebrisPreset { id="WoodenStorage", count=8, radius=.48f, assets=new[]{"debris_wood/PlankA","debris_wood/PlankB","debris_wood/Splinters","debris_paper/Cardboard","debris_soft/Rag"} },
            new DebrisPreset { id="MachineWaste", count=7, radius=.46f, assets=new[]{"debris_metal/Sheet","debris_metal/Ring","debris_metal/Wire","debris_container/CanSilver"} },
            new DebrisPreset { id="PropSurface", count=5, radius=.26f, assets=new[]{"debris_paper/FlatA","debris_paper/CrumpledB","debris_soft/Wrapper","debris_container/CanRed"} },
            new DebrisPreset { id="MixedHeap", count=9, radius=.56f, assets=new[]{"debris_soft/BagIvory","debris_soft/BagBlack","debris_paper/Cardboard","debris_container/BottleOlive","debris_container/CanSilver","debris_paper/CrumpledB","debris_soft/Wrapper"} }
        };

        static void LoadDebrisContext(out Catalog catalog, out Report existing)
        {
            catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root, "catalog.json")));
            existing = JsonUtility.FromJson<Report>(File.ReadAllText(Output + "/BuildReport.json"));
            entries = existing.entries.ToList();
            materials = MapSurfaceLibrary.Load();
            if (materials.Count != 73) throw new InvalidOperationException("Expected the supplied 73 materials.");
        }

        static void ConfigureDebris(GameObject root, string id)
        {
            bool residue = id == "debris_residue";
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = residue ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            if (root.GetComponentsInChildren<Collider>().Length != 0 || root.GetComponentsInChildren<Rigidbody>().Length != 0
                || root.GetComponentsInChildren<MonoBehaviour>().Length != 0) throw new InvalidOperationException("Decorative litter must have no physics/gameplay components.");
            Bounds bounds = BoundsOf(root);
            if (Mathf.Abs(bounds.min.y) > .00001f || Mathf.Abs(bounds.center.x) > .00001f || Mathf.Abs(bounds.center.z) > .00001f)
                throw new InvalidOperationException("Debris must have a centred ground pivot: " + root.name);
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh.colors.Length != 0) throw new InvalidOperationException("Vertex colour overrides are forbidden.");
                int[] indices = mesh.triangles; Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < indices.Length; i += 3)
                    if (Vector3.Cross(vertices[indices[i+1]] - vertices[indices[i]], vertices[indices[i+2]] - vertices[indices[i]]).sqrMagnitude < 1e-18f)
                        throw new InvalidOperationException("Degenerate exported debris triangle.");
            }
        }

        [MenuItem("Tools/KOCP/Map Props/Rebuild Debris Decorations")]
        public static void BuildDebris()
        {
            var hashes = HashLibrary();
            LoadDebrisContext(out Catalog catalog, out Report existing);
            foreach (string path in new[] { Output + "/Prefabs/Decoration", Output + "/Meshes", DebrisPreview, DebrisPreview + "/Detail", Output + "/Preview/Meshes" }) Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
            foreach (Item item in catalog.items.Where(i => i.category == "Decoration")) foreach (string variant in item.variants)
            {
                string name = item.id + "_" + variant, mesh = Output + "/Meshes/SM_" + name + ".asset", prefab = Output + "/Prefabs/Decoration/P_" + name + ".prefab";
                var geometry = new ScenePropGeometry(materials); ScenePropDebris.Build(geometry, item.id, variant);
                GameObject root = geometry.Save("P_" + name, mesh, out int triangles);
                try
                {
                    ConfigureDebris(root, item.id);
                    Entry e = Validate(root), old = entries.SingleOrDefault(x => x.id == item.id && x.variant == variant);
                    if (triangles < item.minTriangles || triangles > item.maxTriangles) throw new InvalidOperationException(name + " triangle budget: " + triangles);
                    e.index = old?.index ?? entries.Max(x => x.index) + 1; e.category = item.category; e.id = item.id; e.source = item.source; e.variant = variant;
                    e.mesh = mesh; e.prefab = prefab; e.triangles = triangles;
                    if (old != null) entries.Remove(old); entries.Add(e);
                    PrefabUtility.SaveAsPrefabAsset(root, prefab);
                    Debug.Log("DEBRIS_ASSET " + name + " triangles=" + triangles + " size=" + e.size.ToString("F3"));
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            entries = entries.OrderBy(e => e.index).ToList();
            ApplyDetailStandards(catalog); AssetDatabase.SaveAssets(); CaptureDebrisPreviews();
            var after = HashLibrary();
            foreach (var pair in hashes) if (!after.TryGetValue(pair.Key, out string value) || value != pair.Value) throw new InvalidOperationException("Material library changed: " + pair.Key);
            var previews = existing.previewScenes.ToList(); previews.Add(DebrisPreview + "/Gallery.png"); previews.Add(DebrisPreview + "/Scatter.png");
            WriteReport(catalog, previews); WriteDebrisReport(catalog);
        }

        static void WriteDebrisReport(Catalog catalog)
        {
            Entry[] batch = entries.Where(e => e.category == "Decoration").ToArray();
            var report = new Report { sourceRows = catalog.items.Count(i => i.category == "Decoration"), entries = batch, prefabs = batch.Length,
                totalTriangles = batch.Sum(e => e.triangles), addedPrefabs = batch.Length, addedTriangles = batch.Sum(e => e.triangles), materialLibraryCount = materials.Count,
                maxUvEdgeError = batch.Max(e => e.maxUvEdgeError), status = "Static decorative geometry; closed shells; no colliders; ground-centred pivot",
                previewScenes = Directory.GetFiles(DebrisPreview, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray() };
            File.WriteAllText(Output + "/DebrisReport.json", JsonUtility.ToJson(report, true));
            var scatter = new DebrisScatterCatalog { presets = DebrisPresets(), assets = batch.Select(e => new DebrisPlacement
            {
                key = e.id + "/" + e.variant, prefab = e.prefab, family = e.id.Substring(7), size = e.size,
                footprintRadius = new Vector2(e.size.x, e.size.z).magnitude * .5f,
                maxSlopeDegrees = e.id == "debris_residue" ? 3 : 12,
                weight = e.id == "debris_paper" ? 3 : e.id == "debris_metal" ? .6f : 1
            }).ToArray() };
            foreach (DebrisPreset preset in scatter.presets) foreach (string key in preset.assets)
                if (!scatter.assets.Any(a => a.key == key)) throw new InvalidOperationException("Missing scatter asset: " + key);
            File.WriteAllText(Output + "/DebrisScatterCatalog.json", JsonUtility.ToJson(scatter, true));
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            Debug.Log("DEBRIS_OK prefabs=" + batch.Length + " triangles=" + report.totalTriangles + " maxUvError=" + report.maxUvEdgeError);
        }

        public static void BuildDebrisBatch()
        {
            try
            {
                if (Environment.GetCommandLineArgs().Contains("-debrisIsolated"))
                {
                    Directory.CreateDirectory("Assets/DebrisStage"); Directory.CreateDirectory("Assets/Scenes"); AssetDatabase.Refresh();
                    var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/DebrisStage/Renderer.asset");
                    if (!data) { data = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(data, "Assets/DebrisStage/Renderer.asset"); }
                    var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/DebrisStage/Pipeline.asset");
                    if (!pipeline) { pipeline = UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(pipeline, "Assets/DebrisStage/Pipeline.asset"); }
                    pipeline.shadowDistance = 30; pipeline.msaaSampleCount = 1; pipeline.renderScale = 1;
                    QualitySettings.renderPipeline = pipeline; GraphicsSettings.defaultRenderPipeline = pipeline;
                    EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), "Assets/Scenes/ParkPrototype03.unity");
                    AssetDatabase.SaveAssets();
                }
                BuildDebris(); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void CaptureDebrisPreviews()
        {
            Directory.CreateDirectory(DebrisPreview + "/Detail");
            Entry[] batch = entries.Where(e => e.category == "Decoration").ToArray();
            Scene old = SceneManager.GetActiveScene(), scene = Kocp.SceneManagement.Editor.PreviewScenes.Create();
            SceneManager.SetActiveScene(scene);
            try
            {
                PopulateDebrisGallery(batch);
                Camera camera = SetupDebrisScene(64); camera.transform.rotation = Quaternion.Euler(64, 0, 0);
                Fit(camera, new Bounds(PDebris(0, .08f, 0), PDebris(4.2f, .24f, 3.05f)), 1.5f);
                AssetDatabase.SaveAssets(); Render(camera, 2400, 1600, DebrisPreview + "/Gallery.png");
                camera.transform.rotation = Quaternion.Euler(90, 0, 0); Fit(camera, new Bounds(Vector3.zero, PDebris(4.2f, .2f, 3.05f)), 1.5f);
                Render(camera, 2400, 1600, DebrisPreview + "/TopDown.png");
            }
            finally { EditorSceneManager.CloseScene(scene, true); if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old); }
            scene = Kocp.SceneManagement.Editor.PreviewScenes.Create(); SceneManager.SetActiveScene(scene);
            try
            {
                Camera camera = SetupDebrisScene(35);
                foreach (Entry e in batch)
                {
                    GameObject prop = Place(e, Vector3.zero);
                    try
                    {
                        foreach (bool rear in new[] { false, true })
                        {
                            camera.transform.rotation = Quaternion.Euler(rear ? 24 : 42, rear ? 150 : -30, 0);
                            Fit(camera, BoundsOf(prop), 1.25f); camera.orthographicSize *= 1.12f;
                            Render(camera, 1000, 800, DebrisPreview + "/Detail/" + e.id + "_" + e.variant + (rear ? "_Rear" : "_Front") + ".png");
                        }
                    }
                    finally { UnityEngine.Object.DestroyImmediate(prop); }
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old); }
            scene = Kocp.SceneManagement.Editor.PreviewScenes.Create(); SceneManager.SetActiveScene(scene);
            try
            {
                PopulateDebrisScatter(); Camera camera = SetupDebrisScene(53); camera.transform.rotation = Quaternion.Euler(53, -12, 0);
                Fit(camera, new Bounds(PDebris(0, .35f, 0), PDebris(5.55f, 1.05f, 3.7f)), 1.5f);
                AssetDatabase.SaveAssets(); Render(camera, 2400, 1600, DebrisPreview + "/Scatter.png");
                camera.transform.rotation = Quaternion.Euler(38, -28, 0);
                Fit(camera, new Bounds(PDebris(0, .55f, -.90f), PDebris(1.65f, 1.1f, 1.55f)), 1.5f);
                Render(camera, 1800, 1200, DebrisPreview + "/PropSurface.png");
            }
            finally { EditorSceneManager.CloseScene(scene, true); if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old); }
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
        }

        static Vector3 PDebris(float x, float y, float z) => new Vector3(x, y, z);
        static Camera SetupDebrisScene(float pitch)
        {
            Camera camera = SetupScene(pitch);
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Light light in root.GetComponentsInChildren<Light>()) light.intensity *= .65f;
            RenderSettings.reflectionIntensity = .65f;
            return camera;
        }
        static void PopulateDebrisGallery(Entry[] batch)
        {
            var display = new ScenePropGeometry(materials);
            display.SharpBox(PDebris(0, -.035f, 0), PDebris(4.15f, .07f, 3.0f), "Concrete_Dark", false);
            for (int i = 0; i < batch.Length; i++)
            {
                float x = (i % 6 - 2.5f) * .66f, z = (1.5f - i / 6) * .70f;
                Place(batch[i], PDebris(x, .002f, z), Quaternion.Euler(0, 15, 0));
                display.Text(batch[i].index.ToString("D3"), PDebris(x, .003f, z - .25f), .014f, "Court_LineWhite", PDebris(90, 0, 0));
            }
            display.Save("Debris gallery ground and labels", Output + "/Preview/Meshes/DebrisGalleryDisplay.asset", out _);
        }

        static void PopulateDebrisScatter()
        {
            var display = new ScenePropGeometry(materials);
            DebrisPreset[] presets = DebrisPresets();
            Entry Find(string key) => entries.Single(e => e.id + "/" + e.variant == key);
            for (int i = 0; i < presets.Length; i++)
            {
                DebrisPreset preset = presets[i];
                Vector3 center = PDebris((i % 3 - 1) * 1.82f, 0, (.5f - i / 3) * 1.80f);
                display.SharpBox(center + PDebris(0, -.045f, 0), PDebris(1.72f, .09f, 1.68f), i == 2 ? "Soil_Gravel" : "Concrete_Dark", false);
                display.Text((i + 1).ToString("D2"), center + PDebris(-.68f, .003f, -.72f), .025f, "Court_LineWhite", PDebris(90, 0, 0));
                float y = .003f;
                if (i == 1)
                {
                    display.Box(center + PDebris(0, .14f, .72f), PDebris(1.55f, .28f, .10f), "Concrete_Light", false);
                    display.Box(center + PDebris(.72f, .14f, .02f), PDebris(.10f, .28f, 1.3f), "Concrete_Light", false);
                    center += PDebris(.15f, 0, .12f);
                }
                if (i == 4)
                {
                    Entry table = entries.Single(e => e.id == "em_furniture" && e.variant == "SmallTable");
                    GameObject support = Place(table, center);
                    y = BoundsOf(support).max.y + .003f;
                }
                string residue = i == 2 ? "Grit" : i == 3 ? "DarkSpill" : i == 1 ? "Mud" : "Dust";
                Entry deposit = Find("debris_residue/" + residue);
                Place(deposit, center + PDebris(.02f, y, 0));
                var random = new System.Random(61206 + i * 101);
                var positions = new List<(Vector2 point, float radius)>();
                Entry[] planned = Enumerable.Range(0, preset.count).Select(n => Find(preset.assets[n % preset.assets.Length]))
                    .OrderByDescending(e => new Vector2(e.size.x, e.size.z).sqrMagnitude).ToArray();
                int made = 0;
                for (int attempt = 0; attempt < 600 && made < preset.count; attempt++)
                {
                    Entry e = planned[made];
                    float r = preset.radius * Mathf.Sqrt((float)random.NextDouble()), a = (float)random.NextDouble() * Mathf.PI * 2;
                    var p = new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a));
                    float boundsRadius = new Vector2(e.size.x, e.size.z).magnitude * .5f;
                    if (i == 1 && (p.x + .15f + boundsRadius > .66f || p.y + .12f + boundsRadius > .66f)) continue;
                    float footprint = new Vector2(e.size.x, e.size.z).magnitude * .34f;
                    if (positions.Any(other => Vector2.Distance(p, other.point) < footprint + other.radius)) continue;
                    float lift = p.sqrMagnitude < .04f ? deposit.size.y : 0;
                    Place(e, center + PDebris(p.x, y + lift, p.y), Quaternion.Euler(0, (float)random.NextDouble() * 360, 0));
                    positions.Add((p, footprint)); made++;
                }
                Debug.Log("DEBRIS_PRESET " + preset.id + " placed=" + made + "/" + preset.count);
                if (made != preset.count) throw new InvalidOperationException("Scatter preview could not fit preset: " + preset.id);
            }
            display.Save("Debris scatter display", Output + "/Preview/Meshes/DebrisScatterDisplay.asset", out _);
        }

        [MenuItem("Tools/KOCP/Map Props/Open Debris Scatter Preview (Unsaved)")]
        public static void OpenDebrisScatterPreview()
        {
            LoadDebrisContext(out _, out _);
            Kocp.SceneManagement.Editor.PreviewScenes.Create(); PopulateDebrisScatter();
            Camera camera = SetupDebrisScene(53); camera.transform.rotation = Quaternion.Euler(53, -12, 0);
            Fit(camera, new Bounds(PDebris(0, .35f, 0), PDebris(5.55f, 1.05f, 3.7f)), 1.5f);
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.LookAt(PDebris(0, .3f, 0), camera.transform.rotation, 4.3f);
        }
    }
}
