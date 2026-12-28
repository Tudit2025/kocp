using Kocp.CharacterMotion;
using Kocp.PlayerControl;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.Networking
{
    public sealed class NetworkAnimationSource : MonoBehaviour, IAnimationStateSource
    {
        public CharacterMotor Motor;
        public GameWeaponController Weapons;
        public PlayerCommand Command;
        public AnimationInput ReadAnimationState() => new AnimationInput {
            Velocity = Motor ? Motor.Velocity : Vector3.zero, Grounded = !Motor || Motor.Grounded,
            Crouch = Motor ? Motor.Crouch : 0, Sprint = Command.Sprint ? 1 : 0,
            Aim = Command.Aiming || Command.FireHeld ? 1 : 0, Weapon = Weapons && !Weapons.Holstered ? 1 : 0,
            AimPoint = Weapons ? Weapons.EffectiveAimPoint : Command.AimPoint };
    }
}
