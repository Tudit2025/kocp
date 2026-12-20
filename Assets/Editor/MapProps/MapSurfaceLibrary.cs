using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static class MapSurfaceLibrary
    {
        public const string Root = "Assets/Art/MapSurfaces";
        const string PixelRoot = "Assets/Art/PixelMaterials/Materials";
        [Serializable] class PixelPalette { public int materialCount; public string[] materialIds; }
        [Serializable] class Config { public Definition[] materials; }
        [Serializable] class Definition { public string id, family, source, color; public float smoothness, metallic, normalStrength; }
        [Serializable] class Surface { public string id, material, source; public float tileMetres, albedoPixelsPerMetre, normalPixelsPerMetre; }
        [Serializable] class Manifest
        {
            public int version = 1;
            public string style = "Stylized palette with restrained PBR detail";
            public string sourceManifest = "Tools/PixelMaterials/sources.json", sourceLicense = "CC0-1.0";
            public string lighting = "Dynamic lights and probes. Lightmap UVs and lightmap baking are not qualified.";
            public Surface[] surfaces;
        }

        public static Dictionary<string, Material> LoadPixelPalette()
        {
            var palette = JsonUtility.FromJson<PixelPalette>(File.ReadAllText("Assets/Art/PixelMaterials/BuildReport.json"));
            if (palette?.materialIds == null || palette.materialIds.Length == 0 || palette.materialIds.Length != palette.materialCount)
                throw new InvalidDataException("Missing canonical pixel material inventory.");
            var ids = new HashSet<string>(palette.materialIds, StringComparer.Ordinal);
            if (ids.Count != palette.materialIds.Length) throw new InvalidDataException("Duplicate canonical material ID.");
            var result = AssetDatabase.FindAssets("t:Material", new[] { PixelRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<Material>).Where(m => m && m.name.StartsWith("M_", StringComparison.Ordinal) && ids.Contains(m.name.Substring(2)))
                .ToDictionary(m => m.name.Substring(2), m => m);
            if (result.Count != ids.Count) throw new InvalidDataException("Canonical pixel material is missing.");
            return result;
        }

        public static Dictionary<string, Material> Load()
        {
            var result = LoadPixelPalette();
            if (Directory.Exists(Root + "/Materials"))
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "/Materials" }))
                {
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    string id = material.name.Substring(2);
                    if (!result.ContainsKey(id)) throw new InvalidOperationException("Map surface has no canonical palette ID: " + id);
                    result[id] = material;
                }
            return result;
        }

        public static void Build(string sourceRoot, IEnumerable<string> ids)
        {
            var config = JsonUtility.FromJson<Config>(File.ReadAllText(Path.Combine(sourceRoot, "materials.json")));
            var selected = new HashSet<string>(ids);
            Shader shader = Shader.Find("KOCP/Map Surface");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Map Surface shader must compile.");
            Directory.CreateDirectory(Root + "/Textures");
            Directory.CreateDirectory(Root + "/Materials");
            var sources = config.materials.Where(d => selected.Contains(d.id) && !string.IsNullOrEmpty(d.source)).Select(d => d.source).Distinct();
            foreach (string source in sources)
            {
                foreach (string suffix in new[] { "_color.jpg", "_normal.png" })
                {
                    string from = Path.Combine(sourceRoot, ".cache", source + suffix);
                    string to = Root + "/Textures/" + source + suffix;
                    File.Copy(from, to, true);
                    AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(to);
                    bool normal = suffix.Contains("normal");
                    importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    importer.sRGBTexture = !normal;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.mipmapEnabled = true;
                    importer.anisoLevel = 8;
                    importer.maxTextureSize = 1024;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }
            }
            AssetDatabase.Refresh();
            var original = LoadPixelPalette();
            var manifest = File.Exists(Root + "/Library.json")
                ? (JsonUtility.FromJson<Manifest>(File.ReadAllText(Root + "/Library.json")).surfaces ?? Array.Empty<Surface>()).Where(s => !selected.Contains(s.id)).ToList()
                : new List<Surface>();
            foreach (Definition definition in config.materials.Where(d => selected.Contains(d.id)))
            {
                string path = Root + "/Materials/M_" + definition.id + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.name = "M_" + definition.id;
                if (definition.family == "Glass" || definition.family == "Emissive")
                {
                    material.CopyPropertiesFromMaterial(original[definition.id]);
                    material.shader = original[definition.id].shader;
                    if (definition.family == "Glass")
                    {
                        material.SetTexture("_BaseMap", Texture2D.whiteTexture);
                        material.SetTexture("_BumpMap", null);
                        material.DisableKeyword("_NORMALMAP");
                        material.SetColor("_BaseColor", new Color(.32f, .43f, .46f, .55f));
                        material.SetFloat("_Smoothness", .87f);
                    }
                }
                else
                {
                    material.shader = shader;
                    material.shaderKeywords = Array.Empty<string>();
                    ColorUtility.TryParseHtmlString("#" + definition.color, out Color palette);
                    bool source = !string.IsNullOrEmpty(definition.source);
                    material.SetTexture("_BaseMap", source ? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + definition.source + "_color.jpg") : Texture2D.whiteTexture);
                    material.SetTexture("_BumpMap", source ? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + definition.source + "_normal.png") : null);
                    Color tint = palette;
                    if (definition.family == "Foliage")
                    {
                        tint = definition.id == "Foliage_Deep" ? new Color(.20f,.29f,.12f)
                            : definition.id == "Foliage_YellowGreen" ? new Color(.43f,.48f,.19f) : new Color(.31f,.40f,.16f);
                    }
                    material.SetColor("_BaseColor", tint);
                    float period = definition.family == "Wood" ? 1.7f : definition.family == "Bark" ? 1.2f : 2.4f;
                    material.SetTextureScale("_BaseMap", Vector2.one / period);
                    material.SetFloat("_BumpScale", source ? Mathf.Min(.26f, definition.normalStrength) : 0);
                    material.SetFloat("_SourceColor", source ? .45f : 0);
                    material.SetFloat("_Smoothness", definition.family == "Metal" ? .50f
                        : definition.family == "PaintedMetal" ? .48f : definition.family == "Wood" ? .22f
                        : definition.family == "Polymer" ? .28f : definition.family == "Foliage" ? .24f : .12f);
                    material.SetFloat("_Metallic", definition.family == "Metal" ? .9f : 0);
                    material.SetFloat("_Variation", source ? .05f : definition.family == "PaintedMetal" ? .035f : .08f);
                    material.SetFloat("_DetailScale", definition.family == "Metal" ? 160 : definition.family == "Foliage" ? 80 : 65);
                    material.SetFloat("_DetailStrength", definition.family == "Metal" || definition.family == "PaintedMetal" ? .025f : .07f);
                    material.SetFloat("_Grain", definition.family == "Wood" || definition.family == "Metal" ? .85f : 0);
                    material.SetFloat("_Weathering", .10f);
                    material.SetFloat("_Foliage", definition.family == "Foliage" ? .65f : 0);
                    material.SetFloat("_Cull", 2);
                }
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                float tiling = material.GetTextureScale("_BaseMap").x;
                var albedo = material.GetTexture("_BaseMap");
                var normalMap = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
                manifest.Add(new Surface { id = definition.id, material = path, source = definition.source,
                    tileMetres = tiling > 0 ? 1 / tiling : 0,
                    albedoPixelsPerMetre = albedo ? albedo.width * tiling : 0,
                    normalPixelsPerMetre = normalMap ? normalMap.width * tiling : 0 });
            }
            File.WriteAllText(Root + "/Library.json", JsonUtility.ToJson(new Manifest { surfaces = manifest.ToArray() }, true));
            AssetDatabase.ImportAsset(Root + "/Library.json");
            AssetDatabase.SaveAssets();
        }
    }
}
