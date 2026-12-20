using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        static readonly string[] VisualSamples = {
            "bench_Backrest", "bin_Round", "lamp_Street", "sign_Map", "tree_MediumSpreading",
            "rock_Cluster", "villa_SingleStorey", "cabin_Porch", "vehicle_Sedan", "statue_Person",
            "supply_Open", "em_medtent_Open", "em_generator_Enclosed", "slide_Curved"
        };
        [Serializable] class VisualCameraSettings { public Vector3 position, euler; public float size; }

        static void MatchVisualCamera(Camera camera, string sample, string phase, string view)
        {
            string path = "output/MapPropsVisual/before/" + sample + view + ".json";
            if (phase == "before")
                File.WriteAllText(path, JsonUtility.ToJson(new VisualCameraSettings {
                    position = camera.transform.position, euler = camera.transform.eulerAngles, size = camera.orthographicSize }, true));
            else
            {
                if (!File.Exists(path)) throw new InvalidOperationException("Capture the matching baseline camera first: " + path);
                var settings = JsonUtility.FromJson<VisualCameraSettings>(File.ReadAllText(path));
                camera.transform.SetPositionAndRotation(settings.position, Quaternion.Euler(settings.euler));
                camera.orthographicSize = settings.size;
            }
        }

        static void PrepareVisualStage()
        {
            if (!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-mapVisualIsolated")
                || !Path.GetFullPath(".").Replace('\\', '/').Contains("/Temp/MapPropsVisualValidation"))
                throw new InvalidOperationException("Visual batch requires the isolated MapProps stage.");
            Directory.CreateDirectory("Assets/VisualStage");
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/VisualStage/Renderer.asset");
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, "Assets/VisualStage/Renderer.asset");
                var aoType = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (aoType != null)
                {
                    var ao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(aoType);
                    ao.name = "Contact occlusion";
                    AssetDatabase.AddObjectToAsset(ao, renderer);
                    renderer.rendererFeatures.Add(ao);
                    var settings = new SerializedObject(ao);
                    settings.FindProperty("m_Settings.Intensity").floatValue = .65f;
                    settings.FindProperty("m_Settings.Radius").floatValue = .25f;
                    settings.FindProperty("m_Settings.DirectLightingStrength").floatValue = .15f;
                    settings.FindProperty("m_Settings.Downsample").boolValue = false;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    ao.Create();
                }
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/VisualStage/Pipeline.asset");
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, "Assets/VisualStage/Pipeline.asset");
            }
            pipeline.shadowDistance = 80;
            pipeline.mainLightShadowmapResolution = 4096;
            pipeline.shadowCascadeCount = 4;
            var pipelineSettings = new SerializedObject(pipeline);
            pipelineSettings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            pipelineSettings.FindProperty("m_SoftShadowsSupported").boolValue = true;
            pipelineSettings.ApplyModifiedPropertiesWithoutUndo();
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), "Assets/Scenes/ParkPrototype03.unity");
            AssetDatabase.SaveAssets();
            entries = JsonUtility.FromJson<Report>(File.ReadAllText(Output + "/BuildReport.json")).entries.ToList();
            materials = MapSurfaceLibrary.LoadPixelPalette();
        }

        static void CaptureVisualSet(string phase)
        {
            string folder = "output/MapPropsVisual/" + phase;
            Directory.CreateDirectory(folder);
            foreach (string sample in VisualSamples)
            {
                var scene = Kocp.SceneManagement.Editor.PreviewScenes.Create();
                try
                {
                    Entry entry = entries.Single(e => e.id + "_" + e.variant == sample);
                    GameObject prop = Place(entry, Vector3.zero);
                    Bounds bounds = BoundsOf(prop);
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floor.name = "Review floor";
                    floor.transform.position = new Vector3(bounds.center.x, bounds.min.y - .08f, bounds.center.z);
                    float size = Mathf.Max(10, bounds.size.magnitude * 4);
                    floor.transform.localScale = new Vector3(size, .15f, size);
                    var floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    floorMaterial.SetColor("_BaseColor", new Color(.18f, .20f, .21f));
                    floorMaterial.SetFloat("_Smoothness", .12f);
                    floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
                    Camera camera = SetupScene(26);
                    camera.transform.rotation = Quaternion.Euler(26, -32, 0);
                    Fit(camera, bounds, 1.4f);
                    camera.orthographicSize *= 1.15f;
                    camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    MatchVisualCamera(camera, sample, phase, "");
                    Render(camera, 1400, 1000, folder + "/" + sample + ".png");
                    camera.transform.rotation = Quaternion.Euler(75, -15, 0);
                    Fit(camera, bounds, 1.4f);
                    camera.orthographicSize *= 1.15f;
                    MatchVisualCamera(camera, sample, phase, "_Top");
                    Render(camera, 980, 700, folder + "/" + sample + "_Top.png");
                    UnityEngine.Object.DestroyImmediate(floorMaterial);
                    Debug.Log("MAP_VISUAL_CAPTURE " + phase + " " + sample);
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        public static void CaptureVisualBeforeBatch()
        {
            try { PrepareVisualStage(); CaptureVisualSet("before"); Debug.Log("MAP_VISUAL_BEFORE_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void BuildVisualBatch()
        {
            try
            {
                PrepareVisualStage();
                var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root, "catalog.json")));
                MapSurfaceLibrary.Build(Path.GetFullPath(Path.Combine(Root, "../PixelMaterials")), entries.SelectMany(e => e.materials).Distinct());
                materials = MapSurfaceLibrary.Load();
                var previous = entries.ToDictionary(e => e.id + "/" + e.variant);
                entries = new System.Collections.Generic.List<Entry>();
                foreach (Item item in catalog.items)
                for (int n = 0; n < item.variants.Length; n++)
                {
                    string variant = item.variants[n];
                    Entry old = previous[item.id + "/" + variant];
                    var geometry = new ScenePropGeometry(materials);
                    ScenePropRecipes.Build(geometry, item.id, variant, n);
                    GameObject prop = geometry.Save("P_" + item.id + "_" + variant, old.mesh, out int triangles);
                    try
                    {
                        if (item.id == "weedblade" || item.id == "weedshort")
                            foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
                        if (item.id.StartsWith("debris_", StringComparison.Ordinal)) ConfigureDebris(prop, item.id);
                        if (item.category == "Emercom") ValidateEmercom(prop, item.id, variant);
                        Entry entry = Validate(prop);
                        entry.index = old.index; entry.id = item.id; entry.variant = variant; entry.source = item.source;
                        entry.category = item.category; entry.prefab = old.prefab; entry.mesh = old.mesh; entry.triangles = triangles;
                        PrefabUtility.SaveAsPrefabAsset(prop, old.prefab);
                        entries.Add(entry);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(prop); }
                    if (entries.Count % 25 == 0) Debug.Log("MAP_VISUAL_BUILD " + entries.Count + "/" + previous.Count);
                }
                ApplyDetailStandards(catalog);
                AssetDatabase.SaveAssets();
                CaptureVisualSet("build");
                foreach (Material material in materials.Values)
                    if (ShaderUtil.ShaderHasError(material.shader)) throw new InvalidOperationException("Shader error: " + material.shader.name);
                WriteReport(catalog, Directory.GetFiles("output/MapPropsVisual/build", "*.png").Select(p=>p.Replace('\\','/')).OrderBy(p=>p).ToList());
                // Refresh the incremental manifests against the current geometry and palette.
                Directory.CreateDirectory(EmercomPreview); Directory.CreateDirectory(DebrisPreview);
                WriteEmercomReport(catalog); WriteDebrisReport(catalog);
                Debug.Log("MAP_VISUAL_BUILD_OK " + entries.Count);
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
