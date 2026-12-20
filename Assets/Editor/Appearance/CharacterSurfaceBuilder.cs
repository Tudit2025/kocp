using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Kocp.Appearance.Editor
{
    public static class CharacterSurfaceBuilder
    {
        public const string Root = "Assets/Art/PixelMaterials/CharacterSurfaces";
        public const string LibraryPath = Root + "/CharacterSurfaceLibrary.asset";
        const string Materials = "Assets/Art/PixelMaterials/Materials/Character";
        [Serializable] public sealed class ProfileData
        {
            public string id, displayName;
            public float tileMetres, normalStrength, patternStrength, roughness, metallic, specular, roughnessVariation;
            public bool anatomy;
        }
        [Serializable] public sealed class Tint { public string id, hex, surface; }
        [Serializable] public sealed class Config { public ProfileData[] profiles; public Tint[] colors; }

        [MenuItem("Tools/KOCP/Materials/Build Character Pixel Surfaces")]
        public static AppearanceSurfaceLibrary Build()
        {
            var config = JsonUtility.FromJson<Config>(File.ReadAllText("Tools/CharacterSurfaces/surfaces.json"));
            Directory.CreateDirectory(Root + "/Profiles"); Directory.CreateDirectory(Materials + "/Surfaces");
            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(Root + "/Textures", "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));
                importer.textureType = TextureImporterType.Default; importer.sRGBTexture = false;
                importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Repeat; importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.isReadable = true;
                importer.SaveAndReimport();
            }
            var shader = Shader.Find("KOCP/Character Pixel Surface");
            if (!shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Pixel surface shader failed: " + (shader ? string.Join("; ",ShaderUtil.GetShaderMessages(shader).Select(m=>m.message+" line "+m.line)) : "missing"));
            var library = Asset<AppearanceSurfaceLibrary>(LibraryPath); library.revision = 1;
            Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + name + ".png");
            library.profiles = config.profiles.Select(d =>
            {
                var p = Asset<AppearanceSurfaceProfile>(Root + "/Profiles/" + d.id + ".asset");
                p.id=d.id; p.displayName=d.displayName; p.pattern=Tex(d.id+"_Pattern"); p.normal=Tex(d.id+"_Normal"); p.response=Tex(d.id+"_Response");
                p.tileMetres=d.tileMetres; p.normalStrength=d.normalStrength; p.patternStrength=d.patternStrength;
                p.roughness=d.roughness; p.metallic=d.metallic; p.specular=d.specular; p.roughnessVariation=d.roughnessVariation; p.anatomy=d.anatomy;
                EditorUtility.SetDirty(p); return p;
            }).ToArray();
            library.colorIds=config.colors.Select(c=>c.id).ToArray();
            library.colors=config.colors.Select(c=>{ ColorUtility.TryParseHtmlString("#"+c.hex,out Color color); return color; }).ToArray();
            var parameters = Texture(Root + "/ProfileData.asset",4,16,TextureFormat.RGBAFloat,true);
            var pixels = new Color[64];
            for(int i=0;i<library.profiles.Length;i++)
            {
                var p=library.profiles[i]; pixels[i*4]=new Color(p.tileMetres,p.normalStrength,p.patternStrength,p.roughness);
                pixels[i*4+1]=new Color(p.metallic,p.specular,p.roughnessVariation,p.anatomy?1:0);
            }
            parameters.SetPixels(pixels); parameters.Apply(false); EditorUtility.SetDirty(parameters);
            var palette = Texture(Root + "/Palette.asset",32,1,TextureFormat.RGBA32,false);
            pixels=Enumerable.Repeat(Color.white,32).ToArray(); Array.Copy(library.colors,pixels,library.colors.Length);
            palette.SetPixels(pixels); palette.Apply(false); EditorUtility.SetDirty(palette);
            void Configure(Material m, int surface, int color, bool batch)
            {
                var p=library.profiles[surface]; m.shader=shader; m.shaderKeywords=Array.Empty<string>();
                m.SetTexture("_PatternAtlas",Tex("PatternAtlas")); m.SetTexture("_NormalAtlas",Tex("NormalAtlas"));
                m.SetTexture("_ResponseAtlas",Tex("ResponseAtlas")); m.SetTexture("_AnatomyMap",Tex("Body05_Anatomy"));
                m.SetTexture("_ProfileData",parameters); m.SetTexture("_Palette",palette);
                m.SetTexture("_BaseMap",p.pattern); m.SetTexture("_BumpMap",p.normal);
                m.SetTextureScale("_BaseMap",Vector2.one/p.tileMetres); m.SetTextureScale("_BumpMap",Vector2.one/p.tileMetres);
                m.SetFloat("_SurfaceIndex",surface); m.SetFloat("_ColorIndex",color); m.SetFloat("_UseVertexSurface",batch?1:0);
                m.SetColor("_BaseColor",library.colors[color]); m.SetFloat("_LightSteps",6); m.SetFloat("_ColorSteps",32); m.SetFloat("_Dither",.16f);
                m.enableInstancing=true; m.renderQueue=2000; m.SetOverrideTag("RenderType","Opaque"); EditorUtility.SetDirty(m);
            }
            Material Mat(string path)
            {
                var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);} return m;
            }
            library.sharedMaterial=Mat(Materials+"/Surfaces/M_CharacterPixelBatch.mat"); Configure(library.sharedMaterial,0,0,true);
            var variants=new List<AppearanceSurfaceLibrary.Variant>();
            for(int c=0;c<config.colors.Length;c++) for(int s=0;s<library.profiles.Length;s++)
            {
                string id=library.profiles[s].id;
                // Retain existing material GUIDs. Extra combinations share textures and profile data.
                if(id!=config.colors[c].surface && id!="Canvas" && id!="Denim" && id!="Tactical" && !(id=="Metal" && config.colors[c].surface=="Tactical")) continue;
                string path=id==config.colors[c].surface ? Materials+"/M_"+config.colors[c].id+".mat" : Materials+"/Surfaces/M_"+id+"_"+config.colors[c].id+".mat";
                var m=Mat(path); Configure(m,s,c,false);
                variants.Add(new AppearanceSurfaceLibrary.Variant{surfaceId=id,colorId=library.colorIds[c],surfaceIndex=s,colorIndex=c,material=m});
            }
            library.variants=variants.ToArray(); library.Validate(); EditorUtility.SetDirty(library);
            var body=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Characters/Body05/Body05_Mesh.asset");
            if(body){body.SetUVs(1,new List<Vector3>(body.vertices));body.SetUVs(2,new List<Vector3>(body.normals));EditorUtility.SetDirty(body);}
            AssetDatabase.SaveAssets(); return library;
        }

        public static void ConfigureItem(AppearanceItem item, AppearanceSurfaceLibrary library)
        {
            if(!item.mesh)return;
            string[] ids=item.id=="head_helmet"?new[]{"Metal","Tactical"}:new[]{"Canvas","Denim","Tactical"};
            var colors=item.materials.Select(m=>library.variants.First(v=>v.material==m).colorId).ToArray();
            item.surfaces=ids.Select(id=>new AppearanceSurfaceOption{id=id,displayName=library.profiles.First(p=>p.id==id).displayName,
                materials=colors.Select(c=>library.Find(id,c)).ToArray()}).ToArray();
            if(item.id=="head_helmet") item.materials=item.surfaces[0].materials;
        }

        static T Asset<T>(string path) where T:ScriptableObject
        {var a=AssetDatabase.LoadAssetAtPath<T>(path);if(!a){a=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(a,path);}return a;}
        static Texture2D Texture(string path,int w,int h,TextureFormat format,bool linear)
        {
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!t){t=new Texture2D(w,h,format,false,linear);AssetDatabase.CreateAsset(t,path);}
            t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;return t;
        }
    }
}
