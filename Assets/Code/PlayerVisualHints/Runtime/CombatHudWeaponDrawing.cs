using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    public static class CombatHudWeaponDrawing
    {
        public static Rect Fit(Rect tile, Texture2D icon)
        {
            if (!icon) return tile;
            float scale = Mathf.Min(tile.width / icon.width, tile.height / icon.height);
            var size = new Vector2(icon.width, icon.height) * scale;
            return new Rect(tile.center - size * .5f, size);
        }
        public static void Draw(Rect tile, CombatHudWeapon weapon, Color tint)
        {
            var previous = GUI.color;
            try
            {
                Rect fitted = Fit(tile, weapon.Icon);
                GUI.color = tint;
                if (weapon.Icon) GUI.DrawTexture(fitted, weapon.Icon, ScaleMode.StretchToFill);
                if (weapon.Attachments == null) return;
                foreach (var attachment in weapon.Attachments)
                {
                    if (!attachment.Icon) continue;
                    GUI.color = tint * attachment.Tint;
                    GUI.DrawTexture(attachment.Place(fitted), attachment.Icon, ScaleMode.ScaleToFit);
                }
            }
            finally { GUI.color = previous; }
        }
    }
}
