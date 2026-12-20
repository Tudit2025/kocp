using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Msfr;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.MapPaths.Editor
{
    public static class PathWallAssets
    {
        public const string Root = "Assets/Art/MapPaths";
        public const string ScenePath = "Assets/Scenes/MapPathWalls.unity";
        public const string SamplePath = Root + "/Examples/path_walls.msfr1";
        public static Vector3[] DemoPoints => new[] { new Vector3(0, 0, 0), new Vector3(5, 0, 0), new Vector3(5, 0, 4), new Vector3(9, 0, 6) };

        static void Ensure(string path) { Directory.CreateDirectory(path); AssetDatabase.Refresh(); }
        public static void BuildLibrary()
        {
            Ensure(Root + "/Profiles"); Ensure(Root + "/Prefabs"); Ensure(Root + "/Meshes"); Ensure(Root + "/Examples"); Ensure("Assets/Scenes");
            foreach (PathWallCorner corner in Enum.GetValues(typeof(PathWallCorner)))
            {
                string path = Root + "/Profiles/" + corner + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(path);
                if (!profile)
                {
                    profile = ScriptableObject.CreateInstance<PathWallProfile>(); profile.corner = corner;
                    AssetDatabase.CreateAsset(profile, path);
                }
                profile.bodyMaterial = Shared("Masonry_RedBrick"); profile.trimMaterial = Shared("Concrete_Light");
                EditorUtility.SetDirty(profile);
                if (!profile.bodyMaterial || !profile.trimMaterial) throw new InvalidOperationException("Missing shared wall materials.");
                var root = new GameObject("P_Wall_" + corner);
                try
                {
                    var source = root.AddComponent<PathWallAuthoring>(); source.profile = profile; source.points = DemoPoints;
                    Bake(source, Root + "/Meshes/" + corner + ".asset");
                    PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/P_Wall_" + corner + ".prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
            BuildPivotJoint();
            WriteExample();
            BakeMsfr(SamplePath, Root + "/Examples/PathWalls_MSFR.prefab");
            AssetDatabase.SaveAssets();
        }
        static Material Shared(string id)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/MapSurfaces/Materials/M_" + id + ".mat");
            if (!material) throw new InvalidOperationException("Build the shared MapSurfaces material first: " + id);
            return material;
        }
        static void BuildPivotJoint()
        {
            var root = new GameObject("JointSource");
            try
            {
                var source = root.AddComponent<PathWallAuthoring>();
                source.profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(Root + "/Profiles/PivotPier.asset");
                source.points = new[] { new Vector3(-3, 0, 0), Vector3.zero, new Vector3(0, 0, 3) };
                Bake(source, Root + "/Meshes/PivotJoint.asset");
                var joint = root.transform.Find("Generated/PivotAxis_1").gameObject;
                joint.name = "P_Wall_PivotJoint";
                PrefabUtility.SaveAsPrefabAsset(joint, Root + "/Prefabs/P_Wall_PivotJoint.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }
        public static void Bake(PathWallAuthoring source, string meshPath)
        {
            using (var result = PathWallGeometry.Build(source.points, source.closed, source.profile, source.heightOverride, source.horizontalScale))
            {
                if (result.reducedRadii > 0) Debug.LogWarning(source.name + ": reduced " + result.reducedRadii + " corner radii to fit adjacent spans.", source);
                Ensure(Path.GetDirectoryName(meshPath));
                var existing = AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().ToDictionary(m => m.name);
                bool hasFile = File.Exists(meshPath);
                var generated = new GameObject("Generated");
                generated.transform.SetParent(source.transform, false);
                try
                {
                    foreach (var part in result.parts)
                    {
                        Mesh stored;
                        if (existing.TryGetValue(part.name, out stored)) { EditorUtility.CopySerialized(part.mesh, stored); EditorUtility.SetDirty(stored); }
                        else
                        {
                            stored = Object.Instantiate(part.mesh); stored.name = part.name;
                            if (!hasFile) { AssetDatabase.CreateAsset(stored, meshPath); hasFile = true; }
                            else AssetDatabase.AddObjectToAsset(stored, meshPath);
                        }
                        var child = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer)); child.transform.SetParent(generated.transform, false);
                        child.GetComponent<MeshFilter>().sharedMesh = stored;
                        child.GetComponent<MeshRenderer>().sharedMaterial = part.trim ? source.profile.trimMaterial : source.profile.bodyMaterial;
                        // Body, coping and shaft supply collision; decorative collars do not.
                        if (!part.trim || part.name.StartsWith("Coping", StringComparison.Ordinal) || part.name.EndsWith("_Shaft", StringComparison.Ordinal)) child.AddComponent<MeshCollider>().sharedMesh = stored;
                        child.isStatic = true;
                    }
                    for (int i = 0; i < source.points.Length; i++)
                    {
                        if (!result.pivots.Contains(source.points[i])) continue;
                        var pivot = new GameObject("PivotAxis_" + i); pivot.transform.SetParent(generated.transform, false); pivot.transform.localPosition = source.points[i];
                        foreach (Transform part in generated.transform.Cast<Transform>().ToArray())
                            if (part.name.StartsWith("Pivot_" + i + "_", StringComparison.Ordinal)) part.SetParent(pivot.transform, true);
                        foreach (int direction in new[] { -1, 1 })
                        {
                            int neighbor = (i + direction + source.points.Length) % source.points.Length;
                            Vector3 axis = (source.points[neighbor] - source.points[i]).normalized;
                            var socket = new GameObject(direction < 0 ? "IncomingSocket" : "OutgoingSocket"); socket.transform.SetParent(pivot.transform, false);
                            socket.transform.localPosition = axis * source.profile.pierRadius * source.horizontalScale;
                            socket.transform.localRotation = Quaternion.FromToRotation(Vector3.right, axis);
                        }
                    }
                    // Only swap the hierarchy after geometry creation succeeds.
                    foreach (Transform child in source.transform.Cast<Transform>().ToArray())
                        if (child != generated.transform && child.name == "Generated") Object.DestroyImmediate(child.gameObject);
                    AssetDatabase.SaveAssets();
                }
                catch { Object.DestroyImmediate(generated); throw; }
            }
        }

        static void WriteExample()
        {
            var db = new XElement("mdb", new XAttribute("id", "kocp_path_walls"));
            foreach (PathWallCorner corner in Enum.GetValues(typeof(PathWallCorner)))
            {
                string id = corner == PathWallCorner.PivotPier ? "kocp_path_wall_pivot" : "kocp_path_wall_rounded";
                var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(Root + "/Profiles/" + corner + ".asset");
                db.Add(new XElement("asset", new XAttribute("id", id), new XAttribute("kind", "polyline"),
                    new XElement("preview", new XAttribute("shape", "wall"), new XAttribute("width", profile.width), new XAttribute("height", profile.height), new XAttribute("fill", "#ad7055")),
                    new XElement("unity", new XAttribute("mode", "marker"), new XAttribute("collider", "none")),
                    new XElement("meta", new XElement("p", new XAttribute("k", "kocp.pathProfile"), new XAttribute("v", AssetDatabase.GetAssetPath(profile))))));
            }
            File.WriteAllText(Root + "/Examples/path_walls.mdb", db.ToString());
            var map = new XElement("msfr", new XAttribute("id", "path_walls"), new XAttribute("width", 40), new XAttribute("height", 30), new XAttribute("scale", 1), new XAttribute("db", "path_walls.mdb"),
                new XElement("polyline", new XAttribute("id", "pivot"), new XAttribute("type", "kocp_path_wall_pivot"), new XAttribute("points", "2,2 7,2 7,6 11,8")),
                new XElement("polyline", new XAttribute("id", "rounded"), new XAttribute("type", "kocp_path_wall_rounded"), new XAttribute("points", "16,2 21,2 21,6 25,8")));
            File.WriteAllText(SamplePath, map.ToString()); AssetDatabase.Refresh();
        }

        [MenuItem("Tools/KOCP/Map Paths/Bake Selected MSFR Path Map")]
        public static void BakeSelectedMsfr()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!path.EndsWith(".msfr1", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Select a path-only .msfr1 file in the Project window.");
            string output = EditorUtility.SaveFilePanelInProject("Bake path map", Path.GetFileNameWithoutExtension(path), "prefab", "Save the generated path map prefab");
            if (!string.IsNullOrEmpty(output)) BakeMsfr(path, output);
        }
        public static void BakeMsfr(string path, string output)
        {
            var probe = Document.ReadMap(File.ReadAllText(path), new System.Collections.Generic.Dictionary<string, Msfr.Asset>());
            string db = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), probe.database));
            var map = Document.ReadMap(File.ReadAllText(path), Document.ReadDatabase(File.ReadAllText(db)));
            if (map.terrain != null || map.elements.Any(e => e.kind != "polyline" || !e.asset.meta.ContainsKey("kocp.pathProfile")))
                throw new InvalidOperationException("This baker handles dedicated path maps only; keep the ordinary MSFR importer for other map elements.");
            var root = new GameObject(map.id);
            try
            {
                foreach (var e in map.elements)
                {
                    var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(e.asset.meta["kocp.pathProfile"]);
                    if (!profile || Mathf.Abs(profile.width - e.asset.lineWidth) > .0001f) throw new InvalidOperationException(e.id + ": missing profile or mismatched MDB width.");
                    var child = new GameObject(e.id); child.transform.SetParent(root.transform, false);
                    var authoring = child.AddComponent<PathWallAuthoring>(); authoring.profile = profile; authoring.closed = e.closed;
                    authoring.points = e.points.Select(p => map.Position(p.x, p.y, e.z)).ToArray(); authoring.heightOverride = e.height; authoring.horizontalScale = map.scale;
                    var identity = child.AddComponent<MsfrInstance>(); identity.elementId = e.id; identity.assetId = e.type; identity.kind = e.kind; identity.tags = e.tags;
                    identity.boundaryA = authoring.points;
                    try { Bake(authoring, Path.ChangeExtension(output, null) + "_Meshes/" + e.id + ".asset"); }
                    catch (Exception ex) { throw new InvalidOperationException("MSFR path " + e.id + ": " + ex.Message, ex); }
                }
                PrefabUtility.SaveAsPrefabAsset(root, output);
            }
            finally { Object.DestroyImmediate(root); }
        }

        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            for (int i = 0; i < 2; i++)
            {
                string name = i == 0 ? "PivotPier" : "Rounded";
                var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/P_Wall_" + name + ".prefab"));
                root.transform.position = new Vector3(i * 13, 0, 0);
                // Closed loops are baked separately, so their courtyard can be checked physically.
                var loop = new GameObject(name + "_Closed"); var source = loop.AddComponent<PathWallAuthoring>(); source.profile = root.GetComponent<PathWallAuthoring>().profile;
                source.closed = true; source.points = new[] { Vector3.zero, new Vector3(6, 0, 0), new Vector3(6, 0, 5), new Vector3(0, 0, 5) };
                Bake(source, Root + "/Meshes/" + name + "_Closed.asset"); loop.transform.position = new Vector3(i * 13, 0, 10);
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Gallery floor"; floor.transform.position = new Vector3(11, -.13f, 7); floor.transform.localScale = new Vector3(30, .2f, 22); floor.GetComponent<Renderer>().sharedMaterial = Shared("Concrete_Light");
            var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.4f; light.shadows = LightShadows.Soft; light.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.52f, .57f, .64f);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>(); camera.tag = "MainCamera";
            camera.transform.position = new Vector3(26, 25, -24); camera.transform.LookAt(new Vector3(11, 0, 7)); camera.orthographic = true; camera.orthographicSize = 17;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.17f, .20f, .24f); camera.farClipPlane = 150;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        public static void Capture()
        {
            if (Application.isBatchMode)
            {
                // Disposable review pipeline. It is never copied to the production project.
                if (!Path.GetFullPath(".").Replace('\\', '/').EndsWith("/Temp/MapPathsValidation", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Batch captures require the isolated MapPathsValidation project.");
                Ensure("Assets/MapPathsReviewPipeline");
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/MapPathsReviewPipeline/Renderer.asset");
                if (!renderer) { renderer = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(renderer, "Assets/MapPathsReviewPipeline/Renderer.asset"); }
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/MapPathsReviewPipeline/Pipeline.asset");
                if (!pipeline) { pipeline = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(pipeline, "Assets/MapPathsReviewPipeline/Pipeline.asset"); }
                pipeline.shadowDistance = 80; pipeline.msaaSampleCount = 4;
                GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
                PlayerSettings.colorSpace = ColorSpace.Linear; AssetDatabase.SaveAssets();
            }
            EditorSceneManager.OpenScene(ScenePath);
            var camera = Camera.main;
            Directory.CreateDirectory("output/MapPathsReview");
            Render(camera, "output/MapPathsReview/Overview.png");
            camera.transform.position = new Vector3(14, 25, 2); camera.transform.rotation = Quaternion.Euler(75, 0, 0); camera.orthographicSize = 16;
            Render(camera, "output/MapPathsReview/Gameplay.png");
            for (int i = 0; i < 2; i++)
            {
                Vector3 target = new Vector3(5 + 13 * i, 1, 1);
                camera.transform.position = target + new Vector3(4, 4, -6); camera.transform.LookAt(target); camera.orthographicSize = 3;
                Render(camera, "output/MapPathsReview/" + (i == 0 ? "Pivot" : "Rounded") + ".png");
            }
        }
        static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(1280, 900, 24); var image = new Texture2D(1280, 900, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            bool async = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false; camera.aspect = 1280f / 900;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 1280, 900), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                var pixels = image.GetPixels32(); int pink = pixels.Count(p => p.r > 220 && p.b > 220 && p.g < 40);
                if (pink > pixels.Length / 100) throw new InvalidOperationException("Capture contains error-shader pixels: " + path);
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; ShaderUtil.allowAsyncCompilation = async; Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target); }
        }
    }
    [CustomEditor(typeof(PathWallAuthoring))]
    public sealed class PathWallAuthoringEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (GUILayout.Button("Bake Wall Meshes"))
            {
                var source = (PathWallAuthoring)target;
                string path = EditorUtility.SaveFilePanelInProject("Save wall mesh asset", source.name, "asset", "Choose a unique mesh asset for this path");
                if (path.Length > 0) { PathWallAssets.Bake(source, path); EditorUtility.SetDirty(source); EditorSceneManager.MarkSceneDirty(source.gameObject.scene); }
            }
        }
        void OnSceneGUI()
        {
            var source = (PathWallAuthoring)target;
            if (source.points == null) return;
            for (int i = 0; i < source.points.Length; i++)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 world = Handles.PositionHandle(source.transform.TransformPoint(source.points[i]), source.transform.rotation);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(source, "Move wall path vertex"); Vector3 local = source.transform.InverseTransformPoint(world); local.y = source.points[0].y; source.points[i] = local; EditorUtility.SetDirty(source);
                }
            }
        }
    }
}
