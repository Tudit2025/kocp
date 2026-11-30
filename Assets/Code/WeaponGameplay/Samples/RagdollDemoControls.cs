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
            if (target && target.Alive) target.ApplyHit(HitZone.UpperChest, target.Health + target.TorsoArmor + 1, 5, -target.transform.forward);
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
        void OnGUI()
        {
            if (!Demo || !Demo.isActiveAndEnabled || !Demo.ShowInterface) return;
            var previous = GUI.matrix; float scale = Mathf.Max(.1f, Mathf.Min(Screen.width/1440f, Screen.height/900f));
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float y = Screen.height / scale - 242;
            if (GUI.Button(new Rect(20,y,140,34),"F6  Ragdoll")) KnockDownObserved();
            if (GUI.Button(new Rect(170,y,140,34),"F7  Reset actors")) ResetActors();
            GUI.matrix = previous;
        }
    }
}
