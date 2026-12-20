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

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        const string EmercomPreview=Output+"/Preview/Emercom";

        [MenuItem("Tools/KOCP/Map Props/Rebuild Emercom Camp")]
        public static void BuildEmercom()
        {
            var hashes=HashLibrary();
            Catalog catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root,"catalog.json")));
            Report existing=JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/BuildReport.json"));
            entries=existing.entries.ToList();
            materials = MapSurfaceLibrary.Load();
            if(materials.Count!=73)throw new InvalidOperationException("Expected the supplied 73 materials.");
            foreach(string folder in new[]{Output+"/Prefabs/Emercom",Output+"/Meshes",EmercomPreview,EmercomPreview+"/Detail",Output+"/Preview/Meshes"})Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var issues=new List<string>();
            foreach(Item item in catalog.items.Where(i=>i.category=="Emercom"))
            {
                foreach(string variant in item.variants)
                {
                    string name=item.id+"_"+variant,mesh=Output+"/Meshes/SM_"+name+".asset",prefab=Output+"/Prefabs/Emercom/P_"+name+".prefab";
                    var geometry=new ScenePropGeometry(materials);ScenePropEmercom.Build(geometry,item.id,variant);
                    GameObject root=geometry.Save("P_"+name,mesh,out int triangles);
                    try
                    {
                        Entry e=Validate(root),old=entries.SingleOrDefault(x=>x.id==item.id&&x.variant==variant);
                        ValidateEmercom(root,item.id,variant);
                        e.index=old?.index??entries.Max(x=>x.index)+1;e.category=item.category;e.id=item.id;e.source=item.source;e.variant=variant;
                        e.prefab=prefab;e.mesh=mesh;e.triangles=triangles;
                        if(old!=null)entries.Remove(old);entries.Add(e);
                        PrefabUtility.SaveAsPrefabAsset(root,prefab);
                        if(triangles<item.minTriangles||triangles>item.maxTriangles)issues.Add(name+": "+triangles+" outside "+item.minTriangles+".."+item.maxTriangles);
                        Debug.Log("EMERCOM_ASSET "+name+" triangles="+triangles+" size="+e.size.ToString("F3"));
                    }
                    finally{UnityEngine.Object.DestroyImmediate(root);}
                }
            }
            entries=entries.OrderBy(x=>x.index).ToList();
            if(issues.Count>0)throw new InvalidOperationException("Emercom budgets:\n"+string.Join("\n",issues));
            ApplyDetailStandards(catalog);AssetDatabase.SaveAssets();
            CaptureEmercomPreviews();
            var after=HashLibrary();
            foreach(var pair in hashes)if(!after.TryGetValue(pair.Key,out string value)||value!=pair.Value)throw new InvalidOperationException("Material library changed: "+pair.Key);
            var previews=existing.previewScenes.ToList();previews.Add(EmercomPreview+"/CampAssembly.png");previews.Add(Output+"/Preview/EmercomGallery.png");
            foreach(string family in new[]{"Shelters","Perimeter","Medical","Equipment","Logistics"})previews.Add(Output+"/Preview/Emercom"+family+"Gallery.png");
            WriteReport(catalog,previews);
            WriteEmercomReport(catalog);
        }

        static void WriteEmercomReport(Catalog catalog)
        {
            var report=new Report{sourceRows=catalog.items.Count(x=>x.category=="Emercom"),entries=entries.Where(e=>e.category=="Emercom").ToArray()};
            report.prefabs=report.entries.Length;report.totalTriangles=report.entries.Sum(e=>e.triangles);report.materialLibraryCount=materials.Count;
            report.addedPrefabs=report.prefabs;report.addedTriangles=report.totalTriangles;
            report.maxUvEdgeError=report.entries.Max(e=>e.maxUvEdgeError);report.previewScenes=Directory.GetFiles(EmercomPreview,"*.png",SearchOption.AllDirectories).Select(p=>p.Replace('\\','/')).ToArray();
            File.WriteAllText(Output+"/EmercomReport.json",JsonUtility.ToJson(report,true));
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
            Debug.Log("EMERCOM_OK rows="+report.sourceRows+" prefabs="+report.prefabs+" triangles="+report.totalTriangles);
        }

        static void ValidateEmercom(GameObject root,string id,string variant)
        {
            foreach(MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=mf.sharedMesh;var v=mesh.vertices;var t=mesh.triangles;
                for(int k=0;k<t.Length;k+=3)
                    if(Vector3.Cross(v[t[k+1]]-v[t[k]],v[t[k+2]]-v[t[k]]).sqrMagnitude<1e-18f)throw new InvalidOperationException("Degenerate triangle: "+root.name);
            }
            if(root.GetComponentsInChildren<Light>().Length!=0||root.GetComponentsInChildren<Rigidbody>().Length!=0)throw new InvalidOperationException("Static assets must not add runtime behaviours.");
            if(new[]{"em_medtent","em_commandtent","em_sleeptent"}.Contains(id))
            {
                foreach(string group in new[]{"Frame","Walls","Roof","Floor","DoorFront","DoorRear","Anchors"})
                    if(!root.transform.Find(group))throw new InvalidOperationException("Missing tent component: "+group);
                Physics.SyncTransforms();
                bool hit=false;
                foreach(Collider c in root.GetComponentsInChildren<Collider>())
                    if(c.Raycast(new Ray(new Vector3(0,1.2f,-10),Vector3.forward),out _,20))hit=true;
                if(hit==(variant=="Open"))throw new InvalidOperationException("Tent door collision does not match its state: "+root.name);
            }
            if(id=="em_toilet")
            {
                Physics.SyncTransforms();
                bool hit=root.GetComponentsInChildren<Collider>().Any(c=>c.Raycast(new Ray(new Vector3(0,1.2f,-2),Vector3.forward),out _,2));
                if(hit==(variant=="Open"))throw new InvalidOperationException("Toilet entrance blocked in open state: "+root.name);
            }
            if(id=="em_corridor")
            {
                Physics.SyncTransforms();
                var colliders=root.GetComponentsInChildren<Collider>();
                bool blocked=colliders.Any(c=>c.Raycast(new Ray(new Vector3(0,1.2f,-5),Vector3.forward),out _,variant=="Corner"?5:10));
                if(variant=="Corner")blocked|=colliders.Any(c=>c.Raycast(new Ray(new Vector3(0,1.2f,0),Vector3.right),out _,3));
                if(blocked)throw new InvalidOperationException("Corridor passage blocked: "+root.name);
            }
        }

        public static void BuildEmercomBatch()
        {
            try
            {
                if(Environment.GetCommandLineArgs().Contains("-emercomIsolated"))
                {
                    // Isolated authoring project only. No pipeline or scene is copied into the live project.
                    Directory.CreateDirectory("Assets/EmercomStage");Directory.CreateDirectory("Assets/Scenes");AssetDatabase.Refresh();
                    var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/EmercomStage/Renderer.asset");
                    if(!data){data=ScriptableObject.CreateInstance<UniversalRendererData>();AssetDatabase.CreateAsset(data,"Assets/EmercomStage/Renderer.asset");}
                    var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/EmercomStage/Pipeline.asset");
                    if(!pipeline){pipeline=UniversalRenderPipelineAsset.Create(data);AssetDatabase.CreateAsset(pipeline,"Assets/EmercomStage/Pipeline.asset");}
                    pipeline.shadowDistance=100;pipeline.msaaSampleCount=1;pipeline.renderScale=1;
                    QualitySettings.renderPipeline=pipeline;GraphicsSettings.defaultRenderPipeline=pipeline;
                    EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single),"Assets/Scenes/ParkPrototype03.unity");
                    AssetDatabase.SaveAssets();
                }
                BuildEmercom();EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }

        static void CaptureEmercomPreviews()
        {
            Entry[] set=entries.Where(e=>e.category=="Emercom").ToArray();
            BuildGallery("Emercom",set);
            foreach(var family in new[]{
                new[]{"Shelters","em_medtent","em_commandtent","em_canopy","em_sleeptent","em_corridor","em_floor"},
                new[]{"Perimeter","em_entry","em_sign","em_fence","em_sandbag"},
                new[]{"Medical","em_cot","em_stretcher","em_medcart","em_medcase","em_iv","em_screen","em_oxygen"},
                new[]{"Equipment","em_furniture","em_board","em_generator","em_light","em_power"},
                new[]{"Logistics","em_pallet","em_water","em_fuel","em_sink","em_toilet","em_litter"}})
                BuildGallery("Emercom"+family[0],set.Where(e=>family.Skip(1).Contains(e.id)).ToArray());
            Scene old=SceneManager.GetActiveScene(),scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                Camera camera=SetupScene(30);
                foreach(Entry e in set)
                {
                    GameObject prop=Place(e,Vector3.zero);Bounds b=BoundsOf(prop);
                    try
                    {
                        foreach(bool rear in new[]{false,true})
                        {
                            camera.transform.rotation=Quaternion.Euler(28,rear?150:-30,0);Fit(camera,b,1.25f);camera.orthographicSize*=1.07f;
                            Render(camera,1000,800,EmercomPreview+"/Detail/"+e.id+"_"+e.variant+(rear?"_Rear":"_Front")+".png");
                        }
                        if((e.id.EndsWith("tent")||e.id=="em_toilet")&&e.variant=="Open")
                        {
                            prop.transform.Find("Roof").gameObject.SetActive(false);
                            camera.transform.rotation=Quaternion.Euler(62,-25,0);Fit(camera,BoundsOf(prop),1.25f);
                            Render(camera,1500,1200,EmercomPreview+"/Detail/"+e.id+"_Interior.png");
                        }
                        void Detail(string name,Vector3 center,Vector3 size,Vector3 angle)
                        {
                            camera.transform.rotation=Quaternion.Euler(angle);Fit(camera,new Bounds(center,size),1.25f);
                            Render(camera,1500,1200,EmercomPreview+"/Detail/"+name+".png");
                        }
                        if(e.id=="em_medtent"&&e.variant=="Open")Detail("TentAnchor",new Vector3(3.5f,1.2f,0),new Vector3(1.8f,2.5f,1.6f),new Vector3(22,-35,0));
                        if(e.id=="em_light"&&e.variant=="Tower")
                        {Detail("LightHeads",new Vector3(0,4.8f,.18f),new Vector3(1.5f,1,1.2f),new Vector3(20,-35,0));Detail("LightBase",new Vector3(0,.55f,0),new Vector3(2.3f,1.3f,2.3f),new Vector3(28,-30,0));}
                        if(e.id=="em_generator"&&e.variant=="Frame")Detail("GeneratorRear",new Vector3(.1f,.43f,.16f),new Vector3(1.1f,.8f,.9f),new Vector3(18,140,0));
                    }
                    finally{UnityEngine.Object.DestroyImmediate(prop);}
                }
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
            scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                PopulateEmercomAssembly();Camera camera=SetupScene(48);camera.transform.rotation=Quaternion.Euler(48,-25,0);
                Fit(camera,new Bounds(new Vector3(0,1.7f,0),new Vector3(35,7,29)),1.5f);
                AssetDatabase.SaveAssets();Render(camera,2400,1600,EmercomPreview+"/CampAssembly.png");
                camera.transform.rotation=Quaternion.Euler(75,0,0);Fit(camera,new Bounds(Vector3.zero,new Vector3(35,6,29)),1.5f);
                Render(camera,2400,1600,EmercomPreview+"/CampTopDown.png");
                foreach(GameObject obj in scene.GetRootGameObjects())if(obj.name.StartsWith("P_em_")&&obj.transform.Find("Roof"))obj.transform.Find("Roof").gameObject.SetActive(false);
                camera.transform.rotation=Quaternion.Euler(60,-22,0);Fit(camera,new Bounds(new Vector3(-7,1.1f,3),new Vector3(8,3,10)),1.5f);
                Render(camera,1800,1200,EmercomPreview+"/MedicalInterior.png");
                camera.transform.rotation=Quaternion.Euler(28,-25,0);Fit(camera,new Bounds(new Vector3(11,1.3f,2),new Vector3(9,4,9)),1.5f);
                Render(camera,1800,1200,EmercomPreview+"/UtilityDetail.png");
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
        }

        static void PopulateEmercomAssembly()
        {
            GameObject Put(string id,string variant,float x,float z,float y=0,float yaw=0)=>Place(entries.Single(e=>e.id==id&&e.variant==variant),new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));
            var ground=new ScenePropGeometry(materials);ground.Box(new Vector3(0,-.12f,0),new Vector3(34,.24f,28),"Soil_Gravel");
            ground.Box(new Vector3(0,.006f,-2),new Vector3(5,.012f,22),"Asphalt_Dark",false);
            ground.Save("Emercom assembly ground",Output+"/Preview/Meshes/EmercomGround.asset",out _);
            Put("em_medtent","Open",-7,3);Put("em_commandtent","Open",3,6);Put("em_sleeptent","Open",10,8);
            Put("em_corridor","Straight",-7,8.5f);Put("em_corridor","Connector",-7,10.3f);
            Put("em_canopy","Square",-6,-6);Put("em_canopy","Long",8,-5);
            Put("em_entry","Complete",0,-12);Put("em_sign","MedicalStanding",-3,-3);Put("em_sign","SupplyStanding",5,-8);
            for(int k=0;k<3;k++)
            {Put("em_cot",k==0?"Bare":k==1?"Mattress":"Blanket",-8.9f,1+k*2,.044f);Put("em_iv",k%2==0?"Single":"Double",-8.25f,1.4f+k*2,.044f);}
            Put("em_medcart","Tray",-5.2f,2,.044f);Put("em_medcart","Drawers",-5.2f,4,.044f);Put("em_screen","Triple",-5.6f,5.4f,.044f,90);
            Put("em_stretcher","Raised",-5.2f,.3f,.044f);Put("em_medcase","LargeOpen",-5.4f,6,.044f);Put("em_oxygen","Trolley",-9.2f,6,.044f);
            Put("em_furniture","LongTable",3,6,.044f);Put("radio","Unit",3.5f,6,.827f);Put("em_board","Standing",3,8,.044f);Put("em_furniture","Chair",3,5,.044f);
            foreach(float x in new[]{9f,11f})Put("em_cot","Blanket",x,8,.044f);Put("em_litter","Bag",9,6.6f,.044f);Put("em_litter","Bedroll",11,9.5f,.044f);
            Put("em_furniture","LongTable",-6,-6);Put("em_furniture","Chair",-6,-5);Put("em_medcase","SmallOpen",-6,-6,.78f);
            Put("em_pallet","Crates",7,-5);Put("em_pallet","Covered",9,-5);Put("em_pallet","Empty",8,-3);Put("supply","Open",10,-7);
            Put("em_generator","Enclosed",11,1);Put("em_generator","Frame",13,1);Put("em_power","Box",10,2);Put("em_light","Tower",13,4);
            Put("em_water","Tank",8,3);Put("em_sink","Double",8,1.5f);Put("em_fuel","Group",14,-1);Put("em_fuel","Drum",14,-2.8f);
            Put("em_toilet","Closed",14,8);Put("em_toilet","Open",14,10);Put("em_water","BarrelStand",11,5);Put("em_litter","WasteBag",15,8);
            for(int k=0;k<4;k++)Put("em_power","CableStraight",11,-.5f+k*2);Put("em_power","CableRamp",11,-.6f);
            Put("em_light","Tripod",-3,-7);Put("em_light","Tripod",4,-8);Put("em_sandbag","HighCorner",-4,-11);Put("em_sandbag","LowStraight",4,-11);
            for(int k=0;k<11;k++)Put("em_fence",k%4==0?"Screen":"Straight",-13.75f+k*2.5f,12.5f);
            for(int k=0;k<8;k++){Put("em_fence","Straight",-15,-8.75f+k*2.5f,0,90);if(k<5)Put("em_fence","Straight",16,-8.75f+k*2.5f,0,90);}
            Put("em_fence","GateOpen",-11,-11);Put("traffic","Cone",-2,-13);Put("traffic","Cone",2,-13);
            Put("em_litter","TippedCrate",6,-7);Put("em_litter","TarpFolded",7,-5,1.1f);
        }

        [MenuItem("Tools/KOCP/Map Props/Open Emercom Assembly (Unsaved)")]
        public static void OpenEmercomAssembly()
        {
            entries=JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/BuildReport.json")).entries.ToList();
            if(!entries.Any(e=>e.category=="Emercom"))throw new InvalidOperationException("Build Emercom assets first.");
            materials = MapSurfaceLibrary.Load();
            Kocp.SceneManagement.Editor.PreviewScenes.Create();PopulateEmercomAssembly();
            Camera camera=SetupScene(55);camera.transform.rotation=Quaternion.Euler(55,-25,0);Fit(camera,new Bounds(Vector3.zero,new Vector3(35,7,29)),1.5f);
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0,0,0),Quaternion.Euler(55,-25,0),28);
        }
    }
}
