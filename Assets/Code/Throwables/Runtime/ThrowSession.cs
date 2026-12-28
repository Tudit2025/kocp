using System;

namespace Kocp.Throwables
{
    // Per-owner state. No input, clock, scene, inventory singleton or asset mutation.
    public sealed class ThrowSession
    {
        readonly float cooldownSeconds;
        bool throwing;
        int remaining;
        public IThrowableStock Stock { get; set; }
        public int Remaining => Stock?.Remaining ?? remaining;
        public float CooldownRemaining { get; private set; }
        public bool CanThrow => !throwing && Remaining > 0 && CooldownRemaining == 0;

        public ThrowSession(int count, float cooldownSeconds)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            ValidateTime(cooldownSeconds);
            remaining = count; this.cooldownSeconds = cooldownSeconds;
        }

        public void Tick(float deltaTime)
        {
            ValidateTime(deltaTime);
            CooldownRemaining = Math.Max(0, CooldownRemaining - deltaTime);
        }

        // One command attempts an immediate throw. Only an accepted spawn commits stock/cooldown.
        public bool TryThrow(Func<bool> trySpawn)
        {
            if (trySpawn == null) throw new ArgumentNullException(nameof(trySpawn));
            if (!CanThrow) return false;
            throwing = true;
            try
            {
                if (!(Stock != null ? Stock.TrySpend(trySpawn) : trySpawn())) return false;
                if (Stock == null) remaining--;
                CooldownRemaining = cooldownSeconds; return true;
            }
            finally { throwing = false; }
        }

        public void Refill(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (Stock != null) throw new InvalidOperationException("Refill the bound inventory instead.");
            remaining = checked(remaining + amount);
        }
        public void ApplyReplica(int count, float cooldown)
        {
            if (throwing || count < 0) throw new ArgumentException("Invalid throwable replica.");
            ValidateTime(cooldown); if (Stock == null) remaining = count; CooldownRemaining = cooldown;
        }
        static void ValidateTime(float value)
        {
            if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        }
    }
}
