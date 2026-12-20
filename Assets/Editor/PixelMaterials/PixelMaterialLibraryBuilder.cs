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

namespace Kocp.PixelMaterials.Editor
{
    /// <summary>Reproducible, editor-only material conversion. Source images are never modified.</summary>
    public static class PixelMaterialLibraryBuilder
    {
        public const string Output = "Assets/Art/PixelMaterials";
        static readonly Dictionary<string, Texture2D> Sources = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Texture2D> Normals = new Dictionary<string, Texture2D>();
        static string sourceRoot;
        static LibraryConfig config;

        [Serializable] public class LibraryConfig
        {
            public float tileMetres;
            public int albedoPixelsPerMetre, normalPixelsPerMetre;
            public Definition[] materials;
            public string[] pending;
        }

        [Serializable] public class Definition
        {
            public string id, family, group, pattern, source, color, accent;
            public float smoothness, normalStrength, metallic, alpha, emission, variation;
        }

        [Serializable] public class BuildReport
        {
            public int materialCount, albedoSize, normalSize;
            public float tileMetres, albedoPixelsPerMetre, normalPixelsPerMetre;
            public string shader, uvConvention, sourceCredit;
            public string[] materialIds, pending;
        }

        [MenuItem("Tools/KOCP/Pixel Materials/Rebuild Library and Gallery")]
        public static void Build() => BuildSelection(false);

        [MenuItem("Tools/KOCP/Pixel Materials/Rebuild Clothing Materials")]
        public static void BuildClothing() => BuildSelection(true);

