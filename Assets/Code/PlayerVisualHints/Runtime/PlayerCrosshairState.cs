using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    public enum PlayerCrosshairTarget { Other, Enemy, Friendly }
    // Spread is the normalized color ramp. Weapon sources supply the actual half-angle and projected radius.
    public readonly struct PlayerCrosshairState
    {
        public readonly Vector2 ScreenPoint;
        public readonly float Spread;
        public readonly float SpreadHalfAngleDegrees;
        public readonly PlayerCrosshairTarget Target;
        public readonly float? RadiusPixels;
        public readonly bool DotOnly;
        public readonly bool Busy;
        public readonly PlayerAimObstructionState? Obstruction;
        public PlayerCrosshairState(Vector2 screenPoint, float spread, PlayerCrosshairTarget target = PlayerCrosshairTarget.Other, float? radiusPixels = null, bool dotOnly = false,
            PlayerAimObstructionState? obstruction = null, float spreadHalfAngleDegrees = 0, bool busy = false)
        {
            ScreenPoint = screenPoint; Spread = spread; Target = target; RadiusPixels = radiusPixels;
            Busy = busy; DotOnly = dotOnly; Obstruction = obstruction; SpreadHalfAngleDegrees = spreadHalfAngleDegrees;
        }
        public bool IsValid => float.IsFinite(ScreenPoint.x) && float.IsFinite(ScreenPoint.y) &&
            float.IsFinite(Spread) && Spread >= 0 && Spread <= 1 &&
            float.IsFinite(SpreadHalfAngleDegrees) && SpreadHalfAngleDegrees >= 0 && SpreadHalfAngleDegrees < 90 &&
            (!RadiusPixels.HasValue || (float.IsFinite(RadiusPixels.Value) && RadiusPixels.Value >= 0)) &&
            (Target == PlayerCrosshairTarget.Other || Target == PlayerCrosshairTarget.Enemy || Target == PlayerCrosshairTarget.Friendly);
    }
}
