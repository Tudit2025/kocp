using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay.Samples;

namespace Kocp.Weapons.Editor
{
    // A separate hidden, non-batch editor session renders IMGUI; batch-mode screenshots omit it.
    [InitializeOnLoad]
    public static class GunplayReviewCapture
    {
        const string Key="KOCP.GunplayReview";
        static double started;
        static int step;
        static string PathName=>Application.dataPath+"/Game/WeaponInteractionDemo/Preview/GunplayRuntime.png";
        static GunplayReviewCapture(){EditorApplication.update+=Update;}
        public static void Start()
        {
            SessionState.SetString(Key+".previous",File.Exists(PathName)?File.GetLastWriteTimeUtc(PathName).Ticks.ToString():"");
            EditorSceneManager.OpenScene(WeaponInteractionDemoBuilder.ScenePath);
            var view=EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));
            view.Show();view.Focus();
            SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
        }
        static void Update()
        {
            if(!SessionState.GetBool(Key,false))return;
            if(started==0)started=EditorApplication.timeSinceStartup;
            try
            {
                double elapsed=EditorApplication.timeSinceStartup-started;
                if(elapsed>90)throw new TimeoutException("Gunplay runtime screenshot timed out");
                if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
                var overlay=UnityEngine.Object.FindFirstObjectByType<GunplayDemoOverlay>();if(!overlay||overlay.Demo.Player.Weapons.State==null)return;
                var demo=overlay.Demo;var weapons=demo.Player.Weapons;
                if(step==0)
                {
                    Application.runInBackground=true;
                    demo.KeyboardControls=false;demo.SetView(0);demo.Player.enabled=false;demo.Player.ControlsEnabled=true;demo.Player.ExternalPointerOverUI=false;
                    foreach(var station in demo.Stations)station.Automatic=false;
                    weapons.RequestEquip(Array.FindIndex(weapons.Catalog.weapons,d=>d.id=="bm4"));
                    weapons.Animation.StateSource=null;
                    weapons.Animation.SetInput(new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=demo.PracticeTargets[1].ZoneCenter(1)});
                    // The API exists in recent Unity editors; fallback retains the current Game view size.
                    var type=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayModeWindow");
                    var method=type?.GetMethod("SetCustomRenderingResolution",BindingFlags.Static|BindingFlags.Public,null,new[]{typeof(uint),typeof(uint),typeof(string)},null);
                    method?.Invoke(null,new object[]{(uint)1440,(uint)900,"Gunplay Review"});
                    step=1;started=EditorApplication.timeSinceStartup;
                }
                else if(step==1&&elapsed>1)
                {
                    weapons.SetCommand(true,true,false,demo.PracticeTargets[1].ZoneCenter(1));step=2;
                }
                else if(step==2&&weapons.LastShot!=null)
                {
                    weapons.SetCommand(false,false,false,demo.PracticeTargets[1].ZoneCenter(1));
                    ScreenCapture.CaptureScreenshot(PathName);step=3;
                }
                else if(step==3&&File.Exists(PathName)&&new FileInfo(PathName).Length>1000&&File.GetLastWriteTimeUtc(PathName).Ticks.ToString()!=SessionState.GetString(Key+".previous",""))
                {
                    Debug.Log("GUNPLAY_RUNTIME_PREVIEW_OK "+Screen.width+"x"+Screen.height);
                    AssetDatabase.ImportAsset("Assets/Game/WeaponInteractionDemo/Preview/GunplayRuntime.png",ImportAssetOptions.ForceSynchronousImport);
                    SessionState.SetBool(Key,false);EditorApplication.Exit(0);
                }
            }
            catch(Exception e){SessionState.SetBool(Key,false);Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