        static void BuildSelection(bool clothingOnly)
        {
            if (!clothingOnly && !Application.isBatchMode && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                throw new InvalidOperationException("Save the current untitled scene before generating an additive material gallery.");
            sourceRoot = Path.Combine(Directory.GetCurrentDirectory(), "Tools/PixelMaterials");
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < arguments.Length; i++)
                if (arguments[i] == "-pixelMaterialSourceRoot") sourceRoot = arguments[i + 1];
            config = JsonUtility.FromJson<LibraryConfig>(File.ReadAllText(Path.Combine(sourceRoot, "materials.json")));
            if (clothingOnly)
            {
                string[] families = { "Cloth", "Denim", "Tactical", "Webbing", "Leather", "Rubber", "Sportswear" };
                config.materials = config.materials.Where(d => families.Contains(d.family)).ToArray();
            }
            if (config.tileMetres <= 0 || config.materials.Length == 0)
                throw new InvalidOperationException("Invalid material library configuration.");
            int colorSize = Mathf.RoundToInt(config.tileMetres * config.albedoPixelsPerMetre);
            int normalSize = Mathf.RoundToInt(config.tileMetres * config.normalPixelsPerMetre);
            if (colorSize != 32 || normalSize != 64)
                throw new InvalidOperationException("This version expects 3.2 m, 10 px/m color and 20 px/m normals.");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("URP Lit shader is unavailable.");
            foreach (Definition def in config.materials.Where(d => !string.IsNullOrEmpty(d.source)))
                foreach (string file in new[] { def.source + "_color.jpg", def.source + "_normal.png" })
                    if (!File.Exists(Path.Combine(sourceRoot, ".cache", file)))
                        throw new FileNotFoundException("Run python Tools/PixelMaterials/fetch_sources.py first.", file);

            Directory.CreateDirectory(Output + "/Textures");
            Directory.CreateDirectory(Output + "/Preview/Meshes");
            Normals.Clear();
            var materials = new List<Material>();
            try
            {
                foreach (Definition def in config.materials)
                {
                    var owned = AssetDatabase.LoadAssetAtPath<Material>(Output + "/Materials/" + def.group + "/M_" + def.id + ".mat");
                    if (owned && owned.shader.name == "KOCP/Character Pixel Surface") { materials.Add(owned); continue; }
                    Shader materialShader = def.emission > 0 ? Shader.Find("KOCP/Pixel Emissive") : shader;
                    if (!materialShader || !materialShader.isSupported) throw new InvalidOperationException("Material shader is unavailable: " + def.id);
                    Texture2D albedo = BuildAlbedo(def, colorSize);
                    Texture2D normal = BuildNormal(def, normalSize);
                    string materialDirectory = Output + "/Materials/" + def.group;
                    Directory.CreateDirectory(materialDirectory);
                    string path = materialDirectory + "/M_" + def.id + ".mat";
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!material) { material = new Material(materialShader); AssetDatabase.CreateAsset(material, path); }
                    material.shader = materialShader;
                    material.name = "M_" + def.id;
                    material.shaderKeywords = Array.Empty<string>();
                    material.SetTexture("_BaseMap", albedo);
                    material.SetTexture("_BumpMap", normal);
                    material.SetColor("_BaseColor", new Color(1, 1, 1, def.alpha));
                    material.SetFloat("_BumpScale", def.normalStrength);
                    material.SetFloat("_Metallic", def.metallic);
                    material.SetFloat("_Smoothness", def.smoothness);
                    material.SetFloat("_WorkflowMode", 1);
                    material.SetFloat("_Cull", (float)CullMode.Back);
                    Vector2 scale = Vector2.one / config.tileMetres;
                    material.SetTextureScale("_BaseMap", scale);
                    material.SetTextureOffset("_BaseMap", Vector2.zero);
                    if (def.emission <= 0) material.EnableKeyword("_NORMALMAP");
                    bool transparent = def.alpha < 1;
                    material.SetFloat("_Surface", transparent ? 1 : 0);
                    material.SetFloat("_Blend", 0);
                    material.SetFloat("_AlphaClip", 0);
                    material.SetFloat("_ZWrite", transparent ? 0 : 1);
                    material.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
                    material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
                    material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    material.SetFloat("_DstBlendAlpha", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
                    material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
                    material.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
                    material.SetShaderPassEnabled("ShadowCaster", !transparent);
                    if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.SetTexture("_EmissionMap", def.emission > 0 ? albedo : null);
                    Color emission = Color.white * def.emission;
                    emission.a = 1;
                    material.SetColor("_EmissionColor", emission);
                    if (def.emission > 0) material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = def.emission > 0 ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                    material.enableInstancing = true;
                    if (def.family == "Skin") Kocp.Appearance.Editor.CharacterRenderingBuilder.ApplySkin(material, def.color);
                    EditorUtility.SetDirty(material);
                    materials.Add(material);
                }
                AssetDatabase.SaveAssets();
                if (!clothingOnly) BuildGallery(materials);
                Validate(materials, colorSize, normalSize);
                var report = new BuildReport
                {
                    materialCount = materials.Count, albedoSize = colorSize, normalSize = normalSize,
                    tileMetres = config.tileMetres, albedoPixelsPerMetre = colorSize / config.tileMetres,
                    normalPixelsPerMetre = normalSize / config.tileMetres, shader = shader.name + "; KOCP/Pixel Emissive for luminous surfaces",
                    uvConvention = "UV0: 1 unit = 1 metre along the surface. Material tiling = 1 / 3.2.",
                    sourceCredit = "Powered by Poly Haven; source assets CC0-1.0; see Tools/PixelMaterials/sources.json.",
                    materialIds = config.materials.Select(d => d.id).ToArray(), pending = config.pending
                };
                File.WriteAllText(Output + (clothingOnly ? "/ClothingReport.json" : "/BuildReport.json"), JsonUtility.ToJson(report, true) + "\n");
                AssetDatabase.Refresh();
                Debug.Log("PIXEL_MATERIAL_BUILD_OK: " + materials.Count + " materials; 32x32 / 64x64; 10 / 20 px per metre.");
            }
            finally
            {
                foreach (Texture2D source in Sources.Values) UnityEngine.Object.DestroyImmediate(source);
                Sources.Clear();
                Normals.Clear();
                EditorUtility.ClearProgressBar();
            }
        }

