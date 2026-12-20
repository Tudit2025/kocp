using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Kocp.WorldMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static class ParkBoundaryBuilder
    {
        public const string MaterialPath = "Assets/Art/VisualThemes/Materials/M_FracturedBoundary.mat";
        [MenuItem("Tools/KOCP/World Map/Apply Fractured Boundary to Park")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Apply();
        }
        public static void Apply()
        {
            string original = File.ReadAllText(ParkWorldMapBuilder.ScenePath);
            var scene = EditorSceneManager.OpenScene(ParkWorldMapBuilder.ScenePath);
            var setup = Object.FindFirstObjectByType<MapScene>();
            if (!setup || !setup.World) throw new InvalidOperationException("Park map setup is missing.");
            Configure(setup.World, setup.View);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            PreserveUnrelatedObjects(original, setup);
        }
        static void PreserveUnrelatedObjects(string original, MapScene setup)
        {
            // A narrow visual update must not rewrite unrelated prefab overrides or
            // discard fields from other modules when Unity reserializes the scene.
            var boundary = setup.World.transform.Find("Fractured loop boundary");
            var owned = new HashSet<string>();
            foreach (var value in new Object[] { boundary.gameObject, boundary,
                boundary.GetComponent<MapBoundaryVisual>(), setup.World.transform,
                setup.View ? setup.View.GetUniversalAdditionalCameraData() : null })
                if (value) owned.Add(GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId.ToString());
            const string pattern = @"(?m)^--- !u!\d+ &(\d+)[^\n]*\n[\s\S]*?(?=^--- !u!|\z)";
            var before = Regex.Matches(original, pattern).Cast<Match>().ToArray();
            var after = Regex.Matches(File.ReadAllText(ParkWorldMapBuilder.ScenePath), pattern)
                .Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Value);
            var previousIds = new HashSet<string>(before.Select(m => m.Groups[1].Value));
            var added = after.Where(pair => !previousIds.Contains(pair.Key)).ToArray();
            if (before.Length == 0 || added.Any(pair => !owned.Contains(pair.Key)) || previousIds.Any(id => !after.ContainsKey(id)))
                throw new InvalidOperationException("Unexpected scene structure change during boundary authoring.");
            var result = new StringBuilder(original.Substring(0, before[0].Index));
            bool appended = false;
            foreach (var block in before)
            {
                if (block.Value.StartsWith("--- !u!1660057539 "))
                {
                    foreach (var pair in added) result.Append(pair.Value);
                    appended = true;
                }
                string id = block.Groups[1].Value;
                result.Append(owned.Contains(id) ? after[id] : block.Value);
            }
            if (!appended) foreach (var pair in added) result.Append(pair.Value);
            File.WriteAllText(ParkWorldMapBuilder.ScenePath, result.ToString(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ParkWorldMapBuilder.ScenePath, ImportAssetOptions.ForceSynchronousImport);
        }
        public static void Configure(MapWorld world, Camera view)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!material)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/VisualThemes/Materials/M_FracturedGlass.mat");
                if (!source) throw new InvalidOperationException("Fractured glass material is missing.");
                material = new Material(source) { name = "M_FracturedBoundary" };
                material.SetFloat("_Cull", 0);
                material.SetFloat("_ShardSize", .38f);
                material.SetFloat("_Motion", .8f); material.SetFloat("_Speed", .85f);
                material.SetFloat("_Refraction", .09f); material.SetFloat("_MirrorFraction", .16f);
                material.SetFloat("_TintStrength", .3f); material.SetFloat("_BoundaryStrength", .6f);
                material.SetFloat("_WorldCrackWidth", .007f); material.SetFloat("_WorldBoundaryWidth", .018f);
                material.SetFloat("_WorldBevelWidth", .012f);
                material.SetVector("_PatternFlow", new Vector4(.018f, -.055f, .012f, 0));
                material.SetFloat("_PulseStrength", .32f); material.SetFloat("_PulseSpeed", 1.3f);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            var child = world.transform.Find("Fractured loop boundary");
            if (!child)
            {
                child = new GameObject("Fractured loop boundary").transform;
                child.SetParent(world.transform, false);
            }
            var boundary = child.GetComponent<MapBoundaryVisual>() ?? child.gameObject.AddComponent<MapBoundaryVisual>();
            boundary.World = world; boundary.Material = material; boundary.Rebuild();
            EditorUtility.SetDirty(boundary);
            if (view)
            {
                var data = view.GetUniversalAdditionalCameraData();
                data.requiresColorTexture = true; data.requiresDepthTexture = true;
                EditorUtility.SetDirty(data);
            }
        }
        public static void BuildBatch()
        {
            try
            {
                Apply();
                var boundary = Object.FindFirstObjectByType<MapBoundaryVisual>();
                if (boundary.GetComponentsInChildren<Collider>(true).Length != 0 ||
                    boundary.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                    throw new InvalidOperationException("Boundary must have no physics components.");
                Capture(boundary);
                var shader = boundary.Material.shader;
                if (ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException(string.Join("; ", ShaderUtil.GetShaderMessages(shader).Select(m => m.message)));
                Debug.Log("PARK_BOUNDARY_OK"); EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
        static void Capture(MapBoundaryVisual boundary)
        {
            const string output = "output/WorldMapBoundary";
            Directory.CreateDirectory(output);
            var camera = new GameObject("Boundary review camera", typeof(Camera)).GetComponent<Camera>();
            camera.fieldOfView = 50; camera.nearClipPlane = .05f; camera.farClipPlane = 180;
            camera.GetUniversalAdditionalCameraData().requiresColorTexture = true;
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            var setup = Object.FindFirstObjectByType<MapScene>();
            setup.Initialize();
            setup.Replicas.Observer = camera.transform;
            camera.transform.position = new Vector3(30, 3.4f, -25);
            camera.transform.LookAt(new Vector3(37, .3f, -30));
            setup.Replicas.Refresh();
            Kocp.VisualThemes.Editor.FracturedGlassPreview.Capture(camera, output + "/Corner.png");
            camera.transform.position = new Vector3(33, 1.5f, -9);
            camera.transform.LookAt(new Vector3(38, .32f, -13));
            setup.Replicas.Refresh();
            var original = boundary.Material;
            var preview = new Material(original); boundary.Material = preview;
            try
            {
                Kocp.VisualThemes.Editor.FracturedGlassPreview.Capture(camera, output + "/WaveA.png");
                preview.SetFloat("_PhaseOffset", 4);
                Kocp.VisualThemes.Editor.FracturedGlassPreview.Capture(camera, output + "/WaveB.png");
            }
            finally { boundary.Material = original; Object.DestroyImmediate(preview); Object.DestroyImmediate(camera.gameObject); }
        }
    }
}
