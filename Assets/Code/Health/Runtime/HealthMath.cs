using System;

namespace Kocp.Health
{
    public readonly struct ArmorDamage
    {
        public readonly float Health, Armor;
        public ArmorDamage(float health, float armor) { Health = health; Armor = armor; }
    }

    public static class HealthMath
    {
        public static ArmorDamage SplitDamage(float damage, int penetration, int grade, float durability)
        {
            NonNegative(damage, nameof(damage)); NonNegative(durability, nameof(durability));
            Grade(penetration, nameof(penetration)); Grade(grade, nameof(grade));
            double fraction = penetration + grade == 0 ? 0 : grade / (double)(penetration + grade);
            float armor = (float)Math.Min(durability, damage * fraction);
            return new ArmorDamage(damage - armor, armor);
        }

        internal static void NonNegative(float value, string name)
        { if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(name); }
        internal static void Positive(float value, string name)
        { if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(name); }
        internal static void Grade(int value, string name)
        { if (value < 0 || value > 5) throw new ArgumentOutOfRangeException(name); }
    }
}
