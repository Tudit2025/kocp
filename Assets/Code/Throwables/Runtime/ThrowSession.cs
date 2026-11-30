using System;

namespace Kocp.Throwables
{
    // Per-owner state. No input, clock, scene, inventory singleton or asset mutation.
    public sealed class ThrowSession
    {
        readonly float cooldownSeconds;
        bool throwing;
        public int Remaining { get; private set; }
        public float CooldownRemaining { get; private set; }
        public bool CanThrow => !throwing && Remaining > 0 && CooldownRemaining == 0;

        public ThrowSession(int count, float cooldownSeconds)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            ValidateTime(cooldownSeconds);
            Remaining = count; this.cooldownSeconds = cooldownSeconds;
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
                if (!trySpawn()) return false;
                Remaining--; CooldownRemaining = cooldownSeconds; return true;
            }
            finally { throwing = false; }
        }

        public void Refill(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Remaining = checked(Remaining + amount);
        }
        static void ValidateTime(float value)
        {
            if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        }
    }
}
