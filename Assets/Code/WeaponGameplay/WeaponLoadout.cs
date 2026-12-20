using System;

namespace Kocp.WeaponGameplay
{
    // Owns slot selection only. Ammunition remains in the existing WeaponSystem states.
    public sealed class WeaponLoadout
    {
        readonly WeaponDefinition[] definitions;
        readonly int[] indices = { -1, -1, -1 };
        public WeaponLoadout(WeaponDefinition[] definitions, int startingIndex, string secondaryId = "", string heavyId = "")
        {
            this.definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            for (int i = 0; i < definitions.Length; i++)
                if (definitions[i] && indices[(int)definitions[i].slot] < 0) indices[(int)definitions[i].slot] = i;
            if (startingIndex >= 0 && startingIndex < definitions.Length) Select(startingIndex);
            SelectId(secondaryId, WeaponSlot.Secondary); SelectId(heavyId, WeaponSlot.Heavy);
        }
        void SelectId(string id, WeaponSlot slot)
        {
            int index = Array.FindIndex(definitions, d => d && d.id == id && d.slot == slot);
            if (index >= 0) indices[(int)slot] = index;
        }
        public int IndexAt(int slot) => slot >= 0 && slot < indices.Length ? indices[slot] : -1;
        public void Select(int index)
        {
            if (index < 0 || index >= definitions.Length || !definitions[index]) throw new ArgumentOutOfRangeException(nameof(index));
            indices[(int)definitions[index].slot] = index;
        }
    }
}
