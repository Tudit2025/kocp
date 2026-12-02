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
        public static readonly string[] Paths = { Park, Training, Wardrobe, WorldMap };
        public static void ConfigureBuildSettings() => EditorBuildSettings.scenes = Paths
            .Where(File.Exists).Select(path => new EditorBuildSettingsScene(path, true)).ToArray();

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
