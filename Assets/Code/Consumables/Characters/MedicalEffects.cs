using Kocp.Combat;
using Kocp.Projectiles;
using Kocp.Projectiles.Combat;
using UnityEngine;

namespace Kocp.Consumables.Characters
{
    public static class MedicalEffects
    {
        public static bool Apply(ConsumableDefinition item, DamageableTarget target)
        {
            if (!target || !target.Alive || !ConsumableSelection.CanUse(item, target.Vitals)) return false;
            int source = target.GetInstanceID();
            switch (item.Kind)
            {
                case ConsumableKind.ArmorRepair: return target.RepairArmor(item.Amount, source) > 0;
                case ConsumableKind.ArmorPlating: return target.AddTemporaryArmor(item.Amount, item.Amount, item.Duration) > 0;
                case ConsumableKind.FirstAid: return target.Heal(item.Amount, source) > 0;
                case ConsumableKind.Recovery: return target.SetRestoration(source, item.Rate, 0, item.Duration);
                case ConsumableKind.Cleanse:
                    if (!target.Cleanse()) return false;
                    target.Heal(item.Amount, source); return true;
                case ConsumableKind.Adrenaline:
                    if (!target.TryActivateDeferral()) return false;
                    target.Heal(item.Amount, source); return true;
                case ConsumableKind.HealingSpray:
                    if (!item.Projectile || !item.Projectile.Payload) return false;
                    ProjectileEffectWorld.Ensure();
                    var area = new ProjectileInstance(item.Projectile, ProjectileLaunchSettings.Contact(), target.transform,
                        target.transform.position + Vector3.up * .15f, Vector3.zero, false);
                    return area.Detonate();
                default: return false;
            }
        }
    }
}
