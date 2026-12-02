using System;
using UnityEngine;

namespace Kocp.WorldMap
{
    [CreateAssetMenu(menuName = "KOCP/World Map/Layout")]
    public sealed class MapLayout : ScriptableObject
    {
        public Vector2Int Dimensions = new Vector2Int(3, 2);
        [Tooltip("Row-major: x + z * width. Each entry is one 200 x 200 tile.")]
        public MapTileDefinition[] Tiles = Array.Empty<MapTileDefinition>();
        public MapTileDefinition GetTile(Vector2Int coordinate)
        {
            if (coordinate.x < 0 || coordinate.y < 0 || coordinate.x >= Dimensions.x || coordinate.y >= Dimensions.y)
                throw new ArgumentOutOfRangeException(nameof(coordinate));
            return Tiles[coordinate.x + coordinate.y * Dimensions.x];
        }
        public void Validate()
        {
            if (Dimensions.x < 1 || Dimensions.y < 1 || Tiles == null || (long)Dimensions.x * Dimensions.y != Tiles.Length)
                throw new InvalidOperationException("Map layout needs one tile per grid cell.");
            foreach (var tile in Tiles)
                if (!tile || !tile.Prefab) throw new InvalidOperationException("Map tile definitions and prefabs must be assigned.");
        }
    }
}
