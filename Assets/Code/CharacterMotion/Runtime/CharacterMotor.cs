using UnityEngine;
using System.Collections.Generic;

namespace Kocp.CharacterMotion
{
    // Owns physical character movement. Player, AI and samples submit the same movement commands.
    [DefaultExecutionOrder(-200), RequireComponent(typeof(CharacterController))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.ProceduralAnimation.Samples", "Kocp.ProceduralAnimation.Samples", "CharacterMotor")]
    public sealed class CharacterMotor : MonoBehaviour
    {
        public float WalkSpeed = 1.5f, RunSpeed = 4.2f, CrouchSpeed = .65f;
        [Min(.01f), Tooltip("Horizontal speed gained per second while moving toward the requested velocity.")]
        public float Acceleration = 8;
        [Min(.01f), Tooltip("Horizontal speed lost per second when releasing movement or slowing down.")]
        public float Deceleration = 7;
        [Min(.01f), Tooltip("Velocity change per second while steering or reversing. Lower values retain more momentum.")]
        public float TurnAcceleration = 10;
        public float StandingHeight = 1.8f, CrouchedHeight = 1.45f, TurnSpeed = 540;
        public LayerMask Obstructions = ~0;
        public Vector3 Velocity { get; private set; }
        public float Crouch { get; private set; }
        public bool Grounded { get; private set; }
        CharacterController capsule;
        Vector3 direction, facing, horizontalVelocity;
        bool sprint, crouch;
        float vertical;
        readonly Collider[] overlaps = new Collider[24];
        readonly List<ICharacterSpeedModifier> speedModifiers = new List<ICharacterSpeedModifier>();
        public float SpeedMultiplier
        {
            get
            {
                float result = 1;
                foreach (var modifier in speedModifiers)
                {
                    float value = modifier.SpeedMultiplier;
                    if (float.IsFinite(value) && value >= 0) result *= value;
                }
                return result;
            }
        }
        public void RegisterSpeedModifier(ICharacterSpeedModifier modifier)
        { if (modifier != null && !speedModifiers.Contains(modifier)) speedModifiers.Add(modifier); }
        public void UnregisterSpeedModifier(ICharacterSpeedModifier modifier) => speedModifiers.Remove(modifier);
        public float Speed(bool run, bool duck) => (duck ? CrouchSpeed : run ? RunSpeed : WalkSpeed) * SpeedMultiplier;
        public static Vector3 ResolveFacing(Vector3 movement, Vector3 aimDirection, bool running) =>
            running && movement.sqrMagnitude > .001f ? movement : aimDirection;
        public void SetCommand(Vector3 movement, Vector3 facingDirection, bool run, bool duck)
        { direction = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(movement, Vector3.up), 1); facing = facingDirection; sprint = run; crouch = duck; }
        void Awake() { capsule = GetComponent<CharacterController>(); }
        void OnDisable() { Stop(); }
        // Teleports and lifecycle resets must not carry momentum into the new position.
        public void Stop()
        { direction = horizontalVelocity = Vector3.zero; facing = transform.forward; sprint = crouch = false; vertical = 0; Velocity = Vector3.zero; }
        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            bool duck = crouch || (Crouch > .01f && !CanStand());
            Crouch = Mathf.MoveTowards(Crouch, duck ? 1 : 0, dt * 4);
            capsule.height = Mathf.Lerp(StandingHeight, CrouchedHeight, Crouch);
            capsule.center = Vector3.up * capsule.height * .5f;
            float speed = Mathf.Lerp(sprint ? RunSpeed : WalkSpeed, CrouchSpeed, Crouch) * SpeedMultiplier;
            Vector3 targetVelocity = direction * speed;
            bool steering = targetVelocity.sqrMagnitude > .001f && horizontalVelocity.sqrMagnitude > .001f &&
                Vector3.Dot(horizontalVelocity.normalized, targetVelocity.normalized) < .99f;
            float response = steering ? TurnAcceleration :
                targetVelocity.sqrMagnitude < horizontalVelocity.sqrMagnitude ? Deceleration : Acceleration;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, Mathf.Max(.01f, response) * dt);
            if (capsule.isGrounded && vertical < 0) vertical = -2;
            vertical = Mathf.Max(vertical - 20 * dt, -30);
            Vector3 previous = transform.position;
            CollisionFlags collisions = capsule.Move((horizontalVelocity + Vector3.up * vertical) * dt);
            Velocity = (transform.position - previous) / dt;
            // Keep only motion allowed by collisions, so pushing into a wall cannot bank momentum.
            horizontalVelocity = Vector3.ProjectOnPlane(Velocity, Vector3.up);
            Grounded = (collisions & CollisionFlags.Below) != 0 || capsule.isGrounded;
            Vector3 look = Vector3.ProjectOnPlane(facing, Vector3.up);
            if (look.sqrMagnitude > .001f) transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(look), TurnSpeed * dt);
        }
        bool CanStand()
        {
            float radius = capsule.radius * .94f;
            int count = Physics.OverlapCapsuleNonAlloc(transform.position + Vector3.up * (capsule.height - radius),
                transform.position + Vector3.up * (StandingHeight - radius), radius, overlaps, Obstructions, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++) if (!overlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }
    }
}
