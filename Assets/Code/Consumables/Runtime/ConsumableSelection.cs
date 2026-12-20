using Kocp.Health;

namespace Kocp.Consumables
{
    public static class ConsumableSelection
    {
        // Catalog order is the explicit, stable tie/fallback order. Debt and extra armor do not alter the ratios.
        public static ConsumableDefinition Medical(ConsumableCatalog catalog, ConsumableInventory inventory, HealthSnapshot vitals)
        {
            if (!catalog || !vitals.Alive) return null;
            if (vitals.Statuses.Bleeding > 0 || vitals.Statuses.Poison > 0)
                foreach (var item in catalog.Items) if (item.Kind == ConsumableKind.Cleanse && inventory.Count(item) > 0) return item;
            float health = vitals.Health / vitals.MaximumHealth;
            float armor = vitals.MaximumArmor > 0 ? vitals.Armor / vitals.MaximumArmor : 1;
            bool preferArmor = armor < health;
            for (int pass = 0; pass < 2; pass++)
                foreach (var item in catalog.Items)
                    if (!item.IsThrowable && item.IsArmor == (pass == 0 ? preferArmor : !preferArmor) &&
                        (item.IsArmor ? armor < 1 : health < 1) && inventory.Count(item) > 0 && CanUse(item, vitals)) return item;
            return null;
        }
        public static ConsumableDefinition Throwable(ConsumableCatalog catalog, ConsumableInventory inventory)
        {
            if (catalog) foreach (var item in catalog.Items) if (item.IsThrowable && inventory.Count(item) > 0) return item;
            return null;
        }
        public static bool CanUse(ConsumableDefinition item, HealthSnapshot vitals)
        {
            if (!item || !vitals.Alive) return false;
            switch (item.Kind)
            {
                case ConsumableKind.ArmorRepair: return vitals.MaximumArmor > vitals.Armor;
                case ConsumableKind.ArmorPlating: return vitals.TemporaryArmor < item.Amount;
                case ConsumableKind.FirstAid: case ConsumableKind.Recovery: return vitals.Health < vitals.MaximumHealth;
                case ConsumableKind.Adrenaline: return vitals.DeferralCooldown <= 0;
                default: return true;
            }
        }
    }
}
