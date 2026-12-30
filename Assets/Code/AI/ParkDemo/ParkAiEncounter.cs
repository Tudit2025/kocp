using Kocp.AI.Characters;
using Kocp.SceneReview;
using Kocp.PlayerVisualHints.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.AI.ParkDemo
{
    [DefaultExecutionOrder(-300)]
    public sealed class ParkAiEncounter : MonoBehaviour
    {
        public ParkVisualReview Review;
        public AiBrain[] Guards = new AiBrain[0];
        public bool ShowStatus = true;
        Vector3[] spawns;
        Quaternion[] rotations;
        ScreenSpaceVisionHint playerVision;
        void Start()
        {
            spawns = new Vector3[Guards.Length]; rotations = new Quaternion[Guards.Length];
            for (int i = 0; i < Guards.Length; i++)
            { spawns[i] = Guards[i].transform.position; rotations[i] = Guards[i].transform.rotation; }
        }
        void Update()
        {
            SyncVisionSettings();
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f8Key.wasPressedThisFrame) ResetEncounter();
                if (Keyboard.current.f9Key.wasPressedThisFrame)
                    foreach (var brain in Guards) if (brain) brain.ShowDebug = !brain.ShowDebug;
            }
        }
        public void SyncVisionSettings()
        {
            if (!Review || !Review.VisualHints) return;
            if (!playerVision) playerVision = Review.VisualHints.GetComponent<ScreenSpaceVisionHint>();
            if (!playerVision) return;
            foreach (var brain in Guards)
            {
                if (!brain) continue;
                var sight = brain.GetComponent<AiPerception>();
                if (!sight) continue;
                sight.ViewAngle = Mathf.Clamp(playerVision.ViewAngle, 1, 360);
                sight.EyeHeight = Mathf.Max(0, playerVision.EyeHeight);
                // Sync base distances only; each guard keeps its authored ViewDistanceRatio.
                sight.RearViewDistance = Mathf.Max(0, playerVision.RearViewDistance);
                sight.ViewDistance = playerVision.DistanceAt(brain.Actor != null ? brain.Actor.Position : brain.transform.position);
                sight.OcclusionMask = playerVision.OccluderLayers;
            }
        }
        public void ResetEncounter()
        {
            if (Review && Review.Player && !Review.Player.TrainingCommandsAllowed) return;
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
