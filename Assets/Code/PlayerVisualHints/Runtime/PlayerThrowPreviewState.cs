using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    /// <summary>Read-only launch data, with no dependency on a particular throwable or input system.</summary>
    public readonly struct PlayerThrowPreviewState
    {
        public readonly Vector3 Origin, Velocity, Gravity, ReleaseCheckOrigin;
        public readonly float Radius, Lifetime;
        public readonly int CollisionMask, ReleaseMask;
        public readonly Vector3 RangeOrigin;
        public readonly float MaximumHorizontalRange;

        public PlayerThrowPreviewState(Vector3 origin, Vector3 velocity, Vector3 gravity, float radius, float lifetime,
            Vector3? releaseCheckOrigin = null, int collisionMask = ~0, int releaseMask = ~0,
            float maximumHorizontalRange = float.PositiveInfinity, Vector3? rangeOrigin = null)
        {
            Origin = origin; Velocity = velocity; Gravity = gravity; Radius = radius; Lifetime = lifetime;
            ReleaseCheckOrigin = releaseCheckOrigin ?? origin; CollisionMask = collisionMask; ReleaseMask = releaseMask;
            MaximumHorizontalRange = maximumHorizontalRange; RangeOrigin = rangeOrigin ?? origin;
        }

        public bool IsValid => Finite(Origin) && Finite(Velocity) && Finite(Gravity) && Finite(ReleaseCheckOrigin) &&
            float.IsFinite(Radius) && Radius > 0 && float.IsFinite(Lifetime) && Lifetime > 0 &&
            Finite(RangeOrigin) && MaximumHorizontalRange > 0;
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
