using System;

namespace Kocp.Health
{
    /// <summary>Hidden intensities and immunity only. All resulting damage goes back through HealthState.</summary>
    internal sealed class StatusState
    {
        readonly double[] values = new double[5];
        readonly int[] sources = new int[5];
        readonly StatusSettings settings;
        double bleedingImmunity, poisonImmunity;
        internal StatusState(StatusSettings settings) { this.settings = settings; }
        internal StatusSnapshot Snapshot => new StatusSnapshot((float)values[0], (float)values[1], (float)values[2],
            (float)values[3], (float)values[4], (float)bleedingImmunity, (float)poisonImmunity, settings);

        internal bool Add(HealthStatus status, float intensity, int sourceId)
        {
            int index = (int)status;
            if (index < 0 || index >= values.Length) throw new ArgumentOutOfRangeException(nameof(status));
            HealthMath.NonNegative(intensity, nameof(intensity));
            if (intensity == 0 || (status == HealthStatus.Bleeding && bleedingImmunity > 0) ||
                (status == HealthStatus.Poison && poisonImmunity > 0)) return false;
            values[index] = Math.Min(100, values[index] + intensity); sources[index] = sourceId;
            return true;
        }

        internal void Cleanse(float seconds)
        {
            values[1] = values[2] = 0;
            bleedingImmunity = Math.Max(bleedingImmunity, seconds); poisonImmunity = Math.Max(poisonImmunity, seconds);
        }

        double Decay(int index, bool moving)
        {
            switch (index)
            {
                case 0: return moving ? settings.BurningMovingDecay : settings.BurningDecay;
                case 1: return moving ? settings.BleedingMovingDecay : settings.BleedingDecay;
                case 2: return settings.PoisonDecay;
                case 3: return settings.ConcussionDecay;
                default: return settings.RevealedDecay;
            }
        }

        internal double LimitStep(double step, bool moving)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] <= 0) continue;
                double boundary = 0;
                if (i == 0) boundary = Math.Max(0, (Math.Ceiling(values[i] / 20 - 1e-9) - 1) * 20);
                double until = (values[i] - boundary) / Decay(i, moving);
                if (until > 1e-9) step = Math.Min(step, until);
            }
            return step;
        }

        internal StatusTick Advance(double dt, bool moving)
        {
            double burning = 0, bleeding = 0, poison = 0;
            int penetration = values[0] > 0 ? (int)Math.Ceiling(values[0] / 20 - 1e-9) : 0;
            for (int i = 0; i < values.Length; i++)
            {
                double before = values[i], after = Math.Max(0, before - Decay(i, moving) * dt);
                if (after < 1e-8) after = 0;
                double area = (before + after) * .5 * Math.Min(dt, before / Decay(i, moving)) / 100;
                if (i == 0) burning = area * settings.BurningDamagePerSecond;
                else if (i == 1) bleeding = area * settings.BleedingDamagePerSecond;
                else if (i == 2) poison = area * settings.PoisonDamagePerSecond;
                values[i] = after;
            }
            bleedingImmunity = Math.Max(0, bleedingImmunity - dt); poisonImmunity = Math.Max(0, poisonImmunity - dt);
            if (bleedingImmunity < 1e-9) bleedingImmunity = 0;
            if (poisonImmunity < 1e-9) poisonImmunity = 0;
            return new StatusTick((float)burning, (float)bleeding, (float)poison, Math.Max(1, penetration), sources[0], sources[1], sources[2]);
        }

        internal readonly struct StatusTick
        {
            internal readonly float Burning, Bleeding, Poison;
            internal readonly int Penetration, BurningSource, BleedingSource, PoisonSource;
            internal StatusTick(float burning, float bleeding, float poison, int penetration, int burningSource, int bleedingSource, int poisonSource)
            { Burning = burning; Bleeding = bleeding; Poison = poison; Penetration = penetration; BurningSource = burningSource; BleedingSource = bleedingSource; PoisonSource = poisonSource; }
        }
    }
}
