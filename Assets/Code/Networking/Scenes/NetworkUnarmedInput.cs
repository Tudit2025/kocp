using Kocp.PlayerControl;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.Networking.Scenes
{
    public sealed class NetworkUnarmedInput : MonoBehaviour
    {
        void Update()
        {
            var world = NetworkGameWorld.Current; var owned = world ? world.Owned : null;
            if (owned == null || owned.Input || !owned.Motor || !owned.Alive) return;
            var throwing = owned.Root.GetComponent<Kocp.Throwables.Samples.ThrowableSampleInput>();
            if (throwing && throwing.enabled) return;
            var keyboard = Keyboard.current; var mouse = Mouse.current; var camera = Camera.main;
            if (keyboard == null || mouse == null || !camera) { world.Stop(); return; }
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector3 move = right * ((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0)) +
                forward * ((keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            Vector3 aim = owned.Root.transform.position + owned.Root.transform.forward * 20;
            if (Physics.Raycast(ray, out var hit, 1000)) aim = hit.point;
            else if (new Plane(Vector3.up, owned.Root.transform.position).Raycast(ray, out float distance)) aim = ray.GetPoint(distance);
            world.Submit(new PlayerCommand { Movement = Vector3.ClampMagnitude(move, 1), Facing = aim - owned.Root.transform.position,
                AimPoint = aim, Sprint = keyboard.leftShiftKey.isPressed, Crouch = keyboard.leftCtrlKey.isPressed });
            bool lab = FindFirstObjectByType<Kocp.WorldMap.Samples.MapDemoControls>(FindObjectsInactive.Include);
            if (mouse.leftButton.wasPressedThisFrame) world.SendAction(new NetworkAction { Kind = lab ? NetworkActionKind.MapLab : NetworkActionKind.Throw, Point = aim });
            if (lab)
            {
                if (keyboard.eKey.wasPressedThisFrame) world.SendAction(new NetworkAction { Kind = NetworkActionKind.MapLab, Code = 1 });
                if (keyboard.rKey.wasPressedThisFrame) world.SendAction(new NetworkAction { Kind = NetworkActionKind.MapLab, Code = 3 });
                var keys = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
                for (int i = 0; i < keys.Length; i++) if (keys[i].wasPressedThisFrame) world.SendAction(new NetworkAction { Kind = NetworkActionKind.MapLab, Code = 2, Argument = i });
            }
        }
        void OnDisable() { if (NetworkGameWorld.Current) NetworkGameWorld.Current.Stop(); }
    }
}
