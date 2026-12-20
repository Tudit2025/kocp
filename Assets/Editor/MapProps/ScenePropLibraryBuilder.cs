using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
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
        const string Output="Assets/Art/MapProps", MaterialRoot="Assets/Art/PixelMaterials";
        [Serializable] public class Catalog { public int version; public Item[] items; }
        [Serializable] public class Item { public string category,id,source; public string[] variants; public int minTriangles,maxTriangles; }
        [Serializable] public class Entry { public int index,triangles,renderers,colliders,previousTriangles; public string category,id,source,variant,prefab,mesh; public Vector3 size; public string[] materials; public float maxUvEdgeError,triangleMultiplier; }
        [Serializable] public class Report { public int sourceRows,prefabs,materialLibraryCount,newMaterials,detailLevel=2,totalTriangles,previousTotalTriangles,baselinePrefabs,addedPrefabs,baselineTriangles,addedTriangles; public string units="1 unit = 1 metre",status="Static map library",surfaceProfile="PixelMaterials"; public float albedoPixelsPerMetre=10,normalPixelsPerMetre=20,maxUvEdgeError,triangleMultiplier,minPrefabTriangleMultiplier; public Entry[] entries; public string[] previewScenes; }
        static Dictionary<string,Material> materials;
        static List<Entry> entries;
        static string Root {get{string[] a=Environment.GetCommandLineArgs();int n=Array.IndexOf(a,"-mapPropSourceRoot");return n>=0&&n+1<a.Length?a[n+1]:Path.GetFullPath("Tools/MapProps");}}
        static void Folder(string path){Directory.CreateDirectory(path);AssetDatabase.Refresh();}
        static Dictionary<string,string> HashLibrary()=>Directory.GetFiles(MaterialRoot,"*",SearchOption.AllDirectories).Where(p=>new[]{".mat",".png",".shader"}.Contains(Path.GetExtension(p))).ToDictionary(p=>p,p=>{using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(File.ReadAllBytes(p)));});
        [MenuItem("Tools/KOCP/Map Props/Rebuild Library and Previews")]
        public static void Build()
        {
            Catalog catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root,"catalog.json"),Encoding.UTF8));
            if(catalog?.items==null||catalog.items.Length==0)throw new InvalidOperationException("Missing prop catalog");
            var hashes=HashLibrary();
            materials = MapSurfaceLibrary.Load();
            if(materials.Count!=73)throw new InvalidOperationException("Expected the supplied 73-material library; refusing to substitute materials.");
            foreach(string path in new[]{Output,Output+"/Meshes",Output+"/Prefabs",Output+"/Preview",Output+"/Preview/Meshes"})Directory.CreateDirectory(path);
            foreach(string category in catalog.items.Select(x=>x.category).Distinct())Directory.CreateDirectory(Output+"/Prefabs/"+category);
            AssetDatabase.Refresh();entries=new List<Entry>();
            foreach(Item item in catalog.items)
            {
                for(int n=0;n<item.variants.Length;n++)
                {
                    string variant=item.variants[n],name=item.id+"_"+variant,path=Output+"/Prefabs/"+item.category+"/P_"+name+".prefab",mesh=Output+"/Meshes/SM_"+name+".asset";
                    var geometry=new ScenePropGeometry(materials);ScenePropRecipes.Build(geometry,item.id,variant,n);
                    GameObject root=geometry.Save("P_"+name,mesh,out int triangles);
                    try
                    {
                        if(item.id=="weedblade"||item.id=="weedshort")foreach(MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>()){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;}
                        if(item.id.StartsWith("debris_",StringComparison.Ordinal))ConfigureDebris(root,item.id);
                        Entry entry=Validate(root);entry.index=entries.Count+1;entry.category=item.category;entry.id=item.id;entry.source=item.source;entry.variant=variant;entry.prefab=path;entry.mesh=mesh;entry.triangles=triangles;
                        PrefabUtility.SaveAsPrefabAsset(root,path);entries.Add(entry);
                    }
                    finally{UnityEngine.Object.DestroyImmediate(root);}
                }
                Debug.Log("MapProps built "+item.id+" ("+item.variants.Length+")");
            }
            AssetDatabase.SaveAssets();
            ApplyDetailStandards(catalog);
            var scenes=new List<string>();
            foreach(string category in catalog.items.Select(x=>x.category).Distinct()){BuildGallery(category,entries.Where(x=>x.category==category).ToArray());scenes.Add(Output+"/Preview/"+category+"Gallery.png");}
            BuildParkDemo();scenes.Add(Output+"/Preview/ParkAssembly.png");
            CaptureDetailPreviews(false);
            CaptureBroadcastPreview();scenes.Add(Output+"/Preview/BroadcastModernTwin.png");
            CaptureWeedPreviews();scenes.Add(Output+"/Preview/WeedPrototype.png");scenes.Add(Output+"/Preview/WeedPatch.png");
            if(catalog.items.Any(i=>i.category=="Emercom")){CaptureEmercomPreviews();scenes.Add(Output+"/Preview/Emercom/CampAssembly.png");}
            if(catalog.items.Any(i=>i.category=="Decoration")){CaptureDebrisPreviews();scenes.Add(DebrisPreview+"/Gallery.png");scenes.Add(DebrisPreview+"/Scatter.png");}
            var afterHashes=HashLibrary();foreach(var pair in hashes)if(!afterHashes.TryGetValue(pair.Key,out string value)||value!=pair.Value)throw new InvalidOperationException("Supplied material library was modified: "+pair.Key);
            if(Directory.GetFiles(Output,"*.mat",SearchOption.AllDirectories).Length!=0)throw new InvalidOperationException("New materials are forbidden");
            WriteReport(catalog,scenes);
            if(catalog.items.Any(i=>i.category=="Emercom"))WriteEmercomReport(catalog);
            if(catalog.items.Any(i=>i.category=="Decoration"))WriteDebrisReport(catalog);
        }
        static void ApplyDetailStandards(Catalog catalog)
        {
            var baseline=JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(Root,"detail-baseline-v1.json"),Encoding.UTF8)).entries.ToDictionary(e=>e.id+"/"+e.variant,e=>e.triangles);
            foreach(Entry e in entries)
            {
                Item item=catalog.items.Single(i=>i.id==e.id);
                if(baseline.TryGetValue(e.id+"/"+e.variant,out int previous))
                {
                    e.previousTriangles=previous;e.triangleMultiplier=e.triangles/(float)previous;
                    if(e.triangleMultiplier<2)throw new InvalidOperationException("Detail below 2x baseline: "+e.id+"/"+e.variant);
                }
                else
                {
                    e.previousTriangles=0;e.triangleMultiplier=0;
                    if(item.minTriangles<=0||item.maxTriangles<item.minTriangles)throw new InvalidOperationException("New asset needs an explicit triangle budget: "+e.id);
                }
                if(item.minTriangles>0&&(e.triangles<item.minTriangles||e.triangles>item.maxTriangles))throw new InvalidOperationException("Triangle budget exceeded: "+e.id+" "+e.triangles+" outside "+item.minTriangles+".."+item.maxTriangles);
            }
        }
        static void WriteReport(Catalog catalog,List<string> scenes)
        {
            var report=new Report{sourceRows=catalog.items.Length,prefabs=entries.Count,materialLibraryCount=materials.Count,newMaterials=0,entries=entries.ToArray(),maxUvEdgeError=entries.Max(x=>x.maxUvEdgeError),previewScenes=scenes.Distinct().ToArray()};
            report.newMaterials = materials.Values.Count(m => AssetDatabase.GetAssetPath(m).StartsWith(MapSurfaceLibrary.Root + "/", StringComparison.Ordinal));
            if (report.newMaterials > 0)
            {
                report.surfaceProfile = "MapSurfaces/Stylized-v1";
                report.status = "Stylized palette surfaces, articulated foliage and modeled architectural detail";
                // Density is material-specific in MapSurfaces/Library.json, not the legacy pixel grid.
                report.albedoPixelsPerMetre = 0; report.normalPixelsPerMetre = 0;
            }
            Entry[] original=entries.Where(e=>e.previousTriangles>0).ToArray();
            report.totalTriangles=entries.Sum(e=>e.triangles);report.previousTotalTriangles=original.Sum(e=>e.previousTriangles);report.baselineTriangles=original.Sum(e=>e.triangles);report.baselinePrefabs=original.Length;report.addedPrefabs=entries.Count-original.Length;report.addedTriangles=report.totalTriangles-report.baselineTriangles;report.triangleMultiplier=report.baselineTriangles/(float)report.previousTotalTriangles;report.minPrefabTriangleMultiplier=original.Min(e=>e.triangleMultiplier);
            File.WriteAllText(Output+"/BuildReport.json",JsonUtility.ToJson(report,true),new UTF8Encoding(false));
            var csv=new StringBuilder("Index,Category,Source,Variant,Prefab,Triangles,Width_m,Height_m,Depth_m,Materials\n");
            foreach(Entry e in entries)csv.AppendLine(string.Join(",",new[]{e.index.ToString(),e.category,e.source,e.variant,e.prefab,e.triangles.ToString(),e.size.x.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),e.size.y.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),e.size.z.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),string.Join(";",e.materials)}));
            File.WriteAllText(Output+"/AssetCatalog.csv",csv.ToString(),new UTF8Encoding(true));AssetDatabase.Refresh();AssetDatabase.SaveAssets();
            var comparison=new StringBuilder("Index,Source,Variant,PreviousTriangles,Triangles,Multiplier\n");foreach(Entry e in entries)comparison.AppendLine(string.Join(",",new[]{e.index.ToString(),e.source,e.variant,e.previousTriangles>0?e.previousTriangles.ToString():"",e.triangles.ToString(),e.previousTriangles>0?e.triangleMultiplier.ToString("F3",System.Globalization.CultureInfo.InvariantCulture):""}));
            File.WriteAllText(Output+"/DetailComparison.csv",comparison.ToString(),new UTF8Encoding(true));AssetDatabase.Refresh();
            Debug.Log("MAP_PROPS_OK sourceRows="+report.sourceRows+" prefabs="+report.prefabs+" sharedMapMaterials="+report.newMaterials+" maxUvError="+report.maxUvEdgeError);
        }
        public static void BuildBatch()
        {
            try{Scene s=SceneManager.GetActiveScene();CaptureDetailPreviews(true);Build();EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static Bounds BoundsOf(GameObject root)
        {Renderer[] r=root.GetComponentsInChildren<Renderer>();if(r.Length==0)throw new InvalidOperationException("Empty prop "+root.name);Bounds b=r[0].bounds;foreach(Renderer x in r)b.Encapsulate(x.bounds);return b;}
        static Entry Validate(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<MeshRenderer>();if(renderers.Length==0)throw new InvalidOperationException("Empty model");float maxError=0;
            foreach(MeshRenderer renderer in renderers)
            {
                if(renderer.sharedMaterials.Any(m=>!m||!materials.Values.Contains(m)))throw new InvalidOperationException("Unapproved material on "+root.name);
                Mesh mesh=renderer.GetComponent<MeshFilter>().sharedMesh;Vector3[] v=mesh.vertices;Vector2[] uv=mesh.uv;int[] t=mesh.triangles;
                if(v.Length==0||uv.Length!=v.Length||mesh.normals.Length!=v.Length||mesh.tangents.Length!=v.Length)throw new InvalidOperationException("Incomplete mesh "+root.name);
                if(v.Any(p=>!float.IsFinite(p.x)||!float.IsFinite(p.y)||!float.IsFinite(p.z))||uv.Any(p=>!float.IsFinite(p.x)||!float.IsFinite(p.y)))throw new InvalidOperationException("Non-finite geometry");
                if(mesh.normals.Any(n=>!float.IsFinite(n.sqrMagnitude)||Mathf.Abs(n.sqrMagnitude-1)>.001f))throw new InvalidOperationException("Invalid surface normals on "+root.name);
                if(mesh.tangents.Any(t=>!float.IsFinite(t.sqrMagnitude)||Mathf.Abs(t.x*t.x+t.y*t.y+t.z*t.z-1)>.001f||Mathf.Abs(Mathf.Abs(t.w)-1)>.001f))throw new InvalidOperationException("Invalid surface tangents on "+root.name);
                for(int k=0;k<t.Length;k+=3)for(int edge=0;edge<3;edge++){int a=t[k+edge],b=t[k+(edge+1)%3];float length=(v[a]-v[b]).magnitude,error=Mathf.Abs((uv[a]-uv[b]).magnitude-length);maxError=Mathf.Max(error,maxError);if(error>Mathf.Max(.0002f,length*.0001f))throw new InvalidOperationException("UV metre density mismatch on "+root.name+": "+error);}
            }
            if(root.transform.localScale!=Vector3.one)throw new InvalidOperationException("Scaled prefab root");
            return new Entry{renderers=renderers.Length,colliders=root.GetComponentsInChildren<Collider>().Length,size=BoundsOf(root).size,materials=renderers.SelectMany(r=>r.sharedMaterials).Select(m=>m.name.Substring(2)).Distinct().OrderBy(m=>m).ToArray(),maxUvEdgeError=maxError};
        }
        static Camera SetupScene(float pitch=60)
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.48f,.55f,.65f);RenderSettings.ambientEquatorColor=new Color(.4f,.43f,.43f);RenderSettings.ambientGroundColor=new Color(.25f,.27f,.25f);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(MaterialRoot+"/Preview/StudioReflection.asset");RenderSettings.reflectionIntensity=.9f;
            Light key=new GameObject("Late afternoon sun",typeof(Light)).GetComponent<Light>();key.type=LightType.Directional;key.color=new Color(1,.91f,.78f);key.intensity=1.5f;key.shadows=LightShadows.Soft;key.transform.rotation=Quaternion.Euler(32,-35,0);
            Light fill=new GameObject("Sky fill",typeof(Light)).GetComponent<Light>();fill.type=LightType.Directional;fill.color=new Color(.62f,.75f,1);fill.intensity=.35f;fill.transform.rotation=Quaternion.Euler(65,140,0);
            var volume=new GameObject("Existing neutral tonemapping",typeof(Volume)).GetComponent<Volume>();volume.isGlobal=true;volume.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(MaterialRoot+"/Preview/GalleryTonemapping.asset");
            Camera camera=new GameObject("Preview Camera",typeof(Camera)).GetComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.15f,.18f);camera.nearClipPlane=.1f;camera.farClipPlane=1200;camera.allowHDR=true;camera.transform.rotation=Quaternion.Euler(pitch,0,0);camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;camera.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.None;return camera;
        }
        static void Fit(Camera c,Bounds b,float aspect=1.5f)
        {
            Quaternion inv=Quaternion.Inverse(c.transform.rotation);Bounds projected=new Bounds(inv*b.center,Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)projected.Encapsulate(inv*(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
            c.aspect=aspect;c.orthographicSize=Mathf.Max(projected.extents.y,projected.extents.x/aspect)*1.08f;c.transform.position=b.center-c.transform.forward*(projected.extents.z+12);
        }
        static GameObject Place(Entry e,Vector3 position,Quaternion rotation=default)
        {var p=PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(e.prefab)) as GameObject;p.transform.position=position;p.transform.rotation=rotation==default?Quaternion.identity:rotation;return p;}
        static void BuildGallery(string category,Entry[] list)
        {
            Scene old=SceneManager.GetActiveScene(),scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                int cols=Mathf.CeilToInt(Mathf.Sqrt(list.Length*1.25f)),rows=Mathf.CeilToInt(list.Length/(float)cols);float[] widths=new float[cols],depths=new float[rows];
                for(int n=0;n<list.Length;n++){widths[n%cols]=Mathf.Max(widths[n%cols],Mathf.Max(list[n].size.x,1.2f)+2);depths[n/cols]=Mathf.Max(depths[n/cols],list[n].size.z+list[n].size.y*.6f+2);}
                float w=widths.Sum(),d=depths.Sum();var decor=new ScenePropGeometry(materials);decor.Box(new Vector3(w/2,-.25f,d/2),new Vector3(w+2,.2f,d+2),"Concrete_Dark");
                for(int n=0;n<list.Length;n++)
                {
                    int col=n%cols,row=n/cols;float x=widths.Take(col).Sum()+widths[col]/2,z=depths.Take(row).Sum()+depths[row]/2;
                    GameObject root=Place(list[n],Vector3.zero);Bounds b=BoundsOf(root);root.transform.position=new Vector3(x-b.center.x,0,z-b.center.z);
                    decor.Text(list[n].index.ToString("D3"),new Vector3(x,-.12f,z-list[n].size.z/2-.6f),.1f,"Court_LineWhite",new Vector3(90,0,0));
                }
                GameObject floor=decor.Save(category+" display",Output+"/Preview/Meshes/"+category+"Display.asset",out _);
                Camera camera=SetupScene(62);Fit(camera,new Bounds(new Vector3(w/2,1,d/2),new Vector3(w+2,8,d+2)),1.5f);
                AssetDatabase.SaveAssets();Render(camera,2400,1600,Output+"/Preview/"+category+"Gallery.png");Debug.Log("MapProps preview "+category);
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);}
        }
        static void BuildParkDemo()
        {
            Scene old=SceneManager.GetActiveScene(),scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                GameObject Put(string id,string variant,float x,float z,float y=0,float yaw=0)=>Place(entries.Single(e=>e.id==id&&e.variant==variant),new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));
                var baseGeometry=new ScenePropGeometry(materials);baseGeometry.Box(new Vector3(0,-.2f,0),new Vector3(40,.2f,36),"Grass_Park");baseGeometry.Save("Park ground",Output+"/Preview/Meshes/ParkGround.asset",out _);
                for(int z=-16;z<=16;z+=4)Put("path","Straight",0,z);for(int x=-16;x<=16;x+=4)Put("path","Straight",x,0,0,90);
                Put("plaza","Circle",0,0,.015f);Put("plinth","Steps",0,0,.03f);Put("pedestal","Square",0,0,.51f);Put("statue","Person",0,0,1.8f);
                foreach(float z in new[]{-8f,8f})foreach(float x in new[]{-3f,3f}){Put("bench","Backrest",x,z,0,x<0?90:-90);Put("lamp","Street",x,z+2);}
                Put("entrance","Complete",0,-16);Put("sign","Map",3,-15);Put("bin","Round",-3,-15);Put("radio","Tabletop",-4,-3);Put("glowstick","Stand",-3,-3);Put("supply","Open",4,3);
                Put("villa","SingleStorey",-12,10);Put("porch","Deck",-12,6.7f);Put("yardprop","TableChairs",-9,4);Put("planter","Round",-15,5);
                Put("cabin","Porch",12,10);Put("storage","Firewood",15,8);Put("picnic","Set",10,4);
                Put("slide","Straight",8,-8);Put("swing","Double",13,-8);Put("playtoy","SpringRider",10,-12);Put("playgroundfloor","Sandpit",8,-8,.015f);
                Put("water","FountainBasin",-9,-8);Put("bikerack","Row",-8,-13);Put("twowheeler","Bicycle",-9,-13,0,90);
                Put("vehicle","Sedan",16,-14);Put("bay","Standard",16,-14);Put("vehicle","Maintenance",16,-2);Put("tunnelentry","Level",-16,-1,0,90);
                for(int k=0;k<10;k++){float z=-14+k*3.2f;Put("tree",k%3==0?"LargeTall":k%2==0?"MediumRound":"LargeSpreading",-18,z);Put("tree",k%2==0?"MediumRound":"LargeTall",18,z+1);}
                foreach(float x in new[]{-12f,-8f,8f,12f}){Put("tree","LargeRound",x,15);Put("hedge","LowStraight",x,-16);}
                Put("rock","Cluster",-5,12);Put("plants","DenseFlowers",5,-3);Put("planter","Straight",4,-13);Put("sign","Direction",-4,3);
                if(entries.Any(e=>e.id=="broadcast"))Put("broadcast","ModernTwin",-4,-10,0,35);
                Camera camera=SetupScene(55);camera.transform.rotation=Quaternion.Euler(55,-25,0);Fit(camera,new Bounds(new Vector3(0,1,0),new Vector3(42,8,38)),1.5f);AssetDatabase.SaveAssets();Render(camera,2400,1600,Output+"/Preview/ParkAssembly.png");
                camera.transform.rotation=Quaternion.Euler(75,0,0);Fit(camera,new Bounds(Vector3.zero,new Vector3(41,5,37)),1.5f);Render(camera,2400,1600,Output+"/Preview/ParkTopDown.png");
                camera.transform.rotation=Quaternion.Euler(48,-25,0);Fit(camera,new Bounds(new Vector3(0,1,-.5f),new Vector3(12,4,11)),1.5f);Render(camera,1800,1200,Output+"/Preview/MaterialDetail.png");
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);}
        }
        static void Render(Camera camera,int width,int height,string path)
        {
            var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);RenderTexture previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=rt;camera.aspect=width/(float)height;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=previous;ShaderUtil.allowAsyncCompilation=async;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);}
        }
        [MenuItem("Tools/KOCP/Map Props/Open Park Assembly")]
        static void OpenPark(){ if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Kocp.SceneManagement.Editor.DemoSceneCatalog.Park); }
    }
}
