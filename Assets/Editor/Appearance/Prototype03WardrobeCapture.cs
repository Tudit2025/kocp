using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.Appearance.Samples;

namespace Kocp.Appearance.Editor
{
    // Use a hidden non-batch editor so IMGUI is included in the review image.
    [InitializeOnLoad]
    public static class Prototype03WardrobeCapture
    {
        const string Key = "KOCP.Prototype03.Capture";
        const string AssetPath = "Assets/Game/Appearance03/Preview/Wardrobe03_Runtime.png";
        static double started;
        static int step;
        static Prototype03WardrobeCapture() { EditorApplication.update += Update; }
        public static void Start()
        {
            SessionState.SetString(Key + ".previous", File.Exists(AssetPath) ? File.GetLastWriteTimeUtc(AssetPath).Ticks.ToString() : "");
            EditorSceneManager.OpenScene(Prototype03AppearanceBuilder.ScenePath);
            var view = EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));
            view.Show(); view.Focus(); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
        }
        static void Update()
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (started == 0) started = EditorApplication.timeSinceStartup;
            try
            {
                double elapsed = EditorApplication.timeSinceStartup - started;
                if (elapsed > 90) throw new TimeoutException("Prototype03 wardrobe screenshot timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var wardrobe = UnityEngine.Object.FindFirstObjectByType<Prototype03Wardrobe>(); if (!wardrobe) return;
                if (step == 0)
                {
                    Application.runInBackground = true;
                    var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PlayModeWindow");
                    type?.GetMethod("SetCustomRenderingResolution", BindingFlags.Static | BindingFlags.Public, null,
                        new[] { typeof(uint), typeof(uint), typeof(string) }, null)?.Invoke(null, new object[] { (uint)1440, (uint)900, "Prototype03 Wardrobe" });
                    step = 1; started = EditorApplication.timeSinceStartup;
                }
                else if (step == 1 && elapsed > 2) { ScreenCapture.CaptureScreenshot(AssetPath); step = 2; }
                else if (step == 2 && File.Exists(AssetPath) && new FileInfo(AssetPath).Length > 1000 &&
                    File.GetLastWriteTimeUtc(AssetPath).Ticks.ToString() != SessionState.GetString(Key + ".previous", ""))
                {
                    AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("APPEARANCE03_RUNTIME_OK"); SessionState.SetBool(Key, false); EditorApplication.Exit(0);
                }
            }
            catch (Exception e) { SessionState.SetBool(Key, false); Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