        public static void BuildBatch()
        {
            try
            {
                // A new batch project starts with an untitled scene; Unity disallows additive scene creation until it is saved.
                Scene startup = SceneManager.GetActiveScene();
                
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/KOCP/Pixel Materials/Open Gallery")]
        public static void OpenGallery()
        {
            BuildGallery(AssetDatabase.FindAssets("t:Material", new[] { Output + "/Materials" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).ToList());
        }

        static Color ParseColor(string hex)
        {
            if (!ColorUtility.TryParseHtmlString("#" + hex, out Color result))
                throw new InvalidOperationException("Invalid palette color: " + hex);
            return result;
        }

        static Texture2D LoadSource(string id, bool normal)
        {
            string file = id + (normal ? "_normal.png" : "_color.jpg");
            if (Sources.TryGetValue(file, out Texture2D source)) return source;
            source = new Texture2D(2, 2, TextureFormat.RGBA32, false, normal);
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(Path.Combine(sourceRoot, ".cache", file)), false))
                throw new InvalidOperationException("Cannot decode " + file);
            source.wrapMode = TextureWrapMode.Repeat;
            Sources.Add(file, source);
            return source;
        }

        // Area averaging occurs before palette quantization. Input photographs remain untouched.
        static Color[] Reduce(Texture2D source, int size, bool normal)
        {
            Color[] original = source.GetPixels();
            Color[] result = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int x0 = x * source.width / size, x1 = (x + 1) * source.width / size;
                int y0 = y * source.height / size, y1 = (y + 1) * source.height / size;
                Color sum = Color.clear;
                for (int sy = y0; sy < y1; sy++)
                for (int sx = x0; sx < x1; sx++)
                {
                    Color sample = original[sy * source.width + sx];
                    sum += normal ? sample : sample.linear;
                }
                sum /= (x1 - x0) * (y1 - y0);
                result[y * size + x] = normal ? sum : sum.gamma;
            }
            return result;
        }

