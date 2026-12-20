using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>Translation-only toroidal XZ geometry. No scene objects or gameplay state.</summary>
    public sealed class MapTopology
    {
        public const float TileSize = 200;
        public Vector2Int Dimensions { get; }
        public Vector3 Origin { get; }
        public Vector2 CellSize { get; }
        public float Width => Dimensions.x * CellSize.x;
        public float Depth => Dimensions.y * CellSize.y;

        public MapTopology(Vector2Int dimensions, Vector3 origin = default, Vector2? cellSize = null)
        {
            var size = cellSize ?? new Vector2(TileSize, TileSize);
            if (dimensions.x < 1 || dimensions.y < 1 || !Finite(origin))
                throw new ArgumentOutOfRangeException(nameof(dimensions));
            if (!float.IsFinite(size.x * dimensions.x) || !float.IsFinite(size.y * dimensions.y) || size.x <= 0 || size.y <= 0)
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            Dimensions = dimensions; Origin = origin; CellSize = size;
        }

        public Vector3 Wrap(Vector3 point)
        {
            if (!Finite(point)) throw new ArgumentOutOfRangeException(nameof(point));
            return new Vector3(Origin.x + Repeat(point.x - Origin.x, Width), point.y,
                Origin.z + Repeat(point.z - Origin.z, Depth));
        }

        public Vector2Int WrapTile(Vector2Int tile) => new Vector2Int(Mod(tile.x, Dimensions.x), Mod(tile.y, Dimensions.y));
        public Vector2Int TileAt(Vector3 position)
        {
            Vector3 local = Wrap(position) - Origin;
            return new Vector2Int(Mathf.FloorToInt(local.x / CellSize.x), Mathf.FloorToInt(local.z / CellSize.y));
        }
        public Vector3 TileOrigin(Vector2Int tile) => Origin + new Vector3(tile.x * CellSize.x, 0, tile.y * CellSize.y);
        public Vector3 ImageOffset(Vector2Int image) => new Vector3(image.x * Width, 0, image.y * Depth);
        public Vector3 NearestImage(Vector3 observer, Vector3 point)
        {
            if (!Finite(observer) || !Finite(point)) throw new ArgumentOutOfRangeException(nameof(point));
            Vector3 delta = point - observer;
            delta.x -= Mathf.Floor(delta.x / Width + .5f) * Width;
            delta.z -= Mathf.Floor(delta.z / Depth + .5f) * Depth;
            return observer + delta;
        }

        /// <summary>All translated images intersecting the observer's XZ window, including corners and multiple laps.</summary>
        public void ImagesOverlapping(Bounds source, Bounds window, List<Vector2Int> result)
        {
            result.Clear();
            if (!Finite(source.center) || !Finite(source.size) || !Finite(window.center) || !Finite(window.size))
                throw new ArgumentOutOfRangeException(nameof(window));
            int minX = Mathf.CeilToInt((window.min.x - source.max.x) / Width);
            int maxX = Mathf.FloorToInt((window.max.x - source.min.x) / Width);
            int minZ = Mathf.CeilToInt((window.min.z - source.max.z) / Depth);
            int maxZ = Mathf.FloorToInt((window.max.z - source.min.z) / Depth);
            if (((long)maxX - minX + 1) * ((long)maxZ - minZ + 1) > 4096)
                throw new ArgumentOutOfRangeException(nameof(window), "Observer window would require over 4096 images per entity.");
            for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
                if (x != 0 || z != 0) result.Add(new Vector2Int(x, z));
        }

        public static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        static int Mod(int value, int length) => (value % length + length) % length;
        static float Repeat(float value, float length)
        {
            float wrapped = value % length;
            if (wrapped < 0) wrapped += length;
            return wrapped >= length ? 0 : wrapped;
        }
    }
}
