using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.MapPaths.Editor
{
    public static class PathWallBatch
    {
        public const string Root = PathWallAssets.Root + "/Batch";
        public const string ScenePath = "Assets/Scenes/MapPathWallCatalog.unity";
        public const string Review = "output/MapPathWallCatalog";
        [Serializable] public sealed class Catalog { public int version; public Family[] families; }
        [Serializable] public sealed class Family
        {
            public string id, name, reference, body, trim;
            public float width, height, copingHeight, copingOverhang, plinthHeight, plinthOverhang, beltHeight, beltElevation, beltOverhang, pierRadius, bendRadius, edgeBevel;
            public int minTriangles, maxTriangles;
        }
        [Serializable] public sealed class Entry { public string id, family, corner, profile, prefab; public int triangles, renderers, colliders; public Vector3 bounds; }
        [Serializable] public sealed class Report { public Entry[] entries; }
        public static Vector3[] Points => new[] { Vector3.zero, new Vector3(4,0,0), new Vector3(4,0,3), new Vector3(7,0,4.5f) };
        public static Catalog ReadCatalog() => JsonUtility.FromJson<Catalog>(File.ReadAllText("Tools/MapPaths/catalog.json"));
        public static string ProfilePath(string id, PathWallCorner corner) => Root + "/Profiles/" + id + "_" + corner + ".asset";
        public static string PrefabPath(string id, PathWallCorner corner) => Root + "/Prefabs/P_" + id + "_" + corner + ".prefab";
        static Material Material(string id)
        {
            var found = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/MapSurfaces/Materials/M_" + id + ".mat");
            if (!found) throw new InvalidOperationException("Missing shared surface: " + id); return found;
        }
        public static void Build()
        {
            foreach (string dir in new[] { "Profiles", "Prefabs", "Meshes", "Examples" }) Directory.CreateDirectory(Root + "/" + dir);
            AssetDatabase.Refresh(); var entries = new List<Entry>();
            var catalog = ReadCatalog(); var db = new XElement("mdb", new XAttribute("id", "kocp_path_wall_catalog"));
            var map = new XElement("msfr", new XAttribute("id", "path_wall_catalog"), new XAttribute("width", 40), new XAttribute("height", 65), new XAttribute("scale", 1), new XAttribute("db", "path_wall_catalog.mdb"));
            for (int index = 0; index < catalog.families.Length; index++)
            foreach (PathWallCorner corner in Enum.GetValues(typeof(PathWallCorner)))
            {
                Family f = catalog.families[index]; string id = f.id + "_" + corner;
                var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(ProfilePath(f.id, corner));
                if (!profile) { profile = ScriptableObject.CreateInstance<PathWallProfile>(); AssetDatabase.CreateAsset(profile, ProfilePath(f.id, corner)); }
                profile.corner = corner; profile.width = f.width; profile.height = f.height; profile.copingHeight = f.copingHeight; profile.copingOverhang = f.copingOverhang;
                profile.plinthHeight = f.plinthHeight; profile.plinthOverhang = f.plinthOverhang; profile.beltHeight = f.beltHeight; profile.beltElevation = f.beltElevation; profile.beltOverhang = f.beltOverhang;
                profile.pierRadius = f.pierRadius; profile.bendRadius = f.bendRadius; profile.edgeBevel = f.edgeBevel; profile.arcStepDegrees = 4;
                profile.bodyMaterial = Material(f.body); profile.trimMaterial = Material(f.trim); EditorUtility.SetDirty(profile);
                var root = new GameObject("P_" + id);
                try
                {
                    var authoring = root.AddComponent<PathWallAuthoring>(); authoring.profile = profile; authoring.points = Points;
                    PathWallAssets.Bake(authoring, Root + "/Meshes/SM_" + id + ".asset");
                    var filters = root.GetComponentsInChildren<MeshFilter>(); int triangles = filters.Sum(m => m.sharedMesh.triangles.Length / 3);
                    if (triangles < f.minTriangles || triangles > f.maxTriangles) throw new InvalidOperationException(id + " exceeds its declared mesh budget: " + triangles);
                    var bounds = filters[0].GetComponent<Renderer>().bounds; foreach (var filter in filters) bounds.Encapsulate(filter.GetComponent<Renderer>().bounds);
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(f.id, corner));
                    entries.Add(new Entry { id = id, family = f.id, corner = corner.ToString(), profile = ProfilePath(f.id, corner), prefab = PrefabPath(f.id, corner), triangles = triangles, renderers = filters.Length, colliders = root.GetComponentsInChildren<Collider>().Length, bounds = bounds.size });
                }
                finally { Object.DestroyImmediate(root); }
                string assetId = "kocp_path_" + id;
                db.Add(new XElement("asset", new XAttribute("id", assetId), new XAttribute("kind", "polyline"), new XAttribute("name", f.name + " / " + corner),
                    new XElement("preview", new XAttribute("shape", "wall"), new XAttribute("width", f.width), new XAttribute("height", f.height), new XAttribute("fill", "#a18d76")),
                    new XElement("unity", new XAttribute("mode", "marker"), new XAttribute("collider", "none")),
                    new XElement("meta", new XElement("p", new XAttribute("k", "kocp.pathProfile"), new XAttribute("v", ProfilePath(f.id, corner))))));
                Vector2 offset = new Vector2(corner == PathWallCorner.PivotPier ? 3 : 18, index * 10 + 3);
                string points = string.Join(" ", Points.Select(p => (p.x + offset.x).ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + (p.z + offset.y).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                map.Add(new XElement("polyline", new XAttribute("id", id), new XAttribute("type", assetId), new XAttribute("points", points)));
            }
            File.WriteAllText(Root + "/AssetCatalog.json", JsonUtility.ToJson(new Report { entries = entries.ToArray() }, true));
            File.WriteAllText(Root + "/Examples/path_wall_catalog.mdb", db.ToString());
            File.WriteAllText(Root + "/Examples/path_wall_catalog.msfr1", map.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets(); BuildScene(catalog);
        }
        public static void BuildScene(Catalog catalog)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            for (int i = 0; i < catalog.families.Length; i++)
            foreach (PathWallCorner corner in Enum.GetValues(typeof(PathWallCorner)))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(catalog.families[i].id, corner)));
                go.transform.position = new Vector3((corner == PathWallCorner.PivotPier ? 0 : 13), 0, i * 9);
            }
            Floor(new Vector3(10, -.12f, 25), new Vector3(29, .2f, 59)); SetupLighting();
            var camera = CameraFor(new Vector3(10, 0, 25), 35); camera.transform.position = new Vector3(10, 56, 9); camera.transform.rotation = Quaternion.Euler(75, 0, 0);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        static void Floor(Vector3 position, Vector3 scale)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Review floor"; floor.transform.position = position; floor.transform.localScale = scale;
            floor.GetComponent<Renderer>().sharedMaterial = Material("Concrete_Light");
        }
        static void SetupLighting()
        {
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.Soft; sun.shadowBias = .02f; sun.shadowNormalBias = .15f; sun.transform.rotation = Quaternion.Euler(55, -30, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .64f);
        }
        static Camera CameraFor(Vector3 center, float size)
        {
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>(); camera.tag = "MainCamera";
            camera.transform.position = center + new Vector3(10, 9, -14); camera.transform.LookAt(center); camera.orthographic = true; camera.orthographicSize = size; camera.farClipPlane = 200;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .15f, .19f); return camera;
        }
        public static void CaptureAll() { PathWallAssets.Capture(); Capture(); }
        public static void Capture()
        {
            Directory.CreateDirectory(Review); var catalog = ReadCatalog();
            foreach (PathWallCorner corner in Enum.GetValues(typeof(PathWallCorner)))
            {
                var sheet = new Texture2D(1920, 960, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                sheet.SetPixels(Enumerable.Repeat(new Color(.10f, .13f, .17f), sheet.width * sheet.height).ToArray());
                try
                {
                    for (int i = 0; i < catalog.families.Length; i++)
                    {
                        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var f = catalog.families[i];
                        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(f.id, corner)));
                        Floor(new Vector3(3.5f, -.12f, 2), new Vector3(13, .2f, 10)); SetupLighting();
                        var camera = CameraFor(new Vector3(3.5f, .9f, 2), 5.1f);
                        using (var capture = new CaptureImage(camera, 1280, 880))
                        {
                            File.WriteAllBytes(Review + "/" + f.id + "_" + corner + ".png", capture.image.EncodeToPNG());
                            int x = (i % 3) * 640, y = (1 - i / 3) * 480;
                            for (int row = 0; row < 440; row++) for (int col = 0; col < 640; col++) sheet.SetPixel(x + col, y + 40 + row, capture.image.GetPixel(col * 2, row * 2));
                            Label(sheet, (i + 1).ToString("00") + " " + f.name.ToUpperInvariant(), x + 16, y + 15);
                        }
                        if (i == 0 || i == catalog.families.Length - 1)
                        {
                            Vector3 target = new Vector3(4, f.height * .5f, .65f);
                            camera.transform.position = target + new Vector3(4, 3.5f, -6); camera.transform.LookAt(target); camera.orthographicSize = 2.5f;
                            using (var detail = new CaptureImage(camera, 1100, 880)) File.WriteAllBytes(Review + "/" + f.id + "_" + corner + "_Detail.png", detail.image.EncodeToPNG());
                        }
                    }
                    sheet.Apply(); File.WriteAllBytes(Review + "/" + corner + "_ContactSheet.png", sheet.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(sheet); }
            }
            EditorSceneManager.OpenScene(ScenePath);
            using (var capture = new CaptureImage(Camera.main, 1100, 1600)) File.WriteAllBytes(Review + "/Layout75.png", capture.image.EncodeToPNG());
            Debug.Log("MAP_PATH_BATCH_PREVIEWS_OK");
        }
        sealed class CaptureImage : IDisposable
        {
            public readonly Texture2D image;
            public CaptureImage(Camera camera, int width, int height)
            {
                image = new Texture2D(width, height, TextureFormat.RGB24, false); var rt = new RenderTexture(width, height, 24);
                var previous = RenderTexture.active; bool async = ShaderUtil.allowAsyncCompilation;
                try
                {
                    ShaderUtil.allowAsyncCompilation = false; camera.aspect = (float)width / height;
                    for (int warmup = 0; warmup < 3; warmup++) RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                    RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                    var pixels = image.GetPixels32(); if (pixels.Count(p => p.r > 220 && p.b > 220 && p.g < 40) > pixels.Length / 100) throw new InvalidOperationException("Error shader in batch preview.");
                }
                catch { Object.DestroyImmediate(image); throw; }
                finally { RenderTexture.active = previous; ShaderUtil.allowAsyncCompilation = async; rt.Release(); Object.DestroyImmediate(rt); }
            }
            public void Dispose() { Object.DestroyImmediate(image); }
        }
        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string> {
            ['A']="01110100011000111111100011000110001", ['B']="11110100011000111110100011000111110", ['C']="01111100001000010000100001000001111", ['D']="11110100011000110001100011000111110", ['E']="11111100001000011110100001000011111", ['F']="11111100001000011110100001000010000", ['G']="01111100001000010111100011000101111", ['H']="10001100011000111111100011000110001", ['I']="11111001000010000100001000010011111", ['J']="00111000100001000010000101001001100", ['K']="10001100101010011000101001001010001", ['L']="10000100001000010000100001000011111", ['M']="10001110111010110101100011000110001", ['N']="10001110011010110011100011000110001", ['O']="01110100011000110001100011000101110", ['P']="11110100011000111110100001000010000", ['Q']="01110100011000110001101011001001101", ['R']="11110100011000111110101001001010001", ['S']="01111100001000001110000010000111110", ['T']="11111001000010000100001000010000100", ['U']="10001100011000110001100011000101110", ['V']="10001100011000110001100010101000100", ['W']="10001100011000110101101011101110001", ['X']="10001100010101000100010101000110001", ['Y']="10001100010101000100001000010000100", ['Z']="11111000010001000100010001000011111", ['0']="01110100011001110101110011000101110", ['1']="00100011000010000100001000010001110", ['2']="01110100010000100010001000100011111", ['3']="11110000010000101110000010000111110", ['4']="00010001100101010010111110001000010", ['5']="11111100001000011110000010000111110", ['6']="01110100001000011110100011000101110" };
        static void Label(Texture2D image, string label, int x, int y)
        {
            for (int i = 0; i < label.Length; i++) if (Glyphs.TryGetValue(label[i], out string glyph))
                for (int row = 0; row < 7; row++) for (int col = 0; col < 5; col++) if (glyph[row * 5 + col] == '1')
                    for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++) image.SetPixel(x + i * 12 + col * 2 + sx, y + (6 - row) * 2 + sy, new Color(.88f, .91f, .95f));
        }
    }
}
