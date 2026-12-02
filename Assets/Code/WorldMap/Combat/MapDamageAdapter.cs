using Kocp.Combat;
using UnityEngine;

namespace Kocp.WorldMap.Combat
{
    [RequireComponent(typeof(MapEntity), typeof(DamageableTarget))]
    public sealed class MapDamageAdapter : MonoBehaviour, IMapEffectReceiver
    {
        public HitZone Zone = HitZone.UpperChest;
        [Range(0, 5)] public int Penetration;
        public void ReceiveMapEffect(MapEffect effect)
        {
            if (effect.Kind != "damage") return;
            var target = GetComponent<DamageableTarget>();
            if (!target.Alive) return;
            Vector3 direction = effect.Impulse.sqrMagnitude > 0 ? effect.Impulse.normalized : (effect.Point - effect.Origin).normalized;
            target.ApplyHit(Zone, effect.Amount, Penetration, direction, new HitImpact(effect.Impulse, effect.Point));
        }
    }
}
