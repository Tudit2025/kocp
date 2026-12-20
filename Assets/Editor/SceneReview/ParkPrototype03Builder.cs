using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Kocp.AI;
using Kocp.AI.ParkDemo;
using Kocp.Appearance;
using Kocp.Combat;
using Kocp.PlayerControl;
using Kocp.ProceduralAnimation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static class ParkPrototype03Builder
    {
        public const string ScenePath = "Assets/Scenes/ParkPrototype03.unity";
        public const string Output = "Assets/Game/ParkPrototype03";
        
        const string CatalogPath = "Assets/Game/Appearance03/AppearanceCatalog03.asset";
        [Serializable] sealed class Report
        {
            public string scene = ScenePath, bodyId = "Prototype03", status = "PASS";
            public int players = 1, guards = 3, bones = 22, maximumOutfitTriangles, grassTufts;
            public bool sourceAssetsUnchanged;
            public string[] characterPrefabs;
        }
        [MenuItem("Tools/KOCP/Play Prototype03 Park")]
        public static void Play()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath); EditorApplication.isPlaying = true;
        }
        [MenuItem("Tools/KOCP/Scene Review/Build Prototype03 Park")]
        public static void BuildMenu()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }
        public static void BuildBatch()
        {
            try { Build(); Debug.Log("PARK_PROTOTYPE03_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void Build()
        {
            var protectedPaths = new[] {
                "Assets/Game/Appearance03", "Assets/Art/Characters/Prototype03", "Assets/Art/PixelMaterials/Materials" };
            string before = Hash(protectedPaths);
            foreach (string folder in new[] { Output, Output + "/Characters", Output + "/Meshes", Output + "/Preview" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            if (!File.Exists(ScenePath)) { ParkReferenceSceneBuilder.Build(); ParkAiSceneBuilder.Apply(); }
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            if (!review || !review.ScenePlayer || !encounter || encounter.Guards.Length != 3) throw new InvalidOperationException("The playable park with three guards is required.");
            if (review.PlayerPreview) Object.DestroyImmediate(review.PlayerPreview.gameObject);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name.StartsWith("04 Dressed characters", StringComparison.Ordinal))
                    foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                        if (!child.GetComponent<WeaponGameInput>()) Object.DestroyImmediate(child.gameObject);
            var catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(CatalogPath); catalog.Validate();
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Prototype03/Prototype03.prefab");
            var actors = new[] { review.ScenePlayer.gameObject }.Concat(encounter.Guards.Select(g => g.gameObject)).ToArray();
            var names = new[] { "Alpha03_Player", "Bravo03_Patrol", "Charlie03_Patrol", "Delta03_Patrol" };
            var paths = new string[actors.Length];
            var report = new Report { grassTufts = review.GrassField.TuftCount };
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                var selection = catalog.MigrateSelection(i == 0 ? review.PlayerOutfit : actor.GetComponent<CharacterAppearance>().Selection);
                // Distinct clothing makes the four examples readable while retaining stable item IDs.
                if (i == 3) { selection.upper.id = "upper_short"; selection.upper.color = 2; selection.head.id = "head_none"; selection.head.color = 0; }
                if (PrefabUtility.IsPartOfPrefabInstance(actor)) PrefabUtility.UnpackPrefabInstance(actor, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Migrate(actor, template, catalog, selection, names[i]);
                paths[i] = Output + "/Characters/" + names[i] + ".prefab";
                SaveCharacter(actor, paths[i]);
                report.maximumOutfitTriangles = Math.Max(report.maximumOutfitTriangles, actor.GetComponent<CharacterAppearance>().Target.sharedMesh.triangles.Length / 3);
            }
            review.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            review.PlayerOutfit = actors[0].GetComponent<CharacterAppearance>().Selection;
            var demo = review.GetComponent<ParkPrototype03Demo>();
            if (demo) { foreach (var preview in demo.EditorPreviews) if (preview) Object.DestroyImmediate(preview); }
            if (!demo) demo = review.gameObject.AddComponent<ParkPrototype03Demo>(); demo.Review = review; demo.Encounter = encounter;
            encounter.ShowStatus = false;
            demo.EditorPreviews = new GameObject[actors.Length];
            for (int i = 0; i < actors.Length; i++)
            {
                demo.EditorPreviews[i] = Preview(actors[i], paths[i], names[i], i == 2 ? .65f : .12f);
                var skin = actors[i].GetComponent<CharacterAppearance>().Target; skin.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
            }
            review.PlayerPreview = demo.EditorPreviews[0].transform;
            review.SetView(0); EditorUtility.SetDirty(review);
            ParkWorldMapBuilder.ConfigureCurrentScene();
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene, ScenePath);
            report.characterPrefabs = paths; report.sourceAssetsUnchanged = before == Hash(protectedPaths);
            if (!report.sourceAssetsUnchanged) throw new InvalidOperationException("A source park, body, outfit or material asset changed.");
            File.WriteAllText(Output + "/BuildReport.json", JsonUtility.ToJson(report, true) + "\n"); AssetDatabase.Refresh();
        }

        // Refresh only authored appearance previews; preserve gameplay and scene settings.
        public static void RefreshAppearancePreviews(bool refreshWeaponPose = false)
        {
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            var demo = review.GetComponent<ParkPrototype03Demo>();
            var actors = new[] { review.ScenePlayer.gameObject }.Concat(encounter.Guards.Select(g => g.gameObject)).ToArray();
            string[] names = { "Alpha03_Player", "Bravo03_Patrol", "Charlie03_Patrol", "Delta03_Patrol" };
            for (int i = 0; i < actors.Length; i++)
            {
                // Keep existing preview object IDs and weapon geometry. Only replace the dressed surface.
                var fresh = Preview(actors[i], Output + "/Characters/" + names[i] + ".prefab", names[i], i == 2 ? .65f : .12f);
                try
                {
                    var target = demo.EditorPreviews[i].transform.Find("Dressed body");
                    var source = fresh.transform.Find("Dressed body");
                    if (!target || !source) throw new InvalidOperationException("Park dressed body preview is missing.");
                    target.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                    target.GetComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
                    EditorUtility.SetDirty(target.GetComponent<MeshRenderer>());
                    if (refreshWeaponPose)
                    {
                        // Keep scene object IDs while updating the cached weapon to the newly baked arms.
                        var remaining = demo.EditorPreviews[i].GetComponentsInChildren<MeshFilter>(true)
                            .Where(f => f.transform.parent == demo.EditorPreviews[i].transform && f.name != "Dressed body").ToList();
                        foreach (var part in fresh.GetComponentsInChildren<MeshFilter>())
                        {
                            if (part.name == "Dressed body") continue;
                            var match = remaining.Find(f => f.sharedMesh == part.sharedMesh && f.name == part.name);
                            if (!match) throw new InvalidOperationException("Cached park weapon preview does not match: " + part.name);
                            remaining.Remove(match);
                            match.transform.SetLocalPositionAndRotation(part.transform.localPosition, part.transform.localRotation);
                            match.transform.localScale = part.transform.localScale;
                            EditorUtility.SetDirty(match.transform);
                        }
                    }
                    foreach (Transform child in demo.EditorPreviews[i].transform)
                        if (child != target && child.name == "Dressed body") child.gameObject.SetActive(false);
                }
                finally { Object.DestroyImmediate(fresh); }
            }
        }

        static void Migrate(GameObject actor, GameObject source, AppearanceCatalog catalog, AppearanceSelection selection, string name)
        {
            actor.name = name;
            Kocp.Appearance.Editor.CurrentCharacterBody.Apply(actor, selection);
            actor.GetComponent<CharacterAppearance>().Target.enabled = true;
        }

        static void SaveCharacter(GameObject actor, string path)
        {
            foreach (Transform child in actor.transform)
                if (child.name == "Editor Preview 03") child.gameObject.SetActive(false);
            var external = new List<(Component component, string property, Object value)>();
            foreach (var component in actor.GetComponentsInChildren<Component>(true))
            {
                if (!component || component is Transform) continue;
                var serialized = new SerializedObject(component); var iterator = serialized.GetIterator();
                while (iterator.Next(true))
                {
                    if (iterator.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var value = iterator.objectReferenceValue;
                    if (!value || EditorUtility.IsPersistent(value)) continue;
                    var transform = value is Component c ? c.transform : value is GameObject go ? go.transform : null;
                    if (!transform || transform == actor.transform || transform.IsChildOf(actor.transform)) continue;
                    external.Add((component, iterator.propertyPath, value)); iterator.objectReferenceValue = null;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var position = actor.transform.localPosition; var rotation = actor.transform.localRotation;
            try
            {
                actor.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                PrefabUtility.SaveAsPrefabAssetAndConnect(actor, path, InteractionMode.AutomatedAction);
            }
            finally
            {
                actor.transform.SetLocalPositionAndRotation(position, rotation); PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
                foreach (var item in external)
                {
                    var serialized = new SerializedObject(item.component); serialized.FindProperty(item.property).objectReferenceValue = item.value;
                    serialized.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.RecordPrefabInstancePropertyModifications(item.component);
                }
            }
        }
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, .025f, p.z), Vector3.up); return true; } }
        static GameObject Preview(GameObject actor, string prefabPath, string name, float crouch)
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
            try
            {
                // Historical prefabs can contain an editor preview. Never bake a preview of that preview.
                foreach (Transform child in source.transform)
                    if (child.name == "Editor Preview 03") child.gameObject.SetActive(false);
                var appearance = source.GetComponent<CharacterAppearance>(); appearance.Apply(appearance.Selection);
                var animation = source.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.StateSource = null;
                var weapons = source.GetComponent<WeaponGameInput>().Weapons; weapons.Initialize(); animation.Initialize(new Ground());
                Vector3 aim = new Vector3(0, 1.3f, 12);
                for (int step = 0; step < 90; step++)
                {
                    weapons.SetCommand(false, false, false, aim); weapons.Tick(1f / 60);
                    animation.Evaluate(new AnimationInput { Grounded = true, Weapon = 1, Aim = 1, Crouch = crouch, AimPoint = aim }, 1f / 60);
                }
                var preview = new GameObject("Editor Preview 03"); preview.transform.SetParent(actor.transform, false);
                var baked = new Mesh { name = name + "_Preview" }; appearance.Target.BakeMesh(baked);
                Part(appearance.Target.transform, SaveMesh(baked), appearance.Target.sharedMaterials, "Dressed body");
                foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (renderer.enabled && renderer.gameObject.activeInHierarchy && filter && filter.sharedMesh)
                        Part(renderer.transform, filter.sharedMesh, renderer.sharedMaterials, renderer.name);
                }
                return preview;
                void Part(Transform from, Mesh mesh, Material[] materials, string partName)
                {
                    var part = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer)); part.transform.SetParent(preview.transform, false);
                    part.transform.localPosition = source.transform.InverseTransformPoint(from.position);
                    part.transform.localRotation = Quaternion.Inverse(source.transform.rotation) * from.rotation; part.transform.localScale = from.lossyScale;
                    part.GetComponent<MeshFilter>().sharedMesh = mesh; part.GetComponent<MeshRenderer>().sharedMaterials = materials;
                }
            }
            finally { Object.DestroyImmediate(source); }
        }
        static Mesh SaveMesh(Mesh mesh)
        {
            string path = Output + "/Meshes/" + mesh.name + ".asset"; var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            existing.Clear(false); existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices; existing.normals = mesh.normals; existing.uv = mesh.uv; existing.tangents = mesh.tangents;
            for(int ch=1;ch<=3;ch++){var values=new System.Collections.Generic.List<Vector3>();mesh.GetUVs(ch,values);if(values.Count>0)existing.SetUVs(ch,values);}
            existing.boneWeights = mesh.boneWeights; existing.bindposes = mesh.bindposes; existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i, false);
            AppearanceBlendShapes.Copy(mesh, existing); existing.bounds = mesh.bounds;
            Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }
        static string Hash(string[] paths)
        {
            using (var sha = SHA256.Create()) using (var stream = new MemoryStream())
            {
                foreach (string path in paths.SelectMany(p => Directory.Exists(p) ? Directory.GetFiles(p, "*", SearchOption.AllDirectories) : new[] { p }).OrderBy(p => p, StringComparer.Ordinal))
                { var bytes = File.ReadAllBytes(path); stream.Write(bytes, 0, bytes.Length); }
                return Convert.ToBase64String(sha.ComputeHash(stream.ToArray()));
            }
        }
    }
}
