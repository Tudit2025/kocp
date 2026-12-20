using Kocp.Combat.ProceduralAnimation;
using Kocp.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.WeaponGameplay.Samples
{
    // Runs on the scene director, so the reset key remains usable while actor input is suspended.
    public sealed class RagdollDemoControls : MonoBehaviour
    {
        public WeaponInteractionDemo Demo;
        public void KnockDownObserved()
        {
            var target = Demo && Demo.Observed ? Demo.Observed.Combatant : null;
            if (target && target.Alive) target.ApplyHit(HitZone.UpperChest, target.Health + target.Armor + 1, 5, -target.transform.forward);
        }
        public void ResetActors()
        {
            foreach (var adapter in FindObjectsByType<RagdollDamageAdapter>(FindObjectsSortMode.None))
                if (adapter.Target) adapter.Target.ResetTarget();
        }
        void Update()
        {
            if (!Demo || !Demo.isActiveAndEnabled || !Demo.KeyboardControls || Keyboard.current == null) return;
            if (Keyboard.current.f6Key.wasPressedThisFrame) KnockDownObserved();
            if (Keyboard.current.f7Key.wasPressedThisFrame) ResetActors();
        }
    }
}
