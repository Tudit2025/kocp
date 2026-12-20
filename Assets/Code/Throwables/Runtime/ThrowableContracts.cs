using UnityEngine;

namespace Kocp.Throwables
{
    // Optional backpack authority. A failed spawn must leave its stock unchanged.
    public interface IThrowableStock
    {
        int Remaining { get; }
        bool TrySpend(System.Func<bool> spawn);
    }
    public readonly struct ThrowLaunch
    {
        public readonly GameObject Owner;
        public readonly Vector3 Position, Velocity;
        public ThrowLaunch(GameObject owner, Vector3 position, Vector3 velocity)
        { Owner = owner; Position = position; Velocity = velocity; }
    }

    // A pool/network implementation can replace the sample Instantiate implementation.
    public interface IThrowableSpawner
    {
        // Return true only after accepting a live projectile. False must leave no projectile behind.
        bool TrySpawn(ThrowLaunch launch);
    }

    public readonly struct ThrowableDetonation
    {
        public readonly GameObject Owner;
        public readonly Vector3 Position;
        public ThrowableDetonation(GameObject owner, Vector3 position)
        { Owner = owner; Position = position; }
    }

    public interface IThrowableEffect
    {
        void Execute(ThrowableDetonation detonation);
    }

    public readonly struct ThrowableHit
    {
        public readonly GameObject Owner;
        public readonly Vector3 Origin, Point;
        public readonly float Damage;
        // Optional N*s along Direction; null keeps legacy callers compatible, zero explicitly disables knockback.
        public readonly float? Impulse;
        public Vector3 Direction => (Point - Origin).sqrMagnitude > .000001f ? (Point - Origin).normalized : Vector3.up;
        public ThrowableHit(GameObject owner, Vector3 origin, Vector3 point, float damage, float? impulse = null)
        {
            if(impulse.HasValue && (!float.IsFinite(impulse.Value) || impulse.Value < 0))
                throw new System.ArgumentException("Throwable impulse must be finite and nonnegative.");
            Owner = owner; Origin = origin; Point = point; Damage = damage; Impulse = impulse;
        }
    }

    // Put one receiver at the root of each damageable entity, above all of its colliders.
    public interface IThrowableHitReceiver
    {
        void ReceiveHit(ThrowableHit hit);
    }

    public static class ThrowTrajectory
    {
        // Shared input validation only. All trajectory prediction lives in PlayerVisualHints.
        public static bool IsFinite(Vector3 value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
