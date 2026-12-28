using System;
using System.IO;
using System.Linq;
using FishNet.Object;
using Kocp.Networking.Scenes;
using Kocp.Projectiles;
using Kocp.Audio;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kocp.Networking.Editor
{
    public static class NetworkProductionBuilder
    {
        [Serializable] sealed class Inventory { public Entry[] scenes; }
        [Serializable] sealed class Entry { public string path, purpose; public bool inBuild; }
        [MenuItem("KOCP/Networking/Refresh content manifest")]
        public static void GenerateContent()
        {
            const string folder = "Assets/Resources/Networking";
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var content = AssetDatabase.LoadAssetAtPath<NetworkContent>(folder + "/Content.asset");
            if (!content) { content = ScriptableObject.CreateInstance<NetworkContent>(); AssetDatabase.CreateAsset(content, folder + "/Content.asset"); }
            var entries = JsonUtility.FromJson<Inventory>(File.ReadAllText("ProjectSettings/KocpSceneInventory.json"));
            content.Scenes = entries.scenes.Select(s => new NetworkSceneContent { Path = s.path,
                Fingerprint = AssetDatabase.GetAssetDependencyHash(s.path).ToString(),
                Gameplay = s.path.Contains("RandomLoopMap") || s.path.Contains("ParkPrototype03") || s.path.Contains("CharacterDemo") ||
                    s.path.Contains("SkillTraining") || s.path.Contains("WeaponTuningRange") || s.path.Contains("WorldMapDemo") }).ToArray();
            content.Projectiles = AssetDatabase.FindAssets("t:ProjectileProfile", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<ProjectileProfile>).ToArray();
            content.Sounds = AssetDatabase.FindAssets("t:SoundCue", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<SoundCue>).ToArray();
            // Scene dependencies alone omit Resources-loaded catalogs and profiles.
            var sharedPaths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/Code/") ||
                (p.Contains("/Resources/") && !p.StartsWith(folder + "/")))
                .Concat(content.Projectiles.Select(AssetDatabase.GetAssetPath)).Concat(content.Sounds.Select(AssetDatabase.GetAssetPath))
                .Where(p => !AssetDatabase.IsValidFolder(p)).Distinct().OrderBy(p => p);
            string shared = Hash128.Compute(File.ReadAllText("Packages/manifest.json") + string.Join("|",
                sharedPaths.Select(p => p + ":" + AssetDatabase.GetAssetDependencyHash(p)))).ToString();
            for (int i = 0; i < content.Scenes.Length; i++)
            { var scene = content.Scenes[i]; scene.Fingerprint = Hash128.Compute(shared + scene.Fingerprint).ToString(); content.Scenes[i] = scene; }
            var root = new GameObject("Network gameplay world"); root.AddComponent<NetworkObject>().SetIsGlobal(true);
            root.AddComponent<NetworkGameWorld>().Content = content;
            content.WorldPrefab = PrefabUtility.SaveAsPrefabAsset(root, folder + "/World.prefab");
            UnityEngine.Object.DestroyImmediate(root); EditorUtility.SetDirty(content); AssetDatabase.SaveAssets();
            Debug.Log("KOCP_NETWORK_CONTENT_PASS scenes=" + content.Scenes.Length);
        }
        public static void Build()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!root.Replace('\\', '/').Contains("/Temp/")) throw new InvalidOperationException("Build in an isolated Temp stage.");
            GenerateContent();
            var content = AssetDatabase.LoadAssetAtPath<NetworkContent>("Assets/Resources/Networking/Content.asset");
            var args = Environment.GetCommandLineArgs(); int labelIndex = Array.IndexOf(args, "-kocpBuildLabel");
            string label = labelIndex >= 0 && labelIndex + 1 < args.Length ? args[labelIndex + 1] : "";
            if (label.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(label, "^[A-Za-z0-9_-]+$")) throw new ArgumentException("Invalid build label.");
            string output = Path.Combine(root, "output/Networking/Production", label, "Kocp.exe"); Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = content.Scenes.Select(s => s.Path).ToArray(),
                locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Network production build failed: " + report.summary.result);
            Debug.Log("KOCP_NETWORK_PRODUCTION_BUILD_PASS " + output);
        }
    }
}
