using Kocp.Combat;
using UnityEngine;

namespace Kocp.Throwables.Combat
{
    [RequireComponent(typeof(DamageableTarget))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.Throwables.WeaponGameplay", "Kocp.Throwables.WeaponGameplay", "ThrowableDamageAdapter")]
    public sealed class ThrowableDamageAdapter : MonoBehaviour, IThrowableHitReceiver
    {
        public HitZone Zone = HitZone.UpperChest;
        [Range(0, 5)] public int Penetration;
        DamageableTarget target;
        public void ReceiveHit(ThrowableHit hit)
        {
            if (!target) target = GetComponent<DamageableTarget>();
            if (isActiveAndEnabled && target && target.Alive)
                target.ApplyHit(Zone, hit.Damage, Penetration, hit.Direction,
                    hit.Impulse.HasValue ? new HitImpact(hit.Direction * hit.Impulse.Value,hit.Point) : (HitImpact?)null);
        }
    }
}
