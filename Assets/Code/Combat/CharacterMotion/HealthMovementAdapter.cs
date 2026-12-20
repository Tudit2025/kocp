using Kocp.CharacterMotion;
using UnityEngine;

namespace Kocp.Combat.CharacterMotion
{
    [DisallowMultipleComponent, RequireComponent(typeof(DamageableTarget), typeof(CharacterMotor))]
    public sealed class HealthMovementAdapter : MonoBehaviour, ICharacterSpeedModifier
    {
        public DamageableTarget Target;
        public CharacterMotor Motor;
        CharacterMotor registered;
        public float SpeedMultiplier => isActiveAndEnabled && Target ? Target.MovementMultiplier : 1;
        void OnEnable() => Bind();
        public void Bind()
        {
            if (!Target) Target = GetComponent<DamageableTarget>();
            if (!Motor) Motor = GetComponent<CharacterMotor>();
            if (registered == Motor) return;
            Unbind();
            if (!isActiveAndEnabled || !Motor) return;
            registered = Motor; registered.RegisterSpeedModifier(this);
        }
        void Unbind()
        { if (registered) registered.UnregisterSpeedModifier(this); registered = null; }
        void OnDisable() => Unbind();
    }
}
