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
using Kocp.WeaponAssets;
using Kocp.ProceduralAnimation;

namespace Kocp.Weapons.Editor
{
    [Serializable] public class WeaponItem
    {
        public string id,name,feed,source,dimensionNote;
        public float length,width,butt,muzzle,axisY,gripX,gripY,supportX,supportY,stockY;
        public int minTriangles,maxTriangles;
    }
    [Serializable] public class WeaponCatalog { public int version;public string textureMode,sourceFolder;public WeaponItem[] items; }
    [Serializable] public class WeaponReportEntry
    {
        public string id,name,prefab,profile,source,note;
        public int triangles,meshCount,colliders,markers;
        public Vector3 size;public float targetLength,lengthError,maxUvEdgeError;public string[] parts,materials;
    }
    [Serializable] public class WeaponReport
    {
        public string status="PASS",texturePolicy="Existing PixelMaterials only; metric UVs; albedo 10 px/m, normals 20 px/m; reference images are not imported.",animationStatus="Authored markers and profiles; runtime reload consumer not implemented.";
        public int count,totalTriangles,newMaterials=0,newSurfaceTextures=0,newShaders=0,sharedMaterialFilesUnchanged;
        public string[] sharedMaterials;public WeaponReportEntry[] entries;
    }
    public static class WeaponLibraryBuilder
    {
        const string Output="Assets/Art/Weapons";
        const string MaterialRoot="Assets/Art/PixelMaterials";
        static string SourceRoot
        {get{string[] a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,"-weaponSourceRoot");return i>=0?a[i+1]:Path.GetFullPath("Tools/Weapons");}}
        [MenuItem("Tools/KOCP/Weapons/Rebuild Shared Material Weapon Batch")]
        public static void Build()
        { BuildSelected(null); }
        public static void BuildSelected(string onlyId)
        {
            var catalog=JsonUtility.FromJson<WeaponCatalog>(File.ReadAllText(Path.Combine(SourceRoot,"catalog.json")));
            if(onlyId!=null&&!catalog.items.Any(i=>i.id==onlyId))throw new ArgumentException("Unknown weapon: "+onlyId);
            CheckNoPrivateSurfaces();var hashes=HashLibrary();var library=LoadLibrary();
            foreach(string folder in new[]{"Meshes","Prefabs","Profiles","Preview"})Directory.CreateDirectory(Output+"/"+folder);
            AssetDatabase.Refresh();var results=new List<WeaponReportEntry>();
            foreach(WeaponItem item in catalog.items.Where(i=>onlyId==null||i.id==onlyId))
            {
                var materials=new Dictionary<string,Material>{{"Surface",library["PaintedMetal_Charcoal"]},{"Detail",library["Polymer_Black"]}};
                var geo=new WeaponGeometry(item,materials);WeaponRecipes.Build(geo);
                MigrateMeshNames(Output+"/Meshes/SM_"+item.id+".asset");
                GameObject visual=geo.mesh.Save("Visual",Output+"/Meshes/SM_"+item.id+".asset",out int triangles);
                GameObject root=new GameObject("W_"+item.id);visual.transform.SetParent(root.transform,false);
                try
                {
                    var e=new WeaponReportEntry{id=item.id,name=item.name,triangles=triangles,prefab=Output+"/Prefabs/W_"+item.id+".prefab",profile=Output+"/Profiles/WP_"+item.id+".asset",source=item.source,note=item.dimensionNote,targetLength=item.length};
                    ApplySharedMaterials(visual,item,library);
                    AddBindings(root,visual,geo,e.profile);
                    AddColliders(root,visual);
                    Validate(root,item,e);
                    PrefabUtility.SaveAsPrefabAsset(root,e.prefab);results.Add(e);
                    Debug.Log("WEAPON_BUILT "+item.id+" triangles="+triangles+" length="+e.size.z);
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();
            Capture(catalog,results);
            foreach(var material in library.Values)if(ShaderUtil.ShaderHasError(material.shader))throw new Exception("Shared material shader compilation failed");
            var after=HashLibrary();if(hashes.Count!=after.Count||hashes.Any(p=>!after.TryGetValue(p.Key,out string hash)||p.Value!=hash))throw new Exception("Shared material library was modified");
            CheckNoPrivateSurfaces();
            if(onlyId!=null)
            {
                var previous=JsonUtility.FromJson<WeaponReport>(File.ReadAllText(Output+"/BuildReport.json"));
                results=catalog.items.Select(i=>results.SingleOrDefault(e=>e.id==i.id)??previous.entries.Single(e=>e.id==i.id)).ToList();
            }
            var report=new WeaponReport{count=results.Count,totalTriangles=results.Sum(e=>e.triangles),entries=results.ToArray(),sharedMaterialFilesUnchanged=hashes.Count,sharedMaterials=results.SelectMany(e=>e.materials).Distinct().OrderBy(m=>m).ToArray()};
            File.WriteAllText(Output+"/BuildReport.json",JsonUtility.ToJson(report,true));
            File.WriteAllText(Output+"/AssetCatalog.csv","id,name,length_m,triangles,prefab\n"+string.Join("\n",results.Select(e=>$"{e.id},{e.name},{e.targetLength:F3},{e.triangles},{e.prefab}")));
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
            Debug.Log("WEAPONS_OK count="+report.count+" triangles="+report.totalTriangles);
        }
        public static void BuildBatch()
        {
            try{Scene start=SceneManager.GetActiveScene();Build();EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        internal static Dictionary<string,string> HashLibrary()
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return Directory.GetFiles(MaterialRoot,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(p))));
        }
        static void CheckNoPrivateSurfaces()
        {
            foreach(string folder in new[]{"Materials","Textures","Shaders"})
                if(Directory.Exists(Output+"/"+folder))throw new Exception("Weapon-specific surfaces are forbidden; remove obsolete batch folder: "+Output+"/"+folder);
            foreach(string pattern in new[]{"*.mat","*.shader","*.shadergraph"})
                if(Directory.GetFiles(Output,pattern,SearchOption.AllDirectories).Length>0)throw new Exception("Weapons must reference the shared material library");
        }
        internal static Dictionary<string,Material> LoadLibrary()
        {
            var result=new Dictionary<string,Material>();
            foreach(string key in new[]{"PaintedMetal_Charcoal","PaintedMetal_Sand","Metal_Gunmetal","Polymer_Black","Wood_Natural"})
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+"/Materials/"+(key=="Wood_Natural"?"Scene":"Props")+"/M_"+key+".mat");
                if(!material)throw new Exception("Missing existing material: "+key);
                Texture albedo=material.GetTexture("_BaseMap"),normal=material.GetTexture("_BumpMap");
                Vector2 tiling=material.GetTextureScale("_BaseMap");
                if(!albedo||!normal||!material.IsKeywordEnabled("_NORMALMAP")||material.GetFloat("_BumpScale")<=0)throw new Exception("Missing shared normal map: "+key);
                if(Mathf.Abs(tiling.x*albedo.width-10)>.001f||Mathf.Abs(tiling.y*albedo.height-10)>.001f||Mathf.Abs(tiling.x*normal.width-20)>.001f||Mathf.Abs(tiling.y*normal.height-20)>.001f)throw new Exception("Shared material texel density mismatch: "+key);
                foreach(Texture texture in new[]{albedo,normal})if(!AssetDatabase.GetAssetPath(texture).StartsWith(MaterialRoot+"/Textures/",StringComparison.Ordinal))throw new Exception("Texture outside shared library");
                result.Add(key,material);
            }
            return result;
        }
        static void MigrateMeshNames(string path)
        {
            // Preserve both the asset GUID and local Mesh file IDs from the previous batch.
            foreach(Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
            {
                if(mesh.name.EndsWith("_Photo",StringComparison.Ordinal))mesh.name=mesh.name.Substring(0,mesh.name.Length-6)+"_Surface";
                else if(mesh.name.EndsWith("_Dark",StringComparison.Ordinal))mesh.name=mesh.name.Substring(0,mesh.name.Length-5)+"_Detail";
                EditorUtility.SetDirty(mesh);
            }
        }
        static string SurfaceFor(WeaponItem item,string part)
        {
            string id=item.id;
            if(id=="gali")
            {
                if(part=="Handguard")return "Wood_Natural";
                if(part=="Stock"||part=="HandguardBands"||part=="CarryHandle")return "PaintedMetal_Charcoal";
            }
            switch(part)
            {
                case "Barrel":case "Bolt":case "Trigger":case "Sights":case "Bipod":case "Heatshield":return "Metal_Gunmetal";
                case "Grip":return id=="bcar"?"PaintedMetal_Sand":"Polymer_Black";
                case "Pump":case "Foregrip":return "Polymer_Black";
                case "Magazine":return id=="300ss"||id=="hka"||id=="hkt"||id=="sbar"?"Polymer_Black":"Metal_Gunmetal";
                case "Stock":
                    if(id=="bcar"||id=="sbar")return "PaintedMetal_Sand";
                    return id=="300ss"||id=="hks"||id=="hkt"||id=="sscm"?"PaintedMetal_Charcoal":"Polymer_Black";
                case "Handguard":
                    if(id=="bcar"||id=="sbar"||id=="sscm")return "PaintedMetal_Sand";
                    return id=="bm4"||id=="gali"||id=="hks"||id=="rambo"||id=="sr25sr93j1"?"Polymer_Black":"PaintedMetal_Charcoal";
                case "Receiver":return id=="bcar"||id=="sscm"?"PaintedMetal_Sand":id=="hkt"?"Polymer_Black":"PaintedMetal_Charcoal";
                default:return "PaintedMetal_Charcoal";
            }
        }
        static void ApplySharedMaterials(GameObject visual,WeaponItem item,Dictionary<string,Material> library)
        {
            foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                string part=renderer.transform.parent.name;
                string key=renderer.name=="Surface"?SurfaceFor(item,part):part=="Barrel"||part=="Optic"||part=="Magazine"?"Polymer_Black":"Metal_Gunmetal";
                renderer.sharedMaterial=library[key];
                // ScenePropGeometry already provides metric UVs and authored geometric normals.
                // No photographic UV projection, vertex color, material copy or property override.
                Mesh mesh=renderer.GetComponent<MeshFilter>().sharedMesh;mesh.colors=Array.Empty<Color>();EditorUtility.SetDirty(mesh);
            }
        }
        static Transform Marker(Transform parent,string name,Vector3 worldLocal,Vector3 euler=default,Transform root=null)
        {
            Transform t=new GameObject(name).transform;t.SetParent(parent,false);
            t.position=(root?root:parent).TransformPoint(worldLocal);t.rotation=(root?root:parent).rotation*Quaternion.Euler(euler);return t;
        }
        static void AddBindings(GameObject root,GameObject visual,WeaponGeometry geo,string path)
        {
            WeaponItem i=geo.item;var binding=root.AddComponent<WeaponAssetBinding>();Transform anchors=new GameObject("Markers").transform;anchors.SetParent(root.transform,false);
            Transform Part(string name)=>visual.transform.Find(name);
            Transform Fixed(string name,Vector3 p,Vector3 rot=default)=>Marker(anchors,name,p,rot,root.transform);
            float sightY=i.axisY-14;
            switch(i.id){case "hka":sightY=49;break;case "hks":sightY=45;break;case "hkt":sightY=66;break;case "bcar":sightY=72;break;case "bm4":sightY=87;break;case "gali":sightY=78;break;case "rambo":sightY=90;break;case "m500":sightY=97;break;}
            binding.AimFrame=Fixed("AimFrame",geo.P(i.gripX,sightY));binding.Muzzle=Marker(Part("Barrel"),"Muzzle",geo.P(i.muzzle,i.axisY),default,root.transform);
            Bounds receiverBounds=BoundsOf(Part("Receiver").gameObject);
            Vector3 port=root.transform.InverseTransformPoint(receiverBounds.center);
            port.x=(i.id=="gali"?receiverBounds.extents.x:i.width*.5f)+.005f;
            binding.EjectionPort=Fixed("EjectionPort",port,new Vector3(0,90,0));
            // Wrist targets deliberately offset from the centers of the grip meshes; +Z is hand-forward.
            binding.PrimaryGrip=Fixed("PrimaryGrip",geo.P(i.gripX,i.gripY)+new Vector3(.012f,-.018f,-.030f),new Vector3(-12,0,-12));
            Transform supportParent=Part(i.id=="m500"?"Pump":i.id=="hkt"?"Foregrip":"Handguard");
            // Prototype03 palm/socket centre is 65 mm forward of its wrist.
            binding.SupportGrip=Marker(supportParent,"SupportGrip",geo.P(i.supportX,i.supportY)+new Vector3(-.013f,-.027f,-.065f),new Vector3(8,0,30),root.transform);
            binding.StockContact=Marker(Part("Stock"),"StockContact",geo.P(i.butt,i.stockY),default,root.transform);
            var moving=new List<WeaponMovingPart>();
            if(i.feed=="Magazine")
            {
                binding.Magazine=Part("Magazine");binding.MagazineSocket=Fixed("MagazineSocket",binding.Magazine.localPosition);
                Bounds magBounds=BoundsOf(binding.Magazine.gameObject);
                binding.MagazineGrip=Marker(binding.Magazine,"MagazineGrip",root.transform.InverseTransformPoint(magBounds.center)+new Vector3(-.02f,-.02f,0),new Vector3(0,0,35),root.transform);
                ConfigureMagazineGrip(binding);
                binding.magazineWithdrawalDistance=Mathf.Clamp(magBounds.size.y+.02f,.06f,.20f);
                moving.Add(new WeaponMovingPart{role="Magazine",part=binding.Magazine,handle=binding.MagazineGrip,localAxis=Vector3.down,visualTravel=binding.magazineWithdrawalDistance});
            }
            else if(i.feed=="Tube")binding.LoadingPort=Fixed("LoadingPort",geo.P(i.id=="bm4"?223:215,i.axisY+15));
            else binding.FeedTray=Fixed("FeedTray",geo.P(178,108));
            Transform actionPart=Part(i.id=="m500"?"Pump":"Bolt");
            Transform action=Marker(actionPart,"ActionHandle",root.transform.InverseTransformPoint(actionPart.position)+new Vector3(-i.width*.42f,0,0),new Vector3(0,0,45),root.transform);
            if(i.id=="m500")action.SetPositionAndRotation(binding.SupportGrip.position,binding.SupportGrip.rotation);
            var handles=new List<Transform>{action};
            moving.Add(new WeaponMovingPart{role=i.id=="m500"?"Pump":"Bolt",part=actionPart,handle=action,localAxis=Vector3.back,visualTravel=i.id=="m500"?.065f:i.id=="sscm"?.07f:.025f});
            if(i.feed=="Belt")
            {
                Transform cover=Part("FeedCover"),handle=Marker(cover,"CoverHandle",geo.P(164,96),new Vector3(0,0,45),root.transform);handles.Add(handle);
                moving.Add(new WeaponMovingPart{role="FeedCover",part=cover,handle=handle,localAxis=Vector3.right,visualTravel=65,angular=true});
            }
            if(i.id=="hkt")moving.Add(new WeaponMovingPart{role="Foregrip",part=Part("Foregrip"),handle=binding.SupportGrip,localAxis=Vector3.right,visualTravel=85,angular=true});
            binding.ActionHandles=handles.ToArray();binding.movingParts=moving.ToArray();
            WeaponAssetProfile profile=AssetDatabase.LoadAssetAtPath<WeaponAssetProfile>(path);
            bool newProfile=!profile;
            if(newProfile){profile=ScriptableObject.CreateInstance<WeaponAssetProfile>();AssetDatabase.CreateAsset(profile,path);}
            profile.id=i.id;profile.displayName=i.name;profile.referenceLength=i.length;profile.dimensionSource=i.source;profile.dimensionNote=i.dimensionNote;profile.feedStyle=(FeedStyle)Enum.Parse(typeof(FeedStyle),i.feed);
            if(newProfile)
            {
            profile.aimingTorsoYaw=30;
            profile.poses=new[]{
                new WeaponPoseSetting{name="Aim",offset=new Vector3(-.12f,.02f,.25f),euler=Vector3.zero,transitionSeconds=.16f},
                new WeaponPoseSetting{name="Sprint",offset=new Vector3(-.10f,-.07f,.15f),euler=new Vector3(20,-50,-15),supportWeight=1,transitionSeconds=.28f},
                new WeaponPoseSetting{name="Reload",offset=new Vector3(-.06f,.10f,.23f),euler=new Vector3(-15,10,-25),supportWeight=0,transitionSeconds=.20f}};
            float kick=i.feed=="Tube"?.025f:i.id=="hkt"||i.id=="hks"?.009f:.016f;
            profile.recoil=new VisualRecoilSetting{positionImpulse=new Vector3(0,0,-kick),rotationImpulse=new Vector3(-kick*130,0,0),recoverySpeed=i.feed=="Tube"?12:18,maximumDistance=kick*3,maximumAngle=8,shoulderFraction=.25f};
            var stages=new List<ReloadStageSetting>();
            void Stage(string name,string marker,float seconds,string ev="",float weight=0)
            {stages.Add(new ReloadStageSetting{name=name,targetMarker=marker,seconds=seconds,eventName=ev,supportWeight=weight,weaponTilt=new Vector3(-15,10,-25),approachOffset=new Vector3(-.04f,-.05f,-.02f),handPathOffsets=new[]{new Vector3(-.04f,-.05f,-.02f),Vector3.zero},interruptible=ev!="InsertMagazine"&&ev!="InsertShell"&&ev!="SeatBelt"});}
            Stage("EnterReload","SupportGrip",.20f,"",1);Stage("ReleaseSupport","SupportGrip",.16f);
            if(i.feed=="Magazine")
            {Stage("ReachMagazine","MagazineGrip",.28f);Stage("RemoveMagazine","MagazineGrip",.28f,"DetachMagazine");Stage("FetchFromEquipment","Character.Equipment.AmmunitionSource",.5f,"RequestFreshMagazine");Stage("InsertMagazine","MagazineSocket",.4f,"InsertMagazine");Stage("OperateAction","ActionHandle",.3f,"CycleAction");}
            else if(i.feed=="Tube")
            {Stage("FetchShellFromEquipment","Character.Equipment.AmmunitionSource",.35f,"RequestShell");Stage("InsertOneShell","LoadingPort",.45f,"InsertShell");Stage("OperateAction","ActionHandle",.3f,"CycleAction");}
            else
            {Stage("OpenCover","CoverHandle",.35f,"OpenCover");Stage("FetchBeltFromEquipment","Character.Equipment.AmmunitionSource",.55f,"RequestBelt");Stage("SeatBelt","FeedTray",.65f,"SeatBelt");Stage("CloseCover","CoverHandle",.35f,"CloseCover");Stage("OperateAction","ActionHandle",.30f,"CycleAction");}
            Stage("Regrip","SupportGrip",.25f,"",1);Stage("Recover","SupportGrip",.20f,"ReloadVisualComplete",1);profile.reloadStages=stages.ToArray();
            if(i.id=="sscm")foreach(var stage in profile.reloadStages)if(stage.eventName=="CycleAction"){stage.hand="Primary";stage.supportWeight=1;}
            }
            EditorUtility.SetDirty(profile);binding.profile=profile;
            // Legacy rig Left/Right slots are opposite anatomical sides; equip resolves other rigs by bind pose.
            var legacy=root.AddComponent<WeaponRig>();legacy.MatchCharacterSize=false;legacy.LeftGrip=binding.PrimaryGrip;legacy.RightGrip=binding.SupportGrip;legacy.LeftCurl=profile.primaryHandCurl;legacy.RightCurl=profile.supportHandCurl;legacy.StockContact=binding.StockContact;legacy.Muzzle=binding.Muzzle;legacy.Visual=visual;
        }
        internal static void ConfigureMagazineGrip(WeaponAssetBinding binding)
        {
            if(!binding.Magazine||!binding.MagazineGrip)return;
            Bounds bounds=BoundsOf(binding.Magazine.gameObject);
            // Support palm rests against the magazine's left face, with fingers up.
            // The marker is a wrist: Prototype03's palm centre lies 65 mm ahead.
            Vector3 fingers=binding.magazineWithdrawalAxis.y>0?Vector3.down:Vector3.up;
            Quaternion rotation=binding.transform.rotation*Quaternion.LookRotation(fingers,Vector3.right);
            Vector3 palm=bounds.center-binding.transform.right*(bounds.extents.x+.012f);
            binding.MagazineGrip.SetPositionAndRotation(palm-rotation*Vector3.forward*.065f,rotation);
        }
        internal static Bounds BoundsOf(GameObject root)
        {Renderer[] rs=root.GetComponentsInChildren<Renderer>();Bounds b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;}
        static void AddColliders(GameObject root,GameObject visual)
        {
            foreach(string name in new[]{"Receiver","Stock","Handguard","Pump","Magazine","Barrel"})
            {Transform part=visual.transform.Find(name);if(!part)continue;Bounds b=BoundsOf(part.gameObject);GameObject c=new GameObject("Collision_"+name);c.transform.SetParent(part,false);BoxCollider box=c.AddComponent<BoxCollider>();box.center=part.InverseTransformPoint(b.center);box.size=b.size;}
        }
        static bool Finite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static void Validate(GameObject root,WeaponItem item,WeaponReportEntry e)
        {
            if(e.triangles<item.minTriangles||e.triangles>item.maxTriangles)throw new Exception(item.id+" triangle budget: "+e.triangles);
            var renderers=root.GetComponentsInChildren<MeshRenderer>();
            e.materials=renderers.Select(r=>AssetDatabase.GetAssetPath(r.sharedMaterial)).Distinct().OrderBy(p=>p).ToArray();
            if(e.materials.Any(p=>!p.StartsWith(MaterialRoot+"/Materials/",StringComparison.Ordinal))||renderers.Any(r=>r.HasPropertyBlock()))throw new Exception("Weapon surface must directly reuse shared materials without overrides");
            MeshFilter[] filters=root.GetComponentsInChildren<MeshFilter>();
            foreach(var f in filters)
            {
                Mesh m=f.sharedMesh;Vector3[] v=m.vertices,n=m.normals;Vector2[] uv=m.uv;Vector4[] t=m.tangents;
                if(v.Length!=n.Length||v.Length!=uv.Length||v.Length!=t.Length)throw new Exception("Missing mesh channels "+m.name);
                if(m.colors.Length>0)throw new Exception("Baked vertex shading is forbidden: "+m.name);
                for(int j=0;j<v.Length;j++)
                {Vector3 tangent=new Vector3(t[j].x,t[j].y,t[j].z);if(!Finite(v[j].sqrMagnitude)||!Finite(n[j].sqrMagnitude)||!Finite(uv[j].sqrMagnitude)||!Finite(t[j].sqrMagnitude)||Mathf.Abs(n[j].magnitude-1)>.005f||Mathf.Abs(tangent.magnitude-1)>.005f||Mathf.Abs(Vector3.Dot(n[j],tangent))>.005f||Mathf.Abs(Mathf.Abs(t[j].w)-1)>.005f)throw new Exception("Invalid mesh values "+m.name);}
                int[] indices=m.triangles;for(int j=0;j<indices.Length;j+=3)if(Vector3.Cross(v[indices[j+1]]-v[indices[j]],v[indices[j+2]]-v[indices[j]]).sqrMagnitude<1e-18f)throw new Exception("Degenerate triangle");
                for(int j=0;j<indices.Length;j+=3)for(int edge=0;edge<3;edge++)
                {int a=indices[j+edge],b=indices[j+(edge+1)%3];float length=(v[a]-v[b]).magnitude,error=Mathf.Abs((uv[a]-uv[b]).magnitude-length);e.maxUvEdgeError=Mathf.Max(e.maxUvEdgeError,error);if(error>Mathf.Max(.00001f,length*.0001f))throw new Exception("UVs must be measured in metres: "+m.name);}
            }
            var binding=root.GetComponent<WeaponAssetBinding>();var rig=root.GetComponent<WeaponRig>();
            if(!binding.AimFrame||!binding.Muzzle||!binding.PrimaryGrip||!binding.SupportGrip||!binding.StockContact||!binding.profile||!rig.Visual)throw new Exception("Missing rig marker");
            if(binding.AimFrame==binding.Muzzle||binding.AimFrame.localPosition==binding.Muzzle.localPosition)throw new Exception("Aim must be distinct from muzzle");
            if(item.feed=="Magazine"&&(!binding.MagazineGrip.IsChildOf(binding.Magazine)||!binding.MagazineSocket))throw new Exception("Magazine ownership");
            foreach(var p in binding.movingParts)if(!p.part||!p.handle||!p.handle.IsChildOf(p.part)||p.visualTravel<=0||Mathf.Abs(p.localAxis.magnitude-1)>.001f)throw new Exception("Invalid moving-part binding");
            if(root.transform.localScale!=Vector3.one||Vector3.Dot(binding.Muzzle.forward,Vector3.forward)<.999f)throw new Exception("Root convention");
            e.size=BoundsOf(root).size;e.lengthError=Mathf.Abs(e.size.z-item.length);
            if(e.lengthError>.003f)throw new Exception(item.id+" overall length error "+e.lengthError);
            e.meshCount=filters.Length;e.colliders=root.GetComponentsInChildren<Collider>().Length;e.markers=root.GetComponentsInChildren<Transform>().Count(t=>t.name.EndsWith("Grip")||t.name.EndsWith("Handle")||t.name.EndsWith("Socket")||t.name=="AimFrame"||t.name=="Muzzle"||t.name=="StockContact"||t.name=="FeedTray"||t.name=="LoadingPort");
            e.parts=Enumerable.Range(0,root.transform.Find("Visual").childCount).Select(j=>root.transform.Find("Visual").GetChild(j).name).Where(n=>n!="Body").ToArray();
            if(binding.profile.poses.Length!=3||binding.profile.reloadStages.Length<7)throw new Exception("Incomplete animation profile");
        }
        static Camera Studio()
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.70f,.76f,.85f);RenderSettings.ambientEquatorColor=new Color(.48f,.50f,.54f);RenderSettings.ambientGroundColor=new Color(.30f,.32f,.37f);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Art/PixelMaterials/Preview/StudioReflection.asset");RenderSettings.reflectionIntensity=.65f;
            Light key=new GameObject("Key",typeof(Light)).GetComponent<Light>();key.type=LightType.Directional;key.cullingMask=1<<31;key.intensity=1.25f;key.transform.rotation=Quaternion.Euler(35,-60,0);
            Light fill=new GameObject("Fill",typeof(Light)).GetComponent<Light>();fill.type=LightType.Directional;fill.cullingMask=1<<31;fill.intensity=.85f;fill.transform.rotation=Quaternion.Euler(25,120,0);
            Camera c=new GameObject("Camera",typeof(Camera)).GetComponent<Camera>();c.orthographic=true;c.cullingMask=1<<31;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.145f,.17f,.20f);c.nearClipPlane=.01f;c.farClipPlane=100;c.allowHDR=true;c.GetUniversalAdditionalCameraData().renderPostProcessing=false;return c;
        }
        static void Fit(Camera c,Bounds b,float aspect,Vector3 direction)
        {
            c.transform.rotation=Quaternion.LookRotation(-direction.normalized,Vector3.up);Quaternion inv=Quaternion.Inverse(c.transform.rotation);Bounds p=new Bounds(inv*b.center,Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)p.Encapsulate(inv*(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
            c.aspect=aspect;c.orthographicSize=Mathf.Max(p.extents.y,p.extents.x/aspect)*1.13f;c.transform.position=b.center+direction.normalized*4;
        }
        static void Render(Camera c,string path,int width=1200,int height=600)
        {
            RenderTexture previous=RenderTexture.active;var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);var image=new Texture2D(width,height,TextureFormat.RGB24,false);bool async=ShaderUtil.allowAsyncCompilation;
            try{ShaderUtil.allowAsyncCompilation=false;c.targetTexture=rt;c.aspect=width/(float)height;c.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{c.targetTexture=null;RenderTexture.active=previous;ShaderUtil.allowAsyncCompilation=async;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);}
        }
        static void Capture(WeaponCatalog catalog,List<WeaponReportEntry> entries)
        {
            Scene old=SceneManager.GetActiveScene(),scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                Camera c=Studio();var objects=new List<GameObject>();
                foreach(var e in entries)
                {
                    GameObject go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(e.prefab));objects.Add(go);Bounds b=BoundsOf(go);
                    foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                    Fit(c,b,2,new Vector3(1,.32f,.24f));Render(c,Output+"/Preview/"+e.id+"_ThreeQuarter.png");
                    Fit(c,b,2,new Vector3(-1,.25f,-.22f));Render(c,Output+"/Preview/"+e.id+"_Reverse.png");
                    Fit(c,b,2,new Vector3(1,0,0));Render(c,Output+"/Preview/"+e.id+"_Side.png");
                    Transform muzzle=go.GetComponent<WeaponAssetBinding>().Muzzle;Fit(c,new Bounds(muzzle.position-Vector3.forward*.045f,new Vector3(.10f,.09f,.12f)),1,new Vector3(-.7f,.4f,1));Render(c,Output+"/Preview/"+e.id+"_Muzzle.png",600,600);
                    go.SetActive(false);
                }
                for(int j=0;j<objects.Count;j++){GameObject go=objects[j];go.SetActive(true);go.transform.position=new Vector3(0,-(j/3)*.48f,(j%3)*1.35f);}
                Bounds all=BoundsOf(objects[0]);foreach(var go in objects.Skip(1))all.Encapsulate(BoundsOf(go));Fit(c,all,1.6f,new Vector3(1,.10f,.06f));
                Render(c,Output+"/Preview/WeaponGallery.png",2400,1500);
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);}
        }
    }
}
