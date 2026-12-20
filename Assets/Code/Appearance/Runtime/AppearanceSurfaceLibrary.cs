using System;
using UnityEngine;

namespace Kocp.Appearance
{
    [CreateAssetMenu(menuName = "KOCP/Appearance/Surface Library")]
    public sealed class AppearanceSurfaceLibrary : ScriptableObject
    {
        [Serializable] public sealed class Variant
        {
            public string surfaceId, colorId;
            public int surfaceIndex, colorIndex;
            public Material material;
        }
        public int revision = 1;
        public AppearanceSurfaceProfile[] profiles;
        public string[] colorIds;
        public Color[] colors;
        public Material sharedMaterial;
        public Variant[] variants;

        public Material Find(string surfaceId, string colorId)
        {
            foreach (var variant in variants)
                if (variant.surfaceId == surfaceId && variant.colorId == colorId) return variant.material;
            throw new InvalidOperationException("Unknown surface/color combination: " + surfaceId + "/" + colorId);
        }
        public Vector2 Coordinates(Material material)
        {
            foreach (var variant in variants)
                if (variant.material == material) return new Vector2(variant.surfaceIndex, variant.colorIndex);
            throw new InvalidOperationException("Material is not registered in the shared surface library: " + material.name);
        }
        public void Validate()
        {
            if (!sharedMaterial || sharedMaterial.shader.name != "KOCP/Character Pixel Surface" || revision < 1 ||
                profiles == null || profiles.Length == 0 || profiles.Length > 16 || colorIds == null ||
                colors == null || colors.Length != colorIds.Length || colors.Length > 32 || variants == null)
                throw new InvalidOperationException("Invalid character surface library.");
            foreach (var variant in variants)
                if (!variant.material || variant.surfaceIndex < 0 || variant.surfaceIndex >= profiles.Length ||
                    variant.colorIndex < 0 || variant.colorIndex >= colors.Length ||
                    profiles[variant.surfaceIndex].id != variant.surfaceId || colorIds[variant.colorIndex] != variant.colorId)
                    throw new InvalidOperationException("Invalid character surface variant.");
        }
    }
}
