using System;
using UnityEngine;

namespace Kocp.AI
{
    public enum AiShootingMode { Mixed, UnaimedOnly, PreferAimed }
    public enum AiShootingPhase { Idle, UnaimedBurst, PreparingAim, AimedBurst, Pause }

    [Serializable]
    public sealed class AiShootingSettings
    {
        public AiShootingMode Mode = AiShootingMode.Mixed;
        [Range(0, 1), Tooltip("Chance of choosing an unaimed burst after the opening bursts. Rolled once per burst, never per frame or bullet.")]
        public float UnaimedBurstChance = .65f;
        [Min(0), Tooltip("Mixed mode starts each engagement with this many unaimed bursts.")]
        public int OpeningUnaimedBursts = 1;
        [Min(0), Tooltip("Raise and settle the weapon for this long before an aimed burst. Weapon accuracy still recovers through its normal system.")]
        public float AimPreparationSeconds = 1;
        [Min(0), Tooltip("At or below this distance use unaimed fire. Zero disables the close-range rule.")]
        public float UnaimedRange = 5;
        [Range(.3f, 1), Tooltip("Suppression coefficient required to prepare or retain aimed fire (1 = no suppression).")]
        public float MinimumAimSuppression = .75f;
    }

    // Chooses trigger/precision requests only. Weapons still own accuracy, dispersion, ammo and damage.
    public sealed class AiShootingController
    {
        readonly AiShootingSettings settings;
        readonly System.Random random;
        object target;
        AiAimRegion region;
        AiShootingMode mode;
        double remaining;
        public AiShootingPhase Phase { get; private set; }
        public int CompletedBursts { get; private set; }
        public bool Aiming => Phase == AiShootingPhase.PreparingAim || Phase == AiShootingPhase.AimedBurst;
        public bool Fire => Phase == AiShootingPhase.UnaimedBurst || Phase == AiShootingPhase.AimedBurst;

        public AiShootingController(AiShootingSettings settings, int seed)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            random = new System.Random(seed);
        }

        public void Reset()
        {
            target = null; Phase = AiShootingPhase.Idle; remaining = 0; CompletedBursts = 0;
        }

        // Ready includes live visibility, aim motor alignment/reaction and weapon availability.
        public void Tick(float dt, object visibleTarget, AiAimRegion visibleRegion, bool ready,
            bool moving, float suppression, float distance, float burstSeconds, float burstPause)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            if (!ready || visibleTarget == null) { Reset(); return; }
            if (!ReferenceEquals(target, visibleTarget) || region != visibleRegion || mode != settings.Mode)
            {
                Reset(); target = visibleTarget; region = visibleRegion; mode = settings.Mode;
            }
            bool stable = !moving && suppression >= Mathf.Clamp(settings.MinimumAimSuppression, .3f, 1) &&
                (settings.UnaimedRange <= 0 || distance > settings.UnaimedRange);
            float burst = Mathf.Max(.05f, burstSeconds), pause = Mathf.Max(.05f, burstPause);
            if (Phase == AiShootingPhase.Idle) BeginCycle(stable, burst);
            // A disruption can lower precision immediately, but never upgrades it halfway through a burst.
            if (!stable && Phase == AiShootingPhase.PreparingAim) BeginBurst(false, burst);
            else if (!stable && Phase == AiShootingPhase.AimedBurst) Phase = AiShootingPhase.UnaimedBurst;

            double elapsed = dt;
            while (elapsed >= remaining)
            {
                elapsed -= remaining;
                switch (Phase)
                {
                    case AiShootingPhase.PreparingAim: BeginBurst(true, burst); break;
                    case AiShootingPhase.UnaimedBurst:
                    case AiShootingPhase.AimedBurst:
                        CompletedBursts++; Phase = AiShootingPhase.Pause; remaining = pause; break;
                    case AiShootingPhase.Pause: BeginCycle(stable, burst); break;
                }
            }
            remaining -= elapsed;
        }

        void BeginCycle(bool stable, float burst)
        {
            bool precise = stable && settings.Mode != AiShootingMode.UnaimedOnly;
            if (precise && settings.Mode == AiShootingMode.Mixed)
                precise = CompletedBursts >= Mathf.Max(0, settings.OpeningUnaimedBursts) &&
                    random.NextDouble() >= Mathf.Clamp01(settings.UnaimedBurstChance);
            float preparation = Mathf.Max(0, settings.AimPreparationSeconds);
            if (precise && preparation > 0)
            { Phase = AiShootingPhase.PreparingAim; remaining = preparation; }
            else BeginBurst(precise, burst);
        }

        void BeginBurst(bool precise, float seconds)
        { Phase = precise ? AiShootingPhase.AimedBurst : AiShootingPhase.UnaimedBurst; remaining = seconds; }
    }
}
