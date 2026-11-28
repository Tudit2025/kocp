using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Appearance
{
    public enum AppearanceCategory { UpperFitted, LowerBody, Headwear, TorsoAddon }

    // These are authoring regions, not separate renderers. Values are serialized: append only.
    public enum SurfaceRegion { Skin, Hair, Torso, ShortSleeve, LongSleeve, Waist, Thigh, Calf, Ankle, Foot }

    [Flags] public enum AttachmentLocation { None = 0, Front = 1, Back = 2, Waist = 4 }

    [Serializable]
    public sealed class AppearanceItem
    {
        public string id, displayName;
        public AppearanceCategory category;
        public int coloredRegions, footwearRegions, hiddenRegions;
        public AttachmentLocation occupies;
        [Tooltip("Optional mesh in the body's bind space, with the same bone order and bind poses. All submeshes use the item's selected material.")]
        public Mesh mesh;
        [Tooltip("Optional lower-body detail mesh using the existing footwear palette; shares the body bind space.")]
        public Mesh footwearMesh;
        public Material[] materials = Array.Empty<Material>();
        public Material[] footwearMaterials = Array.Empty<Material>();
    }

    [Serializable]
    public sealed class ItemSelection
    {
        public string id;
        public int color, footwearColor;
        public ItemSelection Copy() => new ItemSelection { id = id, color = color, footwearColor = footwearColor };
    }

    [Serializable]
    public sealed class AppearanceSelection
    {
        public int version = 1, skin, hair;
        public ItemSelection upper = new ItemSelection(), lower = new ItemSelection(), head = new ItemSelection();
        public ItemSelection[] additions = Array.Empty<ItemSelection>();
        public AppearanceSelection Copy()
        {
            var copy = new AppearanceSelection { version = version, skin = skin, hair = hair,
                upper = upper?.Copy(), lower = lower?.Copy(), head = head?.Copy() };
            copy.additions = new ItemSelection[additions?.Length ?? 0];
            for (int i = 0; i < copy.additions.Length; i++) copy.additions[i] = additions[i]?.Copy();
            return copy;
        }
    }

    [CreateAssetMenu(menuName = "KOCP/Appearance/Catalog")]
    public sealed class AppearanceCatalog : ScriptableObject
    {
        public const int SaveVersion = 1;
        public Mesh body;
        public string[] boneNames;
        public Material[] skinMaterials, hairMaterials;
        public AppearanceItem[] items;
        public AppearanceSelection defaults;
        public AppearanceSelection[] presets;
        public string[] presetNames;
        public Bounds bounds = new Bounds(new Vector3(0, .95f, 0), new Vector3(2.6f, 2.6f, 2.2f));

        public AppearanceItem Find(string id)
        {
            if (items != null) foreach (var item in items) if (item != null && item.id == id) return item;
            return null;
        }

        public void Validate()
        {
            if (!body || body.subMeshCount != Enum.GetValues(typeof(SurfaceRegion)).Length ||
                boneNames == null || boneNames.Length != body.bindposes.Length)
                throw new InvalidOperationException("Appearance body regions or skeleton are invalid.");
            Palette(skinMaterials); Palette(hairMaterials);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (items == null) throw new InvalidOperationException("Appearance items are missing.");
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.id) || !ids.Add(item.id))
                    throw new InvalidOperationException("Appearance IDs must be nonempty and unique.");
                Palette(item.materials);
                if (item.footwearRegions != 0) Palette(item.footwearMaterials);
                if (item.mesh && item.mesh.bindposes.Length != boneNames.Length)
                    throw new InvalidOperationException("Attachment must use the body's bind space: " + item.id);
                if (item.footwearMesh && (item.category != AppearanceCategory.LowerBody || item.footwearRegions == 0 ||
                    item.footwearMesh.bindposes.Length != boneNames.Length))
                    throw new InvalidOperationException("Footwear detail must use a lower-body palette and the body's bind space: " + item.id);
            }
            CheckSelection(defaults);
        }

        static void Palette(Material[] palette)
        {
            if (palette == null || palette.Length == 0) throw new InvalidOperationException("An appearance palette is empty.");
            foreach (var m in palette) if (!m) throw new InvalidOperationException("An appearance material is missing.");
        }

        public void CheckSelection(AppearanceSelection value)
        {
            if (value == null || value.version != SaveVersion) throw new ArgumentException("Unsupported appearance save version.");
            if (value.skin < 0 || value.skin >= skinMaterials.Length || value.hair < 0 || value.hair >= hairMaterials.Length)
                throw new ArgumentException("Skin or hair palette index is invalid.");
            CheckItem(value.upper, AppearanceCategory.UpperFitted);
            CheckItem(value.lower, AppearanceCategory.LowerBody);
            CheckItem(value.head, AppearanceCategory.Headwear);
            if (value.additions == null || value.additions.Length > 3) throw new ArgumentException("Invalid torso additions.");
            AttachmentLocation occupied = AttachmentLocation.None;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pick in value.additions)
            {
                var item = CheckItem(pick, AppearanceCategory.TorsoAddon);
                if (!ids.Add(item.id) || (occupied & item.occupies) != 0)
                    throw new ArgumentException("Torso additions occupy the same location.");
                occupied |= item.occupies;
            }
        }

        AppearanceItem CheckItem(ItemSelection pick, AppearanceCategory category)
        {
            var item = pick == null ? null : Find(pick.id);
            if (item == null || item.category != category) throw new ArgumentException("Invalid appearance item or category.");
            if (pick.color < 0 || pick.color >= item.materials.Length || pick.footwearColor < 0 ||
                (item.footwearRegions != 0 && pick.footwearColor >= item.footwearMaterials.Length))
                throw new ArgumentException("Appearance palette index is invalid.");
            return item;
        }
    }
}
