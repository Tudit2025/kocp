using Kocp.CharacterMotion;
using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.ProceduralAnimation;
using Kocp.Throwables.Animation;

namespace Kocp.Throwables.Samples
{
    // Commands only. Movement uses the shared motor; all throw motion belongs to ProceduralAnimation.
    [DefaultExecutionOrder(-300), RequireComponent(typeof(CharacterMotor))]
    public sealed class ThrowableSampleInput : MonoBehaviour, IAnimationStateSource, IThrowableAimSource, ICharacterCommandSource
    {
        public ThrowableLauncher Launcher;
        public ProceduralThrowAdapter AnimatedThrow;
        public CharacterMotor Motor;
        public CharacterMotor ControlledMotor => Motor;
        public Camera ViewCamera;
        public bool ControlsEnabled = true;
        public System.Action<Vector3, Vector3, bool, bool> SubmitMovement;
        public System.Func<int, bool> RequestRemote;
        public ThrowableSampleTarget[] Targets = new ThrowableSampleTarget[0];
        public ThrowableProjectile ContactPrefab;
        Vector3 direction = Vector3.forward;
        bool running;
        bool aimAvailable, focused = true;
        string status = "LMB starts a throw. Projectile releases from the animated hand.";

        void Awake() { if (!Motor) Motor = GetComponent<CharacterMotor>(); }
        void Start() { if (!ViewCamera) ViewCamera = Camera.main; }
        void Update()
        {
            var keyboard = Keyboard.current; var mouse = Mouse.current;
            if (!focused || !ControlsEnabled || !Launcher || !AnimatedThrow || !ViewCamera || keyboard == null || mouse == null)
            { aimAvailable = false; if (Motor) Motor.SetCommand(Vector3.zero,transform.forward,false,false); return; }
            Vector3 right = Vector3.ProjectOnPlane(ViewCamera.transform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector3 move = right * ((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0)) +
                           forward * ((keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            Ray ray = ViewCamera.ScreenPointToRay(mouse.position.ReadValue());
            // Ground plane keeps throw elevation independent of whichever target is under the cursor.
            var plane = new Plane(Vector3.up, transform.position);
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 aim = Vector3.ProjectOnPlane(ray.GetPoint(distance) - transform.position, Vector3.up);
                if (aim.sqrMagnitude > .001f && !AnimatedThrow.Busy) direction = aim.normalized;
            }
            bool crouch = keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed;
            running = keyboard.leftShiftKey.isPressed && !crouch && move.sqrMagnitude > .001f;
            if (SubmitMovement != null) SubmitMovement(move,direction,running,crouch); else Motor.SetCommand(move,direction,running,crouch);
            if (keyboard.rKey.wasPressedThisFrame) { if (RequestRemote != null) RequestRemote(1); else { Launcher.Initialize(); Launcher.Session.Refill(6); } status = "Range supply requested"; }
            if (keyboard.tKey.wasPressedThisFrame) { if (RequestRemote != null) RequestRemote(2); else foreach (var target in Targets) if (target) target.ResetHealth(); }
            if (keyboard.vKey.wasPressedThisFrame && !AnimatedThrow.Busy)
            {
                if (RequestRemote != null) { RequestRemote(3); return; }
                var spawner = GetComponent<RigidbodyThrowableSpawner>();
                if (spawner)
                {
                    var settings = spawner.NextTriggerSettings ?? spawner.Prefab.LaunchSettings;
                    spawner.NextTriggerSettings = settings.Trigger == Kocp.Projectiles.ProjectileTrigger.Timer ?
                        Kocp.Projectiles.ProjectileLaunchSettings.Contact() : Kocp.Projectiles.ProjectileLaunchSettings.Timed();
                    status = "Next instance: " + spawner.NextTriggerSettings.Value.Trigger;
                }
            }
            bool overHud = mouse.position.ReadValue().x < 620 && mouse.position.ReadValue().y > Screen.height - 125;
            if (!overHud && mouse.leftButton.wasPressedThisFrame)
                status = (RequestRemote != null ? RequestRemote(0) : AnimatedThrow.TryThrow(direction)) ? "Throw requested. Fuse starts at hand release." : "Cannot throw: busy, empty or cooling down.";
            aimAvailable = !overHud;
        }

        public bool TryGetThrowAim(out ThrowableAim aim)
        {
            aim = default;
            if (!isActiveAndEnabled || !ControlsEnabled || !focused || !aimAvailable || !Motor || !AnimatedThrow ||
                !AnimatedThrow.isActiveAndEnabled || AnimatedThrow.Busy || !AnimatedThrow.Animation ||
                !AnimatedThrow.Animation.isActiveAndEnabled || AnimatedThrow.Animation.PhysicsOwnsPose) return false;
            aim = new ThrowableAim(AnimatedThrow.Animation.ReadThrowPose(AnimatedThrow.Hand).position, direction, Motor.Velocity);
            return true;
        }
        public AnimationInput ReadAnimationState() => new AnimationInput { Velocity = Motor.Velocity, Grounded = Motor.Grounded,
            Crouch = Motor.Crouch, Sprint = running ? 1 : 0, AimPoint = transform.position + direction * 10 + Vector3.up * 1.3f };
        void OnDisable() { aimAvailable = running = false; if (SubmitMovement != null) SubmitMovement(Vector3.zero,transform.forward,false,false); else if (Motor) Motor.SetCommand(Vector3.zero,transform.forward,false,false); }
        void OnApplicationFocus(bool value) { focused = value; if (!value) aimAvailable = false; }
        void OnGUI()
        {
            if (!Launcher || Launcher.Session == null) return;
            GUI.Box(new Rect(16, 16, 590, 104), "KOCP / THROWABLE TEMPLATE");
            GUI.Label(new Rect(28, 39, 565, 22), "WASD move | Ctrl kneel | LMB throw | V fuse mode | R +6 | T reset");
            var session = Launcher.Session;
            GUI.Label(new Rect(28, 63, 565, 22), $"Stock {session.Remaining}     Cooldown {session.CooldownRemaining:F1}s");
            GUI.Label(new Rect(28, 87, 565, 22), AnimatedThrow && AnimatedThrow.Busy ? "Throw: " + AnimatedThrow.Animation.ThrowPhase : status);
        }
    }
}
