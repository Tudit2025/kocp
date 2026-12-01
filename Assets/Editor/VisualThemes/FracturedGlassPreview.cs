using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.VisualThemes.Editor
{
    public static class FracturedGlassPreview
    {
        public const string Art = "Assets/Art/VisualThemes";
        const string DataPath = Art + "/Textures/T_FracturedGlass_Data.png";
        const string GlassPath = Art + "/Materials/M_FracturedGlass.mat";
        const string MirrorPath = Art + "/Materials/M_FracturedMirror.mat";

        [MenuItem("Tools/KOCP/Visual Themes/Open Mesh Material Preview")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
            if (type != null) EditorWindow.GetWindow(type).Show();
        }

        [MenuItem("Tools/KOCP/Visual Themes/Apply Glass Material to Selected Meshes")]
        public static void ApplyGlass() { Apply(GlassPath); }

        [MenuItem("Tools/KOCP/Visual Themes/Apply Mirror Material to Selected Meshes")]
        public static void ApplyMirror() { Apply(MirrorPath); }

        static void Apply(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) throw new InvalidOperationException("Build the mesh material preview first.");
            var renderers = Selection.gameObjects.SelectMany(o => o.GetComponentsInChildren<Renderer>())
                .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).Distinct().ToArray();
            Undo.RecordObjects(renderers, "Apply fractured glass material");
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                EditorUtility.SetDirty(renderer);
            }
        }

        [MenuItem("Tools/KOCP/Visual Themes/Rebuild Mesh Material Preview")]
        public static void Rebuild()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        public static void BuildBatch() { RunBatch(true); }
        public static void CaptureBatch() { RunBatch(false); }

        static void RunBatch(bool rebuild)
        {
            try
            {
                Build();
                string output = Argument("-fractureOutput") ?? Path.GetFullPath("Tools/FracturedSpace");
                Directory.CreateDirectory(output);
                var camera = Camera.main;
                camera.aspect = 1440f / 900;
                var glass = GameObject.Find("Glass mesh - UV anchored shards").GetComponent<Renderer>();
                var mirror = GameObject.Find("Mirror mesh - environment reflection").GetComponent<Renderer>();
                float motion = glass.sharedMaterial.GetFloat("_Motion");
                float mirrorMotion = mirror.sharedMaterial.GetFloat("_Motion");
                glass.sharedMaterial.SetFloat("_Motion", 0);
                mirror.sharedMaterial.SetFloat("_Motion", 0);
                glass.enabled = mirror.enabled = false;
                Capture(camera, Path.Combine(output, "MeshBaseline.png"));
                glass.enabled = true;
                Capture(camera, Path.Combine(output, "GlassOnly.png"));
                mirror.enabled = true;
                Capture(camera, Path.Combine(output, "MeshMaterial.png"));
                glass.sharedMaterial.SetFloat("_Motion", motion);
                mirror.sharedMaterial.SetFloat("_Motion", mirrorMotion);
                var shader = glass.sharedMaterial.shader;
                if (ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException(string.Join("; ", ShaderUtil.GetShaderMessages(shader).Select(m => m.message)));
                var report = new CaptureReport
                {
                    glassBounds = ScreenBounds(camera, glass.bounds),
                    mirrorBounds = ScreenBounds(camera, mirror.bounds),
                    shader = shader.name,
                    shaderErrors = ShaderUtil.ShaderHasError(shader),
                    cameraBehaviours = camera.GetComponents<MonoBehaviour>().Select(c => c.GetType().FullName).ToArray()
                };
                File.WriteAllText(Path.Combine(output, "MeshCapture.json"), JsonUtility.ToJson(report, true));
                Debug.Log("FRACTURED_MESH_PREVIEW_OK " + output);
                EditorApplication.Exit(0);
            }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        public static void Build()
        {
            Directory.CreateDirectory(Art + "/Materials");
            Directory.CreateDirectory("Assets/Game/VisualThemes");
            AssetDatabase.Refresh();
            if (!File.Exists(DataPath)) throw new InvalidOperationException("Run Tools/FracturedSpace/generate-shards.py first.");
            var importer = (TextureImporter)AssetImporter.GetAtPath(DataPath);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            var shader = Shader.Find("KOCP/Visual Themes/Fractured Glass");
            if (!shader) throw new InvalidOperationException("Fractured glass shader missing.");
            var glass = MaterialAt(GlassPath, shader);
            bool newMirror = !AssetDatabase.LoadAssetAtPath<Material>(MirrorPath);
            var mirror = MaterialAt(MirrorPath, shader);
            foreach (var material in new[] { glass, mirror })
            {
                material.SetTexture("_ShardMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DataPath));
                material.EnableKeyword("_DEPTH_GUARD");
                material.SetFloat("_DepthGuard", 1);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
            if (newMirror)
            {
                mirror.SetFloat("_MirrorFraction", 1);
                mirror.SetFloat("_MirrorStrength", 1);
                mirror.SetFloat("_FacetTilt", .52f);
                mirror.SetFloat("_Refraction", 0);
                mirror.SetFloat("_Roughness", .045f);
                mirror.SetFloat("_TintStrength", .2f);
                mirror.SetVector("_Tiling", new Vector4(2, 1, 0, 0));
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.4f, .45f, .5f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            var floor = Solid("Floor", new Color(.15f, .19f, .23f));
            var dark = Solid("Frame", new Color(.035f, .045f, .055f));
            var wall = Solid("Wall", new Color(.27f, .32f, .36f));
            var white = Solid("Ivory", new Color(.85f, .86f, .8f));
            var orange = Solid("Orange", new Color(.9f, .28f, .07f));
            var cyan = Solid("Teal", new Color(.045f, .64f, .62f));
            var blue = Solid("Blue", new Color(.08f, .23f, .65f));
            Cube("Floor", new Vector3(0, -.12f, 0), new Vector3(18, .2f, 18), floor);
            Cube("Back wall", new Vector3(0, 2.7f, 4), new Vector3(16, 5.4f, .2f), wall);
            for (int x = -8; x <= 8; ++x)
                Cube("Floor grid X", new Vector3(x, -.011f, 0), new Vector3(.018f, .012f, 18), white);
            for (int z = -8; z <= 8; ++z)
                Cube("Floor grid Z", new Vector3(0, -.011f, z), new Vector3(18, .012f, .018f), white);
            for (int i = -6; i <= 6; ++i)
                Cube("Background vertical " + i, new Vector3(i, 2.65f, 3.86f), new Vector3(.045f, 5.2f, .04f), white);
            for (int i = 1; i < 6; ++i)
                Cube("Background horizontal " + i, new Vector3(0, i, 3.84f), new Vector3(14, .045f, .04f), white);
            Cube("Orange background column", new Vector3(-3.8f, 1.7f, 2.6f), new Vector3(.8f, 3.4f, .8f), orange);
            Cube("Teal background column", new Vector3(-1.15f, 1.45f, 2.7f), new Vector3(.65f, 2.9f, .7f), cyan);
            Cube("Blue background column", new Vector3(3.8f, 1.3f, 2.8f), new Vector3(.8f, 2.6f, .8f), blue);
            // Studio reflection cards are visible to the probe, outside the preview camera's layers.
            Cube("Orange reflected panel", new Vector3(-5.5f, 2.7f, -2), new Vector3(.15f, 5.4f, 5), orange).layer = 30;
            Cube("Teal reflected panel", new Vector3(5.5f, 2.7f, -1.5f), new Vector3(.15f, 5.4f, 5), cyan).layer = 30;
            Cube("White reflected strip", new Vector3(0, 3.5f, -6), new Vector3(5, .5f, .2f), white).layer = 30;
            var light = new GameObject("Key light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.8f;
            light.transform.rotation = Quaternion.Euler(48, -25, 0);
            light.shadows = LightShadows.Soft;
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(5.8f, 4.1f, -12.5f);
            camera.transform.LookAt(new Vector3(0, 1.8f, .7f));
            camera.fieldOfView = 40;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 50;
            camera.cullingMask = ~(1 << 30);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.07f, .09f, .12f);
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.requiresColorTexture = true;
            cameraData.requiresDepthTexture = true;
            cameraData.renderPostProcessing = false;

            var probe = new GameObject("Baked environment reflection", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 2, 0);
            probe.size = new Vector3(30, 16, 30);
            probe.resolution = 256;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(.15f, .19f, .24f);
            probe.boxProjection = true;
            
            string reflectionPath = Art + "/Textures/PreviewEnvironment.exr";
            if (!Lightmapping.BakeReflectionProbe(probe, reflectionPath))
                throw new InvalidOperationException("Preview environment reflection bake failed.");
            AssetDatabase.ImportAsset(reflectionPath, ImportAssetOptions.ForceSynchronousImport);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(reflectionPath);
            if (!probe.customBakedTexture) throw new InvalidOperationException("Baked reflection cubemap missing.");

            var panel = Primitive("Glass mesh - UV anchored shards", PrimitiveType.Quad,
                new Vector3(-2.05f, 2.15f, 0), new Vector3(3.1f, 3.9f, 1), glass);
            Cube("Glass bottom frame", new Vector3(-2.05f, .17f, 0), new Vector3(3.28f, .16f, .15f), dark);
            Cube("Glass top frame", new Vector3(-2.05f, 4.13f, 0), new Vector3(3.28f, .12f, .15f), dark);
            Cube("Glass left frame", new Vector3(-3.64f, 2.15f, 0), new Vector3(.12f, 4.05f, .15f), dark);
            Cube("Glass right frame", new Vector3(-.46f, 2.15f, 0), new Vector3(.12f, 4.05f, .15f), dark);
            var sphere = Primitive("Mirror mesh - environment reflection", PrimitiveType.Sphere,
                new Vector3(1.7f, 1.9f, 0), Vector3.one * 2.7f, mirror);
            Cube("Mirror pedestal", new Vector3(1.7f, .28f, 0), new Vector3(2.1f, .56f, 2.1f), dark);
            Cube("Foreground occlusion reference", new Vector3(-2.8f, .6f, -.8f), new Vector3(.7f, 1.2f, .7f), orange);
            foreach (var obj in new[] { panel, sphere })
            {
                obj.isStatic = false;
                obj.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                obj.GetComponent<Renderer>().reflectionProbeUsage = ReflectionProbeUsage.Simple;
            }
            AssetDatabase.SaveAssets();
            
        }

        static Material MaterialAt(string path, Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            return material;
        }
        static Material Solid(string name, Color color)
        {
            var material = MaterialAt(Art + "/Materials/Preview_" + name + ".mat", Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .22f);
            EditorUtility.SetDirty(material);
            return material;
        }
        static GameObject Cube(string name, Vector3 position, Vector3 scale, Material material)
            => Primitive(name, PrimitiveType.Cube, position, scale, material);
        static GameObject Primitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.position = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ReflectionProbeStatic);
            return obj;
        }
        static string Argument(string key)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        [Serializable] sealed class CaptureReport
        {
            public Rect glassBounds, mirrorBounds;
            public string shader;
            public bool shaderErrors;
            public string[] cameraBehaviours;
        }
        static Rect ScreenBounds(Camera camera, Bounds bounds)
        {
            Vector2 low = Vector2.one, high = Vector2.zero;
            for (int i = 0; i < 8; ++i)
            {
                var point = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i&1)==0?-1:1, (i&2)==0?-1:1, (i&4)==0?-1:1));
                Vector2 uv = camera.WorldToViewportPoint(point);
                low = Vector2.Min(low, uv); high = Vector2.Max(high, uv);
            }
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }
        internal static void Capture(Camera camera, string path)
        {
            var target = new RenderTexture(1440, 900, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                camera.targetTexture = target;
                for (int i = 0; i < 3; ++i) camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                ShaderUtil.allowAsyncCompilation = previousAsync;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
