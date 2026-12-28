using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Weapons
{
    // Explicitly invoked by a loadout screen. Never registered with the in-game HUD.
    public static class WeaponAttachmentLoadoutHud
    {
        public static void Draw(Rect rect, WeaponAttachmentDefinition attachment)
        {
            if (!attachment) return;
            GUILayout.BeginArea(rect, GUI.skin.box);
            try
            {
                if (attachment.displayHud != null && attachment.displayHud.icon)
                {
                    var iconRect = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true));
                    GUI.DrawTexture(iconRect, attachment.displayHud.icon, ScaleMode.ScaleToFit);
                }
                GUILayout.Label(attachment.displayName);
                GUILayout.Label(attachment.type + "  |  " + string.Join(" / ", attachment.tags ?? System.Array.Empty<string>()));
                if (attachment.displayHud != null) GUILayout.Label(attachment.displayHud.description, GUI.skin.label);
                if (attachment.modifiers != null)
                    foreach (var modifier in attachment.modifiers) GUILayout.Label(Describe(modifier));
            }
            finally { GUILayout.EndArea(); }
        }
        public static string Describe(WeaponStatModifier modifier)
        {
            string value = modifier.operation == WeaponModifierOperation.Multiply ? "×" + modifier.value.ToString("0.###") :
                modifier.operation == WeaponModifierOperation.PercentAdd ? (modifier.value * 100).ToString("+0.##;-0.##;0") + "%" :
                modifier.value.ToString("+0.###;-0.###;0");
            return modifier.stat + "  " + value;
        }
    }
}
