using System;
using System.IO;
using System.Reflection;
using Kocp.AI.ParkDemo;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    // Captures the real Game view, including the IMGUI HUD, from an isolated project stage.
    [InitializeOnLoad]
    public static class CombatHudReviewCapture
    {
        const string Key = "KOCP.CombatHudCapture";
        static double started;
        static int step, frame;
        static string Destination => Environment.GetEnvironmentVariable("KOCP_COMBAT_HUD_CAPTURE") ?? "Tools/WeaponHud/Preview";
        static string PathName(int index) => Path.Combine(Destination, index == 0 ? "combat-hud-1440.png" : "combat-hud-1024.png");
        static CombatHudReviewCapture() { EditorApplication.update += Update; }
        public static void Start()
        {
            Directory.CreateDirectory(Destination);
            for (int i = 0; i < 2; i++) SessionState.SetString(Key + i, File.Exists(PathName(i)) ? File.GetLastWriteTimeUtc(PathName(i)).Ticks.ToString() : "");
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var window = EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));
            window.Show(); window.Focus();
            SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
        }
        static void Resolution(uint width, uint height)
        {
            typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayModeWindow").GetMethod("SetCustomRenderingResolution",
                BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(uint), typeof(uint), typeof(string) }, null)
                .Invoke(null, new object[] { width, height, "Combat HUD" });
            frame = Time.frameCount;
        }
        static bool Written(int index) => File.Exists(PathName(index)) && new FileInfo(PathName(index)).Length > 1000 &&
            File.GetLastWriteTimeUtc(PathName(index)).Ticks.ToString() != SessionState.GetString(Key + index, "");
        static void Update()
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (started == 0) started = EditorApplication.timeSinceStartup;
            try
            {
                if (EditorApplication.timeSinceStartup - started > 180) throw new TimeoutException("Combat HUD capture timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var demo = Object.FindFirstObjectByType<ParkPrototype03Demo>();
                if (!demo || !demo.Review.Player || !demo.Review.CombatHud) return;
                if (step == 0)
                {
                    Application.runInBackground = true; Time.captureDeltaTime = 1f / 60;
                    foreach (var weapons in Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None)) weapons.FireAuthorization = () => false;
                    demo.Review.ShowHelp = false; demo.SetHitZones(false);
                    demo.Review.Player.SetControlsEnabled(false);
                    string firstWeapon = Environment.GetEnvironmentVariable("KOCP_COMBAT_HUD_FIRST_WEAPON");
                    if (!string.IsNullOrEmpty(firstWeapon))
                    {
                        var weapons = demo.Review.Player.Weapons;
                        int index = Array.FindIndex(weapons.Catalog.weapons, item => item.id == firstWeapon);
                        if (index < 0) throw new InvalidOperationException("Unknown review weapon: " + firstWeapon);
                        weapons.RequestEquip(index);
                    }
                    Resolution(1440, 810); step = 1;
                }
                else if (step == 1 && Time.frameCount - frame > 60) { ScreenCapture.CaptureScreenshot(PathName(0)); step = 2; }
                else if (step == 2 && Written(0))
                {
                    var weapons = demo.Review.Player.Weapons;
                    string secondWeapon = Environment.GetEnvironmentVariable("KOCP_COMBAT_HUD_SECOND_WEAPON") ?? "rambo";
                    weapons.RequestEquip(Array.FindIndex(weapons.Catalog.weapons, item => item.id == secondWeapon));
                    Resolution(1024, 576); step = 3;
                }
                else if (step == 3 && Time.frameCount - frame > 30) { ScreenCapture.CaptureScreenshot(PathName(1)); step = 4; }
                else if (step == 4 && Written(1))
                {
                    Debug.Log("COMBAT_HUD_CAPTURE_OK"); SessionState.SetBool(Key, false); EditorApplication.Exit(0);
                }
            }
            catch (Exception error) { SessionState.SetBool(Key, false); Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}
