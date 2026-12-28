using System;
using System.Collections.Generic;
using Kocp.WeaponGameplay;

namespace Kocp.PlayerVisualHints.Weapons
{
    // Static loadouts: build once, then reuse snapshots without allocating every frame.
    public sealed class WeaponAttachmentHudCache
    {
        readonly Dictionary<WeaponDefinition, IReadOnlyList<CombatHudAttachment>> entries =
            new Dictionary<WeaponDefinition, IReadOnlyList<CombatHudAttachment>>();

        public IReadOnlyList<CombatHudAttachment> Read(WeaponDefinition weapon)
        {
            if (!weapon) return Array.Empty<CombatHudAttachment>();
            if (entries.TryGetValue(weapon, out var result)) return result;
            var items = new List<CombatHudAttachment>();
            if (weapon.attachmentSlots != null)
                foreach (var slot in weapon.attachmentSlots)
                {
                    if (slot == null || !slot.attachment) continue;
                    var hud = slot.attachment.weaponHud;
                    if (hud == null || !hud.icon) continue;
                    items.Add(new CombatHudAttachment(slot.id, hud.icon, slot.hudRect, hud.tint));
                }
            result = items.AsReadOnly();
            entries.Add(weapon, result);
            return result;
        }
        public void Clear() => entries.Clear();
    }
}
