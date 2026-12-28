namespace Kocp.Health
{
    public enum HealthStatus { Burning, Bleeding, Poison, Concussion, Revealed }
    public enum HealthDamageKind { Direct, Burning, Bleeding, Poison, Deferred }
    public enum RestorationKind { Instant, Effect, Passive }

    /// <summary>HealthDamage is allocated damage (including overkill and debt); HealthLost is actual loss now.</summary>
    public readonly struct HealthDamage
    {
        public readonly float HealthDamageAmount, HealthLost, ArmorDamage, TemporaryArmorDamage, DeferredDamage;
        public readonly bool ArmorBroken, Killed;
        public readonly HealthDamageKind Kind;
        public readonly int SourceId;
        public float BaseArmorDamage => ArmorDamage - TemporaryArmorDamage;
        public HealthDamage(float health, float lost, float armor, float temporary, float deferred, bool broken, bool killed,
            HealthDamageKind kind, int sourceId)
        {
            HealthDamageAmount = health; HealthLost = lost; ArmorDamage = armor; TemporaryArmorDamage = temporary;
            DeferredDamage = deferred; ArmorBroken = broken; Killed = killed; Kind = kind; SourceId = sourceId;
        }
    }

    public readonly struct RestorationResult
    {
        public readonly float Health, Armor;
        public readonly int SourceId;
        public readonly RestorationKind Kind;
        public RestorationResult(float health, float armor, int sourceId = 0, RestorationKind kind = RestorationKind.Instant)
        { Health = health; Armor = armor; SourceId = sourceId; Kind = kind; }
    }

    public readonly struct StatusSnapshot
    {
        public readonly float Burning, Bleeding, Poison, Concussion, Revealed;
        public readonly float BleedingImmunity, PoisonImmunity;
        public readonly float MovementMultiplier, AccuracyMultiplier, HitMultiplier;
        public StatusSnapshot(float burning, float bleeding, float poison, float concussion, float revealed,
            float bleedingImmunity, float poisonImmunity, float movementMultiplier, float accuracyMultiplier, float hitMultiplier)
        {
            Burning = burning; Bleeding = bleeding; Poison = poison; Concussion = concussion; Revealed = revealed;
            BleedingImmunity = bleedingImmunity; PoisonImmunity = poisonImmunity;
            MovementMultiplier = movementMultiplier; AccuracyMultiplier = accuracyMultiplier; HitMultiplier = hitMultiplier;
        }
        public StatusSnapshot(float burning, float bleeding, float poison, float concussion, float revealed,
            float bleedingImmunity, float poisonImmunity, StatusSettings settings)
        {
            Burning = burning; Bleeding = bleeding; Poison = poison; Concussion = concussion; Revealed = revealed;
            BleedingImmunity = bleedingImmunity; PoisonImmunity = poisonImmunity;
            MovementMultiplier = 1 - settings.ConcussionMovementLoss * concussion / 100;
            AccuracyMultiplier = (1 - settings.ConcussionAccuracyLoss * concussion / 100) * (1 - settings.PoisonAccuracyLoss * poison / 100);
            HitMultiplier = 1 + settings.RevealedHitBonus * revealed / 100;
        }
    }

    /// <summary>A value snapshot, never a second mutable health store.</summary>
    public readonly struct HealthSnapshot
    {
        public readonly float Health, MaximumHealth, Armor, MaximumArmor, TemporaryArmor, PendingDamage;
        public readonly int ArmorGrade;
        public readonly float RegenerationWait, DeferralRemaining, DeferralCooldown;
        public readonly StatusSnapshot Statuses;
        public bool Alive => Health > 0;
        public bool HasLethalDebt => Alive && PendingDamage >= Health;
        public HealthSnapshot(float health, float maximumHealth, float armor, float maximumArmor, float temporary,
            int grade, float pending, float regenerationWait, float deferralRemaining, float deferralCooldown, StatusSnapshot statuses)
        {
            Health = health; MaximumHealth = maximumHealth; Armor = armor; MaximumArmor = maximumArmor; TemporaryArmor = temporary;
            ArmorGrade = grade; PendingDamage = pending; RegenerationWait = regenerationWait;
            DeferralRemaining = deferralRemaining; DeferralCooldown = deferralCooldown; Statuses = statuses;
        }
    }
}
