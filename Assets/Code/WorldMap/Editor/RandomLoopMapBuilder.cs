using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WorldMap.Editor
{
    public static class RandomLoopMapBuilder
    {
        public const string Folder = "Assets/Game/WorldMap/RandomLoop";
        public const string ScenePath = "Assets/Scenes/RandomLoopMap.unity";
        public const int DefaultSeed = 20261225;
        public const float Apron = 8;

        public static int[] TileOrder(int seed)
        {
            var order = Enumerable.Range(0, 16).Select(i => i % 4).ToArray();
            var random = new System.Random(seed);
            for (int i = order.Length - 1; i > 0; i--)
            { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            return order;
        }

        // Generates reusable assets only. Scene composition belongs to LoopGameplayBuilder.
        public static MapLayout Build(int seed)
        {
            Directory.CreateDirectory(Folder + "/Tiles");
            Directory.CreateDirectory(Folder + "/Terrain");
            AssetDatabase.Refresh();
            var definitions = ExampleTileBuilder.Ids.Select(BuildTile).ToArray();
            var layout = Asset<MapLayout>(Folder + "/Layout.asset");
            layout.Dimensions = new Vector2Int(4, 4); layout.StaggeredColumns = true;
            layout.Tiles = TileOrder(seed).Select(i => definitions[i]).ToArray();
            layout.Validate(); EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();
            return layout;
        }

        static MapTileDefinition BuildTile(string id)
        {
            var source = AssetDatabase.LoadAssetAtPath<MapTileDefinition>(ExampleTileBuilder.Folder + "/" + id + ".asset");
            if (!source || !source.Prefab) throw new InvalidOperationException("Missing source tile: " + id);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source.Prefab);
            try
            {
                var terrain = root.GetComponentInChildren<Terrain>();
                if (!terrain || !terrain.terrainData)
                    throw new InvalidOperationException("Source tile import is incomplete: " + id + ". Import its referenced prefabs and reimport the MSFR source before building.");
                var original = terrain.terrainData;
                // Unity only persists new control textures when their TerrainData is already an asset.
                string terrainPath = Folder + "/Terrain/" + id + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<TerrainData>(terrainPath);
                if (!data)
                {
                    data = new TerrainData { name = id + "_LoopTerrain" };
                    AssetDatabase.CreateAsset(data, terrainPath);
                }
                data.heightmapResolution = original.heightmapResolution; data.size = original.size;
                data.alphamapResolution = original.alphamapResolution; data.baseMapResolution = original.baseMapResolution;
                float elevation = terrain.transform.position.y;
                int n = data.heightmapResolution;
                var heights = original.GetHeights(0,0,n,n);
                for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
                {
                    float keep = Interior(x * 200f / (n-1), z * 200f / (n-1));
                    heights[z,x] = ((heights[z,x] * data.size.y + elevation) * keep - elevation) / data.size.y;
                }
                data.SetHeights(0,0,heights);
                int a = data.alphamapResolution;
                var weights = original.GetAlphamaps(0,0,a,a);
                float authoredCoverage = 0;
                for (int z = 0; z < a; z++) for (int x = 0; x < a; x++) authoredCoverage += 1-weights[z,x,0];
                if (authoredCoverage < 1) throw new InvalidOperationException("Source terrain has lost its surface controls: " + id);
                for (int z = 0; z < a; z++) for (int x = 0; x < a; x++)
                {
                    float keep = Interior(x * 200f / (a-1), z * 200f / (a-1));
                    for (int layer = 0; layer < weights.GetLength(2); layer++)
                        weights[z,x,layer] = weights[z,x,layer] * keep + (layer == 0 ? 1-keep : 0);
                }
                data.terrainLayers = Array.Empty<TerrainLayer>();
                data.terrainLayers = original.terrainLayers.Select(layer =>
                {
                    string path = Folder + "/Terrain/Layer_" + layer.name + ".terrainlayer";
                    var copy = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                    if (!copy) { copy = Object.Instantiate(layer); AssetDatabase.CreateAsset(copy, path); }
                    else EditorUtility.CopySerialized(layer, copy);
                    // Tile offsets advance in 100 m steps, so texture phases must repeat over half a tile.
                    copy.tileSize = new Vector2(100 / Mathf.Max(1, Mathf.Round(100/layer.tileSize.x)),
                        100 / Mathf.Max(1, Mathf.Round(100/layer.tileSize.y)));
                    copy.tileOffset = Vector2.zero; EditorUtility.SetDirty(copy); return copy;
                }).ToArray();
                // Replacing TerrainLayers resets Unity's splat controls; assign weights afterwards.
                data.SetAlphamaps(0,0,weights);
                // Preserve each object's authored ground offset when flattening the apron.
                foreach (Transform holder in root.transform.GetChild(0))
                {
                    if (holder.GetComponent<Terrain>()) continue;
                    foreach (Transform instance in holder)
                    {
                        var p = root.transform.InverseTransformPoint(instance.position);
                        if (Interior(p.x,p.z) >= 1) continue;
                        float delta = data.GetInterpolatedHeight(p.x/200,p.z/200) - original.GetInterpolatedHeight(p.x/200,p.z/200);
                        instance.position += Vector3.up * delta;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                    }
                }
                foreach (var control in data.alphamapTextures) EditorUtility.SetDirty(control);
                data.SetBaseMapDirty(); EditorUtility.SetDirty(data);
                terrain.terrainData = data; terrain.allowAutoConnect = false;
                terrain.Flush();
                var collision = terrain.GetComponent<TerrainCollider>(); collision.terrainData = data;
                PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
                PrefabUtility.RecordPrefabInstancePropertyModifications(collision);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Tiles/" + id + ".prefab");
                var definition = Asset<MapTileDefinition>(Folder + "/Tiles/" + id + ".asset");
                definition.Id = id; definition.Prefab = prefab; EditorUtility.SetDirty(definition);
                return definition;
            }
            finally { Object.DestroyImmediate(root); }
        }

        public static float Interior(float x, float z)
        { return Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Min(x,z,200-x,200-z) - 1) / (Apron-1))); }

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!value) { value = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(value,path); }
            return value;
        }

    }
}
