using UnityEngine;

namespace Kocp.ProceduralAnimation.Samples
{
    public enum ShowcaseAction { Walk, Run, Shoot, Crouch, CrouchMove, Interact }
    [DefaultExecutionOrder(-100)]
    public sealed class ActionShowcase : MonoBehaviour, IAnimationStateSource
    {
        public ShowcaseAction Action;
        public ProceduralAnimator Animation;
        public Camera Camera;
        Vector3 start;
        float time, shotTimer, interactionTimer;
        AnimationInput input;
        void Start() { start = transform.position; }
        void Update()
        {
            float dt = Time.deltaTime; time += dt; shotTimer -= dt; interactionTimer -= dt;
            float speed = Action == ShowcaseAction.Walk ? 1.25f : Action == ShowcaseAction.Run ? 2.8f : Action == ShowcaseAction.CrouchMove ? .65f : 0;
            transform.position += transform.forward * (speed * dt);
            if (Vector3.Distance(start, transform.position) > 3.2f) { transform.position = start; Animation.ResetSimulation(); }
            input = new AnimationInput { Velocity = transform.forward * speed, Grounded = true,
                Crouch = Action == ShowcaseAction.Crouch || Action == ShowcaseAction.CrouchMove ? 1 : 0,
                Sprint = Action == ShowcaseAction.Run ? 1 : 0,
                Weapon = Action == ShowcaseAction.Interact || Action == ShowcaseAction.Walk || (Action == ShowcaseAction.Run && time % 10 < 5) ? 0 : 1,
                Aim = Action == ShowcaseAction.Shoot ? 1 : 0,
                AimPoint = transform.position + transform.forward * 12 + Vector3.up * 1.2f,
                LookPoint = transform.TransformPoint(new Vector3(Mathf.Sin(time * .7f) * 4, 1.5f, 5)),
                LookWeight = Action == ShowcaseAction.Crouch ? 1 : 0, SuppressDetails = !DemoPresentation.DetailsEnabled };
            if (Action == ShowcaseAction.Shoot && shotTimer <= 0) { Animation.Fire(); shotTimer = time % 2 < .7f ? .14f : .8f; }
            if (Action == ShowcaseAction.Interact && interactionTimer <= 0)
            {
                Animation.BeginInteraction(new InteractionRequest(HandSide.Left,
                    new Pose(transform.TransformPoint(new Vector3(.22f, 1.18f, .36f)), transform.rotation * Quaternion.Euler(0, -90, 0))));
                interactionTimer = 1.8f;
            }
        }
        public AnimationInput ReadAnimationState() => input;
        void OnGUI()
        {
            if (!Camera) return;
            Vector3 p = Camera.WorldToScreenPoint(start + Vector3.up * 2);
            if (p.z > 0) GUI.Label(new Rect(p.x - 55, Screen.height - p.y, 115, 22), Action.ToString());
        }
    }
}
