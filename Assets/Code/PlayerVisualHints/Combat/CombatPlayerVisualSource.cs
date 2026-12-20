using Kocp.Combat;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Combat
{
    /// <summary>The only bridge that knows combat types. Sampling also observes resets without a damage event.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.PlayerVisualHints.WeaponGameplay", "Kocp.PlayerVisualHints.WeaponGameplay", "WeaponPlayerVisualSource")]
    public sealed class CombatPlayerVisualSource : MonoBehaviour, IPlayerVisualStateSource
    {
        public Transform Actor;
        public DamageableTarget Combatant;
        public bool IsSelected = true;
        public bool ShowVitals = true;

        public bool TryGetVisualState(out PlayerVisualState state)
        {
            state = default;
            if (!isActiveAndEnabled || !Actor || !Actor.gameObject.activeInHierarchy) return false;
            PlayerVitals? vitals = ShowVitals && Combatant && Combatant.isActiveAndEnabled
                ? new PlayerVitals(Combatant.Health, Combatant.MaximumHealth, Combatant.Armor, Combatant.MaximumArmor,
                    Combatant.TemporaryArmor, Combatant.PendingDamage, Combatant.TemporaryArmorLimit)
                : (PlayerVitals?)null;
            state = new PlayerVisualState(Actor.position, IsSelected, vitals, Actor.forward);
            return true;
        }
    }
}
