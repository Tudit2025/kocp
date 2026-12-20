using System;
using System.IO;
using System.Linq;
using Kocp.Appearance.Editor;
using Kocp.Combat;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;
using Kocp.SceneReview;
using Kocp.PlayerControl;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kocp.Weapons.Editor
{
    public static class WeaponTuningRangeBuilder
    {
        public const string ScenePath = "Assets/Scenes/WeaponTuningRange.unity";
        [MenuItem("Tools/KOCP/Weapons/Build Designer Range Scene")]
        public static void BuildScene()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(WeaponGameBuilder.CatalogPath);
            if (!catalog) throw new InvalidOperationException("Missing existing weapon catalog.");
            catalog.Validate();
            // Snapshot the actual shipped scene actor (including authored overrides), never an older demo prefab.
            var production = EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity", OpenSceneMode.Single);
            var review = UnityEngine.Object.FindFirstObjectByType<ParkVisualReview>();
            if (!review || !review.ScenePlayer || !review.View) throw new InvalidOperationException("Production player/camera composition missing.");
            var angles = new Vector2(review.ViewPitch, review.ViewYaw);
            var offset = review.FollowOffset; var outfit = review.PlayerOutfit;
            var fog = review.VisionFogColor; var hatch = review.VisionHatchColor;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var actor = UnityEngine.Object.Instantiate(review.ScenePlayer.gameObject);
            actor.name = "RangeProductionPlayer";
            var input = actor.GetComponent<WeaponGameInput>();
            input.Camera = null; input.Targets = Array.Empty<DamageableTarget>(); input.Pickups = Array.Empty<WeaponPickup>();
            Directory.CreateDirectory("Assets/Game/WeaponRange");
            AssetDatabase.Refresh();
            var prefab = PrefabUtility.SaveAsPrefabAsset(actor, "Assets/Game/WeaponRange/RangeProductionPlayer.prefab");
            foreach (var component in actor.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!component) continue;
                var type = component.GetType();
                if ((type.Namespace ?? "").StartsWith("Kocp.AI", StringComparison.Ordinal) || component is WeaponGameInput ||
                    type.Name == "ConsumablePlayerInput" || type.Name == "ProjectileRangeSelector" || type.Name == "ThrowableSampleInput" || type.Name == "GunplayOpponent")
                    UnityEngine.Object.DestroyImmediate(component);
            }
            CombatAffiliation.AssignIfMissing(actor, 1);
            actor.GetComponent<CombatAffiliation>().Team = 1;
            actor.name = "RangeProductionEnemy_NoAI";
            var enemyPrefab = PrefabUtility.SaveAsPrefabAsset(actor, "Assets/Game/WeaponRange/RangeProductionEnemy.prefab");
            UnityEngine.Object.DestroyImmediate(actor);
            var camera = UnityEngine.Object.Instantiate(review.View.gameObject).GetComponent<Camera>();
            camera.name = "Main Camera";
            foreach (var source in production.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Volume>(true)))
                if (source.isGlobal) UnityEngine.Object.Instantiate(source.gameObject);
            EditorSceneManager.CloseScene(production, true);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Range floor"; floor.transform.position = new Vector3(0, -.2f, 45);
            floor.transform.localScale = new Vector3(26, .4f, 110);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_Concrete_Light.mat");
            if (material) floor.GetComponent<Renderer>().sharedMaterial = material;
            foreach (float x in new[] { -13f, 13f })
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Range boundary"; wall.transform.position = new Vector3(x, 1, 45);
                wall.transform.localScale = new Vector3(.3f, 2, 110);
                if (material) wall.GetComponent<Renderer>().sharedMaterial = material;
            }
            foreach (float z in new[] { -10f, 100f })
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Range backstop"; wall.transform.position = new Vector3(0, 1.5f, z);
                wall.transform.localScale = new Vector3(26, 3, .3f);
                if (material) wall.GetComponent<Renderer>().sharedMaterial = material;
            }
            camera.tag = "MainCamera"; camera.farClipPlane = 200;
            camera.backgroundColor = new Color(.12f, .17f, .21f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            var light = new GameObject("Range daylight", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientLight = new Color(.65f, .65f, .65f);
            var lab = new GameObject("Weapon tuning range").AddComponent<WeaponTuningRange>();
            lab.gameObject.AddComponent<WeaponRangeSmokeTest>();
            lab.SourceCatalog = catalog; lab.PlayerPrefab = prefab; lab.ViewCamera = camera;
            lab.EnemyPrefab = enemyPrefab;
            lab.PlayerOutfit = outfit; lab.CameraAngles = angles; lab.FollowOffset = offset;
            lab.VisionFogColor = fog; lab.VisionHatchColor = hatch;
            lab.References = catalog.weapons.Select(WeaponRangeReferenceExport.Export).ToArray();
            float[] distances = { 5, 10, 25, 50, 80 };
            lab.Targets = new DamageableTarget[distances.Length];
            for (int i = 0; i < distances.Length; i++)
            {
                // Runtime creates the same full combat character at these spawn markers, without AI/input.
                var target = new GameObject(distances[i] + "m enemy spawn", typeof(DamageableTarget));
                target.transform.position = new Vector3((i % 2 == 0 ? -1 : 1) * 2, 0, distances[i]);
                var health = target.GetComponent<DamageableTarget>();
                health.StableId = 8000 + i; health.MaximumHealth = 100;
                health.MaximumArmor = i == 1 ? 50 : i == 2 ? 130 : 0;
                health.ArmorGrade = i == 1 ? 2 : i == 2 ? 4 : 0;
                health.HealthConfiguration.RegenerationPerSecond = 0;
                CombatAffiliation.AssignIfMissing(target, 1);
                lab.Targets[i] = health;
                var marker = new GameObject("Distance marker").AddComponent<TextMesh>();
                marker.text = distances[i] + " m"; marker.characterSize = .4f; marker.fontSize = 40;
                marker.transform.position = new Vector3(0, .02f, distances[i]);
                marker.transform.rotation = Quaternion.Euler(90, 0, 0);
                marker.anchor = TextAnchor.MiddleCenter;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("WEAPON_RANGE_SCENE_OK");
        }
        [MenuItem("Tools/KOCP/Weapons/Build Designer Range Windows")]
        public static void BuildPlayer()
        {
            BuildScene();
            EditorUtility.UnloadUnusedAssetsImmediate();
            GC.Collect();
            string output = Environment.GetEnvironmentVariable("KOCP_RANGE_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = Path.GetFullPath("output/WeaponRangeV2");
            Directory.CreateDirectory(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath }, locationPathName = Path.Combine(output, "WeaponRange.exe"),
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Range player build failed: " + report.summary.result);
            string parameters = Path.Combine(output, "WeaponParameters");
            Directory.CreateDirectory(parameters);
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(WeaponGameBuilder.CatalogPath);
            WeaponRangeWorkbook.SeedTable(parameters, catalog.weapons, catalog.weapons.Select(WeaponRangeReferenceExport.Export).ToArray());
            Debug.Log("WEAPON_RANGE_BUILD_OK " + output);
        }
        public static void BuildBatch()
        {
            try { BuildPlayer(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}
