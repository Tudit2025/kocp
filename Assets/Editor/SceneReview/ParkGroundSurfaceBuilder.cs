using System;
using System.IO;
using System.Linq;
using Kocp.GroundSurfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        const string GroundLibrary = "Assets/Art/GroundSurfaces";
        const string GroundControlPath = "Assets/Game/ParkVisualReview/Settings/ParkGroundControl.png";
        static readonly Vector4 GroundRect = new Vector4(-38, -32, 76, 64);

        [MenuItem("Tools/KOCP/Ground Surfaces/Apply to Playable Park")]
        public static void ApplyGroundFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            ApplyGroundSurfaces();
            ApplyLayeredParkGrass();
            ApplyParkDebris();
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
        }

        public static void GroundBatch()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath);
                Directory.CreateDirectory("output/GroundSurfaces");
                CaptureGroundViews("Before");
                ApplyGroundSurfaces();
                ApplyLayeredParkGrass();
                ApplyParkDebris();
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                CaptureGroundViews("After");
                foreach (var shader in new[] { Shader.Find("KOCP/Ground/Layered"), Shader.Find("KOCP/Vegetation/DynamicGrass") })
                {
                    if (!shader || ShaderUtil.ShaderHasError(shader))
                        throw new InvalidOperationException("Ground/grass shader compilation failed: " + shader);
                }
                Debug.Log("GROUND_SURFACES_OK"); EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void ApplyGroundSurfaces()
        {
            Directory.CreateDirectory(GroundLibrary + "/Textures");
            Directory.CreateDirectory(GroundLibrary + "/Materials");
            var grassNormal = ImportGroundNormal("grass_ground");
            var soilNormal = ImportGroundNormal("brown_mud");
            var stoneNormal = ImportGroundNormal("rock_01");
            var concreteNormal = ImportGroundNormal("brushed_concrete");
            var gravelNormal = ImportGroundNormal("gravel");
            var macro = BakeMacro();
            var control = BakeGroundControl();
            var grass = GroundMaterial("ParkGrass", "Grass_Park", grassNormal, grassNormal, soilNormal, macro, true);
            var stone = GroundMaterial("RoughPaving", "Stone_Rough", stoneNormal, concreteNormal, soilNormal, macro, false);
            var light = GroundMaterial("LightPaving", "Concrete_Light", concreteNormal, stoneNormal, soilNormal, macro, false);
            var dark = GroundMaterial("PavingJoints", "Concrete_Dark", concreteNormal, stoneNormal, soilNormal, macro, false);
            var earth = GroundMaterial("Earth", "Soil_Earth", soilNormal, soilNormal, soilNormal, macro, false);
            var gravel = GroundMaterial("Gravel", "Soil_Gravel", gravelNormal, soilNormal, soilNormal, macro, false);
            foreach (var paving in new[] { stone, light })
            {
                paving.SetFloat("_Structure", 1); paving.SetFloat("_BumpScale", .36f);
                paving.SetFloat("_DetailStrength", .09f); paving.SetFloat("_Smoothness", .16f);
                EditorUtility.SetDirty(paving);
            }
            foreach (var loose in new[] { earth, gravel })
            {
                loose.SetFloat("_Structure", 0); loose.SetFloat("_SoilStrength", 0);
                loose.SetFloat("_Smoothness", .055f); loose.SetFloat("_BumpScale", .85f);
                loose.SetFloat("_BasePeriod", loose == earth ? 1.8f : 1.4f);
                loose.SetFloat("_DetailPeriod", loose == earth ? .65f : .28f);
                EditorUtility.SetDirty(loose);
            }
            var group = GameObject.Find("01 Ground and paving");
            if (!group) throw new InvalidOperationException("Park ground group missing.");
            Bind("ParkGround", m => grass);
            Bind("PathPaving", m => m.name.Contains("Stone_Rough") || m.name.Contains("RoughPaving") ? stone :
                m.name.Contains("Concrete_Light") || m.name.Contains("LightPaving") ? light : dark);
            var grassMaterial = AssetDatabase.LoadAssetAtPath<Material>(GrassMaterialPath);
            // The shared template stays map-neutral; each field binds its own mask to its runtime material.
            grassMaterial.SetTexture("_GroundControl", null);
            grassMaterial.SetVector("_GroundControlRect", new Vector4(0, 0, 200, 200));
            grassMaterial.SetFloat("_RootShade", .27f);
            grassMaterial.SetFloat("_DryVariation", .45f);
            EditorUtility.SetDirty(grassMaterial);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            if (review && review.GrassField)
            {
                review.GrassField.SurfaceControl = control;
                review.GrassField.SurfaceBounds = GroundRect;
                EditorUtility.SetDirty(review.GrassField);
            }
            if (review && review.Grass) review.Grass.ReleaseResources();

            void Bind(string name, Func<Material, Material> replace)
            {
                var item = group.transform.Find(name);
                if (!item) throw new InvalidOperationException("Missing ground renderer: " + name);
                var renderers = item.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("No surface renderers in " + name);
                foreach (var renderer in renderers)
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(replace).ToArray();
                    var binding = renderer.GetComponent<GroundSurfaceBinding>() ?? renderer.gameObject.AddComponent<GroundSurfaceBinding>();
                    binding.CoordinateRoot = group.transform; binding.Bounds = GroundRect; binding.ControlMap = control; binding.Apply();
                    EditorUtility.SetDirty(binding); EditorUtility.SetDirty(renderer);
                }
                var entity = item.GetComponent<Kocp.WorldMap.MapEntity>();
                if (entity) entity.InvalidatePresentation();
            }
        }

        static Texture2D ImportGroundNormal(string source)
        {
            string root = Path.GetFullPath("Tools/PixelMaterials/.cache");
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-groundSourceRoot");
            if (index >= 0 && index + 1 < args.Length) root = args[index + 1];
            string path = Path.Combine(root, source + "_normal.png");
            string output = GroundLibrary + "/Textures/N_" + source + ".png";
            // A normal rebuild may reuse the already generated library when source art is not staged.
            if (!File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(output)
                ?? throw new FileNotFoundException("Restore the archived Poly Haven source or pass -groundSourceRoot.", path);
            var input = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
            var result = new Texture2D(512, 512, TextureFormat.RGB24, false, true);
            try
            {
                input.LoadImage(File.ReadAllBytes(path));
                input.wrapMode = TextureWrapMode.Repeat;
                var pixels = new Color[512 * 512];
                for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++)
                {
                    Color c = input.GetPixelBilinear((x + .5f) / 512, (y + .5f) / 512);
                    var n = new Vector3(c.r * 2 - 1, c.g * 2 - 1, c.b * 2 - 1).normalized;
                    pixels[x + y * 512] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f);
                }
                result.SetPixels(pixels); result.Apply(); File.WriteAllBytes(output, result.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(input); Object.DestroyImmediate(result); }
            return ImportGroundTexture(output, true);
        }

        static Texture2D ImportGroundTexture(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = false; importer.convertToNormalmap = false;
            importer.wrapMode = TextureWrapMode.Repeat; importer.filterMode = FilterMode.Trilinear;
            importer.mipmapEnabled = true; importer.anisoLevel = 4; importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float PeriodicNoise(float u, float v)
        {
            float a = Mathf.PI * 2;
            return Mathf.Clamp01(.5f + .19f * Mathf.Sin(a * (u + v) + .4f) +
                .13f * Mathf.Cos(a * (u * 2 - v * 3) + 1.2f) + .1f * Mathf.Sin(a * (u * 5 + v * 4)) +
                .055f * Mathf.Cos(a * (u * 11 - v * 7)));
        }

        static Texture2D BakeMacro()
        {
            var pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            {
                float n = PeriodicNoise((x + .5f) / 128, (y + .5f) / 128);
                pixels[x + y * 128] = new Color(n, n, n);
            }
            return SaveControl(GroundLibrary + "/Textures/T_SurfaceVariation.png", 128, pixels);
        }

        static Texture2D BakeGroundControl()
        {
            var planting = GameObject.Find("03 Trees and planting");
            var trees = planting.transform.Cast<Transform>().Where(t => t.name.StartsWith("P_tree_", StringComparison.Ordinal))
                .Select(t => new Vector2(t.position.x, t.position.z)).ToArray();
            var pixels = new Color[512 * 512];
            for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++)
            {
                float u = (x + .5f) / 512, v = (y + .5f) / 512;
                Vector2 p = new Vector2(GroundRect.x + u * GroundRect.z, GroundRect.y + v * GroundRect.w);
                // Keep the coverage mask lower frequency than the normal detail. This also
                // limits adjacent-texel contrast where Repeat filtering crosses the map seam.
                float n = PeriodicNoise(u * 4, v * 4);
                float edge = Mathf.Exp(-Mathf.Pow(Mathf.Abs(Road(p)) / (.38f + n * .65f), 2));
                float root = 0;
                foreach (var tree in trees)
                {
                    Vector2 d = p - tree;
                    d.x -= Mathf.Round(d.x / GroundRect.z) * GroundRect.z;
                    d.y -= Mathf.Round(d.y / GroundRect.w) * GroundRect.w;
                    root = Mathf.Max(root, Mathf.Exp(-d.sqrMagnitude / (1.15f + n * 1.2f)));
                }
                float dry = Mathf.SmoothStep(.1f, .95f, PeriodicNoise(u * 3, v * 3));
                float bare = Mathf.SmoothStep(0, 1, Mathf.Clamp01((n - .60f) * 3)) * .55f;
                pixels[x + y * 512] = new Color(Mathf.Clamp01(edge * .7f + root * .82f + bare), dry, root * .7f + edge * .2f);
            }
            return SaveControl(GroundControlPath, 512, pixels);
        }

        static Texture2D SaveControl(string path, int size, Color[] pixels)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false, true);
            try { texture.SetPixels(pixels); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG()); }
            finally { Object.DestroyImmediate(texture); }
            return ImportGroundTexture(path, false);
        }

        static Material GroundMaterial(string id, string shared, Texture2D normal, Texture2D detail, Texture2D soil, Texture2D macro, bool grass)
        {
            string path = GroundLibrary + "/Materials/M_Ground_" + id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("KOCP/Ground/Layered")); AssetDatabase.CreateAsset(material, path); }
            material.shader = Shader.Find("KOCP/Ground/Layered"); material.enableInstancing = true;
            var source = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Scene/M_" + shared + ".mat");
            var soilSource = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Scene/M_Soil_Earth.mat");
            if (!source || !soilSource) throw new InvalidOperationException("Missing shared surface palette: " + shared);
            material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            material.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            material.SetTexture("_BumpMap", normal); material.SetTexture("_DetailNormal", detail);
            material.SetTexture("_SoilMap", soilSource.GetTexture("_BaseMap")); material.SetTexture("_SoilNormal", soil);
            material.SetTexture("_MacroMap", macro);
            material.SetFloat("_BumpScale", grass ? .8f : .55f);
            material.SetFloat("_DetailStrength", grass ? .22f : .13f);
            material.SetFloat("_Variation", grass ? .3f : .15f);
            material.SetFloat("_SoilStrength", grass ? 1 : .12f);
            material.SetFloat("_DryStrength", grass ? .55f : 0);
            material.SetFloat("_Smoothness", grass ? .07f : .2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void CaptureGroundViews(string suffix)
        {
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var camera = review.View;
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float size = camera.orthographicSize, aspect = camera.aspect, fov = camera.fieldOfView;
            bool orthographic = camera.orthographic, animate = review.GrassField.AnimateInEditor;
            try
            {
                review.GrassField.AnimateInEditor = false;
                review.Grass.ReleaseResources(); review.Grass.Tick(1.25f);
                Render(camera, "output/GroundSurfaces/Gameplay_" + suffix + ".png");
                camera.orthographic = true; camera.orthographicSize = 6.4f;
                camera.transform.rotation = Quaternion.Euler(68, 30, 0);
                camera.transform.position = new Vector3(6, 0, -5) - camera.transform.forward * 24;
                Render(camera, "output/GroundSurfaces/Detail_" + suffix + ".png");
                camera.orthographicSize = 2.35f;
                camera.transform.position = new Vector3(-4.8f,0,-10) - camera.transform.forward*18;
                Render(camera, "output/GroundSurfaces/Paving_" + suffix + ".png");
                camera.orthographicSize = 3.7f;
                camera.transform.position = new Vector3(.2f,0,-9.3f) - camera.transform.forward*18;
                Render(camera, "output/GroundSurfaces/Dressing_" + suffix + ".png");
                camera.orthographicSize = 4.6f;
                camera.transform.position = new Vector3(-14,0,-11) - camera.transform.forward*22;
                Render(camera, "output/GroundSurfaces/Meadow_" + suffix + ".png");
                camera.orthographicSize = 6.4f;
                camera.transform.position = new Vector3(6,0,-5) - camera.transform.forward*24;
                review.GrassField.enabled = false;
                Render(camera, "output/GroundSurfaces/Surface_" + suffix + ".png");
            }
            finally
            {
                review.GrassField.enabled = true; review.GrassField.AnimateInEditor = animate;
                review.Grass.ReleaseResources(); camera.orthographic = orthographic; camera.orthographicSize = size;
                camera.fieldOfView = fov; camera.aspect = aspect; camera.transform.SetPositionAndRotation(position, rotation);
            }
        }
    }
}
