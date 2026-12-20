using UnityEngine;

namespace Kocp.Consumables
{
    [CreateAssetMenu(menuName = "KOCP/Consumables/Catalog")]
    public sealed class ConsumableCatalog : ScriptableObject
    {
        public ConsumableDefinition[] Items = new ConsumableDefinition[0];
        public Kocp.Throwables.ThrowableDefinition ThrowSettings;
        public ConsumableDefinition Find(string id) => System.Array.Find(Items, item => item && item.Id == id);
        public static ConsumableCatalog Load() => Resources.Load<ConsumableCatalog>("Consumables/Catalog");
    }
}
