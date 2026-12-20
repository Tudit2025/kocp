using System;
using System.IO;
using System.Reflection;
using Kocp.AI.Characters;
using Kocp.AI.ParkDemo;
using Kocp.ProceduralAnimation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    // A hidden non-batch Editor captures the actual Game view, including IMGUI diagnostics.
    [InitializeOnLoad]
    public static class HitZoneReviewCapture
    {
        const string Key = "KOCP.HitZoneReview";
        static readonly string[] Names = { "Park_Standing.png", "Park_Crouched.png", "Park_Hidden.png" };
        static double started;
        static int step, poseFrame;
        static string PathName(int view) => "Tools/HitZones/" + Names[view];
        static HitZoneReviewCapture() { EditorApplication.update += Update; }
        public static void Start()
        {
            Directory.CreateDirectory("Tools/HitZones");
            for (int i = 0; i < Names.Length; i++) SessionState.SetString(Key + i, File.Exists(PathName(i)) ? File.GetLastWriteTimeUtc(PathName(i)).Ticks.ToString() : "");
            EditorSceneManager.OpenScene(ParkPrototype03Builder.ScenePath);
            var window = EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")); window.Show(); window.Focus();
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
                if (EditorApplication.timeSinceStartup - started > 120) throw new TimeoutException("Hit-zone Game-view capture timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var demo = Object.FindFirstObjectByType<ParkPrototype03Demo>();
                if (!demo || !demo.Review.Player || !demo.HitZones) return;
                var target = demo.Encounter.Guards[0].GetComponent<CharacterAiAdapter>();
                if (step == 0)
                {
                    Application.runInBackground = true; Time.captureDeltaTime = 1f / 60;
                    typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayModeWindow")?.GetMethod("SetCustomRenderingResolution",
                        BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(uint), typeof(uint), typeof(string) }, null)?.Invoke(null,
                        new object[] { (uint)1440, (uint)900, "Enemy Hit Zones" });
                    foreach (var guard in demo.Encounter.Guards) guard.enabled = false;
                    target.Weapons.Combatant.ResetTarget(); target.Motor.Stop();
                    demo.Review.Player.SetControlsEnabled(false); demo.Review.Player.Motor.Stop();
                    demo.Review.enabled = false; demo.Encounter.ShowStatus = false;
                    demo.Review.View.transform.position = target.Root.position + new Vector3(2.4f, 2.3f, 3.5f);
                    demo.Review.View.transform.LookAt(target.Root.position + Vector3.up * .95f);
                    demo.Review.View.fieldOfView = 38;
                    SetPose(target, false); demo.SetHitZones(true); poseFrame = Time.frameCount; step = 1;
                }
                else if (step == 1 && Time.frameCount - poseFrame > 100) { ScreenCapture.CaptureScreenshot(PathName(0)); step = 2; }
                else if (step == 2 && Written(0)) { SetPose(target, true); poseFrame = Time.frameCount; step = 3; }
                else if (step == 3 && Time.frameCount - poseFrame > 120) { ScreenCapture.CaptureScreenshot(PathName(1)); step = 4; }
                else if (step == 4 && Written(1)) { demo.SetHitZones(false); poseFrame = Time.frameCount; step = 5; }
                else if (step == 5 && Time.frameCount - poseFrame > 5) { ScreenCapture.CaptureScreenshot(PathName(2)); step = 6; }
                else if (step == 6 && Written(2))
                {
                    Debug.Log("HIT_ZONE_REVIEW_OK"); SessionState.SetBool(Key, false); EditorApplication.Exit(0);
                }
            }
            catch (Exception e) { SessionState.SetBool(Key, false); Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void SetPose(CharacterAiAdapter target, bool crouch)
        {
            var animation = target.Weapons.Animation; animation.StateSource = null;
            animation.SetInput(new AnimationInput { Grounded = true, Weapon = 1, Aim = 1, Crouch = crouch ? 1 : 0,
                AimPoint = target.Root.position + target.Root.forward * 10 + Vector3.up * 1.4f });
        }
    }
}
