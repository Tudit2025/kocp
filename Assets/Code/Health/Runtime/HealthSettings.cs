using System;

namespace Kocp.Health
{
    public enum ArmorClass { None, Light, Medium, Heavy }

    /// <summary>Authoring data. HealthState takes a validated copy; editing this does not change a live life.</summary>
    [Serializable]
    public sealed class HealthSettings
    {
        public float MaximumHealth = 100;
        public float MaximumArmor;
        public int ArmorGrade = 2;
        public float RegenerationDelay = 3;
        public float RegenerationPerSecond = 15;
        public float CombatRestorationPerSecond = 12;
        public float TemporaryArmorLimit = 30;
        public float TemporaryArmorDuration = 6;
        public float DeferralWindow = 5;
        public float DeferralDuration = 3;
        public float DeferralCooldown = 10;
        public float CleansingImmunity = 3;
        public StatusSettings Statuses = new StatusSettings();

        public static HealthSettings ForArmor(ArmorClass armor)
        {
            var settings = new HealthSettings();
            switch (armor)
            {
                case ArmorClass.None: settings.ArmorGrade = 0; break;
                case ArmorClass.Light: settings.MaximumArmor = 50; settings.ArmorGrade = 2; break;
                case ArmorClass.Medium: settings.MaximumArmor = 90; settings.ArmorGrade = 3; break;
                case ArmorClass.Heavy: settings.MaximumArmor = 130; settings.ArmorGrade = 4; break;
                default: throw new ArgumentOutOfRangeException(nameof(armor));
            }
            return settings;
        }

        public void Validate()
        {
            HealthMath.Positive(MaximumHealth, nameof(MaximumHealth));
            HealthMath.NonNegative(MaximumArmor, nameof(MaximumArmor));
            HealthMath.Grade(ArmorGrade, nameof(ArmorGrade));
            HealthMath.NonNegative(RegenerationDelay, nameof(RegenerationDelay));
            HealthMath.NonNegative(RegenerationPerSecond, nameof(RegenerationPerSecond));
            HealthMath.NonNegative(CombatRestorationPerSecond, nameof(CombatRestorationPerSecond));
            HealthMath.NonNegative(TemporaryArmorLimit, nameof(TemporaryArmorLimit));
            HealthMath.Positive(TemporaryArmorDuration, nameof(TemporaryArmorDuration));
            HealthMath.Positive(DeferralWindow, nameof(DeferralWindow));
            HealthMath.Positive(DeferralDuration, nameof(DeferralDuration));
            HealthMath.NonNegative(DeferralCooldown, nameof(DeferralCooldown));
            if (DeferralCooldown < DeferralDuration) throw new ArgumentException("Deferral cooldown must cover its active duration.");
            HealthMath.NonNegative(CleansingImmunity, nameof(CleansingImmunity));
            if (Statuses == null) throw new ArgumentNullException(nameof(Statuses));
            Statuses.Validate();
        }

        internal HealthSettings Copy()
        {
            Validate();
            var copy = (HealthSettings)MemberwiseClone();
            copy.Statuses = Statuses.Copy();
            return copy;
        }
    }

    [Serializable]
    public sealed class StatusSettings
    {
        public float BurningDamagePerSecond = 12, BurningDecay = 25, BurningMovingDecay = 50;
        public float BleedingDamagePerSecond = 6, BleedingDecay = 25, BleedingMovingDecay = 15;
        public float PoisonDamagePerSecond = 3, PoisonDecay = 20;
        public float ConcussionDecay = 25, RevealedDecay = 25;
        public float ConcussionMovementLoss = .4f, ConcussionAccuracyLoss = .35f;
        public float PoisonAccuracyLoss = .15f, RevealedHitBonus = .25f;

        internal StatusSettings Copy() => (StatusSettings)MemberwiseClone();
        public void Validate()
        {
            foreach (float value in new[] { BurningDamagePerSecond, BleedingDamagePerSecond, PoisonDamagePerSecond, RevealedHitBonus })
                HealthMath.NonNegative(value, "status effect");
            foreach (float value in new[] { BurningDecay, BurningMovingDecay, BleedingDecay, BleedingMovingDecay, PoisonDecay, ConcussionDecay, RevealedDecay })
                HealthMath.Positive(value, "status decay");
            foreach (float value in new[] { ConcussionMovementLoss, ConcussionAccuracyLoss, PoisonAccuracyLoss })
                if (!float.IsFinite(value) || value < 0 || value >= 1) throw new ArgumentOutOfRangeException("status multiplier");
        }
    }
}
