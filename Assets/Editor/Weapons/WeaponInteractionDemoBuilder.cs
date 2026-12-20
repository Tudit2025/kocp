using Kocp.PlayerControl;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.Combat.Presentation;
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
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;
using Kocp.Appearance.Editor;

namespace Kocp.Weapons.Editor
{
    public static class WeaponInteractionDemoBuilder
    {
        public const string Output="Assets/Game/WeaponInteractionDemo";
        public const string ScenePath=CharacterDemoBuilder.ScenePath;
        public static void BuildBatch()
        {try{Build();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        [MenuItem("Tools/KOCP/Weapons/Build Interaction Demo")]
        public static void Build()
        {CharacterDemoBuilder.Build();}
        public static void BuildLayout()
        {
            var baseline=Hashes("Assets/Art/PixelMaterials");
            var catalog=AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(WeaponGameBuilder.CatalogPath);
            var playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(AppearanceBuilder.PlayerPath);
            if(!catalog||!playerPrefab)throw new InvalidOperationException("Build game integration first.");
            foreach(var d in catalog.weapons)WeaponGunplaySetup.Upgrade(d);catalog.Validate();
            if(!playerPrefab.GetComponent<DamageableTarget>())
            {
                var contents=PrefabUtility.LoadPrefabContents(WeaponGameBuilder.PlayerPath);
                try{WeaponGunplaySetup.BindActor(contents.GetComponent<GameWeaponController>(),1);PrefabUtility.SaveAsPrefabAsset(contents,WeaponGameBuilder.PlayerPath);}
                finally{PrefabUtility.UnloadPrefabContents(contents);}
                playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(WeaponGameBuilder.PlayerPath);
            }
            Directory.CreateDirectory(Output+"/Preview");AssetDatabase.Refresh();
            Scene scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,Application.isBatchMode?NewSceneMode.Single:NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var materials=new Dictionary<string,Material>();
            foreach(string key in new[]{"Concrete_Light","Concrete_Dark","Court_Green","Court_Blue","Court_Red","Court_LineWhite","Grass_Park","PaintedMetal_Red","PaintedMetal_Yellow","PaintedMetal_Blue","PaintedMetal_Olive"})materials.Add(key,Shared(key));
            var geo=new ScenePropGeometry(materials);
            geo.SharpBox(new Vector3(0,-.22f,1),new Vector3(30,.36f,24),"Grass_Park");
            geo.SharpBox(new Vector3(0,-.07f,1),new Vector3(24,.14f,20),"Concrete_Light");
            geo.SharpBox(new Vector3(0,.004f,-3.1f),new Vector3(13,.008f,8.8f),"Court_Green",false);
            // Four separate demonstration bays; the practice backstop keeps player shots out of them.
            string[] bayColors={"Court_Blue","Court_Red","Court_Green","Concrete_Dark"};
            float[] xs={-7.5f,-2.5f,2.5f,7.5f};
            for(int i=0;i<4;i++)
            {
                float x=xs[i];geo.SharpBox(new Vector3(x,.006f,5.4f),new Vector3(4.5f,.012f,7.4f),bayColors[i],false);
                geo.Box(new Vector3(x,1.1f,9),new Vector3(4.5f,2.2f,.3f),"Concrete_Dark");
                geo.SharpBox(new Vector3(x,.016f,2.7f),new Vector3(3.8f,.02f,.08f),"Court_LineWhite",false);
                geo.Box(new Vector3(x,1.26f,9-.18f),new Vector3(1.2f,.8f,.06f),"PaintedMetal_Yellow",false);
            }
            foreach(float x in new[]{-10f,-5f,0,5f,10f})geo.Box(new Vector3(x,.37f,5.5f),new Vector3(.12f,.74f,7.4f),"Concrete_Dark");
            geo.Box(new Vector3(0,.92f,1.15f),new Vector3(12,1.84f,.28f),"Concrete_Dark");
            foreach(float x in new[]{-2.6f,0,2.6f})
            {
                geo.SharpBox(new Vector3(x,.012f,-3.6f),new Vector3(1.8f,.018f,.08f),"Court_LineWhite",false);
                geo.SharpBox(new Vector3(x,.012f,-2.2f),new Vector3(.05f,.018f,3.8f),"Court_LineWhite",false);
            }
            // A perimeter prevents the freely controlled player from walking off the floor.
            foreach(float x in new[]{-12f,12f})geo.Box(new Vector3(x,.42f,1),new Vector3(.2f,.84f,20),"Concrete_Dark");
            geo.Box(new Vector3(0,.42f,-9),new Vector3(24,.84f,.2f),"Concrete_Dark");
            geo.Box(new Vector3(0,.42f,11),new Vector3(24,.84f,.2f),"Concrete_Dark");

            var player=(GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);player.name="Player";player.transform.position=new Vector3(0,.03f,-3.5f);
            var input=player.GetComponent<WeaponGameInput>();input.ShowHUD=false;input.ControlsEnabled=false;
            var playerHealth=WeaponGunplaySetup.BindActor(input.Weapons,1);PrefabUtility.RecordPrefabInstancePropertyModifications(input.Weapons);
            var pickups=new List<WeaponPickup>();
            for(int i=0;i<catalog.weapons.Length;i++)
            {
                Vector3 p=new Vector3(i<6?-9.2f:9.2f,.92f,-7.1f+(i%6)*1.35f);
                geo.Box(p-Vector3.up*.5f,new Vector3(1.5f,.84f,.9f),"Concrete_Dark");
                geo.Box(p-Vector3.up*.055f,new Vector3(1.52f,.05f,.92f),i<6?"PaintedMetal_Blue":"PaintedMetal_Olive",false);
                var rack=new GameObject("Rack_"+catalog.weapons[i].id);rack.transform.position=p;
                var pickup=rack.AddComponent<WeaponPickup>();pickup.weaponId=catalog.weapons[i].id;pickups.Add(pickup);
                var gun=(GameObject)PrefabUtility.InstantiatePrefab(catalog.weapons[i].visualPrefab);gun.transform.SetParent(rack.transform,false);gun.transform.localPosition=Vector3.up*.16f;gun.transform.localRotation=Quaternion.Euler(0,90,0);
                foreach(var col in gun.GetComponentsInChildren<Collider>())col.enabled=false;
            }
            geo.Box(new Vector3(.9f,.5f,-.22f),new Vector3(.8f,1,.22f),"Concrete_Dark");
            geo.Save("Demonstration Courtyard",Output+"/Courtyard.asset",out _);
            MakeTarget(materials);
            var practice=new List<DamageableTarget>();
            for(int i=0;i<3;i++)
            {
                var t=Target("PracticeTarget_"+(i+1),new Vector3((i-1)*.9f,0,.35f),100);
                t.StableId=10+i;t.HealthConfiguration=Kocp.Health.HealthSettings.ForArmor((Kocp.Health.ArmorClass)(i+1));
                t.Validate();PrefabUtility.RecordPrefabInstancePropertyModifications(t);practice.Add(t);
            }
            var stations=new List<WeaponInteractionShowcase>();
            string[] ids={"300ss","m500","rambo","sscm"};
            string[] titles={"01 弹匣：射击、拆装、中断切枪与继续换弹","02 管式：逐发装填与泵动上膛","03 弹链：开盖、放入、闭盖与恢复射击","04 栓动：强手操作枪机与空仓换弹"};
            for(int i=0;i<4;i++)
            {
                var actor=(GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);PrefabUtility.UnpackPrefabInstance(actor,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                actor.name="Showcase_"+ids[i];actor.transform.position=new Vector3(xs[i],.03f,3.2f);
                UnityEngine.Object.DestroyImmediate(actor.GetComponent<WeaponGameInput>());
                actor.GetComponent<CharacterMotor>().enabled=false;
                var weapons=actor.GetComponent<GameWeaponController>();weapons.StartingWeapon=Array.FindIndex(catalog.weapons,w=>w.id==ids[i]);
                WeaponGunplaySetup.BindActor(weapons,100+i);
                var showcase=actor.AddComponent<WeaponInteractionShowcase>();showcase.Weapons=weapons;showcase.WeaponIndex=weapons.StartingWeapon;
                showcase.Title=titles[i];showcase.ShotsPerCycle=i==1||i==3?2:4;showcase.DemonstrateInterruption=i==0;
                showcase.Target=Target("DemoTarget_"+ids[i],new Vector3(xs[i],0,7.8f),1200);
                // These high-health targets demonstrate complete reload cycles, not PvP durability.
                showcase.Target.StableId=200+i;showcase.Target.MaximumArmor=130;showcase.Target.ArmorGrade=4;PrefabUtility.RecordPrefabInstancePropertyModifications(showcase.Target);
                weapons.Animation.StateSource=showcase;stations.Add(showcase);
            }
            Place("Park/P_bench_Backrest.prefab",new Vector3(-6.7f,0,-8),Quaternion.identity);
            Place("Park/P_bench_Backrest.prefab",new Vector3(6.7f,0,-8),Quaternion.identity);
            Place("Park/P_broadcast_ModernTwin.prefab",new Vector3(-11,0,9.6f),Quaternion.identity);
            foreach(float x in new[]{-13.3f,13.3f})foreach(float z in new[]{-6.8f,8.6f})Place("Nature/P_tree_SmallRound.prefab",new Vector3(x,-.04f,z),Quaternion.identity);
            Camera camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();camera.tag="MainCamera";camera.orthographic=false;camera.nearClipPlane=.05f;camera.farClipPlane=100;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.14f,.19f,.21f);
            var director=new GameObject("Interaction Demo",typeof(WeaponInteractionDemo)).GetComponent<WeaponInteractionDemo>();director.Camera=camera;director.Player=input;director.Stations=stations.ToArray();director.PracticeTargets=practice.ToArray();director.InitialView=0;
            var opponentObject=(GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);PrefabUtility.UnpackPrefabInstance(opponentObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            opponentObject.name="Gunplay Opponent";opponentObject.transform.position=new Vector3(-3.2f,.03f,-1.9f);
            opponentObject.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(player.transform.position-opponentObject.transform.position,Vector3.up));
            UnityEngine.Object.DestroyImmediate(opponentObject.GetComponent<WeaponGameInput>());opponentObject.GetComponent<CharacterMotor>().enabled=false;
            var opponentWeapon=opponentObject.GetComponent<GameWeaponController>();opponentWeapon.StartingWeapon=Array.FindIndex(catalog.weapons,d=>d.id=="hks");WeaponGunplaySetup.BindActor(opponentWeapon,300);
            var opponent=opponentObject.AddComponent<GunplayOpponent>();opponent.Weapons=opponentWeapon;opponent.Target=playerHealth;opponentWeapon.Animation.StateSource=opponent;
            var overlay=director.gameObject.AddComponent<GunplayDemoOverlay>();overlay.Demo=director;overlay.Opponent=opponent;
            director.gameObject.AddComponent<WeaponAudioDemoControls>().Demo=director;
            WeaponAudioBuilder.ConfigureListener(camera,input.transform);
            input.Camera=camera;input.Pickups=pickups.ToArray();input.Targets=practice.ToArray();PrefabUtility.RecordPrefabInstancePropertyModifications(input);
            Light sun=new GameObject("Courtyard Sun",typeof(Light)).GetComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.5f;sun.color=new Color(1,.93f,.82f);sun.transform.rotation=Quaternion.Euler(46,-35,0);sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.58f,.65f,.73f);RenderSettings.ambientEquatorColor=new Color(.42f,.46f,.46f);RenderSettings.ambientGroundColor=new Color(.24f,.27f,.24f);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Art/PixelMaterials/Preview/StudioReflection.asset");
            CharacterDemoBuilder.ConfigureScene(director);
            director.SetView(5);
            EditorSceneManager.SaveScene(scene,ScenePath);
            Kocp.Throwables.Editor.ThrowableSampleBuilder.AppendToTrainingScene(scene);
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);
            Kocp.SceneManagement.Editor.DemoSceneCatalog.ConfigureBuildSettings();
            Capture(director);
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
            if(!baseline.SequenceEqual(Hashes("Assets/Art/PixelMaterials")))throw new InvalidOperationException("Shared material library changed");
            File.WriteAllText(Output+"/BuildReport.json",JsonUtility.ToJson(new Report{scene=ScenePath,weapons=catalog.weapons.Length,automaticStations=4,practiceTargets=3,sharedMaterialFiles=baseline.Length},true));
            File.WriteAllText(Output+"/GunplayCatalog.csv","id,damage,penetration,aimedHalfAngleDegrees,range,pellets,spacing,bloomPerShotDegrees,spreadRecoveryRate,recoil,suppression,unaimedHalfAngleDegrees,maxHalfAngleDegrees\n"+
                string.Join("\n",catalog.weapons.Where(d=>d.slot==WeaponSlot.Primary).Select(d=>FormattableString.Invariant($"{d.id},{d.damage},{d.penetration},{d.aimedHalfAngleDegrees},{d.range},{d.pellets},{d.pelletSpacingDegrees},{d.bloomPerShotDegrees},{d.spreadRecoveryRate},{d.recoilPerShot},{d.suppressionEfficiency},{d.unaimedHalfAngleDegrees},{d.maxHalfAngleDegrees}"))));
            File.WriteAllText(WeaponGameBuilder.Output+"/IntegrationCatalog.csv","id,capacity,reserve,mode,secondsPerShot,pellets,damage\n"+
                string.Join("\n",catalog.weapons.Select(d=>FormattableString.Invariant($"{d.id},{d.capacity},{d.initialReserve},{d.fireMode},{d.secondsPerShot},{d.pellets},{d.damage}"))));
            AssetDatabase.Refresh();Debug.Log("WEAPON_INTERACTION_DEMO_OK scene="+ScenePath);
        }
        [Serializable] class Report {public string status="PASS",scene,gunplay="v0.2 point AA / four zones / suppression / armor / fan pellets";public int weapons,automaticStations,practiceTargets,sharedMaterialFiles;public bool newSurfaceMaterials=false;}
        static string[] Hashes(string folder)
        {using(var hash=SHA256.Create())return Directory.GetFiles(folder,"*",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>p+":"+BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(p)))).ToArray();}
        static Material Shared(string key)=>AssetDatabase.FindAssets("M_"+key+" t:Material",new[]{"Assets/Art/PixelMaterials/Materials"}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).Single(m=>m.name=="M_"+key);
        static void Place(string relative,Vector3 position,Quaternion rotation)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/MapProps/Prefabs/"+relative);
            if(!prefab)throw new InvalidOperationException("Missing shared scene prop: "+relative);
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);obj.transform.SetPositionAndRotation(position,rotation);
        }
        static void MakeTarget(Dictionary<string,Material> materials)
        {
            var geo=new ScenePropGeometry(materials);
            geo.Box(new Vector3(0,.08f,0),new Vector3(.9f,.16f,.65f),"Concrete_Dark");
            geo.Box(new Vector3(0,.54f,0),new Vector3(.12f,.9f,.12f),"Concrete_Dark");
            geo.Box(new Vector3(0,.67f,0),new Vector3(.62f,.27f,.14f),"PaintedMetal_Olive");
            geo.Box(new Vector3(0,1.04f,0),new Vector3(.66f,.30f,.14f),"PaintedMetal_Blue");
            geo.Box(new Vector3(0,1.36f,0),new Vector3(.76f,.30f,.14f),"PaintedMetal_Red");
            geo.Box(new Vector3(0,1.77f,0),new Vector3(.32f,.32f,.14f),"PaintedMetal_Yellow");
            geo.Box(new Vector3(0,1.25f,-.078f),new Vector3(.27f,.34f,.015f),"Court_LineWhite",false);
            var target=geo.Save("Demo Target",Output+"/TargetMesh.asset",out _);target.AddComponent<DamageableTarget>();target.AddComponent<TargetFallPresentation>();
            PrefabUtility.SaveAsPrefabAsset(target,Output+"/Target.prefab");UnityEngine.Object.DestroyImmediate(target);
        }
        static DamageableTarget Target(string name,Vector3 position,float health)
        {
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Output+"/Target.prefab"));obj.name=name;obj.transform.position=position;
            var target=obj.GetComponent<DamageableTarget>();target.MaximumHealth=health;PrefabUtility.RecordPrefabInstancePropertyModifications(target);return target;
        }
        static void Capture(WeaponInteractionDemo demo)
        {
            Physics.SyncTransforms();
            var all=new List<GameWeaponController>{demo.Player.Weapons};all.AddRange(demo.Stations.Select(s=>s.Weapons));
            all.Add(demo.GetComponent<GunplayDemoOverlay>().Opponent.Weapons);
            foreach(var w in all)
            {
                w.Initialize();w.Animation.AutomaticEvaluation=false;
                var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=w.transform.position+new Vector3(0,1.25f,8)};
                for(int f=0;f<60;f++)w.Animation.Evaluate(input,1f/60);
            }
            demo.SetView(5);Render(demo.Camera,Output+"/Preview/Overview.png");
            demo.SetView(0);Render(demo.Camera,Output+"/Preview/Gunplay.png");
            string[] stages={"InsertMagazine","InsertShell","SeatBelt","CycleAction"};
            for(int i=0;i<demo.Stations.Length;i++)
            {
                var w=demo.Stations[i].Weapons;
                for(int n=0;w.State.Rounds>0;n++){w.State.CompleteCycle();w.State.TryFire(100+n*2,true);}
                w.RequestReload();var input=new AnimationInput{Grounded=true,Weapon=1,AimPoint=w.transform.position+new Vector3(0,1.25f,8)};
                for(int f=0;f<1800&&w.IsReloading;f++)
                {
                    w.Tick(1f/60);w.Animation.Evaluate(input,1f/60);
                    if(w.Reload.Stage?.eventName==stages[i]&&w.Reload.Progress>.7f)break;
                }
                demo.SetView(i+1);Render(demo.Camera,Output+"/Preview/Station_"+(i+1)+".png");
            }
            // Saved scene remains uninitialized; preview poses are never serialized into it.
        }
        static void Render(Camera camera,string path)
        {
            var rt=new RenderTexture(1440,900,24);var tex=new Texture2D(1440,900,TextureFormat.RGB24,false);var old=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            try{ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1440,900),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;ShaderUtil.allowAsyncCompilation=async;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
