using System;
using Kocp.Health;
using UnityEngine;

namespace Kocp.Combat
{
    [Serializable]
    public sealed class CombatReplicaState
    {
        public int Life, Hits, Grade;
        public float Health, MaximumHealth, Armor, MaximumArmor, TemporaryArmor, TemporaryArmorLimit, PendingDamage;
        public float RegenerationWait, DeferralRemaining, DeferralCooldown, Suppression, LastThreat;
        public float Burning, Bleeding, Poison, Concussion, Revealed, BleedingImmunity, PoisonImmunity;
        public float MovementMultiplier = 1, AccuracyMultiplier = 1, HitMultiplier = 1;
        public HealthSnapshot Vitals => new HealthSnapshot(Health, MaximumHealth, Armor, MaximumArmor, TemporaryArmor,
            Grade, PendingDamage, RegenerationWait, DeferralRemaining, DeferralCooldown,
            new StatusSnapshot(Burning, Bleeding, Poison, Concussion, Revealed, BleedingImmunity, PoisonImmunity, MovementMultiplier, AccuracyMultiplier, HitMultiplier));
        public bool IsValid => Life > 0 && Hits >= 0 && Grade >= 0 && Grade <= 5 &&
            Finite(Health, MaximumHealth, Armor, MaximumArmor, TemporaryArmor, TemporaryArmorLimit, PendingDamage,
                RegenerationWait, DeferralRemaining, DeferralCooldown, Suppression, LastThreat,
                Burning, Bleeding, Poison, Concussion, Revealed, BleedingImmunity, PoisonImmunity, MovementMultiplier, AccuracyMultiplier, HitMultiplier) &&
            Health <= MaximumHealth && Armor <= MaximumArmor && MaximumHealth > 0;
        static bool Finite(params float[] values) { foreach (var v in values) if (!float.IsFinite(v) || v < 0) return false; return true; }
    }

    
}
