using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    public readonly struct CombatHudAttachment
    {
        public readonly string SlotId;
        public readonly Texture2D Icon;
        public readonly Rect NormalizedRect;
        public readonly Color Tint;
        public CombatHudAttachment(string slotId, Texture2D icon, Rect normalizedRect, Color tint)
        { SlotId = slotId; Icon = icon; NormalizedRect = normalizedRect; Tint = tint; }

        public Rect Place(Rect weaponIconRect) => new Rect(
            weaponIconRect.x + NormalizedRect.x * weaponIconRect.width,
            weaponIconRect.y + NormalizedRect.y * weaponIconRect.height,
            NormalizedRect.width * weaponIconRect.width, NormalizedRect.height * weaponIconRect.height);
    }
}
