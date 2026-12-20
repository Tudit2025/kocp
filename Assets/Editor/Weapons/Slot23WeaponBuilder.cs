using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.ProceduralAnimation;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kocp.Weapons.Editor
{
    public static class Slot23WeaponBuilder
    {
        const string Art="Assets/Art/Weapons",Game="Assets/Game/Weapons";
        public static readonly string[] Ids={"glock18","m9a3","sw686","m72","nlaw","chinalake","m32a1","r10","repeater"};
        static readonly string[] Names={"Glock 18","Beretta M9A3","S&W 686","M72 LAW","NLAW","China Lake","M32A1","Ravin R10","Repeating Compound"};
        static readonly float[] Lengths={.204f,.220f,.242f,.980f,1.016f,.875f,.778f,.838f,.870f};
        static readonly float[] Grips={54,54,38,430,475,310,237,267,267};
        static readonly float[] Supports={62,64,45,625,700,595,585,525,525};
        static readonly string[] Feeds={"Magazine","Magazine","Cylinder","Launcher","Launcher","Tube","Cylinder","Crossbow","Magazine"};
        static readonly string[] Sources={
            "https://eu.glock.com/en/technology/full-auto","https://www.beretta.com/en/product/m9a3-P0056",
            "https://arnzenarms.com/product/smith-wesson/model-686-357-magnum-38-special-p-4-inch-barrel-satin-stainless-finish-adjustable-sight-internal","https://www.nammo.com/products/shoulder-fired-systems/m72-series/",
            "https://www.saab.com/products/nlaw","https://www.forgottenweapons.com/china-lake-40mm-pump-action-grenade-launcher/",
            "https://www.milkorusa.com/product/m32a1-usmc-40mm-v-02/","https://ravincrossbows.com/demo-ravin-r10-black","https://barnettcrossbows.com/products/demun-tristrike"};
        static WeaponItem Item(int n)=>new WeaponItem{id=Ids[n],name=Names[n],length=Lengths[n],butt=0,muzzle=Lengths[n]*1000,
            axisY=0,gripX=Grips[n],gripY=n<3?73:n<5?115:n==5?57:n==6?113:100,supportX=Supports[n],supportY=n<3?83:n==3?61:n==4?123:n==5?73:n==6?98:69,
            width=n<3?.04f:.07f,source=Sources[n],feed=Feeds[n],minTriangles=800,maxTriangles=24000,
            dimensionNote=n==8?"Original game repeating compound crossbow: R10 body/cams + TriStrike magazine concept. Not a Barnett scale replica.":
                n==3?"Deployed reference envelope. Reload replaces the disposable launch unit as a game abstraction.":n==4?"Reference envelope. Reload replaces the disposable launch unit; cursor guidance is a game adaptation.":
                "Reference-informed exterior; prototype proportions, not manufacturing geometry. Existing shared materials only."};

        [MenuItem("Tools/KOCP/Weapons/Build Slot 2 and Slot 3 Assets")]
        public static void Build()
        {
            var hashes=WeaponLibraryBuilder.HashLibrary();var materials=WeaponLibraryBuilder.LoadLibrary();
            foreach(string path in new[]{Art+"/Meshes",Art+"/Prefabs",Art+"/Profiles",Art+"/Preview/Slot23",Game+"/Definitions","Assets/Resources/CombatHud/Weapons"})Directory.CreateDirectory(path);
            AssetDatabase.Refresh();var entries=new List<WeaponReportEntry>();
            for(int n=0;n<Ids.Length;n++)
            {
                var item=Item(n);var geometry=new WeaponGeometry(item,new Dictionary<string,Material>{{"Surface",materials["PaintedMetal_Charcoal"]},{"Detail",materials["Polymer_Black"]}});
                Slot23WeaponRecipes.Build(geometry);
                var visual=geometry.mesh.Save("Visual",Art+"/Meshes/SM_"+item.id+".asset",out int triangles);
                var root=new GameObject("W_"+item.id);visual.transform.SetParent(root.transform,false);
                try
                {
                    Materials(visual,n,materials);
                    Bind(root,visual,geometry,n);
                    foreach(Transform part in visual.transform)
                    {
                        if(part.GetComponentsInChildren<Renderer>().Length==0)continue;
                        Bounds b=WeaponLibraryBuilder.BoundsOf(part.gameObject);
                        if(part.name=="Receiver"||part.name=="Stock"||part.name=="Barrel"||part.name=="Magazine"||part.name=="Cylinder")
                        {var col=part.gameObject.AddComponent<BoxCollider>();col.center=part.InverseTransformPoint(b.center);col.size=b.size;}
                    }
                    var e=Inspect(root,item,triangles);entries.Add(e);
                    PrefabUtility.SaveAsPrefabAsset(root,e.prefab);
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();Capture(entries);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var definitions=new List<WeaponDefinition>();
            for(int n=0;n<Ids.Length;n++)definitions.Add(Definition(n));
            AppendCatalog(definitions);
            UpgradeHosts();AssetDatabase.SaveAssets();
            var after=WeaponLibraryBuilder.HashLibrary();
            if(hashes.Count!=after.Count||hashes.Any(p=>after[p.Key]!=p.Value))throw new Exception("Shared materials changed");
            var report=new WeaponReport{count=entries.Count,totalTriangles=entries.Sum(e=>e.triangles),entries=entries.ToArray(),sharedMaterialFilesUnchanged=hashes.Count,
                animationStatus="Aim/Sprint/Reload, staged magazine/cylinder/single-unit/pump/crossbow actions; slot 1/3 back carry.",
                sharedMaterials=entries.SelectMany(e=>e.materials).Distinct().ToArray()};
            File.WriteAllText(Art+"/Slot23BuildReport.json",JsonUtility.ToJson(report,true));AssetDatabase.Refresh();
            Debug.Log("SLOT23_BUILD_OK weapons="+entries.Count+" triangles="+report.totalTriangles);
        }
        public static void BuildBatch(){try{Build();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        static void Materials(GameObject visual,int n,Dictionary<string,Material> library)
        {
            foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                string part=renderer.transform.parent.name,key="PaintedMetal_Charcoal";
                if(part=="Grip"||part=="Foregrip"||part=="BowString"||part=="Magazine")key="Polymer_Black";
                if(part=="Barrel"||part=="Cylinder"||part=="Hammer"||part=="Arrow")key="Metal_Gunmetal";
                if((n==1&&(part=="Receiver"||part=="Bolt"))||(n==5&&(part=="Stock"||part=="Pump"))||(n>=7&&(part=="Receiver"||part=="Limbs")))key="PaintedMetal_Sand";
                if(n==2&&part!="Grip")key="Metal_Gunmetal";
                if(n==0&&part=="Receiver")key="Polymer_Black";
                if(n==0&&(part=="Bolt"||part=="Selector"))key="Metal_Gunmetal";
                if(n==3||n==4){if(part=="Receiver"||part=="Stock")key="PaintedMetal_Sand";}
                if(renderer.name=="Detail")key=part=="Grip"||part=="Stock"||part=="BowString"?"Polymer_Black":"PaintedMetal_Charcoal";
                renderer.sharedMaterial=library[key];
            }
        }
        static Transform Marker(Transform parent,string name,Vector3 rootPoint,Transform root,Vector3 angles=default)
        {var t=new GameObject(name).transform;t.SetParent(parent,false);t.SetPositionAndRotation(root.TransformPoint(rootPoint),root.rotation*Quaternion.Euler(angles));return t;}
        static void Bind(GameObject root,GameObject visual,WeaponGeometry g,int n)
        {
            var b=root.AddComponent<WeaponAssetBinding>();Transform markers=new GameObject("Markers").transform;markers.SetParent(root.transform,false);
            Transform Part(string name)=>visual.transform.Find(name);
            Transform Fixed(string name,Vector3 p,Vector3 angles=default)=>Marker(markers,name,p,root.transform,angles);
            Transform On(Transform parent,string name,Vector3 p,Vector3 angles=default)=>Marker(parent,name,p,root.transform,angles);
            b.AimFrame=Fixed("AimFrame",g.P(g.item.gripX,n<3?-25:n<5?-105:n>=7?-60:-40));
            b.Muzzle=On(Part("Barrel"),"Muzzle",g.P(g.item.muzzle,n==6?10:n>=7?-17:0));
            b.PrimaryGrip=Fixed("PrimaryGrip",g.P(g.item.gripX,g.item.gripY)+new Vector3(.012f,-.018f,-.030f),new Vector3(-12,0,-12));
            var supportParent=Part(n==5?"Pump":n>=3?"Foregrip":"Grip");if(!supportParent)supportParent=markers;
            b.SupportGrip=On(supportParent,"SupportGrip",g.P(g.item.supportX,g.item.supportY)+new Vector3(-.013f,-.022f,-.047f),new Vector3(8,0,n<3?65:30));
            if(n>=3)b.StockContact=On(Part("Stock"),"StockContact",g.P(n==3?125:n==4?205:6,n<5?38:n==5?65:42));
            if(n<2||n==5)b.EjectionPort=Fixed("EjectionPort",g.P(n==0?114:n==1?80:410,n<2?0:5,n==0?.017f:n==1?.023f:.036f),new Vector3(0,90,0));
            b.EjectsCasings=n<2||n==5;
            var moving=new List<WeaponMovingPart>();var handles=new List<Transform>();
            void Move(string name,string role,string handle,Vector3 point,Vector3 axis,float travel,bool angular=false)
            {
                Transform part=Part(name);var h=On(part,handle,point,new Vector3(0,0,35));handles.Add(h);
                moving.Add(new WeaponMovingPart{part=part,handle=h,role=role,localAxis=axis,visualTravel=travel,angular=angular});
            }
            if(g.item.feed=="Magazine")
            {
                b.Magazine=Part("Magazine");b.MagazineSocket=Fixed("MagazineSocket",root.transform.InverseTransformPoint(b.Magazine.position));
                Bounds mb=WeaponLibraryBuilder.BoundsOf(b.Magazine.gameObject);
                b.MagazineGrip=On(b.Magazine,"MagazineGrip",root.transform.InverseTransformPoint(mb.center)+new Vector3(-.022f,0,0),new Vector3(0,0,35));
                b.magazineWithdrawalAxis=n==8?Vector3.up:Vector3.down;b.magazineWithdrawalDistance=n==8?.12f:.13f;
                WeaponLibraryBuilder.ConfigureMagazineGrip(b);
                moving.Add(new WeaponMovingPart{role="Magazine",part=b.Magazine,handle=b.MagazineGrip,localAxis=b.magazineWithdrawalAxis,visualTravel=b.magazineWithdrawalDistance});
            }
            if(n==2||n==6)
            {
                var cylinder=Part("Cylinder");var gate=new GameObject("CylinderGate").transform;gate.SetParent(visual.transform,false);
                gate.localPosition=g.P(n==2?67:452,n==2?34:65,n==2?0:.072f);cylinder.SetParent(gate,true);
                var handle=On(gate,"CylinderHandle",g.P(n==2?86:373,n==2?14:71,n==2?-.025f:-.087f));handles.Add(handle);
                moving.Add(new WeaponMovingPart{role="CylinderGate",part=gate,handle=handle,localAxis=n==2?Vector3.forward:Vector3.up,visualTravel=n==2?-65:-75,angular=true});
                var index=On(cylinder,"CylinderIndex",g.P(n==2?88:371,n==2?10:65));
                moving.Add(new WeaponMovingPart{role="Cylinder",part=cylinder,handle=index,localAxis=Vector3.forward,visualTravel=60,angular=true});
                b.LoadingPort=On(gate,"LoadingPort",g.P(n==2?65:300,n==2?10:65,n==2?-.025f:-.045f));
                handles.Add(Fixed("ActionHandle",g.P(n==2?26:270,n==2?-15:25)));
            }
            else if(n==3||n==4)
            {
                b.LoadingPort=Fixed("LoadingPort",g.P(n==3?90:180,50,-.06f));
                Move("Breech","Breech","ActionHandle",g.P(35,-75),Vector3.forward,65,true);
            }
            else if(n>=7)
            {
                b.LoadingPort=Fixed("LoadingPort",g.P(450,-25));
                Move("CockingLever","CockingLever","ActionHandle",g.P(n==8?557:299,n==8?112:57,-.045f),Vector3.right,n==8?55:110,true);
                Move("StringLeft","BowString","StringLeftHandle",g.P(419,-12),Vector3.forward,.18f);
                Move("StringRight","BowString","StringRightHandle",g.P(419,-12),Vector3.forward,.18f);
                Move("CamLeft","Cam","CamLeftHandle",g.P(660,7,-.185f),Vector3.up,45,true);
                Move("CamRight","Cam","CamRightHandle",g.P(660,7,.185f),Vector3.up,-45,true);
                Move("Arrow","Arrow","ArrowHandle",g.P(540,-17),Vector3.forward,.001f);
            }
            else
            {
                if(n==5)b.LoadingPort=Fixed("LoadingPort",g.P(419,46));
                Move(n==5?"Pump":"Bolt",n==5?"Pump":"Bolt","ActionHandle",n==5?root.transform.InverseTransformPoint(b.SupportGrip.position):g.P(55,-5,-.023f),Vector3.back,n==5?.085f:.030f);
            }
            b.ActionHandles=handles.ToArray();b.movingParts=moving.ToArray();
            b.profile=Profile(g.item,n);
            var rig=root.AddComponent<WeaponRig>();rig.MatchCharacterSize=false;rig.LeftGrip=b.PrimaryGrip;rig.RightGrip=b.SupportGrip;rig.LeftCurl=b.profile.primaryHandCurl;rig.RightCurl=b.profile.supportHandCurl;rig.StockContact=b.StockContact;rig.Muzzle=b.Muzzle;rig.Visual=visual;
        }
        static WeaponAssetProfile Profile(WeaponItem item,int n)
        {
            string path=Art+"/Profiles/WP_"+item.id+".asset";var p=AssetDatabase.LoadAssetAtPath<WeaponAssetProfile>(path);
            if(p){p.dimensionSource=item.source;EditorUtility.SetDirty(p);return p;} // Artist-adjusted poses and paths survive every rebuild.
            p=ScriptableObject.CreateInstance<WeaponAssetProfile>();p.id=item.id;p.displayName=item.name;p.dimensionSource=item.source;p.dimensionNote=item.dimensionNote;p.referenceLength=item.length;
            p.feedStyle=(FeedStyle)Enum.Parse(typeof(FeedStyle),item.feed);p.aimingTorsoYaw=n<3?0:30;p.integrationStatus="Runtime staged reload + slot 1/3 back carry; prototype tuning";
            p.poses=new[]{new WeaponPoseSetting{name="Aim",offset=n<3?new Vector3(0,.0f,.36f):new Vector3(-.12f,.02f,.25f),transitionSeconds=.16f},
                new WeaponPoseSetting{name="Sprint",offset=new Vector3(-.08f,-.10f,.17f),euler=n<3?new Vector3(55,-15,-15):new Vector3(20,-50,-15),transitionSeconds=.26f},
                new WeaponPoseSetting{name="Reload",offset=new Vector3(-.06f,.07f,.27f),euler=n==8?new Vector3(20,-15,55):new Vector3(-12,10,-22),supportWeight=0,transitionSeconds=.22f}};
            p.primaryHandCurl=.85f;p.supportHandCurl=n<3?.72f:.55f;
            float kick=n>=7?.008f:n==2?.020f:n<2?.012f:.024f;
            p.recoil=new VisualRecoilSetting{positionImpulse=new Vector3(0,0,-kick),rotationImpulse=new Vector3(-kick*140,0,0),maximumDistance=kick*3,maximumAngle=8,recoverySpeed=n<3?20:13,shoulderFraction=n<3?.08f:.3f};
            var stages=new List<ReloadStageSetting>();
            void Stage(string name,string marker,float seconds,string ev="",float support=0)
            {stages.Add(new ReloadStageSetting{name=name,targetMarker=marker,seconds=seconds,eventName=ev,supportWeight=support,
                handCurl=marker.Contains("Equipment")?.45f:.70f,weaponTilt=n==8?new Vector3(20,-15,55):new Vector3(-12,10,-22),approachOffset=new Vector3(-.04f,-.04f,-.02f),
                handPathOffsets=new[]{new Vector3(-.04f,-.04f,-.02f),Vector3.zero},interruptible=ev!="InsertMagazine"&&ev!="InsertShell"&&ev!="LoadCylinder"&&ev!="LoadRound"});}
            Stage("EnterReload","SupportGrip",.18f,"",1);Stage("ReleaseSupport","SupportGrip",.12f);
            switch(p.feedStyle)
            {
                case FeedStyle.Magazine:
                    Stage("ReachMagazine","MagazineGrip",.20f);Stage("RemoveMagazine","MagazineGrip",.24f,"DetachMagazine");
                    Stage("FetchFromEquipment","Character.Equipment.AmmunitionSource",.45f,"RequestFreshMagazine");Stage("InsertMagazine","MagazineSocket",.34f,"InsertMagazine");
                    Stage("OperateAction","ActionHandle",n==8?.6f:.27f,"CycleAction");break;
                case FeedStyle.Cylinder:
                    Stage("SwingOutCylinder","CylinderHandle",.38f,"OpenAction");Stage("EjectSpentCases","LoadingPort",.28f);
                    Stage("FetchSpeedloader","Character.Equipment.AmmunitionSource",.5f);Stage("LoadCylinder","LoadingPort",n==6?1.3f:.58f,"LoadCylinder");
                    Stage("CloseCylinder","CylinderHandle",.36f,"CloseAction");Stage("IndexCylinder","ActionHandle",.22f,"CycleAction");break;
                case FeedStyle.Launcher:
                    Stage("ReleaseSpentUnit","LoadingPort",.40f,"OpenAction");Stage("FetchReplacementUnit","Character.Equipment.AmmunitionSource",.90f);
                    Stage("SeatReplacementUnit","LoadingPort",.65f,"LoadRound");Stage("SecureLauncher","ActionHandle",.38f,"CloseAction");Stage("ReadyLauncher","ActionHandle",.30f,"CycleAction");break;
                case FeedStyle.Tube:
                    Stage("FetchShell","Character.Equipment.AmmunitionSource",.40f,"RequestShell");Stage("InsertShell","LoadingPort",.48f,"InsertShell");Stage("PumpAction","ActionHandle",.5f,"CycleAction");break;
                case FeedStyle.Crossbow:
                    Stage("ReachCockingHandle","ActionHandle",.30f);Stage("DrawAndLatchString","ActionHandle",.95f,"CycleAction");
                    Stage("FetchBolt","Character.Equipment.AmmunitionSource",.45f);Stage("SeatBolt","LoadingPort",.55f,"LoadRound");break;
            }
            Stage("Regrip","SupportGrip",.25f,"",1);Stage("Recover","SupportGrip",.18f,"ReloadVisualComplete",1);
            p.reloadStages=stages.ToArray();AssetDatabase.CreateAsset(p,path);return p;
        }
        static WeaponReportEntry Inspect(GameObject root,WeaponItem item,int triangles)
        {
            if(triangles<item.minTriangles||triangles>item.maxTriangles)throw new Exception(item.id+" triangle budget "+triangles);
            var filters=root.GetComponentsInChildren<MeshFilter>();float uvError=0;
            foreach(var f in filters)
            {
                Mesh mesh=f.sharedMesh;var v=mesh.vertices;var uv=mesh.uv;var normals=mesh.normals;var tangents=mesh.tangents;
                if(v.Length!=uv.Length||v.Length!=normals.Length||v.Length!=tangents.Length||mesh.colors.Length>0)throw new Exception("Mesh channels: "+mesh.name);
                foreach(var p in v)if(!float.IsFinite(p.sqrMagnitude))throw new Exception("Non-finite mesh");
                int[] t=mesh.triangles;for(int j=0;j<t.Length;j+=3){if(Vector3.Cross(v[t[j+1]]-v[t[j]],v[t[j+2]]-v[t[j]]).sqrMagnitude<1e-18f)throw new Exception("Degenerate triangle");
                    for(int k=0;k<3;k++){int a=t[j+k],b=t[j+(k+1)%3];float distance=(v[a]-v[b]).magnitude,error=Mathf.Abs((uv[a]-uv[b]).magnitude-distance);uvError=Mathf.Max(uvError,error);if(error>Mathf.Max(.00001f,distance*.0001f))throw new Exception("Non-metric UVs");}}
            }
            Vector3 size=WeaponLibraryBuilder.BoundsOf(root).size;
            if(Mathf.Abs(size.z-item.length)>.006f)throw new Exception(item.id+" length mismatch: "+size.z+" expected "+item.length);
            return new WeaponReportEntry{id=item.id,name=item.name,triangles=triangles,meshCount=filters.Length,colliders=root.GetComponentsInChildren<Collider>().Length,
                markers=root.GetComponentsInChildren<Transform>().Count(t=>t.name.EndsWith("Grip")||t.name.EndsWith("Handle")||t.name.EndsWith("Socket")||t.name=="AimFrame"||t.name=="Muzzle"||t.name=="StockContact"||t.name=="LoadingPort"),
                prefab=Art+"/Prefabs/W_"+item.id+".prefab",profile=Art+"/Profiles/WP_"+item.id+".asset",source=item.source,note=item.dimensionNote,targetLength=item.length,size=size,lengthError=Mathf.Abs(size.z-item.length),maxUvEdgeError=uvError,
                materials=root.GetComponentsInChildren<MeshRenderer>().Select(r=>AssetDatabase.GetAssetPath(r.sharedMaterial)).Distinct().ToArray(),parts=Enumerable.Range(0,root.transform.Find("Visual").childCount).Select(i=>root.transform.Find("Visual").GetChild(i).name).ToArray()};
        }
        static WeaponDefinition Definition(int n)
        {
            string path=Game+"/Definitions/WD_"+Ids[n]+".asset";var d=AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);bool fresh=!d;
            if(fresh){d=ScriptableObject.CreateInstance<WeaponDefinition>();AssetDatabase.CreateAsset(d,path);}
            d.id=Ids[n];d.displayName=Names[n];d.visualPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Prefabs/W_"+d.id+".prefab");
            d.animationProfile=AssetDatabase.LoadAssetAtPath<WeaponAssetProfile>(Art+"/Profiles/WP_"+d.id+".asset");d.slot=n<3?WeaponSlot.Secondary:WeaponSlot.Heavy;
            d.hudIcon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/CombatHud/Weapons/"+d.id+".png");
            if(fresh)
            {
                d.capacity=new[]{33,17,6,1,1,4,6,1,5}[n];d.initialReserve=d.capacity*(n<3?4:3);
                d.fireMode=n==0?WeaponFireMode.Automatic:WeaponFireMode.SemiAutomatic;d.secondsPerShot=n==0?.05f:n<3?.24f:n>=7?.65f:.72f;
                if(n==0){d.shotPitch=1.08f;d.shotGainDb=-1;}
                d.manualCycle=n==5||n==8;d.cycleSeconds=n==8?.62f:.52f;
                d.delivery=n<3?WeaponDelivery.Bullet:n==3?WeaponDelivery.Rocket:n==4?WeaponDelivery.GuidedRocket:n<7?WeaponDelivery.Grenade:WeaponDelivery.Bolt;
                d.damage=n<2?20:n==2?40:n<5?55:n<7?32:24;d.range=n<3?45:n>=7?70:95;
                d.baseAccuracy=n==0?.9f:n<3?.97f:.98f;d.bloomPerShot=n==0?.08f:.1f;d.recoilPerShot=n==2?.14f:.1f;
                d.bloomRecovery=1.1f;d.penetration=n<3?1:n>=7?3:4;d.projectileSpeed=n<5?40:22;d.blastRadius=n<5?4:3;
            }
            BindAudio(d,n);WeaponGunplaySetup.Upgrade(d);d.Validate();EditorUtility.SetDirty(d);return d;
        }
        static void BindAudio(WeaponDefinition d,int n)
        {
            string bank=n<2?"Pistol9":n==2?"Revolver357":n<5?"Launcher":n<7?"GrenadeLauncher":"Crossbow";
            string folder="Assets/Audio/Weapons/Slot23",path=folder+"/WA_"+bank+".asset";
            var profile=AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>(path);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<WeaponAudioProfile>();profile.id=bank;
                profile.sourceModel=n<3?"CC0 firearm recording, category approximation; see Slot23/SourceManifest.json":"Original procedural game sound; not a field recording";
                profile.shots=Directory.GetFiles(folder,"SG_"+bank+"_*.wav").OrderBy(p=>p).Select(p=>AssetDatabase.LoadAssetAtPath<AudioClip>(p.Replace('\\','/'))).ToArray();
                profile.output=AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/Weapons/Gunshots.mixer").FindMatchingGroups("Master").Single();
                profile.maxDistance=n>=7?28:90;profile.gainDb=n>=7?-5:-3;profile.Validate();AssetDatabase.CreateAsset(profile,path);
            }
            d.shotAudio=profile;
        }
        public static void AppendCatalog(IEnumerable<WeaponDefinition> extra)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(Game+"/WeaponCatalog.asset");
            if(!catalog)throw new Exception("Build the existing primary weapon catalog first");
            catalog.weapons=catalog.weapons.Concat(extra).Where(d=>d).GroupBy(d=>d.id).Select(g=>g.First()).ToArray();catalog.Validate();EditorUtility.SetDirty(catalog);
        }
        public static void AppendExistingToCatalog()
        {AppendCatalog(Ids.Select(id=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>(Game+"/Definitions/WD_"+id+".asset")).Where(d=>d));}
        static void ConfigureHost(GameWeaponController host)
        {
            var carry=host.GetComponent<WeaponBackCarry>();if(!carry)carry=host.gameObject.AddComponent<WeaponBackCarry>();carry.Weapons=host;
            // Migrate the previous splayed, centre-mounted defaults; retain authored offsets.
            if(carry.PrimaryTilt==-16)carry.PrimaryTilt=0;if(carry.HeavyTilt==16)carry.HeavyTilt=0;
            if(carry.PrimaryOffset==new Vector3(-.19f,-.07f,-.25f)||carry.PrimaryOffset==new Vector3(-.19f,-.07f,-.18f))
                carry.PrimaryOffset=new Vector3(-.18f,-.07f,-.11f);
            if(carry.HeavyOffset==new Vector3(.20f,-.06f,-.32f)||carry.HeavyOffset==new Vector3(.20f,-.06f,-.20f))
                carry.HeavyOffset=new Vector3(.18f,-.06f,-.11f);
            if(string.IsNullOrEmpty(host.SecondaryWeaponId))host.SecondaryWeaponId="m9a3";
            if(string.IsNullOrEmpty(host.HeavyWeaponId))host.HeavyWeaponId="chinalake";
            EditorUtility.SetDirty(host);EditorUtility.SetDirty(carry);
        }
        static void UpgradeHosts()
        {
            // Existing entries only; preserve scene structure and all authored settings.
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{Game}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab.GetComponentInChildren<GameWeaponController>(true))continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try{foreach(var host in root.GetComponentsInChildren<GameWeaponController>(true))ConfigureHost(host);PrefabUtility.SaveAsPrefabAsset(root,path);}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try{foreach(string path in new[]{"Assets/Scenes/CharacterDemo.unity","Assets/Scenes/ParkPrototype03.unity"})
            {var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);foreach(var root in scene.GetRootGameObjects())foreach(var host in root.GetComponentsInChildren<GameWeaponController>(true))ConfigureHost(host);EditorSceneManager.SaveScene(scene);}}
            finally{EditorSceneManager.RestoreSceneManagerSetup(setup);}
        }
        static void Capture(List<WeaponReportEntry> entries)
        {
            var old=SceneManager.GetActiveScene();var scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.8f,.85f,.9f);RenderSettings.ambientEquatorColor=new Color(.55f,.56f,.59f);RenderSettings.ambientGroundColor=new Color(.25f,.27f,.3f);
                RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Art/PixelMaterials/Preview/StudioReflection.asset");
                foreach(var settings in new[]{new Vector4(35,-50,0,1.3f),new Vector4(25,130,0,.9f)}){var light=new GameObject("Studio light").AddComponent<Light>();light.type=LightType.Directional;light.cullingMask=1<<31;light.intensity=settings.w;light.transform.rotation=Quaternion.Euler(settings.x,settings.y,settings.z);}
                var camera=new GameObject("Camera").AddComponent<Camera>();camera.orthographic=true;camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;camera.cullingMask=1<<31;
                for(int n=0;n<entries.Count;n++)
                {
                    var e=entries[n];var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(e.prefab));
                    try
                    {
                        foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                        Bounds b=WeaponLibraryBuilder.BoundsOf(go);
                        Fit(camera,b,n>=7?new Vector3(.55f,1,.25f):new Vector3(1,.30f,.25f));
                        Render(camera,Art+"/Preview/Slot23/"+e.id+".png",1200,600,false);
                        Fit(camera,b,n>=7?new Vector3(.65f,1,0):Vector3.right);
                        Render(camera,"Assets/Resources/CombatHud/Weapons/"+e.id+".png",512,256,true);
                    }
                    finally{UnityEngine.Object.DestroyImmediate(go);}
                }
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
        static void Fit(Camera c,Bounds b,Vector3 direction)
        {
            c.transform.rotation=Quaternion.LookRotation(-direction.normalized,Vector3.up);var inv=Quaternion.Inverse(c.transform.rotation);Bounds p=new Bounds(inv*b.center,Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)p.Encapsulate(inv*(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
            c.aspect=2;c.orthographicSize=Mathf.Max(p.extents.y,p.extents.x/2)*1.15f;c.transform.position=b.center+direction.normalized*4;
        }
        internal static void Render(Camera c,string path,int width,int height,bool icon)
        {
            var old=RenderTexture.active;var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
            bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;c.backgroundColor=icon?Color.clear:new Color(.12f,.15f,.18f,1);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                if(icon){var pixels=image.GetPixels32();for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(255,255,255,pixels[i].a);image.SetPixels32(pixels);image.Apply();}
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally{ShaderUtil.allowAsyncCompilation=async;c.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);}
        }
    }
}
