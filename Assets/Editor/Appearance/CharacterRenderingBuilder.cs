using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Kocp.PixelMaterials.Editor;

namespace Kocp.Appearance.Editor
{
    public static class CharacterRenderingBuilder
    {
        public const string OutlineMaterialPath="Assets/Art/PixelMaterials/Effects/M_CharacterOutline.mat";
        public static void Configure()
        {
            var config=JsonUtility.FromJson<PixelMaterialLibraryBuilder.LibraryConfig>(File.ReadAllText("Tools/PixelMaterials/materials.json"));
            CharacterSurfaceBuilder.Build();
            var shader=Shader.Find("KOCP/Character Pixel Surface");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Pixel skin shader must compile.");
            foreach(var def in config.materials.Where(d=>d.family=="Skin"))
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Character/M_"+def.id+".mat");
                if(!material)throw new InvalidOperationException("Missing existing skin material: "+def.id);
                ApplySkin(material,def.color);
            }
            var outlineShader=Shader.Find("KOCP/Character Outline");
            if(!outlineShader||ShaderUtil.ShaderHasError(outlineShader))throw new InvalidOperationException("Outline shader must compile: "+(outlineShader?string.Join("; ",ShaderUtil.GetShaderMessages(outlineShader).Select(m=>m.message+" line "+m.line)):"not found"));
            Directory.CreateDirectory(Path.GetDirectoryName(OutlineMaterialPath));AssetDatabase.Refresh();
            var effect=AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if(!effect){effect=new Material(outlineShader);AssetDatabase.CreateAsset(effect,OutlineMaterialPath);}
            effect.shader=outlineShader;effect.SetColor("_OutlineColor",new Color(1,.58f,.62f,.8f));effect.SetFloat("_WidthPixels",2);EditorUtility.SetDirty(effect);
            foreach(string path in new[]{"Assets/Settings/PC_Renderer.asset","Assets/Settings/Mobile_Renderer.asset"})
            {
                var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                var feature=renderer.rendererFeatures.OfType<CharacterOutlineFeature>().FirstOrDefault();
                if(!feature){feature=ScriptableObject.CreateInstance<CharacterOutlineFeature>();feature.name="Character Outline";AssetDatabase.AddObjectToAsset(feature,renderer);renderer.rendererFeatures.Add(feature);}
                feature.Material=effect;feature.SetActive(true);feature.Create();renderer.SetDirty();EditorUtility.SetDirty(feature);EditorUtility.SetDirty(renderer);
            }
            AssetDatabase.SaveAssets();
            string reportPath="Assets/Art/PixelMaterials/BuildReport.json";
            var report=JsonUtility.FromJson<PixelMaterialLibraryBuilder.BuildReport>(File.ReadAllText(reportPath));
            report.shader="KOCP/Character Pixel Surface for characters; URP Lit for world; KOCP/Pixel Emissive for luminous surfaces; KOCP/Character Outline is one shared screen effect.";
            File.WriteAllText(reportPath,JsonUtility.ToJson(report,true)+"\n");AssetDatabase.ImportAsset(reportPath);
        }
        public static void ApplySkin(Material material,string hex)
        {
            if (material.shader.name == "KOCP/Character Pixel Surface") return;
            material.shader=Shader.Find("KOCP/Character Flat Skin");material.shaderKeywords=Array.Empty<string>();
            if(!ColorUtility.TryParseHtmlString("#"+hex,out var color))throw new InvalidOperationException("Invalid skin palette.");
            material.SetColor("_BaseColor",color);material.renderQueue=2000;material.enableInstancing=true;
            material.SetOverrideTag("RenderType","Opaque");EditorUtility.SetDirty(material);
        }
    }
}
