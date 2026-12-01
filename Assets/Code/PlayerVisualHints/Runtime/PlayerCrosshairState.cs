using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    // Screen coordinates use Unity's bottom-left origin. Spread is normalized accuracy loss.
    public readonly struct PlayerCrosshairState
    {
        public readonly Vector2 ScreenPoint;
        public readonly float Spread;
        public PlayerCrosshairState(Vector2 screenPoint, float spread)
        { ScreenPoint = screenPoint; Spread = spread; }
        public bool IsValid => float.IsFinite(ScreenPoint.x) && float.IsFinite(ScreenPoint.y) &&
            float.IsFinite(Spread) && Spread >= 0 && Spread <= 1;
    }
}
