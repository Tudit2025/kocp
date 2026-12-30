using Kocp.CharacterMotion;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.PlayerControl
{
    /// <summary>Training/local authority adapter. Also executes validated server requests.</summary>
    public sealed class LocalPlayerCommandSink : IPlayerCommandSink
    {
        readonly WeaponGameInput source;
        readonly bool allowTraining;
        public bool UsesLocalAimResolver => allowTraining;
        public LocalPlayerCommandSink(WeaponGameInput source, bool allowTraining = true)
        { this.source = source; this.allowTraining = allowTraining; }

        public void Submit(PlayerCommand command)
        {
            if (!source.GroundCommandsAllowed) { Stop(); return; }
            if (!command.IsValid) return;
            if (source.Motor) source.Motor.SetCommand(command.Movement, command.Facing, command.Sprint, command.Crouch);
            if (!source.Weapons) return;
            source.Weapons.SetCommand(command.FireHeld, command.FirePressed, command.Sprint, command.AimPoint, command.Aiming, command.Moving);
            source.Weapons.Runtime.DiagnosticRole = "player";
        }
        public bool Request(PlayerAction action, int argument = 0)
        {
            if (!source.GroundCommandsAllowed) return false;
            var weapons = source.Weapons;
            if (!weapons || (weapons.Combatant && !weapons.Combatant.Alive)) return false;
            switch (action)
            {
                case PlayerAction.Reload: return weapons.RequestReload();
                case PlayerAction.ToggleHolster: weapons.ToggleHolster(); return true;
                case PlayerAction.PreviousWeapon: weapons.CycleWeapon(-1); return true;
                case PlayerAction.EquipWeapon:
                    if (!weapons.Catalog || argument < 0 || argument >= weapons.Catalog.weapons.Length) return false;
                    weapons.RequestEquip(argument); return true;
                case PlayerAction.Pickup:
                    WeaponPickup nearest = null; float distance = 1.8f;
                    foreach (var pickup in source.Pickups)
                    {
                        if (!pickup) continue;
                        float candidate = Vector3.Distance(source.transform.position, pickup.transform.position);
                        if (candidate < distance) { nearest = pickup; distance = candidate; }
                    }
                    return nearest && nearest.TryEquip(weapons);
                case PlayerAction.RefillTrainingAmmo:
                    if (!allowTraining || !source.TrainingCommandsAllowed) return false;
                    weapons.Initialize(); weapons.State.RefillReserve(weapons.State.Definition.capacity * 3); return true;
                case PlayerAction.ResetTrainingTargets:
                    if (!allowTraining || !source.TrainingCommandsAllowed) return false;
                    foreach (var target in source.Targets) if (target) target.ResetTarget();
                    return true;
                default: return false;
            }
        }
        public void Stop()
        {
            if (source.Weapons && source.Weapons.Runtime != null)
            { source.Weapons.ClearCommand(); source.Weapons.Runtime.SetCommand(false, false, false, source.Weapons.InputAimPoint); }
            if (source.Motor) source.Motor.SetCommand(Vector3.zero, source.transform.forward, false, false);
        }
    }
}
