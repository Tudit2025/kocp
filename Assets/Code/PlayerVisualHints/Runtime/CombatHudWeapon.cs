using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    /// <summary>Read-only presentation snapshot; ammunition remains owned by WeaponSystem.</summary>
    public readonly struct CombatHudWeapon
    {
        public readonly string Id, Label;
        public readonly Texture2D Icon;
        public readonly int Rounds, Reserve, Capacity;
        public readonly bool Selected;
        public readonly System.Collections.Generic.IReadOnlyList<CombatHudAttachment> Attachments;
        public bool IsValid => !string.IsNullOrEmpty(Id);

        public CombatHudWeapon(string id, string label, Texture2D icon, int rounds, int reserve, bool selected = false, int capacity = 0,
            System.Collections.Generic.IReadOnlyList<CombatHudAttachment> attachments = null)
        { Id = id; Label = label; Icon = icon; Rounds = rounds; Reserve = reserve; Selected = selected; Capacity = capacity; Attachments = attachments; }
    }
}
