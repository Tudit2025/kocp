using System;
using Kocp.Networking.FishNet;
using Kocp.PlayerControl;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.Networking.Samples
{
    public sealed class NetworkMovementSample : MonoBehaviour
    {
        public FishNetSession Session;
        bool smoke;
        SessionMode mode;
        float started;
        bool sawTwoMoving, sawOwned;
        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            smoke = Array.IndexOf(args, "-kocpSmoke") >= 0;
            int portIndex = Array.IndexOf(args, "-kocpPort");
            if (portIndex >= 0 && portIndex + 1 < args.Length && ushort.TryParse(args[portIndex + 1], out var port)) Session.Port = port;
            int index = Array.IndexOf(args, "-kocpMode");
            if (index < 0 || index + 1 >= args.Length || !Enum.TryParse(args[index + 1], true, out mode)) return;
            if (!Session.StartSession(mode)) { Debug.LogError("KOCP_NETWORK_START_FAILED"); Application.Quit(2); }
            started = Time.realtimeSinceStartup;
        }
        void Update()
        {
            var actors = FindObjectsByType<FishNetMotor>(FindObjectsSortMode.None);
            var keyboard = Keyboard.current;
            Vector3 move = smoke ? Vector3.forward : keyboard == null ? Vector3.zero : new Vector3(
                (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), 0,
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            foreach (var actor in actors)
                if (actor.IsOwner) actor.SubmitMovement(new PlayerCommand { Movement = Vector3.ClampMagnitude(move, 1), Facing = move,
                    Sprint = keyboard != null && keyboard.leftShiftKey.isPressed, Crouch = keyboard != null && keyboard.leftCtrlKey.isPressed });
            if (!smoke) return;
            float elapsed = Time.realtimeSinceStartup - started;
            bool server = mode == SessionMode.Server;
            int moved = 0, owned = 0;
            foreach (var actor in actors)
            { if (actor.transform.position.z > 2) moved++; if (actor.IsOwner) owned++; }
            sawTwoMoving |= actors.Length >= 2 && moved >= 2;
            sawOwned |= owned == 1;
            if (elapsed < (mode == SessionMode.Client ? 14 : 22)) return;
            bool pass = sawTwoMoving && (server || sawOwned);
            Debug.Log($"KOCP_NETWORK_SMOKE {(pass ? "PASS" : "FAIL")} mode={mode} actors={actors.Length} moved={moved} owned={owned} observedTwoMoving={sawTwoMoving}");
            Application.Quit(pass ? 0 : 3);
            enabled = false;
        }
        void OnGUI()
        {
            if (smoke) return;
            if (GUI.Button(new Rect(16, 16, 120, 32), "Start host")) Session.StartSession(SessionMode.Host);
            if (GUI.Button(new Rect(144, 16, 120, 32), "Connect")) Session.StartSession(SessionMode.Client);
            if (GUI.Button(new Rect(272, 16, 120, 32), "Start server")) Session.StartSession(SessionMode.Server);
            if (GUI.Button(new Rect(400, 16, 120, 32), "Disconnect")) Session.StopSession();
            GUI.Label(new Rect(16, 54, 600, 28), "WASD move | Shift run | Ctrl crouch | Locomotion integration sample");
        }
    }
}
