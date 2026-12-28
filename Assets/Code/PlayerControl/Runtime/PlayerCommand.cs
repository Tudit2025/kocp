using Kocp.CharacterMotion;
using UnityEngine;

namespace Kocp.PlayerControl
{
    public struct PlayerCommand
    {
        public Vector3 Movement, Facing, AimPoint;
        public bool Sprint, Crouch, FireHeld, FirePressed, Aiming, Moving;
        public bool IsValid => CharacterMotionState.Finite(Movement) && CharacterMotionState.Finite(Facing) &&
            CharacterMotionState.Finite(AimPoint) && Movement.sqrMagnitude <= 1.001f &&
            float.IsFinite(Facing.sqrMagnitude) && float.IsFinite(AimPoint.sqrMagnitude);
    }

    public enum PlayerAction { Reload, ToggleHolster, PreviousWeapon, EquipWeapon, Pickup, RefillTrainingAmmo, ResetTrainingTargets }

    /// <summary>Input submits intent; the selected authority decides whether to execute it.</summary>
    public interface IPlayerCommandSink
    {
        bool UsesLocalAimResolver { get; }
        void Submit(PlayerCommand command);
        bool Request(PlayerAction action, int argument = 0);
        void Stop();
    }
}