        static Texture2D BuildAlbedo(Definition def, int size)
        {
            Color baseColor = ParseColor(def.color), accent = ParseColor(def.accent);
            Color[] pixels = new Color[size * size];
            if (!string.IsNullOrEmpty(def.source))
            {
                Color[] source = Reduce(LoadSource(def.source, false), size, false);
                float mean = source.Average(c => c.grayscale);
                float deviation = Mathf.Sqrt(source.Average(c => Mathf.Pow(c.grayscale - mean, 2)));
                for (int i = 0; i < pixels.Length; i++)
                {
                    float value = Mathf.Clamp((source[i].grayscale - mean) / Mathf.Max(deviation, .015f), -2, 2);
                    // Seven restrained shades retain large source forms without photographic noise.
                    float shade = Mathf.Round(value * 1.5f) / 1.5f;
                    float contrast = def.family == "Grass" || def.family == "Bark" || def.family == "Masonry" ? .16f : .10f;
                    if (def.variation > 0) contrast = def.variation;
                    Color color = baseColor * (1 + shade * contrast);
                    color.a = 1;
                    pixels[i] = color;
                }
            }
            else
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size, v = (y + .5f) / size;
                    float noise = PeriodicNoise(u, v);
                    Color color = baseColor;
                    switch (def.pattern)
                    {
                        case "plaid":
                            bool a = x % 8 < 3, b = y % 8 < 3;
                            color = Color.Lerp(baseColor, accent, a && b ? .95f : a || b ? .6f : 0);
                            if (x % 8 == 7 || y % 8 == 7) color *= 1.12f;
                            break;
                        case "stripes": color = x % 16 < 2 ? accent : baseColor; break;
                        case "panels": color = x % 16 < 5 ? accent : baseColor; break;
                        case "roof":
                            int row = y / 8;
                            color *= (x + row * 4) % 8 == 0 || y % 8 == 0 ? .57f : .85f + .25f * noise;
                            break;
                        case "foliage": color *= .72f + .16f * Mathf.Round(noise * 4); break;
                        case "hair": color *= .85f + .09f * Mathf.Round((.5f + .5f * Mathf.Sin(u * 16 * Mathf.PI)) * 3); break;
                        case "webbing": color *= y % 2 == 0 ? 1.14f : .86f; break;
                        case "fabric":
                            // Five broad, tileable shades at the library's real 10 px/m density.
                            float amplitude = def.variation > 0 ? def.variation : .04f;
                            color *= 1 + (Mathf.Round(noise * 4) / 2 - 1) * amplitude;
                            break;
                        case "skin": color *= .98f + Mathf.Round(noise * 2) * .02f; break;
                        case "flat": break;
                        default: color *= .96f + Mathf.Round(noise * 2) * .04f; break;
                    }
                    color.a = 1;
                    pixels[y * size + x] = color;
                }
            }
            return SaveTexture("T_" + def.id + "_Albedo", pixels, size, false);
        }

        static float PeriodicNoise(float u, float v)
        {
            return Mathf.Clamp01(.5f + .23f * Mathf.Sin(2 * Mathf.PI * (u * 3 + v * 2))
                + .16f * Mathf.Sin(2 * Mathf.PI * (u * 7 - v * 5))
                + .09f * Mathf.Cos(2 * Mathf.PI * (u * 11 + v * 13)));
        }

        static float Height(string pattern, float u, float v)
        {
            switch (pattern)
            {
                case "flat": return 0;
                case "roof":
                    int row = Mathf.FloorToInt(v * 4);
                    float tileU = Mathf.Repeat(u * 4 + (row % 2) * .5f, 1);
                    float tileV = Mathf.Repeat(v * 4, 1);
                    return tileU < .06f || tileV < .06f ? -.035f : .025f * Mathf.Sin(tileU * Mathf.PI) + .018f * tileV;
                case "foliage": return .03f * PeriodicNoise(u, v);
                case "hair": return .006f * Mathf.Sin(u * 16 * Mathf.PI) + .002f * PeriodicNoise(u, v);
                case "webbing": return .006f * Mathf.Cos(v * 32 * Mathf.PI);
                case "fabric": case "plaid": case "stripes": case "panels":
                    return .004f * Mathf.Sin(2 * Mathf.PI * (u * 12 + v * 8))
                        + .002f * Mathf.Cos(2 * Mathf.PI * (u * 8 - v * 12));
                case "brushed": return .001f * Mathf.Sin(u * 48 * Mathf.PI);
                case "skin": return .0005f * PeriodicNoise(u, v);
                default: return .003f * PeriodicNoise(u, v);
            }
        }

        static Texture2D BuildNormal(Definition def, int size)
        {
            string key = string.IsNullOrEmpty(def.source) ? def.pattern : def.source;
            if (Normals.TryGetValue(key, out Texture2D existing)) return existing;
            Color[] pixels = new Color[size * size];
            if (!string.IsNullOrEmpty(def.source))
            {
                Color[] source = Reduce(LoadSource(def.source, true), size, true);
                for (int i = 0; i < pixels.Length; i++)
                {
                    Vector3 n = new Vector3(source[i].r * 2 - 1, source[i].g * 2 - 1, source[i].b * 2 - 1).normalized;
                    pixels[i] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
                }
            }
            else
            {
                float step = 1f / size, metreStep = config.tileMetres / size;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size, v = (y + .5f) / size;
                    float dx = (Height(def.pattern, u + step, v) - Height(def.pattern, u - step, v)) / (2 * metreStep);
                    float dy = (Height(def.pattern, u, v + step) - Height(def.pattern, u, v - step)) / (2 * metreStep);
                    Vector3 n = new Vector3(-dx, -dy, 1).normalized;
                    pixels[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
                }
            }
            Texture2D normal = SaveTexture("T_" + key + "_Normal", pixels, size, true);
            Normals.Add(key, normal);
            return normal;
        }

        static Texture2D SaveTexture(string name, Color[] pixels, int size, bool normal)
        {
            string path = Output + "/Textures/" + name + ".png";
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, false, normal);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.convertToNormalmap = false;
            importer.flipGreenChannel = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.mipMapsPreserveCoverage = false;
            importer.anisoLevel = 0;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = size;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.isReadable = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Validate(List<Material> materials, int colorSize, int normalSize)
        {
            if (materials.Select(m => m.name).Distinct().Count() != materials.Count)
                throw new InvalidOperationException("Duplicate material identifiers.");
            foreach (Material material in materials)
            {
                if (material.shader.name == "KOCP/Character Pixel Surface")
                {
                    if (ShaderUtil.ShaderHasError(material.shader) || !material.GetTexture("_PatternAtlas") || !material.GetTexture("_ProfileData"))
                        throw new InvalidOperationException("Invalid shared character surface: " + material.name);
                    continue;
                }
                Texture albedo = material.GetTexture("_BaseMap"), normal = material.GetTexture("_BumpMap");
                if (!albedo || albedo.width != colorSize || albedo.height != colorSize || !normal || normal.width != normalSize || normal.height != normalSize)
                    throw new InvalidOperationException("Texture density failure: " + material.name);
                if (albedo.filterMode != FilterMode.Point || normal.filterMode != FilterMode.Point)
                    throw new InvalidOperationException("Filtering failure: " + material.name);
                if (Mathf.Abs(material.GetTextureScale("_BaseMap").x * albedo.width - 10) > .001f)
                    throw new InvalidOperationException("UV density failure: " + material.name);
                if (ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("Shader compilation failure: " + material.name);
            }
            foreach (string path in Directory.GetFiles(Output + "/Textures", "*_Normal.png"))
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
                texture.LoadImage(File.ReadAllBytes(path));
                foreach (Color color in texture.GetPixels())
                {
                    Vector3 n = new Vector3(color.r * 2 - 1, color.g * 2 - 1, color.b * 2 - 1);
                    if (Mathf.Abs(n.magnitude - 1) > .015f || n.z < 0)
                        throw new InvalidOperationException("Invalid normal vector in " + path);
                }
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        static Mesh StoreMesh(string name, Mesh mesh)
        {
            string path = Output + "/Preview/Meshes/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Mesh MetricPrimitive(PrimitiveType type, Vector3 dimensions, string name)
        {
            GameObject temporary = GameObject.CreatePrimitive(type);
            Mesh original = temporary.GetComponent<MeshFilter>().sharedMesh;
            Mesh result = PixelMaterialMetricUV.Create(original, Matrix4x4.Scale(dimensions), true);
            UnityEngine.Object.DestroyImmediate(temporary);
            return StoreMesh(name, result);
        }

        static GameObject AddMesh(string name, Mesh mesh, Material material, Vector3 position)
        {
            GameObject obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            obj.transform.position = position;
            return obj;
        }

        static void BuildGallery(List<Material> materials)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene gallery = Kocp.SceneManagement.Editor.PreviewScenes.Create();
            SceneManager.SetActiveScene(gallery);
            try
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.48f, .55f, .65f);
                RenderSettings.ambientEquatorColor = new Color(.42f, .43f, .43f);
                RenderSettings.ambientGroundColor = new Color(.22f, .25f, .24f);
                RenderSettings.reflectionIntensity = .9f;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                Cubemap reflection = new Cubemap(16, TextureFormat.RGBAHalf, false);
                for (int face = 0; face < 6; face++)
                {
                    Color[] pixels = new Color[256];
                    for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                        pixels[y * 16 + x] = Color.Lerp(new Color(.18f, .22f, .25f), new Color(.7f, .8f, .94f), y / 15f);
                    reflection.SetPixels(pixels, (CubemapFace)face);
                }
                reflection.Apply();
                string reflectionPath = Output + "/Preview/StudioReflection.asset";
                Cubemap oldReflection = AssetDatabase.LoadAssetAtPath<Cubemap>(reflectionPath);
                if (oldReflection) { EditorUtility.CopySerialized(reflection, oldReflection); UnityEngine.Object.DestroyImmediate(reflection); reflection = oldReflection; }
                else AssetDatabase.CreateAsset(reflection, reflectionPath);
                RenderSettings.customReflectionTexture = reflection;

                Light sun = new GameObject("Warm key", typeof(Light)).GetComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1, .9f, .76f);
                sun.intensity = 1.5f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(38, -35, 0);
                Light fill = new GameObject("Cool fill", typeof(Light)).GetComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = new Color(.58f, .72f, 1);
                fill.intensity = .45f;
                fill.transform.rotation = Quaternion.Euler(60, 130, 0);

                Mesh tile = MetricPrimitive(PrimitiveType.Cube, new Vector3(2.4f, .12f, 2.4f), "Tile_2p4m");
                Mesh cube = MetricPrimitive(PrimitiveType.Cube, new Vector3(.8f, .8f, .8f), "Cube_0p8m");
                Mesh sphere = StoreMesh("FacetedSphere_1m", PixelMaterialMetricUV.FacetedSphere(.5f, 10, 6));
                Material backdrop = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                backdrop.SetColor("_BaseColor", new Color(.13f, .17f, .18f));
                backdrop.SetFloat("_Smoothness", .1f);
                string backdropPath = Output + "/Preview/GalleryBackdrop.mat";
                Material existingBackdrop = AssetDatabase.LoadAssetAtPath<Material>(backdropPath);
                if (existingBackdrop) { EditorUtility.CopySerialized(backdrop, existingBackdrop); UnityEngine.Object.DestroyImmediate(backdrop); backdrop = existingBackdrop; }
                else AssetDatabase.CreateAsset(backdrop, backdropPath);

                const int columns = 8;
                int rows = Mathf.CeilToInt(materials.Count / (float)columns);
                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                for (int i = 0; i < materials.Count; i++)
                {
                    Vector3 origin = new Vector3((i % columns) * 3.1f, 0, -(i / columns) * 3.3f);
                    Material material = materials[i];
                    AddMesh(material.name + " 2.4m tile", tile, material, origin);
                    AddMesh(material.name + " 0.8m cube", cube, material, origin + new Vector3(-.55f, .46f, .3f));
                    AddMesh(material.name + " 1m faceted sphere", sphere, material, origin + new Vector3(.55f, .57f, .3f));
                    if (config.materials[i].alpha < 1)
                        AddMesh("Glass contrast backing", cube, materials.First(m => m.name == "M_PaintedMetal_Red"), origin + new Vector3(-.55f, .4f, .45f));
                    TextMesh label = new GameObject("Label " + material.name, typeof(TextMesh)).GetComponent<TextMesh>();
                    label.font = font;
                    label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                    label.text = (i + 1).ToString("D2") + "  " + config.materials[i].id.Replace('_', ' ');
                    label.fontSize = 48;
                    label.characterSize = .035f;
                    label.color = new Color(.87f, .9f, .86f);
                    label.anchor = TextAnchor.MiddleCenter;
                    label.transform.position = origin + new Vector3(0, .02f, -1.43f);
                    label.transform.rotation = Quaternion.Euler(75, 0, 0);
                }
                Mesh floor = MetricPrimitive(PrimitiveType.Cube, new Vector3(columns * 3.1f + 2, .12f, rows * 3.3f + 2), "GalleryFloor");
                Vector3 center = new Vector3((columns - 1) * 3.1f / 2, 0, -(rows - 1) * 3.3f / 2);
                AddMesh("Gallery floor", floor, backdrop, center + Vector3.down * .14f);
                Camera camera = new GameObject("Gallery Camera 75 degrees", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                camera.tag = "MainCamera";
                camera.orthographic = true;
                camera.orthographicSize = rows * 3.3f * .53f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.09f, .12f, .14f);
                camera.transform.rotation = Quaternion.Euler(75, 0, 0);
                camera.transform.position = center - camera.transform.forward * 65;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 150;
                camera.allowHDR = true;
                string profilePath = Output + "/Preview/GalleryTonemapping.asset";
                VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
                if (!profile) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, profilePath); }
                if (!profile.TryGet(out Tonemapping tonemapping))
                {
                    tonemapping = profile.Add<Tonemapping>(true);
                    AssetDatabase.AddObjectToAsset(tonemapping, profile);
                }
                tonemapping.mode.Override(TonemappingMode.Neutral);
                EditorUtility.SetDirty(profile);
                EditorUtility.SetDirty(tonemapping);
                Volume volume = new GameObject("Preview HDR tonemapping", typeof(Volume)).GetComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
                var cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.None;
                cameraData.renderShadows = true;
                AssetDatabase.SaveAssets();
                
                RenderPreview(camera, 2200, 2700, Output + "/Preview/MaterialGallery.png");

                // A close view makes the ten-centimetre color cells and finer normal lighting inspectable.
                foreach (GameObject root in gallery.GetRootGameObjects())
                {
                    Renderer renderer = root.GetComponent<Renderer>();
                    if (renderer && root.name != "Gallery floor" && (root.transform.position.x > 7.5f || root.transform.position.z < -4.8f))
                        renderer.enabled = false;
                }
                camera.orthographicSize = 3.4f;
                camera.transform.rotation = Quaternion.Euler(53, 0, 0);
                camera.transform.position = new Vector3(3.1f, .15f, -1.6f) - camera.transform.forward * 18;
                RenderPreview(camera, 1500, 1100, Output + "/Preview/MaterialCloseup.png");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(gallery, true);
            }
        }

        static void RenderPreview(Camera camera, int width, int height, string path)
        {
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            bool previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                camera.targetTexture = rt;
                camera.aspect = width / (float)height;
                camera.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
