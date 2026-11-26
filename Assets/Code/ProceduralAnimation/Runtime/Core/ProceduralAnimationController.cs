using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>
    /// State-in / pose-out facade. No GameObjects, input devices, physics queries, movement or bone-name lookup.
    /// Each instance owns its simulation state. The returned pose is reused; consume it before the next Evaluate.
    /// </summary>
    public sealed class ProceduralAnimationController
    {
        readonly SkeletonMetrics metrics;
        readonly AnimationSettings settings;
        WeaponGripData grips;
        readonly GaitPlanner gait;
        readonly BodyPoseModel body = new BodyPoseModel();
        readonly UpperBodyModel upper = new UpperBodyModel();
        readonly RecoilModel recoil = new RecoilModel();
        readonly InteractionModel interaction = new InteractionModel();
        readonly MotionContext motion = new MotionContext();
        readonly LookPoseModel look = new LookPoseModel();
        readonly SecondaryMotionModel secondary;
        readonly KneelingPoseModel kneeling;
        readonly CharacterPose pose = new CharacterPose();
        float crouch, aim, sprint;
        public CharacterPose CurrentPose => pose;
        public void SetWeaponGrips(WeaponGripData value) => grips = value;
        public InteractionPhase InteractionPhase => interaction.Phase;
        public event Action InteractionContact { add => interaction.Contact += value; remove => interaction.Contact -= value; }
        public event Action InteractionCompleted { add => interaction.Completed += value; remove => interaction.Completed -= value; }

        public ProceduralAnimationController(SkeletonMetrics metrics, AnimationSettings settings, IGroundProbe ground, WeaponGripData grips, int variationSeed = 0)
        {
            this.metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
            this.settings = (settings ?? throw new ArgumentNullException(nameof(settings))).CopyValidated();
            this.grips = grips;
            secondary = new SecondaryMotionModel(variationSeed);
            gait = new GaitPlanner(metrics, this.settings, ground ?? throw new ArgumentNullException(nameof(ground)));
            kneeling = new KneelingPoseModel(metrics, this.settings, ground);
        }
        public CharacterPose Evaluate(CharacterFrame frame, AnimationInput input, float deltaTime)
        {
            if (!float.IsFinite(deltaTime) || deltaTime < 0 || !AnimationMath.Finite(input.Velocity) || !AnimationMath.Finite(input.AimPoint) ||
                !float.IsFinite(input.Crouch) || !float.IsFinite(input.Sprint) || !float.IsFinite(input.Aim) || !float.IsFinite(input.Weapon) ||
                !float.IsFinite(input.LookWeight) || !AnimationMath.Finite(input.LookPoint))
                throw new ArgumentException("Animation input must be finite and time cannot go backwards.");
            // Prevent a large suspended-frame delta from advancing multiple gait cycles in one pose.
            float dt = Mathf.Min(deltaTime, .1f);
            crouch = AnimationMath.Damp(crouch, Mathf.Clamp01(input.Crouch), settings.StanceResponse, dt);
            aim = AnimationMath.Damp(aim, Mathf.Clamp01(input.Aim), settings.AimResponse, dt);
            sprint = AnimationMath.Damp(sprint, Mathf.Clamp01(input.Sprint), settings.StanceResponse, dt);
            input.Crouch = crouch; input.Aim = aim;
            input.Sprint = sprint; input.Weapon = Mathf.Clamp01(input.Weapon);
            input.LookWeight = Mathf.Clamp01(input.LookWeight);
            motion.Tick(frame, input, metrics, settings.Details, dt);
            recoil.Tick(dt, settings); interaction.Tick(dt);
            kneeling.Prepare(frame, input, gait, pose, dt);
            gait.Tick(frame, input, dt);
            secondary.Tick(input, motion, interaction, settings.Details, dt);
            look.Tick(frame, input, metrics, motion, secondary, interaction, settings, pose, dt);
            pose.LeftFoot = gait.Left; pose.RightFoot = gait.Right;
            body.Evaluate(frame, input, gait, metrics, settings, motion, look, secondary, recoil, interaction, dt, pose);
            kneeling.Apply(frame, input, gait, dt, pose);
            look.Apply(metrics, motion, settings.Details, pose);
            upper.Evaluate(frame, input, metrics, settings, grips, motion, gait, recoil, interaction, dt, pose);
            return pose;
        }
        public void Fire(float strength = 1)
        {
            if (!float.IsFinite(strength)) throw new ArgumentException("Invalid recoil strength.");
            recoil.Fire(settings, strength);
        }
        public bool BeginInteraction(InteractionRequest request, CharacterFrame frame)
        {
            float length = request.Hand == HandSide.Left ? metrics.LeftArmLength : metrics.RightArmLength;
            Vector3 origin = frame.Point(PoseComposer.ArmOrigin(request.Hand, metrics, pose));
            if (Vector3.Distance(origin, request.Target.position) > length * frame.Scale * .98f) return false;
            return interaction.Begin(request);
        }
        public void UpdateInteractionTarget(Pose target) => interaction.SetTarget(target);
        public void CancelInteraction() => interaction.Cancel();
        public void Reset()
        {
            gait.Reset(); body.Reset(); upper.Reset(); recoil.Reset(); interaction.Reset(); motion.Reset(); look.Reset(); secondary.Reset(); crouch = aim = sprint = 0;
            kneeling.Reset(); pose.KneelWeight = pose.KneeContactWeight = 0;
            pose.HipsOffset = Vector3.zero;
            pose.HipsRotation = pose.SpineRotation = pose.ChestRotation = pose.HeadRotation = Quaternion.identity;
            pose.NeckRotation = pose.LeftShoulderRotation = pose.RightShoulderRotation = pose.LeftToesRotation = pose.RightToesRotation = Quaternion.identity;
            pose.Breath = pose.SuggestedTurnDegrees = 0;
            pose.Crouch = pose.GaitPhase = pose.Speed = 0; pose.WeaponVisible = false;
        }
    }
}
