using UnityEngine;
namespace Kocp.PlayerVisualHints
{
    public readonly struct CombatHudConsumable
    {
        public readonly Texture2D Icon;
        public readonly Color Color;
        public readonly int Count;
        public readonly bool Prepared;
        public CombatHudConsumable(Texture2D icon, Color color, int count, bool prepared)
        { Icon = icon; Color = color; Count = count; Prepared = prepared; }
    }
}
