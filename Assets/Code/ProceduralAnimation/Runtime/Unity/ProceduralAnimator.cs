using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public readonly struct ThrowRelease
    {
        public readonly HandSide Hand;
        public readonly Pose Pose;
        public readonly Vector3 Direction, Velocity;
        public ThrowRelease(HandSide hand, Pose pose, Vector3 direction, Vector3 velocity)
        { Hand = hand; Pose = pose; Direction = direction; Velocity = velocity; }
    }
    /// <summary>Unity lifecycle adapter. Feed it from a source component or SetInput; it never moves the actor.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ProceduralAnimator : MonoBehaviour
    {
        public HumanoidRigBinding Rig;
        public AnimationProfile Profile;
        public PhysicsGroundProbe Ground;
        public WeaponRig Weapon;
        [Tooltip("Optional component implementing IAnimationStateSource. Otherwise use SetInput.")]
        public MonoBehaviour StateSource;
        [Tooltip("Optional ICharacterPoseModifier, applied before IK writes the final pose.")]
        public MonoBehaviour PoseModifier;
        public bool AutomaticEvaluation = true;
        [Tooltip("Stable per-character seed for breathing and idle observation; independent of Unity Random.")]
        public int VariationSeed;
        ProceduralAnimationController controller;
        ICharacterPoseSink sink;
        AnimationInput input;
        bool animatorWasEnabled, ownsPose, hasPose;
        public ProceduralAnimationController Controller { get { Initialize(); return controller; } }
        public CharacterPose CurrentPose => controller?.CurrentPose;
        public AnimationInput LastInput { get; private set; }
        public bool PhysicsOwnsPose { get; private set; }
        public bool ThrowActive => controller != null && controller.ThrowActive;
        public ThrowPhase ThrowPhase => controller != null ? controller.ThrowPhase : ThrowPhase.None;
        public event Action<ThrowRelease> ThrowReleased;
        public event Action<bool> ThrowFinished;
        public event Action InteractionContact;
        public event Action InteractionCompleted;
        public event Action Fired;
        public event Action<FootPlant> FootPlanted;

        void OnEnable() { if (Application.isPlaying) Initialize(); }
        public void Initialize(IGroundProbe groundOverride = null, ICharacterPoseSink sinkOverride = null, ITwoBoneSolver solverOverride = null)
        {
            if (controller != null) return;
            if (!Rig || !Profile || (!Ground && groundOverride == null)) throw new InvalidOperationException("Assign rig, profile and ground probe.");
            if (StateSource && !(StateSource is IAnimationStateSource)) throw new InvalidOperationException("StateSource must implement IAnimationStateSource.");
            SkeletonMetrics metrics = Rig.CreateMetrics();
            controller = new ProceduralAnimationController(metrics, Profile.Settings, groundOverride ?? Ground,
                Weapon ? Weapon.ReadGrips() : WeaponGripData.Rifle, VariationSeed);
            if (Weapon)
            {
                if (Weapon.transform.parent != Rig.transform) throw new InvalidOperationException("WeaponRig must be a direct child of the character root.");
                Weapon.transform.localScale = Weapon.MatchCharacterSize ? Vector3.one * metrics.Size : Vector3.one;
                controller.SetWeaponGrips(ReadGrips(metrics));
            }
            sink = sinkOverride ?? new TransformPoseWriter(Rig, solverOverride ?? new TwoBoneIKSolver(), Weapon);
            controller.InteractionContact += () => InteractionContact?.Invoke();
            controller.InteractionCompleted += () => InteractionCompleted?.Invoke();
            if (Rig.Animator) { animatorWasEnabled = Rig.Animator.enabled; Rig.Animator.enabled = false; }
            ownsPose = true;
            input = AnimationInput.Idle(transform.position + transform.forward * 10 + transform.up * metrics.Chest.y);
        }
        public void SetInput(AnimationInput value) => input = value;
        WeaponGripData ReadGrips(SkeletonMetrics metrics)
        {
            var grips = Weapon ? Weapon.ReadGrips() : WeaponGripData.Rifle;
            if (Weapon && !Weapon.MatchCharacterSize) { grips.LeftPosition /= metrics.Size; grips.RightPosition /= metrics.Size; grips.StockPosition /= metrics.Size; }
            return grips;
        }
        public void SetWeapon(WeaponRig value)
        {
            if (value && value.transform.parent != Rig.transform) throw new InvalidOperationException("Weapon must be directly under the character root.");
            Weapon = value;
            if (controller == null) return;
            SkeletonMetrics metrics = Rig.CreateMetrics();
            if (Weapon) Weapon.transform.localScale = Weapon.MatchCharacterSize ? Vector3.one * metrics.Size : Vector3.one;
            controller.SetWeaponGrips(ReadGrips(metrics));
            if (sink is TransformPoseWriter writer) writer.SetWeapon(value);
        }
        public CharacterPose Evaluate(AnimationInput value, float dt)
        {
            if (PhysicsOwnsPose) return CurrentPose;
            Initialize();
            LastInput = value;
            var modifier = PoseModifier && PoseModifier.isActiveAndEnabled ? PoseModifier as ICharacterPoseModifier : null;
            CharacterPose pose = controller.Evaluate(Rig.Frame, value, dt, modifier);
            sink.ApplyPose(Rig.Frame, pose);
            hasPose = true;
            if (dt > 0 && value.Grounded)
            {
                if (controller.LeftFootLanded) FootPlanted?.Invoke(new FootPlant(FootSide.Left, pose.LeftFoot.Position, value));
                if (controller.RightFootLanded) FootPlanted?.Invoke(new FootPlant(FootSide.Right, pose.RightFoot.Position, value));
            }
            if (controller.ConsumeThrowRelease(out var action))
                ThrowReleased?.Invoke(new ThrowRelease(action.Hand, ReadThrowPose(action.Hand), action.Direction, value.Velocity));
            DispatchThrowFinished();
            return pose;
        }
        void LateUpdate()
        {
            if (!AutomaticEvaluation || PhysicsOwnsPose) return;
            Evaluate(StateSource is IAnimationStateSource source ? source.ReadAnimationState() : input, Time.deltaTime);
        }
        public void Fire(float strength = 1) { if (PhysicsOwnsPose) return; Controller.Fire(strength); Fired?.Invoke(); }
        public void Fire(RecoilImpulse impulse) { if (PhysicsOwnsPose) return; Controller.Fire(impulse); Fired?.Invoke(); }
        public void Hit(Vector3 direction, float strength = 1, HitRegion region = HitRegion.Torso) { if (!PhysicsOwnsPose) Controller.Hit(Rig.Frame, direction, strength, region); }
        public bool BeginInteraction(InteractionRequest request)
        {
            if (!isActiveAndEnabled || PhysicsOwnsPose) return false;
            if (PoseModifier && PoseModifier.isActiveAndEnabled && PoseModifier is IUpperBodyActionGate gate && !gate.CanBeginUpperBodyAction) return false;
            return Controller.BeginInteraction(request, Rig.Frame);
        }
        public void UpdateInteractionTarget(Pose target) => Controller.UpdateInteractionTarget(target);
        public void CancelInteraction() => Controller.CancelInteraction();
        public bool BeginThrow(ThrowRequest request)
        {
            if (!isActiveAndEnabled || PhysicsOwnsPose || ThrowActive) return false;
            if (PoseModifier && PoseModifier.isActiveAndEnabled && PoseModifier is IUpperBodyActionGate gate && !gate.CanBeginUpperBodyAction) return false;
            Initialize();
            if (!hasPose) Evaluate(input,0);
            return controller.BeginThrow(request);
        }
        public Pose ReadThrowPose(HandSide hand)
        {
            Pose value = Rig.ReadHandPose(hand);
            value.position += value.rotation * (Controller.ThrowPalmOffset * Rig.Frame.Scale);
            return value;
        }
        public void CancelThrow(bool immediate = false)
        {
            if (controller == null) return;
            controller.CancelThrow(immediate); if (immediate) DispatchThrowFinished();
        }
        void DispatchThrowFinished() { if (controller != null && controller.ConsumeThrowFinished(out bool cancelled)) ThrowFinished?.Invoke(cancelled); }
        public void ResetSimulation() { if (PhysicsOwnsPose) return; CancelThrow(true); Controller.Reset(); sink.RestorePose(); hasPose = false; }
        public void TranslateWorld(Vector3 delta)
        {
            controller?.TranslateWorld(delta);
            input.AimPoint += delta; input.LookPoint += delta;
            var last = LastInput; last.AimPoint += delta; last.LookPoint += delta; LastInput = last;
        }
        // Physics takes the current pose as-is; disabling this component normally restores the bind pose.
        public void SetPhysicsOwnership(bool value)
        {
            if (PhysicsOwnsPose == value) return;
            if (value) { Initialize(); PhysicsOwnsPose = true; CancelThrow(true); controller.CancelInteraction(); }
            else
            {
                PhysicsOwnsPose = false;
                ResetSimulation();
                if (!isActiveAndEnabled) OnDisable();
            }
        }
        void OnDisable()
        {
            if (!ownsPose || PhysicsOwnsPose) return;
            CancelThrow(true);
            sink.RestorePose();
            if (Rig.Animator) Rig.Animator.enabled = animatorWasEnabled;
            if (Weapon && Weapon.Visual) Weapon.Visual.SetActive(false);
            controller = null; sink = null; ownsPose = hasPose = false;
        }
    }
}
