using System.Linq;
using Kocp.PlayerControl;
using Kocp.CharacterMotion;
using System;
using System.IO;
using Kocp.Throwables;
using Kocp.Throwables.Samples;
using Kocp.Throwables.Animation;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Throwables;
using Kocp.PlayerVisualHints.Trajectory;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Throwables.Editor
{
    public static class ThrowableSampleBuilder
    {
        public const string Output = "Assets/Game/Throwables";
        public const string ScenePath = "Assets/Scenes/CharacterDemo.unity";
        [MenuItem("Tools/KOCP/Throwables/Build Playable Sample")]
        public static void Build() => Kocp.Appearance.Editor.CharacterDemoBuilder.Build();
        static Scene CreateRange()
        {
            foreach (string folder in new[] { Output, Output + "/Prefabs", Output + "/Definitions", Output + "/Preview" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var scene = Kocp.SceneManagement.Editor.PreviewScenes.Create();
            SceneManager.SetActiveScene(scene);
            var ground = Material("Scene/M_Concrete_Light");
            var dark = Material("Scene/M_Concrete_Dark");
            var green = Material("Scene/M_Court_Green");
            var red = Material("Scene/M_Court_Red");
            var white = Material("Scene/M_Court_LineWhite");

            var definition = AssetDatabase.LoadAssetAtPath<ThrowableDefinition>(Output + "/Definitions/TD_Grenade.asset");
            if (!definition)
            { definition = ScriptableObject.CreateInstance<ThrowableDefinition>(); AssetDatabase.CreateAsset(definition, Output + "/Definitions/TD_Grenade.asset"); }
            definition.Validate();

            var flashPrefab = AssetDatabase.LoadAssetAtPath<ThrowableBurstVisual>(Output + "/Prefabs/ExplosionRing.prefab");
            if (!flashPrefab)
            {
                var flashObject = new GameObject("ExplosionRing");
                var line = flashObject.AddComponent<LineRenderer>(); line.sharedMaterial = white;
                flashObject.AddComponent<ThrowableBurstVisual>();
                flashPrefab = PrefabUtility.SaveAsPrefabAsset(flashObject, Output + "/Prefabs/ExplosionRing.prefab").GetComponent<ThrowableBurstVisual>();
                Object.DestroyImmediate(flashObject);
            }

            var projectilePrefab = AssetDatabase.LoadAssetAtPath<ThrowableProjectile>(Output + "/Prefabs/Grenade.prefab");
            if (!projectilePrefab)
            {
                var projectileObject = Shape("Grenade", PrimitiveType.Sphere, Vector3.zero, Vector3.one * .22f, green);
                var body = projectileObject.AddComponent<Rigidbody>(); body.mass = .4f; body.angularDamping = .1f;
                projectileObject.AddComponent<ThrowableProjectile>();
                projectileObject.AddComponent<RadialDamageEffect>();
                projectileObject.AddComponent<ThrowableBurstEffect>().VisualPrefab = flashPrefab;
                projectilePrefab = PrefabUtility.SaveAsPrefabAsset(projectileObject, Output + "/Prefabs/Grenade.prefab").GetComponent<ThrowableProjectile>();
                Object.DestroyImmediate(projectileObject);
            }

            Shape("Floor", PrimitiveType.Cube, new Vector3(0, -.2f, 4), new Vector3(24, .4f, 28), ground);
            Shape("Cover", PrimitiveType.Cube, new Vector3(3, 1.25f, 6), new Vector3(3, 2.5f, .5f), dark);
            Shape("Backstop", PrimitiveType.Cube, new Vector3(0, 1, 17.5f), new Vector3(24, 2, .5f), dark);
            var targets = new ThrowableSampleTarget[3];
            for (int i = 0; i < targets.Length; i++)
            {
                Vector3 position = i == 0 ? new Vector3(-3, 0, 6) : i == 1 ? new Vector3(0, 0, 9) : new Vector3(3, 0, 7.5f);
                var root = new GameObject(i == 2 ? "Behind cover" : "Target " + (i + 1)); root.transform.position = position;
                targets[i] = root.AddComponent<ThrowableSampleTarget>();
                targets[i].Initialize();
                var shape = Shape("Body", PrimitiveType.Capsule, position + Vector3.up, new Vector3(.8f, 1, .8f), red);
                shape.transform.SetParent(root.transform, true);
                var extra = Shape("Second hit collider", PrimitiveType.Cube, position + new Vector3(.35f, .8f, 0), Vector3.one * .4f, red);
                extra.transform.SetParent(root.transform, true);
            }

            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab");
            if (!source) throw new InvalidOperationException("Build the dressed character before the throwable sample.");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(source); player.name = "Player_ThrowableSample"; player.transform.position = new Vector3(0, .04f, -4);
            PrefabUtility.UnpackPrefabInstance(player,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            player.GetComponent<GameWeaponController>().enabled = false;
            player.GetComponent<WeaponGameInput>().enabled = false;
            player.GetComponent<WeaponEffects>().enabled = false;
            var animation = player.GetComponent<ProceduralAnimator>(); animation.PoseModifier = null;
            var launcher = player.AddComponent<ThrowableLauncher>(); launcher.Definition = definition; launcher.Owner = player;
            launcher.ReleasePoint = animation.Rig[BoneId.RightHand].Transform;
            var spawner = player.AddComponent<RigidbodyThrowableSpawner>(); spawner.Prefab = projectilePrefab; launcher.SpawnProvider = spawner;
            var adapter = player.AddComponent<ProceduralThrowAdapter>(); adapter.Animation = animation; adapter.Launcher = launcher;
            var held = Shape("HeldThrowable",PrimitiveType.Sphere,Vector3.zero,projectilePrefab.transform.localScale,green);
            Object.DestroyImmediate(held.GetComponent<Collider>()); held.transform.SetParent(player.transform,false); held.SetActive(false); adapter.HeldVisual = held;
            var input = player.AddComponent<ThrowableSampleInput>(); input.Launcher = launcher; input.AnimatedThrow = adapter; input.Motor = player.GetComponent<CharacterMotor>();
            animation.StateSource = input;
            var visualSource = player.AddComponent<ThrowablePlayerVisualSource>();
            visualSource.Launcher = launcher; visualSource.AimProvider = input;
            var visualHints = player.AddComponent<PlayerVisualHintSystem>(); visualHints.SourceComponent = visualSource;
            var throwHint = player.AddComponent<PlayerThrowPreviewHint>(); throwHint.SharedMaterial = white; throwHint.IgnoreRoot = player.transform;
            visualHints.HintComponents = new MonoBehaviour[] { throwHint };
            PrefabUtility.SaveAsPrefabAsset(player, Output + "/Prefabs/Player_ThrowableSample.prefab");
            input.Targets = targets;

            var cameraObject = new GameObject("Main Camera"); cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>(); cameraObject.AddComponent<AudioListener>();
            camera.transform.position = new Vector3(0, 18, -4); camera.transform.LookAt(new Vector3(0, 0, 2));
            camera.orthographic = true; camera.orthographicSize = 8; camera.farClipPlane = 100;
            camera.backgroundColor = new Color(.13f, .17f, .2f); camera.clearFlags = CameraClearFlags.SolidColor; input.ViewCamera = camera;
            var light = new GameObject("Sun").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(.6f, .65f, .7f);
            AssetDatabase.SaveAssets();
            return scene;
        }
        public static void AppendToTrainingScene(Scene training)
        {
            if (training.GetRootGameObjects().Any(root => root.GetComponent<Kocp.Appearance.Samples.CharacterTrainingModes>())) return;
            var originalRoots = training.GetRootGameObjects();
            var range = CreateRange();
            var weaponRoot = new GameObject("Weapon training"); SceneManager.MoveGameObjectToScene(weaponRoot, training);
            foreach (var root in originalRoots) root.transform.SetParent(weaponRoot.transform, true);
            var throwRoot = new GameObject("Throw training"); SceneManager.MoveGameObjectToScene(throwRoot, training);
            foreach (var root in range.GetRootGameObjects())
            { SceneManager.MoveGameObjectToScene(root, training); root.transform.SetParent(throwRoot.transform, true); }
            EditorSceneManager.CloseScene(range, true); SceneManager.SetActiveScene(training);
            var modes = new GameObject("Training mode (F4)").AddComponent<Kocp.Appearance.Samples.CharacterTrainingModes>();
            modes.WeaponRange = weaponRoot; modes.ThrowRange = throwRoot; modes.SetThrowMode(false);
        }
        public static void BuildBatch()
        { try { Build(); EditorApplication.Exit(0); } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }
        static Material Material(string name)
        {
            var value = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/" + name + ".mat");
            if (!value) throw new InvalidOperationException("Missing shared material: " + name);
            return value;
        }
        static GameObject Shape(string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material)
        {
            var value = GameObject.CreatePrimitive(primitive); value.name = name;
            value.transform.position = position; value.transform.localScale = scale;
            value.GetComponent<Renderer>().sharedMaterial = material; return value;
        }
    }
}
