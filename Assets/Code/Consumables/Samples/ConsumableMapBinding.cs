using Kocp.Consumables.Characters;
using Kocp.WorldMap;
using UnityEngine;

namespace Kocp.Consumables.Samples
{
    // Scene integration only; consumable stock and effects do not depend on the map implementation.
    public sealed class ConsumableMapBinding : MonoBehaviour
    {
        void OnEnable() => ConsumablePickup.Created += PickupCreated;
        void OnDisable() => ConsumablePickup.Created -= PickupCreated;
        void OnTransformChildrenChanged() => GetComponent<MapEntity>()?.InvalidatePresentation();
        static void PickupCreated(ConsumablePickup pickup)
        {
            if (!(pickup.Space is MapWorld world)) return;
            var entity = pickup.GetComponent<MapEntity>(); if (!entity) entity = pickup.gameObject.AddComponent<MapEntity>();
            entity.Bind(world); entity.WrapNow();
        }
    }
}
