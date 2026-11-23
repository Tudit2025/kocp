using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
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
        public bool AutomaticEvaluation = true;
        ProceduralAnimationController controller;
        ICharacterPoseSink sink;
        AnimationInput input;
        bool animatorWasEnabled, ownsPose;
        public ProceduralAnimationController Controller { get { Initialize(); return controller; } }
        public CharacterPose CurrentPose => controller?.CurrentPose;
        public event Action InteractionContact;
        public event Action InteractionCompleted;
        public event Action Fired;

        void OnEnable() { if (Application.isPlaying) Initialize(); }
        public void Initialize(IGroundProbe groundOverride = null, ICharacterPoseSink sinkOverride = null, ITwoBoneSolver solverOverride = null)
        {
            if (controller != null) return;
            if (!Rig || !Profile || (!Ground && groundOverride == null)) throw new InvalidOperationException("Assign rig, profile and ground probe.");
            if (StateSource && !(StateSource is IAnimationStateSource)) throw new InvalidOperationException("StateSource must implement IAnimationStateSource.");
            SkeletonMetrics metrics = Rig.CreateMetrics();
            controller = new ProceduralAnimationController(metrics, Profile.Settings, groundOverride ?? Ground,
                Weapon ? Weapon.ReadGrips() : WeaponGripData.Rifle);
            if (Weapon)
            {
                if (Weapon.transform.parent != Rig.transform) throw new InvalidOperationException("WeaponRig must be a direct child of the character root.");
                Weapon.transform.localScale = Vector3.one * metrics.Size;
            }
            sink = sinkOverride ?? new TransformPoseWriter(Rig, solverOverride ?? new TwoBoneIKSolver(), Weapon);
            controller.InteractionContact += () => InteractionContact?.Invoke();
            controller.InteractionCompleted += () => InteractionCompleted?.Invoke();
            if (Rig.Animator) { animatorWasEnabled = Rig.Animator.enabled; Rig.Animator.enabled = false; }
            ownsPose = true;
            input = AnimationInput.Idle(transform.position + transform.forward * 10 + transform.up * metrics.Chest.y);
        }
        public void SetInput(AnimationInput value) => input = value;
        public CharacterPose Evaluate(AnimationInput value, float dt)
        {
            Initialize();
            CharacterPose pose = controller.Evaluate(Rig.Frame, value, dt);
            sink.ApplyPose(Rig.Frame, pose);
            return pose;
        }
        void LateUpdate()
        {
            if (!AutomaticEvaluation) return;
            Evaluate(StateSource is IAnimationStateSource source ? source.ReadAnimationState() : input, Time.deltaTime);
        }
        public void Fire(float strength = 1) { Controller.Fire(strength); Fired?.Invoke(); }
        public bool BeginInteraction(InteractionRequest request) => Controller.BeginInteraction(request, Rig.Frame);
        public void UpdateInteractionTarget(Pose target) => Controller.UpdateInteractionTarget(target);
        public void CancelInteraction() => Controller.CancelInteraction();
        public void ResetSimulation() { Controller.Reset(); sink.RestorePose(); }
        void OnDisable()
        {
            if (!ownsPose) return;
            sink.RestorePose();
            if (Rig.Animator) Rig.Animator.enabled = animatorWasEnabled;
            if (Weapon && Weapon.Visual) Weapon.Visual.SetActive(false);
            controller = null; sink = null; ownsPose = false;
        }
    }
}
