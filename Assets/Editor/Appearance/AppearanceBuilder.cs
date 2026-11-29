using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Kocp.Appearance.Samples;
using Kocp.ProceduralAnimation;
using Kocp.ProceduralAnimation.Samples;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Editor
{
    public static class AppearanceBuilder
    {
        public const string Art = "Assets/Art/Characters/Appearance";
        public const string Game = "Assets/Game/Appearance";
        public const string CatalogPath = Game + "/AppearanceCatalog.asset";
        public const string PlayerPath = Game + "/Player_Appearance.prefab";
        public const string ScenePath = "Assets/Scenes/CharacterDemo.unity";
        const string Source = "Assets/Game/Weapons/Player_Weapons.prefab";
        const string MaterialRoot = "Assets/Art/PixelMaterials";

        [Serializable] sealed class Report
        {
            public string status = "PASS", bodySource = "Prototype02", materialPolicy = "Existing PixelMaterials shared assets only";
            public int detailRevision = 4, baselineMaximumTriangles = 1152, triangleBudget = 2304;
            public float headwearScale = 1.25f;
            public int armorStyles = 3;
            public float triangleRatioToBaseline;
            public int bodyTriangles, boneCount, categories = 4, items, combinations, paletteChecks, maximumTriangles, maximumMaterialGroups;
            public int characterRenderers = 1, newMaterials = 1, newSurfaceMaterials=0, newSurfaceTextures = 0, newShaders = 2;
            public int sharedOutlineEffectMaterials=1;
            public string skinShading="KOCP/Character Flat Skin",outline="Optional 2 px pale-red visible silhouette; no pass when all characters disable it";
            public bool metricUVs, sharedMaterialHashesUnchanged, originalBodyUnchanged, originalPlayerUnchanged;
            public string prefab = PlayerPath, scene = ScenePath;
            public string[] previews;
            public ItemGeometry[] itemGeometry;
        }
        [Serializable] sealed class ItemGeometry { public string id; public int triangles,footwearTriangles; }

        public static void BuildBatch()
        {
            try { Build(); Debug.Log("APPEARANCE_BUILD_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/KOCP/Appearance/Build Standard and Wardrobe")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try { CharacterDemoBuilder.Build(); }
            finally { if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }

        [MenuItem("Tools/KOCP/Appearance/Open Wardrobe")]
        public static void OpenWardrobe()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath); }

        public static void BuildAssets()
        {
            var before = HashMaterials();
            string originalBodyPath = "Assets/Art/Characters/Prototype02/Prototype02_Mesh.asset";
            string bodyHash = Hash(originalBodyPath), playerHash = Hash(Source);
            foreach (var folder in new[] { Art, Art + "/Meshes", Game, Game + "/Preview" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (!prefab) throw new InvalidOperationException("Build the existing weapon player first.");
            var source = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            var catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(CatalogPath);
            if (!catalog) { catalog = ScriptableObject.CreateInstance<AppearanceCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
            catalog.body = SaveMesh(AppearanceGeometry.Body(source.sharedMesh));
            catalog.boneNames = source.bones.Select(b => b.name).ToArray();
            catalog.skinMaterials = Mats("Skin_Light", "Skin_Medium", "Skin_Dark");
            catalog.hairMaterials = Mats("Hair_Black", "Hair_Brown", "Hair_Grey");
            var details = new AppearanceDetails(source.sharedMesh,catalog.boneNames);
            Mesh shoeDetails=SaveMesh(details.Footwear(false)),bootDetails=SaveMesh(details.Footwear(true));
            int Mask(params SurfaceRegion[] regions) => regions.Aggregate(0,(mask,region)=>mask | (1 << (int)region));
            var cloth = Mats("Cloth_Ivory","Cloth_Grey","Cloth_Navy","Cloth_PlaidRedBlack","Cloth_PlaidBlueWhite");
            var nylon = Mats("Tactical_Olive","Tactical_Sand","Tactical_Charcoal");
            var shoes = Mats("Leather_Black","Leather_Brown","Rubber_HardBlack");
            int torso = Mask(SurfaceRegion.Torso), shortSleeve = Mask(SurfaceRegion.ShortSleeve), longSleeve = Mask(SurfaceRegion.LongSleeve);
            int upperLegs = Mask(SurfaceRegion.Waist,SurfaceRegion.Thigh), lowerLegs = Mask(SurfaceRegion.Calf,SurfaceRegion.Ankle);
            catalog.items = new[]
            {
                new AppearanceItem { id="upper_vest",displayName="贴身背心",category=AppearanceCategory.UpperFitted,coloredRegions=torso,mesh=SaveMesh(details.Upper(0)),materials=cloth },
                new AppearanceItem { id="upper_short",displayName="贴身短袖",category=AppearanceCategory.UpperFitted,coloredRegions=torso|shortSleeve,mesh=SaveMesh(details.Upper(1)),materials=cloth },
                new AppearanceItem { id="upper_long",displayName="贴身长袖",category=AppearanceCategory.UpperFitted,coloredRegions=torso|shortSleeve|longSleeve,mesh=SaveMesh(details.Upper(2)),materials=cloth },
                new AppearanceItem { id="lower_jeans",displayName="长裤与低帮鞋",category=AppearanceCategory.LowerBody,coloredRegions=upperLegs|lowerLegs,footwearRegions=Mask(SurfaceRegion.Foot),mesh=SaveMesh(details.Lower(0)),footwearMesh=shoeDetails,materials=Mats("Denim_DarkBlue","Denim_LightBlue","Denim_Black"),footwearMaterials=shoes },
                new AppearanceItem { id="lower_shorts",displayName="短裤与低帮鞋",category=AppearanceCategory.LowerBody,coloredRegions=upperLegs,footwearRegions=Mask(SurfaceRegion.Foot),mesh=SaveMesh(details.Lower(1)),footwearMesh=shoeDetails,materials=nylon,footwearMaterials=shoes },
                new AppearanceItem { id="lower_cargo",displayName="工装裤与短靴",category=AppearanceCategory.LowerBody,coloredRegions=upperLegs|Mask(SurfaceRegion.Calf),footwearRegions=Mask(SurfaceRegion.Ankle,SurfaceRegion.Foot),mesh=SaveMesh(details.Lower(2)),footwearMesh=bootDetails,materials=nylon,footwearMaterials=shoes },
                new AppearanceItem { id="head_none",displayName="无头饰",category=AppearanceCategory.Headwear,materials=nylon },
                new AppearanceItem { id="head_cap",displayName="棒球帽",category=AppearanceCategory.Headwear,hiddenRegions=Mask(SurfaceRegion.Hair),mesh=SaveMesh(details.Headwear(false)),materials=nylon },
                new AppearanceItem { id="head_helmet",displayName="头盔",category=AppearanceCategory.Headwear,hiddenRegions=Mask(SurfaceRegion.Hair),mesh=SaveMesh(details.Headwear(true)),materials=nylon },
                new AppearanceItem { id="torso_vest_light",displayName="轻型护具",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Front,mesh=SaveMesh(details.LightArmor()),materials=nylon },
                new AppearanceItem { id="torso_vest",displayName="中型护具",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Front,mesh=SaveMesh(details.Vest()),materials=nylon },
                new AppearanceItem { id="torso_vest_heavy",displayName="重型护具",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Front,mesh=SaveMesh(details.HeavyArmor()),materials=nylon },
                new AppearanceItem { id="torso_pack",displayName="背包",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Back,mesh=SaveMesh(details.Backpack()),materials=nylon }
            };
            ItemSelection Pick(string id,int color=0,int footwear=0) => new ItemSelection { id=id,color=color,footwearColor=footwear };
            catalog.defaults = new AppearanceSelection { upper=Pick("upper_short"),lower=Pick("lower_jeans"),head=Pick("head_none") };
            catalog.presets = new[]
            {
                catalog.defaults.Copy(),
                new AppearanceSelection { skin=1,upper=Pick("upper_long",3),lower=Pick("lower_jeans",2,1),head=Pick("head_cap",2),additions=new[]{Pick("torso_pack",1)} },
                new AppearanceSelection { skin=1,upper=Pick("upper_long",1),lower=Pick("lower_cargo",0),head=Pick("head_helmet"),additions=new[]{Pick("torso_vest"),Pick("torso_pack")} }
            };
            catalog.presetNames = new[] { "便装", "野外", "战术" };
            catalog.Validate(); EditorUtility.SetDirty(catalog);
            var report = new Report { bodyTriangles=catalog.body.triangles.Length/3,boneCount=catalog.boneNames.Length,items=catalog.items.Length,metricUVs=true };
            ValidateCombinations(catalog,report);
            report.triangleRatioToBaseline=(float)report.maximumTriangles/report.baselineMaximumTriangles;
            report.itemGeometry=catalog.items.Select(item=>new ItemGeometry{id=item.id,triangles=item.mesh?item.mesh.triangles.Length/3:0,footwearTriangles=item.footwearMesh?item.footwearMesh.triangles.Length/3:0}).ToArray();
            if(report.maximumTriangles>report.triangleBudget||report.maximumMaterialGroups>7)
                throw new InvalidOperationException("Appearance detail exceeded the two-times geometry budget or existing material groups.");
            CreatePlayer(prefab,catalog);
            AssetDatabase.SaveAssets();
            ExportPreviews(catalog,report);
            ExportArmorHeadwearPreviews(catalog);
            report.sharedMaterialHashesUnchanged = SameHashes(before,HashMaterials());
            report.originalBodyUnchanged = bodyHash == Hash(originalBodyPath);
            report.originalPlayerUnchanged = playerHash == Hash(Source);
            if (!report.sharedMaterialHashesUnchanged || !report.originalBodyUnchanged || !report.originalPlayerUnchanged)
                throw new InvalidOperationException("Appearance build changed a protected source asset.");
            File.WriteAllText(Game + "/BuildReport.json",JsonUtility.ToJson(report,true)+"\n");
            AssetDatabase.Refresh();
        }

        static void ValidateCombinations(AppearanceCatalog catalog,Report report)
        {
            var armorIds=new[]{(string)null}.Concat(catalog.items.Where(x=>x.category==AppearanceCategory.TorsoAddon&&x.occupies==AttachmentLocation.Front).Select(x=>x.id)).ToArray();
            foreach(var upper in catalog.items.Where(x=>x.category==AppearanceCategory.UpperFitted))
            foreach(var lower in catalog.items.Where(x=>x.category==AppearanceCategory.LowerBody))
            foreach(var head in catalog.items.Where(x=>x.category==AppearanceCategory.Headwear))
            foreach(string armor in armorIds)
            for(int pack=0;pack<2;pack++)
            {
                var selection=catalog.defaults.Copy(); selection.upper.id=upper.id;selection.lower.id=lower.id;selection.head.id=head.id;
                var extra=new List<ItemSelection>();if(armor!=null)extra.Add(new ItemSelection{id=armor});if(pack!=0)extra.Add(new ItemSelection{id="torso_pack"});selection.additions=extra.ToArray();
                report.combinations++;
                for(int palette=0;palette<3;palette++)
                {
                    selection.head.color=palette%head.materials.Length;
                    for(int i=0;i<selection.additions.Length;i++)selection.additions[i].color=(palette+i+1)%catalog.Find(selection.additions[i].id).materials.Length;
                    var entry=AppearanceMeshCache.Acquire(catalog,selection);
                    try
                    {
                        report.paletteChecks++;report.maximumTriangles=Math.Max(report.maximumTriangles,entry.Mesh.triangles.Length/3);
                        report.maximumMaterialGroups=Math.Max(report.maximumMaterialGroups,entry.Materials.Length);
                        foreach(var material in entry.Materials)if(!AssetDatabase.GetAssetPath(material).StartsWith(MaterialRoot+"/",StringComparison.Ordinal))throw new InvalidOperationException("Appearance material is outside the existing library.");
                    }
                    finally{AppearanceMeshCache.Release(entry);}
                }
            }
        }

        static void CreatePlayer(GameObject source,AppearanceCatalog catalog)
        {
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                actor.name="Player_Appearance";
                var appearance=actor.AddComponent<CharacterAppearance>();appearance.Catalog=catalog;appearance.Target=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var outline=actor.AddComponent<CharacterOutline>();outline.Target=appearance.Target;
                appearance.SetInitialSelection(catalog.defaults);appearance.Apply(catalog.defaults);
                var baked=Object.Instantiate(appearance.Target.sharedMesh);baked.name="DefaultOutfit";baked.hideFlags=HideFlags.None;
                var materials=appearance.Target.sharedMaterials;appearance.Restore();
                appearance.Target.sharedMesh=SaveMesh(baked);appearance.Target.sharedMaterials=materials;
                appearance.Target.localBounds=catalog.bounds;
                PrefabUtility.SaveAsPrefabAsset(actor,PlayerPath);
            }
            finally{Object.DestroyImmediate(actor);}
        }

        static void CreateScene(AppearanceCatalog catalog)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
            actor.name="Player";
            var wardrobe=actor.AddComponent<AppearanceWardrobe>();
            wardrobe.Appearance=actor.GetComponent<CharacterAppearance>();wardrobe.Animation=actor.GetComponent<ProceduralAnimator>();
            wardrobe.Weapons=actor.GetComponent<GameWeaponController>();wardrobe.Input=actor.GetComponent<WeaponGameInput>();wardrobe.Motor=actor.GetComponent<CharacterMotor>();
            wardrobe.Input.ShowHUD=false;
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=1.3f;
            camera.transform.position=new Vector3(2,1.9f,4);camera.transform.LookAt(Vector3.up*.95f);camera.nearClipPlane=.05f;camera.farClipPlane=60;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.075f,.095f,.105f);
            wardrobe.Camera=camera;wardrobe.Input.Camera=camera;
            GroundAndLight();EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);
        }

        static void GroundAndLight()
        {
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="WardrobeGround";
            ground.transform.position=new Vector3(0,-.055f,0);
            var floorSize=new Vector3(24,.1f,24);
            var floor=Kocp.PixelMaterials.Editor.PixelMaterialMetricUV.Create(ground.GetComponent<MeshFilter>().sharedMesh,Matrix4x4.Scale(floorSize),true);
            floor.name="WardrobeGround_MetricUV";ground.GetComponent<MeshFilter>().sharedMesh=SaveMesh(floor);ground.GetComponent<BoxCollider>().size=floorSize;
            ground.GetComponent<Renderer>().sharedMaterial=Shared("Concrete_Dark");
            var light=new GameObject("Key Light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;
            light.transform.rotation=Quaternion.Euler(48,-35,0);light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.6f,.63f,.66f);
        }

        sealed class Ground:IGroundProbe
        {
            public bool Sample(Vector3 p,Vector3 up,float above,float below,out GroundContact contact)
            {contact=new GroundContact(new Vector3(p.x,0,p.z),Vector3.up);return true;}
        }

        static void ExportPreviews(AppearanceCatalog catalog,Report report)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);GroundAndLight();
            var camera=new GameObject("ReviewCamera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=1.12f;
            camera.nearClipPlane=.05f;camera.farClipPlane=60;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.075f,.095f,.105f);
            const int width=400,height=480;
            var rt=new RenderTexture(width,height,24);rt.Create();camera.targetTexture=rt;
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);var sheet=new Texture2D(width*3,height*2,TextureFormat.RGB24,false);
            var old=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
            report.previews=new[]{"01_Casual","02_Outdoor","03_Tactical","04_Kneeling","05_Back","06_Top75"};
            try
            {
                for(int view=0;view<6;view++)
                {
                    var actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
                    var appearance=actor.GetComponent<CharacterAppearance>();appearance.Apply(catalog.presets[Mathf.Min(view,2)]);
                    var animation=actor.GetComponent<ProceduralAnimator>();var weapons=actor.GetComponent<GameWeaponController>();
                    animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize(new Ground());weapons.Initialize();
                    for(int frame=0;frame<120;frame++)
                    {
                        var input=new AnimationInput{Grounded=true,Weapon=1,Crouch=view==3?1:0,AimPoint=new Vector3(0,1.3f,10)};
                        weapons.SetCommand(false,false,false,input.AimPoint);weapons.Tick(1f/60);animation.Evaluate(input,1f/60);
                    }
                    var baked=new Mesh();appearance.Target.BakeMesh(baked);
                    foreach(var v in baked.vertices)if(float.IsNaN(v.x)||float.IsInfinity(v.x)||float.IsNaN(v.y)||float.IsInfinity(v.y)||float.IsNaN(v.z)||float.IsInfinity(v.z))throw new InvalidOperationException("Nonfinite appearance pose.");
                    var render=new GameObject("BakedReview",typeof(MeshFilter),typeof(MeshRenderer));render.transform.SetParent(appearance.Target.transform,false);
                    render.GetComponent<MeshFilter>().sharedMesh=baked;render.GetComponent<MeshRenderer>().sharedMaterials=appearance.Target.sharedMaterials;appearance.Target.enabled=false;
                    Vector3 focus=Vector3.up*(view==3?.7f:.88f);
                    Vector3 offset=view==4?new Vector3(-2,1,-4):view==5?new Vector3(0,5,-1.34f):new Vector3(2,1,4);
                    camera.transform.position=focus+offset;camera.transform.LookAt(focus);camera.orthographicSize=view==5?1.05f:1.12f;
                    camera.Render();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                    File.WriteAllBytes(Game+"/Preview/"+report.previews[view]+".png",image.EncodeToPNG());
                    sheet.SetPixels((view%3)*width,(1-view/3)*height,width,height,image.GetPixels());
                    if(view==0||view==2)
                    {
                        weapons.ToggleHolster();
                        for(int frame=0;frame<120;frame++)
                        {
                            var relaxed=new AnimationInput{Grounded=true,Weapon=0,AimPoint=new Vector3(0,1.3f,10)};
                            weapons.SetCommand(false,false,false,relaxed.AimPoint);weapons.Tick(1f/60);animation.Evaluate(relaxed,1f/60);
                        }
                        appearance.Target.BakeMesh(baked);
                        camera.orthographicSize=1.02f;focus=Vector3.up*.92f;camera.transform.position=focus+new Vector3(.8f,.6f,4);camera.transform.LookAt(focus);
                        camera.Render();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                        File.WriteAllBytes(Game+"/Preview/"+(view==0?"Detail_Casual":"Detail_Tactical")+".png",image.EncodeToPNG());
                        if(view==0)
                        {
                            camera.orthographicSize=.26f;focus=new Vector3(0,.14f,.05f);camera.transform.position=focus+new Vector3(.7f,.55f,1.2f);camera.transform.LookAt(focus);
                            camera.Render();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                            File.WriteAllBytes(Game+"/Preview/Detail_Footwear.png",image.EncodeToPNG());
                        }
                    }
                    Object.DestroyImmediate(baked);Object.DestroyImmediate(actor);
                }
                sheet.Apply();File.WriteAllBytes(Game+"/Preview/Appearance_Review.png",sheet.EncodeToPNG());
                string beforePath=Game+"/Preview/Appearance_BeforeDetail.png";
                if(File.Exists(beforePath))
                {
                    var before=new Texture2D(2,2,TextureFormat.RGB24,false);var comparison=new Texture2D(width*6,height*2,TextureFormat.RGB24,false);
                    try
                    {
                        before.LoadImage(File.ReadAllBytes(beforePath));
                        if(before.width!=sheet.width||before.height!=sheet.height)throw new InvalidOperationException("Before/after preview dimensions differ.");
                        comparison.SetPixels(0,0,before.width,before.height,before.GetPixels());
                        comparison.SetPixels(sheet.width,0,sheet.width,sheet.height,sheet.GetPixels());comparison.Apply();
                        File.WriteAllBytes(Game+"/Preview/Appearance_BeforeAfter.png",comparison.EncodeToPNG());
                    }
                    finally{Object.DestroyImmediate(before);Object.DestroyImmediate(comparison);}
                }
            }
            finally
            {
                RenderTexture.active=old;camera.targetTexture=null;rt.Release();ShaderUtil.allowAsyncCompilation=async;
                Object.DestroyImmediate(rt);Object.DestroyImmediate(image);Object.DestroyImmediate(sheet);
            }
        }

        static void ExportArmorHeadwearPreviews(AppearanceCatalog catalog)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);GroundAndLight();
            var camera=new GameObject("ArmorReviewCamera").AddComponent<Camera>();camera.orthographic=true;
            camera.nearClipPlane=.05f;camera.farClipPlane=60;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.075f,.095f,.105f);
            const int width=480,height=560;
            var rt=new RenderTexture(width,height,24);rt.Create();camera.targetTexture=rt;
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            var armorSheet=new Texture2D(width*3,height*2,TextureFormat.RGB24,false);
            var motionSheet=new Texture2D(width*3,height*2,TextureFormat.RGB24,false);
            var headSheet=new Texture2D(width*2,height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
            string[] ids={"torso_vest_light","torso_vest","torso_vest_heavy"};
            try
            {
                for(int view=0;view<14;view++)
                {
                    var actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
                    var baked=new Mesh();
                    try
                    {
                        var appearance=actor.GetComponent<CharacterAppearance>();var selection=catalog.presets[2].Copy();
                        bool armor=view<6,motion=view>=8;
                        selection.head.id=armor?"head_none":view==6?"head_cap":"head_helmet";
                        selection.additions=armor?new[]{new ItemSelection{id=ids[view%3]}}:motion?new[]{new ItemSelection{id=ids[(view-8)%3]},new ItemSelection{id="torso_pack"}}:Array.Empty<ItemSelection>();
                        appearance.Apply(selection);
                        var animation=actor.GetComponent<ProceduralAnimator>();var weapons=actor.GetComponent<GameWeaponController>();
                        animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize(new Ground());weapons.Initialize();if(!motion)weapons.ToggleHolster();
                        for(int frame=0;frame<120;frame++)
                        {
                            var input=new AnimationInput{Grounded=true,Weapon=motion?1:0,Crouch=view>=11?1:0,AimPoint=new Vector3(0,1.3f,10)};
                            weapons.SetCommand(false,false,false,input.AimPoint);weapons.Tick(1f/60);animation.Evaluate(input,1f/60);
                        }
                        appearance.Target.BakeMesh(baked);
                        var render=new GameObject("BakedArmorReview",typeof(MeshFilter),typeof(MeshRenderer));render.transform.SetParent(appearance.Target.transform,false);
                        render.GetComponent<MeshFilter>().sharedMesh=baked;render.GetComponent<MeshRenderer>().sharedMaterials=appearance.Target.sharedMaterials;appearance.Target.enabled=false;
                        Vector3 focus=armor?Vector3.up*1.28f:motion?Vector3.up*(view>=11?.65f:.85f):appearance.Target.transform.TransformPoint(new Vector3(0,baked.bounds.max.y-.18f,.015f));
                        Vector3 offset=armor&&view>=3?new Vector3(-.8f,.25f,-4):new Vector3(.9f,.28f,4);
                        camera.orthographicSize=armor?.45f:motion?1.05f:.28f;camera.transform.position=focus+offset;camera.transform.LookAt(focus);
                        camera.Render();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                        if(armor)armorSheet.SetPixels((view%3)*width,(1-view/3)*height,width,height,image.GetPixels());
                        else if(motion)motionSheet.SetPixels(((view-8)%3)*width,(1-(view-8)/3)*height,width,height,image.GetPixels());
                        else headSheet.SetPixels((view-6)*width,0,width,height,image.GetPixels());
                    }
                    finally{Object.DestroyImmediate(actor);Object.DestroyImmediate(baked);}
                }
                armorSheet.Apply();headSheet.Apply();motionSheet.Apply();
                File.WriteAllBytes(Game+"/Preview/Armor_LightMediumHeavy.png",armorSheet.EncodeToPNG());
                File.WriteAllBytes(Game+"/Preview/Headwear_125.png",headSheet.EncodeToPNG());
                File.WriteAllBytes(Game+"/Preview/Armor_MotionReview.png",motionSheet.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=old;camera.targetTexture=null;rt.Release();ShaderUtil.allowAsyncCompilation=async;
                Object.DestroyImmediate(rt);Object.DestroyImmediate(image);Object.DestroyImmediate(armorSheet);Object.DestroyImmediate(headSheet);Object.DestroyImmediate(motionSheet);
            }
        }

        public static Mesh SaveMesh(Mesh mesh)
        {
            string path=Art+"/Meshes/"+mesh.name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing)
            {
                // Native Mesh vertex buffers must be replaced explicitly when topology grows.
                // CopySerialized can leave the old vertex buffer beside the new index buffer.
                existing.Clear(false);existing.indexFormat=mesh.indexFormat;
                existing.vertices=mesh.vertices;existing.normals=mesh.normals;existing.uv=mesh.uv;existing.tangents=mesh.tangents;
                existing.boneWeights=mesh.boneWeights;existing.bindposes=mesh.bindposes;
                existing.subMeshCount=mesh.subMeshCount;
                for(int i=0;i<mesh.subMeshCount;i++)existing.SetTriangles(mesh.GetTriangles(i),i,false);
                AppearanceBlendShapes.Copy(mesh,existing);
                existing.bounds=mesh.bounds;
                Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);return existing;
            }
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Material[] Mats(params string[] names)=>names.Select(Shared).ToArray();
        static Material Shared(string name)
        {
            foreach(var group in new[]{"Character","Scene","Props"})
            {var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+"/Materials/"+group+"/M_"+name+".mat");if(material)return material;}
            throw new InvalidOperationException("Required existing material is missing: "+name);
        }
        static string Hash(string path)
        {using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));}
        static Dictionary<string,string> HashMaterials()=>Directory.GetFiles(MaterialRoot,"*",SearchOption.AllDirectories)
            .Where(p=>!p.Contains("Preview")&&!p.EndsWith("BuildReport.json",StringComparison.Ordinal)).ToDictionary(p=>p,Hash);
        static bool SameHashes(Dictionary<string,string> a,Dictionary<string,string> b)=>a.Count==b.Count&&a.All(pair=>b.TryGetValue(pair.Key,out var hash)&&hash==pair.Value);
    }
}
