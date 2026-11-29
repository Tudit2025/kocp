using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Kocp.MapProps.Editor;
using Kocp.ProceduralAnimation;
using Kocp.ProceduralAnimation.Samples;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;

namespace Kocp.Weapons.Editor
{
    public static class WeaponGameBuilder
    {
        public const string Output="Assets/Game/Weapons";
        public const string ScenePath="Assets/Scenes/WeaponsGameplay.unity";
        public const string PlayerPath=Output+"/Player_Weapons.prefab";
        public const string CatalogPath=Output+"/WeaponCatalog.asset";
        static string SourceRoot
        {get{var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-weaponSourceRoot");return i<0?Path.GetFullPath("Tools/Weapons"):args[i+1];}}
        public static void BuildBatch()
        {try{Build();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        [MenuItem("Tools/KOCP/Weapons/Build Game Integration")]
        public static void Build()
        {
            var materialBaseline=MaterialHashes();
            foreach(string folder in new[]{Output,Output+"/Definitions",Output+"/Preview","Assets/Scenes"})Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();Scene scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,Application.isBatchMode?NewSceneMode.Single:NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var source=JsonUtility.FromJson<WeaponCatalog>(File.ReadAllText(Path.Combine(SourceRoot,"catalog.json")));
            var catalog=AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(CatalogPath);
            if(!catalog){catalog=ScriptableObject.CreateInstance<WeaponGameCatalog>();AssetDatabase.CreateAsset(catalog,CatalogPath);}
            var definitions=new List<WeaponDefinition>();
            foreach(var item in source.items)
            {
                string path=Output+"/Definitions/WD_"+item.id+".asset";
                var d=AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);bool newDefinition=!d;if(newDefinition){d=ScriptableObject.CreateInstance<WeaponDefinition>();AssetDatabase.CreateAsset(d,path);}
                d.id=item.id;d.displayName=item.name.Replace(" style","");d.visualPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Weapons/Prefabs/W_"+item.id+".prefab");
                var binding=d.visualPrefab.GetComponent<WeaponAssetBinding>();d.animationProfile=binding.profile;
                d.animationProfile.aimingTorsoYaw=-30;d.animationProfile.maximumStockDistance=.25f;
                // Reapply catalog wrist coordinates so visual-only and gameplay builds agree.
                float metric=item.length/(item.muzzle-item.butt);
                binding.SupportGrip.position=d.visualPrefab.transform.TransformPoint(new Vector3(-.013f,(item.axisY-item.supportY)*metric-.027f,(item.supportX-item.gripX)*metric-.025f));
                if(item.id=="m500")binding.ActionHandles[0].SetPositionAndRotation(binding.SupportGrip.position,binding.SupportGrip.rotation);
                foreach(var pose in d.animationProfile.poses)if(pose.name=="Reload")pose.offset.y=.10f;
                if(item.id=="sscm")foreach(var stage in d.animationProfile.reloadStages)if(stage.eventName=="CycleAction"){stage.hand="Primary";stage.supportWeight=1;}
                d.animationProfile.integrationStatus="Consumed by GameWeaponController and WeaponPoseDriver; gameplay state is per player, definitions and visual profiles are shared read-only data.";EditorUtility.SetDirty(d.animationProfile);
                d.visualPrefab.GetComponent<WeaponRig>().MatchCharacterSize=false;EditorUtility.SetDirty(d.visualPrefab.GetComponent<WeaponRig>());PrefabUtility.SavePrefabAsset(d.visualPrefab);
                if(newDefinition)
                {
                d.capacity=30;d.secondsPerShot=.12f;d.damage=25;d.pellets=1;d.spreadDegrees=.4f;d.range=80;d.manualCycle=false;d.cycleSeconds=.55f;d.fireMode=WeaponFireMode.Automatic;
                switch(item.id)
                {
                    case "bcar":d.capacity=20;d.damage=34;d.secondsPerShot=.14f;break;
                    case "bm4":d.capacity=7;d.damage=11;d.pellets=8;d.spreadDegrees=3;d.range=35;d.secondsPerShot=.35f;d.fireMode=WeaponFireMode.SemiAutomatic;break;
                    case "gali":d.capacity=25;d.damage=28;d.secondsPerShot=.14f;break;
                    case "hka":d.secondsPerShot=.10f;break;
                    case "hks":d.damage=19;d.secondsPerShot=.09f;break;
                    case "hkt":d.capacity=20;d.damage=16;d.secondsPerShot=.075f;break;
                    case "m500":d.capacity=6;d.damage=12;d.pellets=8;d.spreadDegrees=3.2f;d.range=35;d.manualCycle=true;d.secondsPerShot=.65f;d.fireMode=WeaponFireMode.SemiAutomatic;break;
                    case "rambo":d.capacity=60;d.damage=29;d.secondsPerShot=.12f;break;
                    case "sr25sr93j1":d.capacity=10;d.damage=50;d.secondsPerShot=.30f;d.fireMode=WeaponFireMode.SemiAutomatic;break;
                    case "sscm":d.capacity=5;d.damage=80;d.secondsPerShot=.9f;d.cycleSeconds=.72f;d.manualCycle=true;d.fireMode=WeaponFireMode.SemiAutomatic;break;
                }
                d.initialReserve=d.capacity*3;
                }
                WeaponGunplaySetup.Upgrade(d);d.Validate();EditorUtility.SetDirty(d);definitions.Add(d);
            }
            catalog.weapons=definitions.ToArray();catalog.traceMaterial=Shared("Emissive_WarmWhite");catalog.Validate();EditorUtility.SetDirty(catalog);
            WeaponAudioBuilder.Build();
            GameObject actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProceduralAnimation/Prototype02_Tactical.prefab"));
            PrefabUtility.UnpackPrefabInstance(actor,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);actor.name="Player_Weapons";
            var animation=actor.GetComponent<ProceduralAnimator>();
            foreach(var effect in actor.GetComponents<MuzzleFlash>())UnityEngine.Object.DestroyImmediate(effect);
            if(animation.Weapon)UnityEngine.Object.DestroyImmediate(animation.Weapon.gameObject);animation.Weapon=null;
            var capsule=actor.GetComponent<CharacterController>();if(!capsule)capsule=actor.AddComponent<CharacterController>();capsule.height=1.8f;capsule.radius=.22f;capsule.center=Vector3.up*.9f;capsule.skinWidth=.015f;capsule.stepOffset=.22f;
            var motor=actor.GetComponent<CharacterMotor>();if(!motor)motor=actor.AddComponent<CharacterMotor>();
            Transform equipment=new GameObject("Equipment").transform;equipment.SetParent(actor.transform,false);
            Transform ammo=new GameObject("AmmunitionSource").transform;ammo.SetParent(equipment,false);ammo.localPosition=new Vector3(.17f,1.03f,.13f);ammo.localRotation=Quaternion.Euler(0,0,25);
            Transform carry=new GameObject("AmmunitionCarry").transform;carry.SetParent(equipment,false);
            var weapons=actor.AddComponent<GameWeaponController>();weapons.Animation=animation;weapons.Catalog=catalog;weapons.AmmunitionSource=ammo;weapons.AmmunitionCarry=carry;
            WeaponGunplaySetup.BindActor(weapons,1);
            animation.PoseModifier=weapons;var fx=actor.AddComponent<WeaponEffects>();fx.Weapons=weapons;
            var input=actor.AddComponent<WeaponGameInput>();input.Motor=motor;input.Weapons=weapons;animation.StateSource=input;
            PrefabUtility.SaveAsPrefabAsset(actor,PlayerPath);UnityEngine.Object.DestroyImmediate(actor);
            actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));actor.name="Player";actor.transform.position=new Vector3(0,.03f,0);
            input=actor.GetComponent<WeaponGameInput>();
            var mats=new Dictionary<string,Material>{{"Concrete_Light",Shared("Concrete_Light")},{"Concrete_Dark",Shared("Concrete_Dark")},{"Court_Green",Shared("Court_Green")},{"PaintedMetal_Red",Shared("PaintedMetal_Red")}};
            var env=new ScenePropGeometry(mats);
            env.SharpBox(new Vector3(0,-.15f,3),new Vector3(24,.3f,22),"Concrete_Light");
            env.SharpBox(new Vector3(0,.005f,3),new Vector3(13,.01f,16),"Court_Green",false);
            foreach(float x in new[]{-3f,3f})env.Box(new Vector3(x,.46f,3),new Vector3(1.5f,.92f,.5f),"Concrete_Dark");
            env.Box(new Vector3(0,1.3f,13),new Vector3(22,2.6f,.4f),"Concrete_Dark");
            var pickups=new List<WeaponPickup>();
            for(int i=0;i<definitions.Count;i++)
            {
                Vector3 p=new Vector3(i<6?-8:8,0,-3+(i%6)*1.8f);env.Box(p+Vector3.up*.40f,new Vector3(1.3f,.8f,1.2f),"Concrete_Dark");
                GameObject rack=new GameObject("Rack_"+definitions[i].id);rack.transform.position=p+Vector3.up*.9f;
                var pickup=rack.AddComponent<WeaponPickup>();pickup.weaponId=definitions[i].id;pickups.Add(pickup);
                var display=(GameObject)PrefabUtility.InstantiatePrefab(definitions[i].visualPrefab);display.transform.SetParent(rack.transform,false);display.transform.localPosition=new Vector3(0,.18f,-.18f);display.transform.localRotation=Quaternion.Euler(0,90,0);
                foreach(var col in display.GetComponentsInChildren<Collider>())col.enabled=false;
            }
            env.Save("Weapon field",Output+"/Environment.asset",out _);
            var targets=new List<DamageableTarget>();
            for(int i=0;i<5;i++)
            {
                var shape=new ScenePropGeometry(mats);shape.Box(new Vector3(0,.95f,0),new Vector3(.8f,1.9f,.2f),"PaintedMetal_Red");shape.Box(new Vector3(0,.08f,0),new Vector3(.9f,.16f,.6f),"Concrete_Dark");
                GameObject target=shape.Save("Target_"+(i+1),Output+"/Target_"+i+".asset",out _);target.transform.position=new Vector3((i-2)*2.8f,0,8+(i%2));targets.Add(target.AddComponent<DamageableTarget>());
            }
            Camera camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener),typeof(WeaponFollowCamera)).GetComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=9.8f;camera.nearClipPlane=.05f;camera.farClipPlane=80;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.15f,.17f);
            var follow=camera.GetComponent<WeaponFollowCamera>();follow.Target=actor.transform;camera.transform.rotation=Quaternion.Euler(75,0,0);camera.transform.position=actor.transform.position+Vector3.up*.6f-camera.transform.forward*16;
            input.Camera=camera;input.Pickups=pickups.ToArray();input.Targets=targets.ToArray();PrefabUtility.RecordPrefabInstancePropertyModifications(input);
            WeaponAudioBuilder.ConfigureListener(camera,actor.transform);
            Light sun=new GameObject("Evening sun",typeof(Light)).GetComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.5f;sun.color=new Color(1,.89f,.72f);sun.transform.rotation=Quaternion.Euler(28,-35,0);sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.55f,.62f,.72f);RenderSettings.ambientEquatorColor=new Color(.4f,.43f,.46f);RenderSettings.ambientGroundColor=new Color(.25f,.26f,.25f);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Art/PixelMaterials/Preview/StudioReflection.asset");
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);
            var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList();scenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=scenes.ToArray();
            File.WriteAllText(Output+"/IntegrationCatalog.csv","id,capacity,reserve,mode,secondsPerShot,pellets,damage\n"+string.Join("\n",definitions.Select(d=>$"{d.id},{d.capacity},{d.initialReserve},{d.fireMode},{d.secondsPerShot},{d.pellets},{d.damage}")));
            CaptureReview(actor,camera,catalog);
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
            if(!materialBaseline.SequenceEqual(MaterialHashes()))throw new InvalidOperationException("Shared material library changed during game integration");
            Debug.Log("WEAPON_GAME_BUILD_OK definitions="+definitions.Count+" scene="+ScenePath);
            Kocp.Appearance.Editor.CharacterDemoBuilder.Build();
        }
        static string[] MaterialHashes()
        {
            using(var hash=SHA256.Create())return Directory.GetFiles("Assets/Art/PixelMaterials","*",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>p+":"+BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(p)))).ToArray();
        }
        static Material Shared(string key)
        {
            var paths=AssetDatabase.FindAssets("M_"+key+" t:Material",new[]{"Assets/Art/PixelMaterials/Materials"}).Select(AssetDatabase.GUIDToAssetPath);
            return paths.Select(AssetDatabase.LoadAssetAtPath<Material>).Single(m=>m.name=="M_"+key);
        }
        [Serializable] class Review {public string status="PASS";public int definitions;public float maximumHandError,maximumPoseError;public Hold[] weapons;}
        [Serializable] class Hold {public string id;public float handError;public Vector3 primary,support,stock;public PoseError[] poses;}
        [Serializable] class PoseError {public string pose;public float error;}
        static float HandError(ProceduralAnimator animation)=>Mathf.Max(Vector3.Distance(animation.Rig[BoneId.LeftHand].Transform.position,animation.CurrentPose.LeftHand.Position),Vector3.Distance(animation.Rig[BoneId.RightHand].Transform.position,animation.CurrentPose.RightHand.Position));
        static void CaptureReview(GameObject actor,Camera camera,WeaponGameCatalog catalog)
        {
            var weapons=actor.GetComponent<GameWeaponController>();var animation=actor.GetComponent<ProceduralAnimator>();
            Physics.SyncTransforms();animation.AutomaticEvaluation=false;weapons.Initialize();var holds=new List<Hold>();
            camera.GetComponent<WeaponFollowCamera>().enabled=false;
            animation.Evaluate(new AnimationInput{Grounded=true,Weapon=1,AimPoint=actor.transform.position+new Vector3(0,1.25f,10)},1f/60);
            Render(camera,Output+"/Preview/Gameplay.png");
            foreach(var definition in catalog.weapons)
            {
                weapons.RequestEquip(Array.IndexOf(catalog.weapons,definition));
                var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=actor.transform.position+new Vector3(0,1.25f,10)};
                for(int i=0;i<60;i++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}
                Vector3 l=animation.Rig[BoneId.LeftHand].Transform.position,r=animation.Rig[BoneId.RightHand].Transform.position;
                float error=Mathf.Max(Vector3.Distance(l,weapons.Equipped.SupportGrip.position),Vector3.Distance(r,weapons.Equipped.PrimaryGrip.position));
                var hold=new Hold{id=definition.id,handError=error,primary=r,support=l,stock=weapons.Equipped.StockContact.position};holds.Add(hold);
                camera.transform.position=actor.transform.position+new Vector3(2.3f,1.9f,2.1f);camera.transform.LookAt(actor.transform.position+Vector3.up*1.12f);camera.orthographicSize=1.18f;
                Render(camera,Output+"/Preview/"+definition.id+"_Held.png");
                var errors=new List<PoseError>();
                foreach(string poseName in new[]{"LowReady","Aim","Sprint","CrouchAim","CrouchLow"})
                {
                    input.Aim=poseName=="Aim"||poseName=="CrouchAim"?1:0;input.Crouch=poseName.StartsWith("Crouch")?1:0;input.Sprint=poseName=="Sprint"?1:0;
                    for(int f=0;f<80;f++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}
                    errors.Add(new PoseError{pose=poseName,error=HandError(animation)});
                }
                input.Aim=input.Crouch=input.Sprint=0;
                for(int f=0;f<80;f++)animation.Evaluate(input,1f/60);
                for(int shot=0;weapons.State.Rounds>0;shot++){weapons.State.CompleteCycle();if(!weapons.State.TryFire(200+shot*2,true))throw new Exception("Cannot prepare empty reload review");}
                weapons.RequestReload();float reloadError=0;string worstStage="";var captured=new HashSet<string>();
                for(int f=0;f<1800&&weapons.IsReloading;f++)
                {
                    weapons.Tick(1f/60);animation.Evaluate(input,1f/60);if(HandError(animation)>reloadError){reloadError=HandError(animation);worstStage=weapons.Reload.Stage?.name;}
                    var stage=weapons.Reload.Stage;
                    if(stage!=null&&weapons.Reload.Progress>.7f&&(definition.id=="300ss"||definition.id=="m500"||definition.id=="rambo"||definition.id=="sscm")&&
                        (stage.eventName=="InsertMagazine"||stage.eventName=="InsertShell"||stage.eventName=="SeatBelt"||stage.eventName=="CycleAction")&&captured.Add(stage.eventName))
                        Render(camera,Output+"/Preview/"+definition.id+"_"+stage.eventName+".png");
                }
                for(int f=0;f<30;f++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}
                errors.Add(new PoseError{pose="EmptyReload/"+worstStage,error=reloadError});hold.poses=errors.ToArray();
            }
            float maximum=holds.Max(h=>h.handError);
            float poseMaximum=holds.SelectMany(h=>h.poses).Max(p=>p.error);
            File.WriteAllText(Output+"/IntegrationReport.json",JsonUtility.ToJson(new Review{status=maximum<=.04f&&poseMaximum<=.04f?"PASS":"NEEDS_HAND_CALIBRATION",definitions=holds.Count,maximumHandError=maximum,maximumPoseError=poseMaximum,weapons=holds.ToArray()},true));
            // The scene was saved before this editor-only posing; the saved player starts uninitialized.
            animation.enabled=false;weapons.enabled=false;
            if(maximum>.04f||poseMaximum>.04f)throw new InvalidOperationException("Weapon hand reach exceeds 4 cm; inspect IntegrationReport.json");
        }
        static void Render(Camera camera,string path)
        {
            var rt=new RenderTexture(1000,1000,24);var tex=new Texture2D(1000,1000,TextureFormat.RGB24,false);var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            try{ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1000,1000),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=previous;ShaderUtil.allowAsyncCompilation=async;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
