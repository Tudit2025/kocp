using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.SceneManagement.Editor
{
    public static class DemoSceneCatalog
    {
        public const string Park = "Assets/Scenes/ParkPrototype03.unity";
        public const string Training = "Assets/Scenes/CharacterDemo.unity";
        public const string Wardrobe = "Assets/Scenes/AppearanceWardrobe.unity";
        public const string WorldMap = "Assets/Scenes/WorldMapDemo.unity";
        [Serializable] public sealed class SceneEntry
        {
            public string path;
            public bool inBuild;
            public string purpose;
        }
        [Serializable] sealed class Inventory { public SceneEntry[] scenes; }
        public static SceneEntry[] MaintainedScenes
        {
            get
            {
                var inventory = JsonUtility.FromJson<Inventory>(File.ReadAllText(
                    Path.Combine(Application.dataPath, "../ProjectSettings/KocpSceneInventory.json")));
                if (inventory?.scenes == null || inventory.scenes.Length == 0)
                    throw new InvalidDataException("The maintained scene inventory is empty.");
                var paths = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                foreach (var scene in inventory.scenes)
                {
                    if (scene == null || string.IsNullOrWhiteSpace(scene.path) ||
                        !scene.path.StartsWith("Assets/", StringComparison.Ordinal) ||
                        !scene.path.EndsWith(".unity", StringComparison.Ordinal) ||
                        scene.path.Contains("..") || string.IsNullOrWhiteSpace(scene.purpose) || !paths.Add(scene.path))
                        throw new InvalidDataException("Invalid or duplicate maintained scene entry.");
                }
                return inventory.scenes;
            }
        }
        public static string[] Paths => MaintainedScenes.Where(scene => scene.inBuild).Select(scene => scene.path).ToArray();
        public static void ConfigureBuildSettings()
        {
            var paths = Paths;
            foreach (var path in paths)
                if (!File.Exists(path)) throw new FileNotFoundException("Cannot configure a missing build scene.", path);
            EditorBuildSettings.scenes = paths.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
        }

        [MenuItem("Tools/KOCP/Scenes/00 Playable Loop Landscape")]
        static void OpenLoop() => Open("Assets/Scenes/RandomLoopMap.unity");

        [MenuItem("Tools/KOCP/Scenes/01 Park")]
        static void OpenPark() => Open(Park);
        [MenuItem("Tools/KOCP/Scenes/02 Character and Weapon Training")]
        static void OpenTraining() => Open(Training);
        [MenuItem("Tools/KOCP/Scenes/03 Appearance Wardrobe")]
        static void OpenWardrobe() => Open(Wardrobe);
        [MenuItem("Tools/KOCP/Scenes/04 World Map Lab")]
        static void OpenWorldMap() => Open(WorldMap);
        static void Open(string path)
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(path); }

        [MenuItem("Assets/KOCP/Preview Selected Prefab (Unsaved)", false, 30)]
        public static void PreviewSelected()
        {
            var prefab = Selection.activeObject as GameObject;
            if (!prefab || !EditorUtility.IsPersistent(prefab)) return;
            var scene = Kocp.SceneManagement.Editor.PreviewScenes.Create();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Selection.activeGameObject = instance;
            SceneView.lastActiveSceneView?.FrameSelected();
        }
    }
}
