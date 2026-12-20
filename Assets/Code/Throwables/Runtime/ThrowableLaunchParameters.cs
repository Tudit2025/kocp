using System;
using Kocp.Projectiles;
using UnityEngine;

namespace Kocp.Throwables
{
    public interface IThrowableLaunchSource
    {
        bool TryGetLaunchParameters(out ThrowableLaunchParameters parameters);
    }

    /// <summary>A validated snapshot shared by spawning and read-only launch previews.</summary>
    public readonly struct ThrowableLaunchParameters
    {
        public readonly float Radius;
        public readonly Vector3 Gravity;
        public readonly int CollisionMask, ReleaseMask;
        public readonly ProjectileLaunchSettings Settings;
        public float Lifetime => (Settings.Trigger & ProjectileTrigger.Timer) != 0 ?
            Mathf.Min(Settings.FuseSeconds, Settings.MaximumLifetime) : Settings.MaximumLifetime;

        public ThrowableLaunchParameters(float radius, Vector3 gravity, int collisionMask, int releaseMask, ProjectileLaunchSettings settings)
        {
            if (!float.IsFinite(radius) || radius <= 0 || !ThrowTrajectory.IsFinite(gravity))
                throw new ArgumentException("Invalid throwable shape or acceleration.");
            settings.Validate();
            Radius = radius; Gravity = gravity; CollisionMask = collisionMask; ReleaseMask = releaseMask; Settings = settings;
        }

        public static bool TryRead(ThrowableProjectile projectile, ProjectileLaunchSettings settings, int releaseMask,
            out ThrowableLaunchParameters parameters)
        {
            parameters = default;
            if (!projectile || !projectile.enabled || !ThrowTrajectory.IsFinite(projectile.AngularVelocity)) return false;
            try
            {
                settings.Validate();
                if (projectile.Profile) projectile.Profile.Validate();
            }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException) { return false; }
            if (projectile.Profile && projectile.Profile.Motion == ProjectileMotionKind.Guided) return false;
            var shell = projectile.GetComponent<SphereCollider>();
            if (!shell || !shell.enabled || shell.isTrigger || !ThrowTrajectory.IsFinite(shell.center) || shell.center.sqrMagnitude > .000001f) return false;
            Vector3 scale = projectile.transform.localScale;
            if (!ThrowTrajectory.IsFinite(scale)) return false;
            float radius = shell.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            Vector3 gravity = projectile.Acceleration;
            if (!float.IsFinite(radius) || radius <= 0 || !ThrowTrajectory.IsFinite(gravity)) return false;
            int collisionMask = ~0;
            for (int i = 0; i < 32; i++) if (Physics.GetIgnoreLayerCollision(projectile.gameObject.layer, i)) collisionMask &= ~(1 << i);
            parameters = new ThrowableLaunchParameters(radius, gravity, collisionMask, releaseMask, settings);
            return true;
        }
    }
}
