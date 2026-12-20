using Kocp.CharacterMotion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.ProceduralAnimation.Samples
{
    [DefaultExecutionOrder(-300)]
    public sealed class TacticalDemoInput : MonoBehaviour, IAnimationStateSource, ICharacterCommandSource
    {
        public CharacterMotor Motor;
        public CharacterMotor ControlledMotor => Motor;
        public ProceduralAnimator Animation;
        public Camera Camera;
        public InteractionTarget[] Targets;
        bool armed = true, aiming, running, looking;
        Vector3 aimPoint;
        float shotTimer, noticeTimer;
        string notice;
        InteractionTarget activeTarget;
        void OnEnable() { Animation.InteractionContact += Contact; Animation.InteractionCompleted += Complete; }
        void OnDisable() { if (Animation) { Animation.InteractionContact -= Contact; Animation.InteractionCompleted -= Complete; } }
        void Contact() { if (activeTarget) { activeTarget.Contact(); notice = "Interaction contact"; noticeTimer = 1.5f; } }
        void Complete() { activeTarget = null; }
        void Update()
        {
            Keyboard keyboard = Keyboard.current; Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null || !Camera) return;
            Vector3 forward = Vector3.ProjectOnPlane(Camera.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 move = right * ((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0)) +
                forward * ((keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            running = keyboard.leftShiftKey.isPressed;
            bool crouch = keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed;
            if (keyboard.tabKey.wasPressedThisFrame) armed = !armed;
            if (keyboard.bKey.wasPressedThisFrame) DemoPresentation.DetailsEnabled = !DemoPresentation.DetailsEnabled;
            looking = keyboard.lKey.isPressed;
            aiming = armed && (mouse.rightButton.isPressed || mouse.leftButton.isPressed);
            Ray ray = Camera.ScreenPointToRay(mouse.position.ReadValue());
            float aimHeight = Mathf.Lerp(1.3f, .95f, Motor.Crouch);
            Plane plane = new Plane(Vector3.up, transform.position + Vector3.up * aimHeight);
            if (plane.Raycast(ray, out float distance)) aimPoint = ray.GetPoint(distance);
            running &= !aiming && !crouch && move.sqrMagnitude > .001f;
            Motor.SetCommand(move, CharacterMotor.ResolveFacing(move, aimPoint - transform.position, running), running, crouch);
            shotTimer -= Time.deltaTime; noticeTimer -= Time.deltaTime;
            if (armed && mouse.leftButton.isPressed && shotTimer <= 0 && Animation.Controller.InteractionPhase == InteractionPhase.None)
            { Animation.Fire(); shotTimer = .13f; }
            if (keyboard.eKey.wasPressedThisFrame && !activeTarget) Interact();
            if (activeTarget) Animation.UpdateInteractionTarget(activeTarget.TargetPose);
        }
        void Interact()
        {
            foreach (InteractionTarget target in Targets)
            {
                if (!target || !Animation.BeginInteraction(target.Request)) continue;
                activeTarget = target; notice = "Reaching..."; noticeTimer = 1.5f; return;
            }
            notice = "Move within arm reach of the orange console"; noticeTimer = 2;
        }
        public AnimationInput ReadAnimationState() => new AnimationInput { Velocity = Motor.Velocity, Grounded = Motor.Grounded,
            Crouch = Motor.Crouch, Sprint = running ? 1 : 0, Aim = aiming ? 1 : 0, Weapon = armed ? 1 : 0, AimPoint = aimPoint,
            LookPoint = aimPoint, LookWeight = looking ? 1 : 0, SuppressDetails = !DemoPresentation.DetailsEnabled };
        void OnGUI()
        {
            GUI.Box(new Rect(16, 16, 570, 122), "PROCEDURAL TACTICAL ANIMATION / Prototype 02");
            GUI.Label(new Rect(30, 42, 490, 24), "WASD move  |  Shift run  |  Ctrl / C crouch  |  Mouse aim");
            GUI.Label(new Rect(30, 64, 490, 24), "RMB aim  |  LMB fire  |  Tab holster  |  E interact");
            GUI.Label(new Rect(30, 86, 490, 24), "Back row: six autonomous examples using the same animation core");
            GUI.Label(new Rect(30, 108, 550, 24), "Hold L: independent look  |  B: details " + (DemoPresentation.DetailsEnabled ? "ON" : "OFF"));
            if (noticeTimer > 0) GUI.Label(new Rect(20, Screen.height - 42, 700, 30), notice);
        }
    }
}
