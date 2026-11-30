using Kocp.AI.Characters;
using Kocp.SceneReview;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.AI.ParkDemo
{
    public sealed class ParkAiEncounter : MonoBehaviour
    {
        public ParkVisualReview Review;
        public AiBrain[] Guards = new AiBrain[0];
        public bool ShowStatus = true;
        Vector3[] spawns;
        Quaternion[] rotations;
        void Start()
        {
            spawns = new Vector3[Guards.Length]; rotations = new Quaternion[Guards.Length];
            for (int i = 0; i < Guards.Length; i++)
            { spawns[i] = Guards[i].transform.position; rotations[i] = Guards[i].transform.rotation; }
        }
        void Update()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f8Key.wasPressedThisFrame) ResetEncounter();
                if (Keyboard.current.f9Key.wasPressedThisFrame)
                    foreach (var brain in Guards) if (brain) brain.ShowDebug = !brain.ShowDebug;
            }
            if (Review && Review.View)
                foreach (var brain in Guards)
                    if (brain && brain.ActorSource is CharacterAiAdapter adapter && adapter.Weapons)
                        adapter.Weapons.AimPlaneNormal = -Review.View.transform.forward;
        }
        public void ResetEncounter()
        {
            if (spawns == null) return;
            foreach (var brain in Guards) if (brain) brain.enabled = false;
            if (Review && Review.Player)
            {
                Review.Player.Weapons.Combatant.ResetTarget(); Review.ResetPlayer();
                Review.Player.Weapons.State.RefillReserve(Review.Player.Weapons.State.Definition.capacity * 3);
            }
            for (int i = 0; i < Guards.Length; i++)
            {
                var brain = Guards[i]; if (!brain) continue;
                var adapter = (CharacterAiAdapter)brain.ActorSource;
                adapter.Weapons.Combatant.ResetTarget();
                var controller = adapter.Root.GetComponent<CharacterController>();
                controller.enabled = false; adapter.Root.SetPositionAndRotation(spawns[i], rotations[i]); controller.enabled = true;
                adapter.Weapons.State.RefillReserve(adapter.Weapons.State.Definition.capacity * 3);
                brain.enabled = true;
            }
        }
        void OnGUI()
        {
            if (!ShowStatus || (Review && !Review.ShowHelp)) return;
            int alive = 0; foreach (var brain in Guards) if (brain && brain.Actor != null && brain.Actor.Alive) alive++;
            GUI.Box(new Rect(16, 16, 390, 55), "PARK ENCOUNTER  |  Guards " + alive + " / " + Guards.Length +
                "\nF8 Reset encounter    F9 AI states    Use walls to break sight");
        }
    }
}
