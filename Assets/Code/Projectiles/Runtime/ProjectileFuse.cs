using System;

namespace Kocp.Projectiles
{
    public enum ProjectileResolution { None, Detonate, Expire }

    // The same one-shot trigger owns the timer for rigidbody throws and swept weapon rounds.
    public sealed class ProjectileFuse
    {
        public bool Active { get; private set; }
        public float Age { get; private set; }
        public float Remaining => Math.Max(0, fuse - Age);
        public bool Timed => (mode & ProjectileTrigger.Timer) != 0;
        public float TimeUntilResolution => Math.Max(0, Math.Min(lifetime, Timed ? fuse : lifetime) - Age);
        ProjectileTrigger mode;
        float fuse, lifetime, arming;

        public void Arm(ProjectileTrigger trigger, float fuseSeconds, float maximumLifetime, float armingSeconds = 0)
        {
            if (Active) throw new InvalidOperationException("Projectile is already armed.");
            if (trigger == 0 || (trigger & ~(ProjectileTrigger.Timer | ProjectileTrigger.Contact)) != 0 ||
                !float.IsFinite(fuseSeconds) || fuseSeconds <= 0 || !float.IsFinite(maximumLifetime) || maximumLifetime <= 0 ||
                !float.IsFinite(armingSeconds) || armingSeconds < 0 || armingSeconds >= maximumLifetime ||
                ((trigger & ProjectileTrigger.Timer) != 0 && fuseSeconds > maximumLifetime))
                throw new ArgumentException("Invalid projectile trigger settings.");
            mode = trigger; fuse = fuseSeconds; lifetime = maximumLifetime; arming = armingSeconds;
            Age = 0; Active = true;
        }
        public ProjectileResolution Advance(float seconds)
        {
            if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!Active) return ProjectileResolution.None;
            Age += seconds;
            if (Timed && Age >= fuse) { Active = false; return ProjectileResolution.Detonate; }
            if (Age >= lifetime) { Active = false; return ProjectileResolution.Expire; }
            return ProjectileResolution.None;
        }
        public bool Contact()
        {
            if (!Active || Age < arming || (mode & ProjectileTrigger.Contact) == 0) return false;
            Active = false; return true;
        }
        public bool Resolve()
        {
            if (!Active) return false;
            Active = false; return true;
        }
        public void Clear() { Active = false; Age = 0; }
    }
}
