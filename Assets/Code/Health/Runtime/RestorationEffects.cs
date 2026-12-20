using System;
using System.Collections.Generic;

namespace Kocp.Health
{
    /// <summary>One lease per source; repeated updates refresh it, and channels take the strongest active rate.</summary>
    internal sealed class RestorationEffects
    {
        internal readonly struct ActiveRates
        {
            internal readonly float Health, Armor;
            internal readonly int HealthSource, ArmorSource;
            internal ActiveRates(float health, float armor, int healthSource, int armorSource)
            { Health = health; Armor = armor; HealthSource = healthSource; ArmorSource = armorSource; }
        }
        struct Effect { internal int Source; internal float Health, Armor; internal double End; }
        readonly List<Effect> effects = new List<Effect>();
        internal void Set(int source, float health, float armor, double end)
        {
            var effect = new Effect { Source = source, Health = health, Armor = armor, End = end };
            for (int i = 0; i < effects.Count; i++) if (effects[i].Source == source) { effects[i] = effect; return; }
            effects.Add(effect);
        }
        internal void Remove(int source)
        { for (int i = effects.Count - 1; i >= 0; i--) if (effects[i].Source == source) effects.RemoveAt(i); }
        internal double LimitStep(double now, double step)
        {
            foreach (var effect in effects) if (effect.End > now + 1e-9) step = Math.Min(step, effect.End - now);
            return step;
        }
        internal ActiveRates Rates(double now)
        {
            float health = 0, armor = 0;
            int healthSource = int.MaxValue, armorSource = int.MaxValue;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var effect = effects[i];
                if (effect.End <= now + 1e-9) { effects.RemoveAt(i); continue; }
                if (effect.Health > health || (effect.Health == health && effect.Source < healthSource))
                { health = effect.Health; healthSource = effect.Source; }
                if (effect.Armor > armor || (effect.Armor == armor && effect.Source < armorSource))
                { armor = effect.Armor; armorSource = effect.Source; }
            }
            return new ActiveRates(health, armor, healthSource, armorSource);
        }
        internal void Clear() => effects.Clear();
    }
}
