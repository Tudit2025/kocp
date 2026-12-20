using System;
using System.IO;
using System.Reflection;
using Kocp.Appearance.Samples;
using Kocp.Throwables;
using Kocp.Throwables.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Editor
{
    [InitializeOnLoad]
    public static class ProjectileGameViewCapture
    {
        const string Key = "KOCP.ProjectileGameView";
        static int step, frame;
        static double started;
        static readonly System.Collections.Generic.List<ThrowableProjectile> rounds = new System.Collections.Generic.List<ThrowableProjectile>();
        static string Destination => Environment.GetEnvironmentVariable("KOCP_PROJECTILE_CAPTURE") ?? "Tools/Projectiles/Preview";
        static string PathName(int index) => Path.Combine(Destination, index == 0 ? "Warning-GameView.png" : index == 1 ? "Explosion-GameView.png" : "Armory-GameView.png");
        static ProjectileGameViewCapture() { EditorApplication.update += Update; }
        public static void Start()
        {
            Directory.CreateDirectory(Destination);
            for (int i = 0; i < 3; i++) SessionState.SetString(Key + i, File.Exists(PathName(i)) ? File.GetLastWriteTimeUtc(PathName(i)).Ticks.ToString() : "");
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            Object.FindFirstObjectByType<CharacterTrainingModes>().SetThrowMode(true);
            var window = EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")); window.Show(); window.Focus();
            SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
        }
        static bool Written(int index) => File.Exists(PathName(index)) && new FileInfo(PathName(index)).Length > 1000 &&
            File.GetLastWriteTimeUtc(PathName(index)).Ticks.ToString() != SessionState.GetString(Key + index, "");
        static void Update()
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (started == 0) started = EditorApplication.timeSinceStartup;
            try
            {
                if (EditorApplication.timeSinceStartup - started > 150) throw new TimeoutException("Projectile Game view capture timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var input = Object.FindFirstObjectByType<ThrowableSampleInput>(); if (!input || !input.Launcher) return;
                if (step == 0)
                {
                    Application.runInBackground = true; Time.captureDeltaTime = 1f / 60; input.ControlsEnabled = false;
                    typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayModeWindow").GetMethod("SetCustomRenderingResolution",
                        BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(uint), typeof(uint), typeof(string) }, null)
                        .Invoke(null, new object[] { (uint)1440, (uint)900, "Projectile review" });
                    int index = 0;
                    foreach (var recipe in ProjectileCatalog.Load().Entries)
                    {
                        if(recipe.Profile.Family != ProjectileFamily.HandGrenade)continue;
                        var round = Object.Instantiate(Resources.Load<ThrowableProjectile>("Projectiles/Throwables/"+recipe.Id));
                        if(index==5)round.TriggerSettings=ProjectileLaunchSettings.Contact();
                        round.Launch(new ThrowLaunch(input.gameObject,new Vector3(-6+(index%4)*4,1,(index/4)*3.3f),Vector3.zero),p=>p.gameObject.SetActive(false));
                        round.Tick(.6f+(index%4)*.35f);rounds.Add(round);index++;
                    }
                    Time.timeScale = 0;
                    frame = Time.frameCount; step = 1;
                }
                else if (step == 1 && Time.frameCount - frame > 8) { ScreenCapture.CaptureScreenshot(PathName(0)); step = 2; }
                else if (step == 2 && Written(0))
                {
                    rounds[0].Detonate(); rounds[5].Detonate(); Time.timeScale = 1; frame = Time.frameCount; step = 3;
                }
                else if (step == 3 && Time.frameCount - frame >= 5)
                { Time.timeScale = 0; ScreenCapture.CaptureScreenshot(PathName(1)); step = 4; }
                else if (step == 4 && Written(1))
                {
                    var selector=input.GetComponent<Kocp.Projectiles.Samples.ProjectileRangeSelector>();
                    if(!selector.Select(ProjectileCatalog.Load().Find("grenade_emp")))throw new InvalidOperationException("Armory did not accept EMP selection.");
                    selector.SetOpen(true);frame=Time.frameCount;step=5;
                }
                else if(step==5 && Time.frameCount-frame>5){ScreenCapture.CaptureScreenshot(PathName(2));step=6;}
                else if(step==6 && Written(2))
                { SessionState.SetBool(Key, false); Debug.Log("PROJECTILE_GAME_VIEW_OK"); EditorApplication.Exit(0); }
            }
            catch (Exception error) { SessionState.SetBool(Key, false); Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}
