using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        [Serializable]
        class WeedPrototypeReport
        {
            public int seed, blades, singleTriangles, tuftTriangles, singleVertices, tuftVertices;
            public Vector3 singleSize, tuftSize;
            public string material = "Foliage_Green", motion = "Static", topology = "Closed, consistent winding, positive volume";
            public bool colliders, castShadows;
            public float maxUvEdgeError;
        }

        [MenuItem("Tools/KOCP/Map Props/Rebuild Weed Prototype")]
        public static void BuildWeedPrototype()
        {
            var hashes = HashLibrary();
            Catalog catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root, "catalog.json")));
            Report existing = JsonUtility.FromJson<Report>(File.ReadAllText(Output + "/BuildReport.json"));
            entries = existing.entries.ToList();
            materials = AssetDatabase.FindAssets("t:Material", new[] { MaterialRoot + "/Materials" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>)
                .ToDictionary(m => m.name.Substring(2), m => m);
            if (materials.Count != 73) throw new InvalidOperationException("Expected the supplied material library.");
            foreach (string id in new[] { "weedblade", "weedshort" })
            {
                Item item = catalog.items.Single(x => x.id == id);
                string variant = item.variants.Single(), name = id + "_" + variant;
                string mesh = Output + "/Meshes/SM_" + name + ".asset";
                string prefab = Output + "/Prefabs/Nature/P_" + name + ".prefab";
                var geometry = new ScenePropGeometry(materials);
                ScenePropRecipes.Build(geometry, id, variant, 0);
                GameObject root = geometry.Save("P_" + name, mesh, out int triangles);
                try
                {
                    foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = true;
                    }
                    Entry e = Validate(root), previous = entries.SingleOrDefault(x => x.id == id && x.variant == variant);
                    if (e.colliders != 0 || e.renderers != 1) throw new InvalidOperationException("Grass needs one renderer and no collider.");
                    if (triangles != (id == "weedblade" ? 22 : 220)) throw new InvalidOperationException("Unexpected grass triangle count.");
                    e.index = previous?.index ?? entries.Max(x => x.index) + 1;
                    e.category = item.category; e.id = id; e.source = item.source; e.variant = variant;
                    e.mesh = mesh; e.prefab = prefab; e.triangles = triangles;
                    if (previous != null) entries.Remove(previous);
                    entries.Add(e);
                    PrefabUtility.SaveAsPrefabAsset(root, prefab);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            entries = entries.OrderBy(x => x.index).ToList();
            ApplyDetailStandards(catalog);
            AssetDatabase.SaveAssets();
            CaptureWeedPreviews();
            Entry single = entries.Single(x => x.id == "weedblade"), tuft = entries.Single(x => x.id == "weedshort");
            int VertexCount(Entry e) => AssetDatabase.LoadAllAssetsAtPath(e.mesh).OfType<Mesh>().Sum(m => m.vertexCount);
            var info = new WeedPrototypeReport
            {
                seed = ScenePropWeeds.ShortSeed, blades = ScenePropWeeds.ShortBladeCount,
                singleTriangles = single.triangles, tuftTriangles = tuft.triangles,
                singleVertices = VertexCount(single), tuftVertices = VertexCount(tuft),
                singleSize = single.size, tuftSize = tuft.size,
                maxUvEdgeError = Mathf.Max(single.maxUvEdgeError, tuft.maxUvEdgeError)
            };
            File.WriteAllText(Output + "/WeedPrototypeReport.json", JsonUtility.ToJson(info, true));
            var after = HashLibrary();
            foreach (var pair in hashes)
                if (!after.TryGetValue(pair.Key, out string value) || value != pair.Value) throw new InvalidOperationException("Material library changed: " + pair.Key);
            var scenes = existing.previewScenes.ToList();
            scenes.Add(Output + "/Preview/WeedPrototype.unity");
            scenes.Add(Output + "/Preview/WeedPatch.unity");
            WriteReport(catalog, scenes);
            Debug.Log("WEED_PROTOTYPE_OK single=22 tuft=220 leaves=10 material=Foliage_Green uvError=" + info.maxUvEdgeError);
        }

        public static void BuildWeedPrototypeBatch()
        {
            try
            {
                Scene current = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(current.path)) EditorSceneManager.SaveScene(current, "Assets/MapPropBakeBootstrap.unity");
                BuildWeedPrototype();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void CaptureWeedPreviews()
        {
            Entry singleEntry = entries.SingleOrDefault(x => x.id == "weedblade");
            Entry tuftEntry = entries.SingleOrDefault(x => x.id == "weedshort");
            if (singleEntry == null || tuftEntry == null) return;
            Directory.CreateDirectory(Output + "/Preview/Detail");
            Scene old = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                GameObject single = Place(singleEntry, new Vector3(-.36f, 0, 0), Quaternion.Euler(0, 105, 0));
                GameObject tuft = Place(tuftEntry, new Vector3(.22f, 0, 0));
                var ground = new ScenePropGeometry(materials);
                ground.SharpBox(new Vector3(0, -.04f, 0), new Vector3(4, .08f, 4), "Concrete_Dark", false);
                ground.Save("Weed preview ground", Output + "/Preview/Meshes/WeedPrototypeDisplay.asset", out _);
                Camera camera = SetupScene(30);
                camera.transform.rotation = Quaternion.Euler(30, -12, 0);
                Bounds overview = BoundsOf(single); overview.Encapsulate(BoundsOf(tuft)); overview.Expand(.12f);
                Fit(camera, overview, 1.5f);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scene, Output + "/Preview/WeedPrototype.unity");
                Render(camera, 1800, 1200, Output + "/Preview/WeedPrototype.png");

                tuft.SetActive(false);
                camera.transform.rotation = Quaternion.Euler(25, -25, 0);
                Fit(camera, BoundsOf(single), 1.2f); camera.orthographicSize *= 1.2f;
                Render(camera, 1200, 1000, Output + "/Preview/Detail/weedblade_Single_Close.png");
                camera.transform.rotation = Quaternion.Euler(25, 155, 0);
                Fit(camera, BoundsOf(single), 1.2f); camera.orthographicSize *= 1.2f;
                Render(camera, 1200, 1000, Output + "/Preview/Detail/weedblade_Single_Rear.png");

                single.SetActive(false); tuft.SetActive(true);
                camera.transform.rotation = Quaternion.Euler(30, -25, 0);
                Fit(camera, BoundsOf(tuft), 1.2f); camera.orthographicSize *= 1.2f;
                Render(camera, 1440, 1200, Output + "/Preview/Detail/weedshort_A_Close.png");
                foreach (int pitch in new[] { 60, 75, 90 })
                {
                    camera.transform.rotation = Quaternion.Euler(pitch, 0, 0);
                    Fit(camera, BoundsOf(tuft), 1.2f); camera.orthographicSize *= 1.15f;
                    Render(camera, 1440, 1200, Output + "/Preview/Detail/weedshort_A_Top" + pitch + ".png");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(old); }

            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var ground = new ScenePropGeometry(materials);
                ground.SharpBox(new Vector3(0, -.06f, 0), new Vector3(3.6f, .12f, 3), "Grass_Park", false);
                ground.Save("Weed patch ground", Output + "/Preview/Meshes/WeedPatchDisplay.asset", out _);
                var random = new System.Random(721);
                var positions = new System.Collections.Generic.List<Vector2>();
                for (int attempt = 0; attempt < 600 && positions.Count < 36; attempt++)
                {
                    Vector2 point = new Vector2(-1.45f + (float)random.NextDouble() * 2.9f, -1.1f + (float)random.NextDouble() * 2.2f);
                    float patch = Mathf.Exp(-(point - new Vector2(-.85f, .45f)).sqrMagnitude / .6f)
                        + Mathf.Exp(-(point - new Vector2(.8f, -.65f)).sqrMagnitude / .5f);
                    if (random.NextDouble() > .18f + .65f * patch) continue;
                    if (Mathf.Abs(point.x - .12f - Mathf.Sin(point.y * 2) * .25f) < .15f) continue;
                    if (Vector2.Distance(point, new Vector2(.85f, .1f)) < .38f || positions.Any(p => Vector2.Distance(p, point) < .29f)) continue;
                    positions.Add(point);
                    Place(tuftEntry, new Vector3(point.x, 0, point.y), Quaternion.Euler(0, (float)random.NextDouble() * 360, 0));
                }
                GameObject characterAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Prototype02/Prototype02.prefab");
                if (characterAsset)
                {
                    var character = (GameObject)PrefabUtility.InstantiatePrefab(characterAsset);
                    character.name = "1.8m character scale reference";
                    character.transform.position = new Vector3(.85f, 0, .1f);
                    character.transform.rotation = Quaternion.Euler(0, 180, 0);
                }
                Camera camera = SetupScene(60);
                camera.transform.rotation = Quaternion.Euler(60, -15, 0);
                Fit(camera, new Bounds(new Vector3(0, .7f, 0), new Vector3(3.7f, 1.9f, 3.1f)), 1.5f);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scene, Output + "/Preview/WeedPatch.unity");
                Render(camera, 1800, 1200, Output + "/Preview/WeedPatch.png");
                camera.transform.rotation = Quaternion.Euler(75, 0, 0);
                Fit(camera, new Bounds(new Vector3(0, .7f, 0), new Vector3(3.7f, 1.9f, 3.1f)), 1.5f);
                Render(camera, 1800, 1200, Output + "/Preview/Detail/weedshort_A_Patch75.png");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(old); }
            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
        }
    }
}
