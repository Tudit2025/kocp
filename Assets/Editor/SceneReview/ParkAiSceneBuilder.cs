using Kocp.PlayerControl;
using Kocp.CharacterMotion;
using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.AI;
using Kocp.AI.Characters;
using Kocp.AI.ParkDemo;
using Kocp.Appearance;
using Kocp.SceneReview;
using Kocp.WeaponGameplay;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static class ParkAiSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/ParkVisualReview.unity";
        const string Output = "Assets/Game/ParkVisualReview/AI";
        const string RootName = "09 AI Encounter";
        static Material concrete, wood, dark;
        static Transform obstacleRoot, coverRoot;

        [MenuItem("GameObject/KOCP/Attach AI to Existing Character", false, 20)]
        public static void AttachSelected()
        {
            var selected = Selection.activeGameObject;
            var weapons = selected ? selected.GetComponentInParent<GameWeaponController>() : null;
            if (!weapons && selected) weapons = selected.GetComponentInChildren<GameWeaponController>();
            if (!weapons) { Debug.LogWarning("Select an existing character with GameWeaponController and CharacterMotor."); return; }
            var adapter = weapons.GetComponent<CharacterAiAdapter>();
            if (!adapter) adapter = Undo.AddComponent<CharacterAiAdapter>(weapons.gameObject);
            adapter.BindExistingCharacter();
            if (!adapter.Available) { Debug.LogWarning("The selected character has no usable existing movement/combat binding."); return; }
            var brain = weapons.GetComponent<AiBrain>();
            if (!brain) brain = Undo.AddComponent<AiBrain>(weapons.gameObject);
            Undo.RecordObject(brain, "Bind existing character AI"); brain.ActorSource = adapter;
            EditorUtility.SetDirty(brain); Selection.activeGameObject = weapons.gameObject;
        }

        [MenuItem("Tools/KOCP/Scene Review/Apply Park AI Encounter")]
        public static void ApplyFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Apply();
        }
        public static void BuildBatch()
        {
            try { Apply(); Debug.Log("PARK_AI_BUILD_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            if (!review || !review.ScenePlayer || !review.PlayerPrefab) throw new InvalidOperationException("Park player and existing character prefab are required.");
            var previous = GameObject.Find(RootName); if (previous) Object.DestroyImmediate(previous);
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets/Game/ParkVisualReview", "AI");
            concrete = Material("Concrete_Light"); wood = Material("Wood_Dark"); dark = Material("Concrete_Dark");
            var root = new GameObject(RootName);
            obstacleRoot = Child(root.transform, "Obstacles"); coverRoot = Child(root.transform, "Cover points");
            // Clear central spawn; overlapping fields of cover around the existing park paths.
            Barrier("East L wall", new Vector3(5.5f, 0, 3), 4, 2.1f, 0);
            Box("East L return", new Vector3(7.2f, 1.05f, 4.3f), new Vector3(.6f, 2.1f, 2.5f), 0, concrete);
            Barrier("East low cover", new Vector3(10.4f, 0, -1.5f), 3, 1.55f, 20);
            Barrier("West stagger A", new Vector3(-4.6f, 0, 4.2f), 3.4f, 1.65f, -20);
            Barrier("West stagger B", new Vector3(-7.1f, 0, 7.4f), 3.8f, 2.2f, 15);
            Box("West return", new Vector3(-8.8f, 1.1f, 8.6f), new Vector3(.55f, 2.2f, 2.5f), 15, concrete);
            Barrier("South stagger A", new Vector3(3.2f, 0, -5.5f), 3.1f, 1.65f, -25);
            Barrier("South stagger B", new Vector3(7.5f, 0, -8), 3.1f, 1.55f, 15);
            Barrier("North fallback", new Vector3(1, 0, 10.8f), 3, 1.65f, 0);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(11.8f + (i % 2) * 1.3f, .65f, -5.4f + (i / 2) * 1.3f);
                Box("Supply crate " + i, p, new Vector3(1.15f, 1.3f, 1.15f), 10, wood);
                Box("Crate band " + i, p + Vector3.up * .35f, new Vector3(1.18f, .12f, 1.18f), 10, dark, false);
            }
            Box("Upper supply crate", new Vector3(11.8f, 1.9f, -5.4f), new Vector3(1.05f, 1.2f, 1.05f), -10, wood);
            var playerAdapter = review.ScenePlayer.GetComponent<CharacterAiAdapter>();
            if (!playerAdapter) playerAdapter = review.ScenePlayer.gameObject.AddComponent<CharacterAiAdapter>();
            playerAdapter.Faction = 0; playerAdapter.BindExistingCharacter();
            PrefabUtility.RecordPrefabInstancePropertyModifications(playerAdapter);

            var actorRoot = Child(root.transform, "Existing character instances");
            var routeRoot = Child(root.transform, "Patrol routes");
            var guards = new[] {
                Guard(review, actorRoot, routeRoot, "Bravo - Courtyard patrol", new Vector3(-4, .05f, 10), 160, 1,
                    new[]{new Vector3(-4, .05f, 10),new Vector3(-2, .05f, 7),new Vector3(-6, .05f, 10)}),
                Guard(review, actorRoot, routeRoot, "Charlie - East patrol", new Vector3(12, .05f, 3), -90, 2,
                    new[]{new Vector3(12, .05f, 3),new Vector3(9, .05f, 1),new Vector3(13, .05f, .5f)}),
                Guard(review, actorRoot, routeRoot, "Delta - South patrol", new Vector3(6, .05f, -10.5f), 0, 1,
                    new[]{new Vector3(6, .05f, -10.5f),new Vector3(5, .05f, -7.5f),new Vector3(2, .05f, -9)})
            };
            var encounter = root.AddComponent<ParkAiEncounter>(); encounter.Review = review; encounter.Guards = guards;
            Bake(root.transform, review.ScenePlayer.Motor);
            foreach (var guard in guards)
            {
                if (!NavMesh.SamplePosition(guard.transform.position, out var point, 1, NavMesh.AllAreas)) throw new InvalidOperationException("Guard spawn is not on navigation mesh: " + guard.name);
                guard.transform.position = point.position + Vector3.up * .02f;
                foreach (var node in guard.PatrolPoints)
                {
                    if (!NavMesh.SamplePosition(node.position, out var hit, 1, NavMesh.AllAreas)) throw new InvalidOperationException("Patrol point is not walkable.");
                    node.position = hit.position;
                }
            }
            // Keep posed review characters as editor references without duplicating actors in Play.
            foreach (var go in scene.GetRootGameObjects())
                if (go.name.StartsWith("04 Dressed characters", StringComparison.Ordinal))
                    foreach (Transform child in go.transform) if (!child.GetComponent<WeaponGameInput>()) child.gameObject.SetActive(false);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        static Material Material(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_" + name + ".mat");
            if (!material) throw new InvalidOperationException("Missing existing material: " + name);
            return material;
        }
        static Transform Child(Transform parent, string name) { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
        static void Box(string name, Vector3 position, Vector3 size, float yaw, Material material, bool collision = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(obstacleRoot, false);
            go.transform.SetPositionAndRotation(position + Vector3.up * .025f, Quaternion.Euler(0, yaw, 0)); go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        static void Barrier(string name, Vector3 position, float width, float height, float yaw)
        {
            Box(name, position + Vector3.up * height * .5f, new Vector3(width, height, .6f), yaw, concrete);
            Box(name + " cap", position + Vector3.up * (height + .035f), new Vector3(width + .08f, .07f, .68f), yaw, dark, false);
            var rotation = Quaternion.Euler(0, yaw, 0);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var point = Child(coverRoot, name + (sign < 0 ? " south" : " north"));
                point.SetPositionAndRotation(position + rotation * new Vector3(0, .05f, sign * .85f), rotation);
                point.gameObject.AddComponent<AiCoverPoint>().PeekOffset = new Vector3(width * .5f + .8f, 0, 0);
            }
        }
        static AiBrain Guard(ParkVisualReview review, Transform parent, Transform routes, string name, Vector3 position, float yaw, int outfit, Vector3[] points)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(review.PlayerPrefab); go.name = name; go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var input = go.GetComponent<WeaponGameInput>(); input.enabled = false; input.ShowHUD = false;
            var appearance = go.GetComponent<CharacterAppearance>(); appearance.SetInitialSelection(appearance.Catalog.presets[outfit].Copy());
            var weapon = go.GetComponent<GameWeaponController>();
            weapon.StartingWeapon = Mathf.Max(0, Array.FindIndex(weapon.Catalog.weapons, w => w.id == "hka"));
            weapon.AimPlaneNormal = -review.View.transform.forward;
            weapon.Combatant.MaximumHealth = 150; weapon.Combatant.MaximumHeadArmor = 25; weapon.Combatant.MaximumTorsoArmor = 45;
            weapon.Combatant.StableId = 200 + parent.childCount; weapon.RandomSeed = 917 + parent.childCount * 101;
            var adapter = go.AddComponent<CharacterAiAdapter>(); adapter.Faction = 1; adapter.BindExistingCharacter();
            var brain = go.AddComponent<AiBrain>(); brain.ActorSource = adapter;
            var route = Child(routes, name + " route");
            brain.PatrolPoints = points.Select((p, i) => { var node = Child(route, "Point " + i); node.position = p; return node; }).ToArray();
            foreach (var component in go.GetComponents<Component>()) if (component) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            return brain;
        }
        static void Bake(Transform root, CharacterMotor motor)
        {
            var surface = Child(root, "Navigation").gameObject.AddComponent<NavMeshSurface>(); surface.agentTypeID = 0;
            var capsule = motor.GetComponent<CharacterController>();
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = capsule.radius + .05f; settings.agentHeight = motor.StandingHeight;
            settings.agentClimb = capsule.stepOffset; settings.agentSlope = capsule.slopeLimit;
            settings.overrideVoxelSize = true; settings.voxelSize = .075f;
            var sources = new List<NavMeshBuildSource>();
            var markup = Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None)
                .Select(w => new NavMeshBuildMarkup { root = w.transform, ignoreFromBuild = true }).ToList();
            var bounds = new Bounds(new Vector3(0, 0, 0), new Vector3(75, 12, 63));
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markup, sources);
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (!data) throw new InvalidOperationException("Park navigation build failed.");
            data.name = "ParkAI_Navigation";
            string path = Output + "/ParkAI_Navigation.asset";
            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (existing) { EditorUtility.CopySerialized(data, existing); Object.DestroyImmediate(data); data = existing; EditorUtility.SetDirty(data); }
            else AssetDatabase.CreateAsset(data, path);
            surface.navMeshData = data; surface.AddData();
            Debug.Log("Park AI: baked " + sources.Count + " collision sources; radius=" + settings.agentRadius + ", climb=" + settings.agentClimb);
        }
    }
}
