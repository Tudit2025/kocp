using System;
using System.IO;
using System.Reflection;
using Kocp.AI.ParkDemo;
using Kocp.ProceduralAnimation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.SceneReview.Editor
{
    [InitializeOnLoad]
    public static class ParkPrototype03Capture
    {
        const string Key = "KOCP.ParkPrototype03.Capture";
        static double started; static int step;
        static string PathName(int view) => ParkPrototype03Builder.Output + "/Preview/" + (view == 0 ? "Park03_Runtime.png" : "Park03_Character.png");
        static ParkPrototype03Capture() { EditorApplication.update += Update; }
        public static void Start()
        {
            for (int i = 0; i < 2; i++) SessionState.SetString(Key + i, File.Exists(PathName(i)) ? File.GetLastWriteTimeUtc(PathName(i)).Ticks.ToString() : "");
            EditorSceneManager.OpenScene(ParkPrototype03Builder.ScenePath);
            var view = EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")); view.Show(); view.Focus();
            SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
        }
        static bool Written(int view) => File.Exists(PathName(view)) && new FileInfo(PathName(view)).Length > 1000 &&
            File.GetLastWriteTimeUtc(PathName(view)).Ticks.ToString() != SessionState.GetString(Key + view, "");
        static void Update()
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (started == 0) started = EditorApplication.timeSinceStartup;
            try
            {
                double elapsed = EditorApplication.timeSinceStartup - started;
                if (elapsed > 90) throw new TimeoutException("Park03 runtime capture timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var demo = UnityEngine.Object.FindFirstObjectByType<ParkPrototype03Demo>(); if (!demo || !demo.Review.Player) return;
                if (step == 0)
                {
                    Application.runInBackground = true;
                    demo.SetVision(false);
                    typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayModeWindow")?.GetMethod("SetCustomRenderingResolution",
                        BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(uint), typeof(uint), typeof(string) }, null)?.Invoke(null,
                        new object[] { (uint)1440, (uint)900, "Prototype03 Park" });
                    step = 1; started = EditorApplication.timeSinceStartup;
                }
                else if (step == 1 && elapsed > 2) { ScreenCapture.CaptureScreenshot(PathName(0)); step = 2; }
                else if (step == 2 && Written(0))
                {
                    // Hold a readable inspection pose for the close-up instead of capturing
                    // a random incoming-hit reaction. This only changes the capture session.
                    foreach (var guard in demo.Encounter.Guards) guard.enabled = false;
                    var player = demo.Review.Player;
                    player.Weapons.Combatant.ResetTarget();
                    player.transform.rotation = Quaternion.Euler(0, demo.Review.ViewYaw + 150, 0);
                    player.SetControlsEnabled(false); player.Motor.Stop();
                    var animation = player.Weapons.Animation; animation.ResetSimulation(); animation.StateSource = null;
                    animation.SetInput(new AnimationInput { Grounded = true, Weapon = 1, Aim = .3f,
                        AimPoint = player.transform.position + player.transform.forward * 10 + Vector3.up * 1.3f });
                    demo.SetInspect(true); step = 3; started = EditorApplication.timeSinceStartup;
                }
                else if (step == 3 && elapsed > 1) { ScreenCapture.CaptureScreenshot(PathName(1)); step = 4; }
                else if (step == 4 && Written(1))
                {
                    for (int i = 0; i < 2; i++) AssetDatabase.ImportAsset(PathName(i), ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("PARK_PROTOTYPE03_RUNTIME_OK"); SessionState.SetBool(Key, false); EditorApplication.Exit(0);
                }
            }
            catch (Exception e) { SessionState.SetBool(Key, false); Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
