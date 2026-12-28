using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WorldMap.Editor
{
    /// <summary>Wraps imported MSFR art in the project's positive-XZ tile contract.</summary>
    public static class ExampleTileBuilder
    {
        public const string Folder = "Assets/Game/WorldMap/ExampleTiles";
        public static readonly string[] Ids = { "WideWalkSide", "Forest", "SparseLawn", "MixedClearing" };

        [MenuItem("Tools/KOCP/World Map/Build Example Tiles")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var definitions = new MapTileDefinition[Ids.Length];
            for (int i = 0; i < Ids.Length; i++)
            {
                string id = Ids[i], source = "Assets/Maps/MSFR/ExampleTiles/" + id + ".msfr1";
                var xml = XDocument.Load(source).Root;
                if ((float)xml.Attribute("width") != 200 || (float)xml.Attribute("height") != 200)
                    throw new InvalidOperationException("Expected 200m tile: " + source);
                var imported = AssetDatabase.LoadAssetAtPath<GameObject>(source);
                if (!imported) throw new InvalidOperationException("MSFR import failed: " + source);
                var root = new GameObject(id);
                try
                {
                    var art = (GameObject)PrefabUtility.InstantiatePrefab(imported, root.transform);
                    art.transform.localPosition = new Vector3(0, 0, 200);
                    var entity = root.AddComponent<MapEntity>();
                    entity.WrapPosition = false; entity.DynamicPresentation = false;
                    Validate(root, xml);
                    var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + id + ".prefab");
                    string path = Folder + "/" + id + ".asset";
                    var definition = AssetDatabase.LoadAssetAtPath<MapTileDefinition>(path);
                    if (!definition) { definition = ScriptableObject.CreateInstance<MapTileDefinition>(); AssetDatabase.CreateAsset(definition, path); }
                    definition.Id = id; definition.Prefab = prefab;
                    EditorUtility.SetDirty(definition); definitions[i] = definition;
                }
                finally { Object.DestroyImmediate(root); }
            }
            string layoutPath = Folder + "/ExampleLayout.asset";
            var layout = AssetDatabase.LoadAssetAtPath<MapLayout>(layoutPath);
            if (!layout) { layout = ScriptableObject.CreateInstance<MapLayout>(); AssetDatabase.CreateAsset(layout, layoutPath); }
            layout.Dimensions = new Vector2Int(2, 2); layout.Tiles = definitions;
            layout.Validate(); EditorUtility.SetDirty(layout);
            var worldRoot = new GameObject("Example tile world");
            try
            {
                var world = worldRoot.AddComponent<MapWorld>(); world.Layout = layout;
                PrefabUtility.SaveAsPrefabAsset(worldRoot, Folder + "/ExampleWorld.prefab");
                world.Build();
                if (world.Chunks.Count != 4 || world.Entities.Count != 4)
                    throw new InvalidOperationException("Tile registration failed.");
                Physics.SyncTransforms();
                foreach (var chunk in world.Chunks)
                {
                    var terrain = chunk.GetComponentInChildren<Terrain>();
                    var p = terrain.transform.position + new Vector3(100, 100, 100);
                    if (!world.RaycastAll(p, Vector3.down, 200, ~0, QueryTriggerInteraction.Ignore).Any())
                        throw new InvalidOperationException("Missing registered ground collision: " + chunk.name);
                }
            }
            finally { Object.DestroyImmediate(worldRoot); }
            AssetDatabase.SaveAssets();
            Debug.Log("EXAMPLE_TILES_BUILD_OK: 4 tiles, 400x400 layout, registered collision verified.");
        }

        static void Validate(GameObject root, XElement xml)
        {
            var terrain = root.GetComponentInChildren<Terrain>();
            if (!terrain || !terrain.terrainData || !terrain.GetComponent<TerrainCollider>())
                throw new InvalidOperationException("Tile requires terrain and collision.");
            Vector3 p = root.transform.InverseTransformPoint(terrain.transform.position);
            if (Mathf.Abs(p.x) > .001f || Mathf.Abs(p.z) > .001f ||
                terrain.terrainData.size.x != 200 || terrain.terrainData.size.z != 200)
                throw new InvalidOperationException("Terrain must occupy [0,200] XZ.");
            int elements = xml.Elements().Count(e => e.Name == "point" || e.Name == "polyline" || e.Name == "pairpoly");
            if (root.transform.GetChild(0).childCount != elements + 1)
                throw new InvalidOperationException("Imported element count differs from source.");
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.sharedMaterials.Any(m => !m || !m.shader))
                    throw new InvalidOperationException("Missing material: " + renderer.name);
            foreach (var layer in terrain.terrainData.terrainLayers)
                if (!layer || !layer.diffuseTexture) throw new InvalidOperationException("Missing terrain layer texture.");
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}
