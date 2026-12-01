using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.VisualThemes.Editor
{
    public static class FracturedWorldPreview
    {
        const string Art = "Assets/Art/VisualThemes";
        const string VolumePath = Art + "/Textures/T_FracturedGlass_World.asset";
        const int Size = 128;

        [MenuItem("Tools/KOCP/Visual Themes/Open World Space Preview")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAndValidate(Path.GetFullPath("Temp/VisualThemePreview"));
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/M_FracturedGlass.mat");
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
            if (type != null) EditorWindow.GetWindow(type).Show();
        }

        public static void BuildBatch()
        {
            try
            {
                string rawPath = Argument("-worldShardData");
                var bytes = File.ReadAllBytes(rawPath);
                if (bytes.Length != Size * Size * Size * 4) throw new InvalidOperationException("Invalid shard volume size.");
                var generated = new Texture3D(Size, Size, Size, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.MipChain)
                {
                    name = "T_FracturedGlass_World", wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear, anisoLevel = 1
                };
                generated.SetPixelData(bytes, 0);
                generated.Apply(true, true);
                var volume = AssetDatabase.LoadAssetAtPath<Texture3D>(VolumePath);
                if (volume) { EditorUtility.CopySerialized(generated, volume); Object.DestroyImmediate(generated); }
                else { volume = generated; AssetDatabase.CreateAsset(volume, VolumePath); }
                EditorUtility.SetDirty(volume);
                // Native Texture3D import can replace the transient creation object.
                // Bind the imported asset, so material references survive scene loading.
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(VolumePath, ImportAssetOptions.ForceSynchronousImport);
                volume = AssetDatabase.LoadAssetAtPath<Texture3D>(VolumePath);
                if (!volume) throw new InvalidOperationException("World volume failed to import.");
                foreach (var name in new[] { "M_FracturedGlass", "M_FracturedMirror" })
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/" + name + ".mat");
                    if (!material) throw new InvalidOperationException("Missing material: " + name);
                    SetVolumeReference(material, volume);
                    material.SetFloat("_UseMeshUV", 0);
                    material.DisableKeyword("_MESH_UV");
                    EditorUtility.SetDirty(material);
                }
                AssetDatabase.SaveAssets();
                var check = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/M_FracturedGlass.mat");
                if (!check.GetTexture("_WorldShardMap")) throw new InvalidOperationException("World volume binding missing.");
                string output = Argument("-fractureOutput");
                Directory.CreateDirectory(output);
                CaptureExistingPreview(output);
                BuildAndValidate(output);
                var shader = Shader.Find("KOCP/Visual Themes/Fractured Glass");
                if (!shader || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException(shader ? string.Join("; ", ShaderUtil.GetShaderMessages(shader).Select(m => m.message)) : "Shader missing");
                Debug.Log("FRACTURED_MESH_PREVIEW_OK world space " + output);
                EditorApplication.Exit(0);
            }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        static void CaptureExistingPreview(string output)
        {
            FracturedGlassPreview.Build();
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(r => r.sharedMaterial && r.sharedMaterial.shader.name == "KOCP/Visual Themes/Fractured Glass").ToArray();
            foreach (var renderer in renderers)
            {
                var original = renderer.sharedMaterial;
                var copy = new Material(original);
                copy.SetFloat("_Motion", 0);
                renderer.sharedMaterial = copy;
            }
            FracturedGlassPreview.Capture(Camera.main, Path.Combine(output, "WorldMeshMaterial.png"));
        }

        static void BuildAndValidate(string output)
        {
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var glass = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/M_FracturedGlass.mat");
            var floor = LoadSolid("Floor"); var white = LoadSolid("Ivory"); var wall = LoadSolid("Wall");
            var dark = LoadSolid("Frame"); var orange = LoadSolid("Orange"); var teal = LoadSolid("Teal");
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.4f, .45f, .5f);
            RenderSettings.fog = false;
            Box("Floor", new Vector3(0, -.12f, 2), new Vector3(20, .2f, 14), floor);
            Box("Background wall", new Vector3(0, 3, 3), new Vector3(18, 6, .2f), wall);
            for (int i = -8; i <= 8; ++i)
                Box("One-unit grid vertical", new Vector3(i, 3, 2.85f), new Vector3(.035f, 6, .03f), white);
            for (int i = 0; i <= 6; ++i)
                Box("One-unit grid horizontal", new Vector3(0, i, 2.83f), new Vector3(18, .035f, .03f), white);
            for (int i = -2; i <= 2; ++i)
                Box("Background column", new Vector3(i * 2.7f, 1.8f, 2), new Vector3(.42f, 3.6f, .4f), (i & 1) == 0 ? orange : teal);
            var light = new GameObject("Key light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.8f;
            light.transform.rotation = Quaternion.Euler(48, -25, 0);
            var probe = new GameObject("Shared baked reflection", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 2, 0);
            probe.size = new Vector3(30, 16, 30);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(Art + "/Textures/PreviewEnvironment.exr");
            probe.boxProjection = true;
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 2.2f, -10);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true; camera.orthographicSize = 4.4f; camera.aspect = 1.6f;
            camera.nearClipPlane = .1f; camera.farClipPlane = 40;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.07f, .09f, .12f);
            var additional = camera.GetUniversalAdditionalCameraData();
            additional.requiresColorTexture = true; additional.requiresDepthTexture = true;
            additional.renderPostProcessing = false;

            var parts = new Renderer[3];
            // Same surface built with three unrelated local coordinate/UV conventions.
            var left = Quad("Left - scaled primitive", new Vector3(-3.4f, 2, 0), new Vector3(3.4f, 4, 1), glass);
            parts[0] = left.GetComponent<Renderer>();
            var middle = Quad("Middle - baked dimensions, no UV or tangents", new Vector3(0, 2, 0), Vector3.one, glass);
            middle.GetComponent<MeshFilter>().sharedMesh = StoreMesh("WorldPanelBaked", CreateQuad(3.4f, 4, Matrix4x4.identity));
            parts[1] = middle.GetComponent<Renderer>();
            var parent = new GameObject("Right - rotated and nonuniformly scaled parent").transform;
            parent.position = new Vector3(3.4f, 2, 0);
            parent.rotation = Quaternion.Euler(0, 0, 23);
            parent.localScale = new Vector3(2, .5f, 1);
            var right = Quad("Right - compensated local mesh, no UV or tangents", Vector3.zero, Vector3.one, glass);
            right.transform.SetParent(parent, false);
            right.GetComponent<MeshFilter>().sharedMesh = StoreMesh("WorldPanelCompensated", CreateQuad(3.4f, 4, parent.worldToLocalMatrix));
            parts[2] = right.GetComponent<Renderer>();
            // End frames only: joins at x=-1.7 and x=+1.7 remain visible for inspection.
            Box("Lower rail", new Vector3(0, -.035f, 0), new Vector3(10.4f, .07f, .1f), dark);
            Box("Upper rail", new Vector3(0, 4.035f, 0), new Vector3(10.4f, .07f, .1f), dark);
            Box("Left frame", new Vector3(-5.15f, 2, 0), new Vector3(.1f, 4.2f, .1f), dark);
            Box("Right frame", new Vector3(5.15f, 2, 0), new Vector3(.1f, 4.2f, .1f), dark);
            foreach (float x in new[] { -1.7f, 1.7f })
                Box("Panel join marker", new Vector3(x, -.22f, 0), new Vector3(.08f, .3f, .1f), teal);
            var reference = Quad("Validation - equivalent single surface", new Vector3(0, 2, 0), new Vector3(10.2f, 4, 1), glass);
            reference.SetActive(false);
            AssetDatabase.SaveAssets();
            

            var testMaterial = new Material(glass);
            testMaterial.SetFloat("_Motion", 0);
            foreach (var part in parts) part.sharedMaterial = testMaterial;
            reference.GetComponent<Renderer>().sharedMaterial = testMaterial;
            FracturedGlassPreview.Capture(camera, Path.Combine(output, "WorldStitched.png"));
            foreach (var part in parts) part.enabled = false;
            reference.SetActive(true);
            FracturedGlassPreview.Capture(camera, Path.Combine(output, "WorldSingle.png"));
            var before = reference.transform.localScale;
            reference.transform.localScale = Vector3.Scale(before, new Vector3(1.25f, 1.35f, 1));
            FracturedGlassPreview.Capture(camera, Path.Combine(output, "WorldScaled.png"));
            reference.transform.localScale = before;
            testMaterial.SetFloat("_UseMeshUV", 1); testMaterial.EnableKeyword("_MESH_UV");
            FracturedGlassPreview.Capture(camera, Path.Combine(output, "WorldLegacyUV.png"));
            testMaterial.SetFloat("_UseMeshUV", 0); testMaterial.DisableKeyword("_MESH_UV");
            var low = camera.WorldToViewportPoint(new Vector3(-5.1f, 0, 0));
            var high = camera.WorldToViewportPoint(new Vector3(5.1f, 4, 0));
            File.WriteAllText(Path.Combine(output, "WorldCapture.json"), JsonUtility.ToJson(new Report
            {
                surface = Rect.MinMaxRect(low.x, low.y, high.x, high.y),
                shardSize = glass.GetFloat("_ShardSize"),
                blueLineWidth = glass.GetFloat("_WorldBoundaryWidth"),
                cameraBehaviours = camera.GetComponents<MonoBehaviour>().Select(c => c.GetType().FullName).ToArray(),
                volumeFormat = ((Texture3D)glass.GetTexture("_WorldShardMap")).graphicsFormat.ToString()
            }, true));
            Object.DestroyImmediate(testMaterial);
        }

        static Material LoadSolid(string name) => AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/Preview_" + name + ".mat");
        static void SetVolumeReference(Material material, Texture3D volume)
        {
            // Author the persistent texture reference in the serialized material sheet.
            var serialized = new SerializedObject(material);
            var textures = serialized.FindProperty("m_SavedProperties.m_TexEnvs");
            SerializedProperty entry = null;
            for (int i = 0; i < textures.arraySize; ++i)
            {
                var candidate = textures.GetArrayElementAtIndex(i);
                if (candidate.FindPropertyRelative("first").stringValue == "_WorldShardMap") { entry = candidate; break; }
            }
            if (entry == null)
            {
                textures.InsertArrayElementAtIndex(textures.arraySize);
                entry = textures.GetArrayElementAtIndex(textures.arraySize - 1);
                entry.FindPropertyRelative("first").stringValue = "_WorldShardMap";
            }
            entry.FindPropertyRelative("second.m_Texture").objectReferenceValue = volume;
            entry.FindPropertyRelative("second.m_Scale").vector2Value = Vector2.one;
            entry.FindPropertyRelative("second.m_Offset").vector2Value = Vector2.zero;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        static GameObject Box(string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.position = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
        static GameObject Quad(string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name; go.transform.position = position; go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
        static Mesh CreateQuad(float width, float height, Matrix4x4 compensation)
        {
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-width/2,-height/2), new Vector3(-width/2,height/2),
                new Vector3(width/2,height/2), new Vector3(width/2,-height/2) }.Select(compensation.MultiplyVector).ToArray();
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = Enumerable.Repeat(Vector3.back, 4).ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }
        static Mesh StoreMesh(string name, Mesh mesh)
        {
            string path = "Assets/Game/VisualThemes/" + name + ".asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        static string Argument(string key)
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, key);
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing argument " + key);
            return args[index + 1];
        }
        [Serializable] sealed class Report
        {
            public Rect surface;
            public float shardSize, blueLineWidth;
            public string[] cameraBehaviours;
            public string volumeFormat;
        }
    }
}
