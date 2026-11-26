using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.PixelMaterials.Editor;
using Kocp.ProceduralAnimation;
using Kocp.Vegetation;
using Kocp.Vegetation.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        const string GrassOutput = "Assets/Game/Vegetation";
        [Serializable] class DynamicGrassReport
        {
            public int triangles = 220, vertices, maxActors = GrassInteractionModel.Capacity, grassInstances, captureFrames = 120, captureFps = 15;
            public string shader = "KOCP/Vegetation/DynamicGrass", sourceMaterial = "M_Foliage_Green";
            public string data = "UV0: metric; UV3: leaf t/flexibility/phase/height; UV4: root OS";
            public bool originalMaterialLibraryUnchanged, shaderErrors;
            public float maxUvEdgeError;
        }

        [MenuItem("Tools/KOCP/Vegetation/Build Dynamic Grass Demo")]
        public static void BuildDynamicGrassDemo()
        {
            var hashes = HashLibrary();
            foreach (string folder in new[] { "", "/Materials", "/Meshes", "/Prefabs", "/Preview", "/Preview/Meshes" })
                Directory.CreateDirectory(GrassOutput + folder);
            AssetDatabase.Refresh();
            Shader shader = Shader.Find("KOCP/Vegetation/DynamicGrass");
            if (!shader) throw new InvalidOperationException("Dynamic grass shader missing.");
            Material source = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/Materials/Scene/M_Foliage_Green.mat");
            string materialPath = GrassOutput + "/Materials/M_GrassDynamic.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
            material.shader = shader; material.CopyPropertiesFromMaterial(source); material.name = "M_GrassDynamic";
            material.enableInstancing = true; material.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(material);
            Mesh mesh = BuildDynamicGrassMesh();
            var root = new GameObject("P_WeedShortDynamic", typeof(MeshFilter), typeof(MeshRenderer));
            var renderer = root.GetComponent<MeshRenderer>(); root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = true;
            string prefabPath = GrassOutput + "/Prefabs/P_WeedShortDynamic.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath); UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            materials = AssetDatabase.FindAssets("t:Material", new[] { MaterialRoot + "/Materials" }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<Material>).ToDictionary(m => m.name.Substring(2), m => m);
            Scene old = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            int instances = 0;
            DynamicGrassController controller = null;
            try
            {
                var floor = new ScenePropGeometry(materials);
                floor.SharpBox(new Vector3(0, -.055f, 0), new Vector3(4.2f, .11f, 2.6f), "Soil_Earth", false);
                floor.Save("Soil preview ground", GrassOutput + "/Preview/Meshes/DemoGround.asset", out _);
                var patch = new GameObject("Grass patch");
                var renderers = new List<MeshRenderer>(); var random = new System.Random(8903);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                for (int z = 0; z < 6; z++) for (int x = 0; x < 11; x++)
                {
                    if (random.NextDouble() < .12) continue;
                    var tuft = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    tuft.transform.SetParent(patch.transform, false);
                    tuft.transform.position = new Vector3(-1.8f + x * .35f + (float)random.NextDouble() * .13f,
                        0, -.95f + z * .36f + (float)random.NextDouble() * .10f);
                    tuft.transform.rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
                    renderers.Add(tuft.GetComponent<MeshRenderer>());
                }
                instances = renderers.Count;
                controller = new GameObject("Dynamic grass controller").AddComponent<DynamicGrassController>();
                controller.Configure(material, renderers.ToArray()); controller.AutomaticUpdate = false;
                GameObject actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProceduralAnimation/Prototype02_Tactical.prefab"));
                actor.name = "Walking actor - bus publisher"; actor.transform.position = new Vector3(-2.1f, 0, .02f);
                var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false;
                var demo = new GameObject("Event bus demo").AddComponent<GrassInteractionDemo>();
                demo.Grass = controller; demo.Actor = animation;
                Camera camera = SetupScene(57);
                camera.name = "Main Camera"; camera.tag = "MainCamera";
                camera.transform.rotation = Quaternion.Euler(57, -12, 0);
                Fit(camera, new Bounds(new Vector3(0, .65f, 0), new Vector3(4.4f, 1.95f, 2.9f)), 1.5f);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scene, GrassOutput + "/Preview/DynamicGrassDemo.unity");

                // Actual GPU-rendered interaction checks at a fixed view, without actor or wind masking the difference.
                actor.SetActive(false);
                controller.SetWind(new GrassWindState { Direction = Vector2.right }); controller.Tick(0);
                // Warm camera/lighting state before taking the comparison baseline.
                Render(camera, 1200, 800, GrassOutput + "/Preview/InteractionBefore.png");
                Render(camera, 1200, 800, GrassOutput + "/Preview/InteractionBefore.png");
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Grass shader compilation failed before capture.");
                controller.UpsertInteractor(new GrassInteractorState(99, Vector3.zero, Vector3.right, .8f)); controller.Tick(.25f);
                Render(camera, 1200, 800, GrassOutput + "/Preview/InteractionPressed.png");
                controller.RemoveInteractor(99); controller.Tick(1.5f);
                Render(camera, 1200, 800, GrassOutput + "/Preview/InteractionRecovered.png");
                controller.UpsertInteractor(new GrassInteractorState(100, Vector3.up * 3, Vector3.right, .8f)); controller.Tick(.25f);
                Render(camera, 1200, 800, GrassOutput + "/Preview/InteractionOtherFloor.png");
                controller.ResetSimulation(); actor.SetActive(true);

                demo.Automatic = false; demo.Initialize();
                string[] args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-grassFrames");
                string frames = index >= 0 && index + 1 < args.Length ? args[index + 1] : Path.GetFullPath("Temp/DynamicGrassFrames");
                Directory.CreateDirectory(frames);
                for (int frame = 0; frame < 120; frame++)
                {
                    for (int tick = 0; tick < 4; tick++) demo.Step(1f / 60);
                    Render(camera, 1200, 800, Path.Combine(frames, frame.ToString("D4") + ".png"));
                    if (frame == 48) Render(camera, 1800, 1200, GrassOutput + "/Preview/DynamicGrassDemo.png");
                    if (frame % 30 == 0) Debug.Log("GRASS_CAPTURE frame=" + frame);
                }
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Grass shader compilation failed.");
            }
            finally
            {
                if (controller) controller.ReleaseResources();
                EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(old);
            }
            var after = HashLibrary();
            foreach (var pair in hashes) if (!after.TryGetValue(pair.Key, out string value) || value != pair.Value)
                throw new InvalidOperationException("Original material library changed: " + pair.Key);
            var report = new DynamicGrassReport
            { vertices = mesh.vertexCount, grassInstances = instances, originalMaterialLibraryUnchanged = true, maxUvEdgeError = CheckDynamicGrassMesh(mesh) };
            File.WriteAllText(GrassOutput + "/BuildReport.json", JsonUtility.ToJson(report, true));
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            Debug.Log("DYNAMIC_GRASS_OK actors=" + GrassInteractionModel.Capacity + " instances=" + instances + " triangles=220 vertices=" + mesh.vertexCount + " shaderErrors=false");
        }

        static Mesh BuildDynamicGrassMesh()
        {
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var indices = new List<int>();
            var blades = new List<Vector4>(); var roots = new List<Vector4>();
            ScenePropWeeds.Blade[] settings = ScenePropWeeds.ShortBlades();
            for (int leaf = 0; leaf < settings.Length; leaf++)
            {
                ScenePropWeeds.Blade b = settings[leaf]; ScenePropWeeds.CreateBlade(b, out Vector3[] points, out int[] tris);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 normal = Vector3.Cross(points[tris[i + 1]] - points[tris[i]], points[tris[i + 2]] - points[tris[i]]);
                    normal /= normal.magnitude;
                    for (int j = 0; j < 3; j++)
                    {
                        int sourceIndex = tris[i + j];
                        float t = sourceIndex == points.Length - 1 ? 1 : .84f * (sourceIndex / 3) / (b.sections - 1);
                        indices.Add(vertices.Count); vertices.Add(points[sourceIndex]); normals.Add(normal);
                        blades.Add(new Vector4(t, Mathf.Lerp(.7f, 1, b.height / .34f), leaf * 2.39996f, b.height));
                        roots.Add(new Vector4(b.root.x, b.root.y, b.root.z, 0));
                    }
                }
            }
            var source = new Mesh(); source.SetVertices(vertices); source.SetNormals(normals); source.SetTriangles(indices, 0);
            source.SetUVs(2, blades); source.SetUVs(3, roots);
            Mesh mesh = PixelMaterialMetricUV.Create(source, Matrix4x4.identity, true); UnityEngine.Object.DestroyImmediate(source);
            mesh.name = "SM_WeedShortDynamic";
            Bounds expanded = mesh.bounds; expanded.Expand(1.0f); mesh.bounds = expanded; // 0.5m movement margin in every direction.
            CheckDynamicGrassMesh(mesh);
            string path = GrassOutput + "/Meshes/SM_WeedShortDynamic.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        static float CheckDynamicGrassMesh(Mesh mesh)
        {
            var blade = new List<Vector4>(); var root = new List<Vector4>(); mesh.GetUVs(2, blade); mesh.GetUVs(3, root);
            if (mesh.vertexCount != 660 || mesh.triangles.Length != 660 || blade.Count != 660 || root.Count != 660)
                throw new InvalidOperationException("Incomplete grass deformation attributes.");
            Vector3[] p = mesh.vertices; Vector2[] uv = mesh.uv; int[] tris = mesh.triangles; float maxError = 0;
            for (int i = 0; i < tris.Length; i += 3) for (int side = 0; side < 3; side++)
            {
                int a = tris[i + side], b = tris[i + (side + 1) % 3];
                maxError = Mathf.Max(maxError, Mathf.Abs(Vector3.Distance(p[a], p[b]) - Vector2.Distance(uv[a], uv[b])));
            }
            if (maxError > .0002f || blade.Any(b => b.x < 0 || b.x > 1 || b.w <= 0)) throw new InvalidOperationException("Invalid grass UV or bend data.");
            return maxError;
        }
        public static void BuildDynamicGrassDemoBatch()
        {
            try
            {
                Scene current = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(current.path)) EditorSceneManager.SaveScene(current, "Assets/GrassBakeBootstrap.unity");
                BuildDynamicGrassDemo(); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
