using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.PixelMaterials.Editor;
using Kocp.SceneReview.Editor;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Editor
{
    /// <summary>Updates surfaces and baked appearances without rebuilding gameplay prefabs.</summary>
    public static class ClothingMaterialBuilder
    {
        [Serializable] sealed class Report
        {
            public string status = "PASS";
            public int prefabs, sceneCharacters;
            public string[] publishPaths;
        }
        static readonly HashSet<string> Published = new HashSet<string>(StringComparer.Ordinal);
        public static void BuildBatch()
        {
            try { Build(); Debug.Log("CLOTHING_MATERIALS_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void RefreshParkBatch()
        {
            try
            {
                foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { ParkPrototype03Builder.Output + "/Characters" }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    var actor = PrefabUtility.LoadPrefabContents(path);
                    try { Refresh(actor.GetComponent<CharacterAppearance>(), true); PrefabUtility.SaveAsPrefabAsset(actor, path); }
                    finally { PrefabUtility.UnloadPrefabContents(actor); }
                }
                var scene = EditorSceneManager.OpenScene(ParkPrototype03Builder.ScenePath);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var appearance in root.GetComponentsInChildren<CharacterAppearance>(true)) Refresh(appearance);
                ParkPrototype03Builder.RefreshAppearancePreviews();
                AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
                Debug.Log("CLOTHING_PARK_REFRESH_OK"); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void Build()
        {
            Published.Clear();
            var report = new Report();
            var catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(Prototype03AppearanceBuilder.CatalogPath);
            // Capture identical lighting/poses before changing either textures or mesh slots.
            Prototype03AppearanceBuilder.Capture(catalog);
            File.Copy(Prototype03AppearanceBuilder.Game + "/Preview/Appearance03_Review.png",
                Prototype03AppearanceBuilder.Game + "/Preview/Clothing_Before.png", true);
            PixelMaterialLibraryBuilder.BuildClothing();
            Prototype03AppearanceBuilder.BuildAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab.GetComponentsInChildren<CharacterAppearance>(true).Any(a => a.Catalog == catalog)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var appearance in root.GetComponentsInChildren<CharacterAppearance>(true))
                        if (appearance.Catalog == catalog) Refresh(appearance, true);
                    PrefabUtility.SaveAsPrefabAsset(root, path); Published.Add(path); report.prefabs++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (string path in new[] { Prototype03AppearanceBuilder.ScenePath, CharacterDemoBuilder.ScenePath, ParkPrototype03Builder.ScenePath })
            {
                var scene = EditorSceneManager.OpenScene(path);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var appearance in root.GetComponentsInChildren<CharacterAppearance>(true))
                        if (appearance.Catalog == catalog) { Refresh(appearance); report.sceneCharacters++; }
                if (path == ParkPrototype03Builder.ScenePath) ParkPrototype03Builder.RefreshAppearancePreviews();
                EditorSceneManager.SaveScene(scene); Published.Add(path);
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            foreach (string folder in new[] { Prototype03AppearanceBuilder.Art, Prototype03AppearanceBuilder.Game, ParkPrototype03Builder.Output + "/Meshes" })
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) Published.Add(file.Replace('\\', '/'));
            var surfaces = JsonUtility.FromJson<PixelMaterialLibraryBuilder.BuildReport>(File.ReadAllText(PixelMaterialLibraryBuilder.Output + "/ClothingReport.json"));
            foreach (string id in surfaces.materialIds)
            {
                string path = PixelMaterialLibraryBuilder.Output + "/Materials/Character/M_" + id + ".mat";
                Published.Add(path);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                Published.Add(AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap")));
                Published.Add(AssetDatabase.GetAssetPath(material.GetTexture("_BumpMap")));
            }
            Published.Add(PixelMaterialLibraryBuilder.Output + "/ClothingReport.json");
            foreach (string path in Published.ToArray()) if (File.Exists(path + ".meta")) Published.Add(path + ".meta");
            report.publishPaths = Published.OrderBy(p => p, StringComparer.Ordinal).ToArray();
            File.WriteAllText("Library/ClothingPublish.json", JsonUtility.ToJson(report, true));
        }
        static void Refresh(CharacterAppearance appearance, bool prefab = false)
        {
            var target = appearance.Target;
            string path = AssetDatabase.GetAssetPath(target.sharedMesh);
            if (!path.StartsWith(Prototype03AppearanceBuilder.Art + "/Meshes/", StringComparison.Ordinal))
                throw new InvalidOperationException("Expected an existing derived outfit mesh: " + path);
            string name = Path.GetFileNameWithoutExtension(path);
            appearance.Apply(appearance.Selection);
            var mesh = Object.Instantiate(target.sharedMesh); mesh.name = name; mesh.hideFlags = HideFlags.None;
            var materials = target.sharedMaterials; appearance.Restore();
            target.sharedMesh = Prototype03AppearanceBuilder.Save(mesh); target.sharedMaterials = materials; target.localBounds = appearance.Catalog.bounds;
            if (prefab)
                foreach (Transform child in appearance.transform)
                    if (child.name == "Editor Preview 03")
                    {
                        foreach (var renderer in child.GetComponentsInChildren<MeshRenderer>(true))
                            if (renderer.name == "Dressed body") renderer.sharedMaterials = materials;
                        child.gameObject.SetActive(false);
                    }
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
