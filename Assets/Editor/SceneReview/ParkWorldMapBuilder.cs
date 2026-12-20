using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.AI.ParkDemo;
using Kocp.SceneReview;
using Kocp.WeaponGameplay;
using Kocp.WorldMap;
using Kocp.WorldMap.Gameplay;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static class ParkWorldMapBuilder
    {
        public const string ScenePath = "Assets/Scenes/ParkPrototype03.unity";
        public const string NavigationPath = "Assets/Game/ParkVisualReview/AI/ParkAI_Navigation.asset";

        [MenuItem("Tools/KOCP/World Map/Apply to Playable Park")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Apply();
        }
        public static void BuildBatch()
        {
            try { Apply(); Debug.Log("PARK_WORLD_MAP_OK"); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            ConfigureCurrentScene();
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        public static void ConfigureCurrentScene()
        {
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            if (!review || !review.ScenePlayer || !encounter) throw new InvalidOperationException("Playable park is required.");
            var walls = GameObject.Find("08 Play area bounds"); if (walls) Object.DestroyImmediate(walls);
            var root = GameObject.Find("10 World Map"); if (!root) root = new GameObject("10 World Map");
            root.transform.position = new Vector3(-38, 0, -32);
            var world = Get<MapWorld>(root); world.UseSceneBounds = true; world.SceneSize = new Vector2(76, 64);
            world.BuildOnStart = false;
            var setup = Get<MapScene>(root); setup.World = world;
            var statics = new List<MapEntity>();
            foreach (string name in new[] { "01 Ground and paving", "02 Park furniture and landmarks", "03 Trees and planting" })
            {
                var group = GameObject.Find(name);
                if (!group) throw new InvalidOperationException("Missing authored scenery: " + name);
                foreach (Transform child in group.transform)
                {
                    // Grass is already divided into compact renderer batches; keep that granularity.
                    if (child.name == "Dynamic lawn grass") foreach (Transform batch in child) AddStatic(batch);
                    else AddStatic(child);
                }
            }
            foreach (Transform child in encounter.transform.Find("Obstacles")) AddStatic(child);
            foreach (Transform child in encounter.transform.Find("Cover points")) AddStatic(child);
            setup.StaticContent = statics.ToArray();
            setup.Actors = new[] { review.ScenePlayer.gameObject }.Concat(encounter.Guards.Select(g => g.gameObject))
                .Select(actor => { var entity = Get<MapEntity>(actor); entity.RequiresContactReplicas = true; entity.Bind(world); Get<MapCharacterBinding>(actor); return entity; }).ToArray();
            setup.CameraTarget = setup.Actors[0]; setup.View = review.View;
            if (review.PlayerActionPoints) Get<MapCameraAnchor>(review.PlayerActionPoints.gameObject).Bind(setup.CameraTarget);
            var audio = Get<MapAudioBinding>(root); audio.World = world; audio.Observer = setup.CameraTarget.transform;
            var effects = Get<MapWeaponPresentation>(root); effects.World = world; effects.Observer = setup.CameraTarget.transform;
            setup.Replicas = Get<MapReplicaSystem>(root);
            setup.Replicas.World = world; setup.Replicas.Observer = review.View.transform;
            setup.Replicas.ViewRadius = 45; setup.Replicas.IncludeContactObservers = true; setup.Replicas.SimulationRadius = 10;
            if (review.GrassField) { review.GrassField.World = world; review.GrassField.ImageRadius = setup.Replicas.ViewRadius; EditorUtility.SetDirty(review.GrassField); }
            world.Build();
            ParkBoundaryBuilder.Configure(world, review.View);
            BakeNavigation(world, review, encounter);
            foreach (var component in root.GetComponents<Component>()) EditorUtility.SetDirty(component);

            void AddStatic(Transform value)
            {
                var entity = Get<MapEntity>(value.gameObject); entity.WrapPosition = false;
                entity.DynamicPresentation = false; entity.Bind(world); statics.Add(entity);
                PrefabUtility.RecordPrefabInstancePropertyModifications(entity);
            }
        }
        static T Get<T>(GameObject root) where T : Component => root.GetComponent<T>() ?? root.AddComponent<T>();

        static void BakeNavigation(MapWorld world, ParkVisualReview review, ParkAiEncounter encounter)
        {
            var surface = encounter.GetComponentInChildren<NavMeshSurface>();
            if (!surface) throw new InvalidOperationException("Park navigation surface is missing.");
            surface.RemoveData();
            var motor = review.ScenePlayer.Motor; var capsule = motor.GetComponent<CharacterController>();
            var settings = NavMesh.GetSettingsByID(surface.agentTypeID);
            settings.agentRadius = capsule.radius + .05f; settings.agentHeight = motor.StandingHeight;
            settings.agentClimb = capsule.stepOffset; settings.agentSlope = capsule.slopeLimit;
            settings.overrideVoxelSize = true; settings.voxelSize = .075f;
            var markup = Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None)
                .Select(w => new NavMeshBuildMarkup { root = w.transform, ignoreFromBuild = true }).ToList();
            var sources = new List<NavMeshBuildSource>();
            var bounds = new Bounds(new Vector3(0, 0, 0), new Vector3(world.SceneSize.x, 16, world.SceneSize.y));
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markup, sources);
            var repeated = new List<NavMeshBuildSource>();
            for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++) foreach (var original in sources)
            {
                var source = original;
                source.transform = Matrix4x4.Translate(new Vector3(x * world.SceneSize.x, 0, z * world.SceneSize.y)) * original.transform;
                repeated.Add(source);
            }
            // Bake the continuous 3x3 surface together so seam edges do not acquire agent-radius gaps.
            bounds.size = new Vector3(world.SceneSize.x * 3, 16, world.SceneSize.y * 3);
            var data = NavMeshBuilder.BuildNavMeshData(settings, repeated, bounds, Vector3.zero, Quaternion.identity);
            if (!data) throw new InvalidOperationException("Periodic navigation bake failed.");
            data.name = "ParkAI_Navigation";
            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavigationPath);
            if (existing) { EditorUtility.CopySerialized(data, existing); Object.DestroyImmediate(data); data = existing; EditorUtility.SetDirty(data); }
            else AssetDatabase.CreateAsset(data, NavigationPath);
            surface.navMeshData = data; surface.AddData(); EditorUtility.SetDirty(surface);
        }
    }
}
