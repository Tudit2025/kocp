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
        readonly WeaponCarryMotionModel carryMotion = new WeaponCarryMotionModel();
        readonly RecoilModel recoil = new RecoilModel();
        readonly HitReactionModel hit = new HitReactionModel();
        readonly InteractionModel interaction = new InteractionModel();
        readonly MotionContext motion = new MotionContext();
        readonly LookPoseModel look = new LookPoseModel();
        readonly SecondaryMotionModel secondary;
        readonly KneelingPoseModel kneeling;
        readonly ThrowMotionModel throwing;
        readonly CharacterPose pose = new CharacterPose();
        float crouch, aim, sprint;
        public CharacterPose CurrentPose => pose;
        public bool LeftFootLanded => gait.LeftLanded;
        public bool RightFootLanded => gait.RightLanded;
        public float ReadyPitch => settings.ReadyPitch;
        public void SetWeaponGrips(WeaponGripData value) => grips = value;
        public InteractionPhase InteractionPhase => interaction.Phase;
        public float InteractionProgress => interaction.Progress;
        public bool InteractionWasCancelled => interaction.Cancelled;
        public ThrowPhase ThrowPhase => throwing.Phase;
        public bool ThrowActive => throwing.Active;
        public ThrowRequest CurrentThrow => throwing.Request;
        public Vector3 ThrowPalmOffset => settings.Throwing.PalmOffset * metrics.Size;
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
            throwing = new ThrowMotionModel(this.settings.Throwing);
        }
        public CharacterPose Evaluate(CharacterFrame frame, AnimationInput input, float deltaTime, ICharacterPoseModifier modifier = null)
        {
            if (!float.IsFinite(deltaTime) || deltaTime < 0 || !AnimationMath.Finite(input.Velocity) || !AnimationMath.Finite(input.AimPoint) ||
                !float.IsFinite(input.Crouch) || !float.IsFinite(input.Sprint) || !float.IsFinite(input.Aim) || !float.IsFinite(input.Weapon) ||
                !float.IsFinite(input.LookWeight) || !AnimationMath.Finite(input.LookPoint))
                throw new ArgumentException("Animation input must be finite and time cannot go backwards.");
            // Prevent a large suspended-frame delta from advancing multiple gait cycles in one pose.
            float dt = Mathf.Min(deltaTime, .1f);
            throwing.Tick(dt); throwing.ApplyAttention(frame, ref input);
            crouch = AnimationMath.Damp(crouch, Mathf.Clamp01(input.Crouch), settings.StanceResponse, dt);
            aim = AnimationMath.Damp(aim, Mathf.Clamp01(input.Aim), settings.AimResponse, dt);
            sprint = AnimationMath.Damp(sprint, Mathf.Clamp01(input.Sprint), settings.StanceResponse, dt);
            input.Crouch = crouch; input.Aim = aim;
            input.Sprint = sprint; input.Weapon = Mathf.Clamp01(input.Weapon);
            input.LookWeight = Mathf.Clamp01(input.LookWeight);
            motion.Tick(frame, input, metrics, settings.Details, dt);
            recoil.Tick(dt, settings); hit.Tick(dt); interaction.Tick(dt);
            pose.WeaponRecoilPosition = recoil.Position; pose.WeaponRecoilEuler = recoil.Euler;
            kneeling.Prepare(frame, input, gait, pose, dt);
            gait.Tick(frame, input, dt, pose);
            carryMotion.Evaluate(input, metrics, settings.Details, motion, gait, dt, pose);
            secondary.Tick(input, motion, interaction, settings.Details, dt);
            look.Tick(frame, input, metrics, motion, secondary, interaction, settings, pose, dt);
            pose.LeftFoot = gait.Left; pose.RightFoot = gait.Right;
            body.Evaluate(frame, input, gait, metrics, settings, motion, look, secondary, recoil, interaction, dt, pose);
            kneeling.Apply(frame, input, gait, dt, pose);
            body.ApplyBalance(frame, input, metrics, settings.Details, motion, gait.RunWeight, dt, pose);
            hit.ApplyBody(pose);
            var weaponOwner = modifier as IWeaponPoseModifier;
            weaponOwner?.PrepareBody(frame, input, dt, pose);
            throwing.ApplyBody(metrics, pose);
            look.Apply(metrics, motion, settings.Details, pose);
            hit.ApplyHead(pose);
            upper.Evaluate(frame, input, metrics, settings, grips, motion, gait, recoil, interaction, dt, pose, weaponOwner != null);
            modifier?.ModifyPose(frame, input, dt, pose);
            throwing.ApplyHands(frame, metrics, pose);
            upper.FinalizeHands(interaction, motion.DetailWeight, dt, pose);
            return pose;
        }
        public void Fire(float strength = 1)
        {
            if (!float.IsFinite(strength)) throw new ArgumentException("Invalid recoil strength.");
            recoil.Fire(settings, strength);
        }
        public bool BeginInteraction(InteractionRequest request, CharacterFrame frame)
        {
            if (throwing.Active) return false;
            float length = request.Hand == HandSide.Left ? metrics.LeftArmLength : metrics.RightArmLength;
            Vector3 origin = frame.Point(PoseComposer.ArmOrigin(request.Hand, metrics, pose));
            if (Vector3.Distance(origin, request.Target.position) > length * frame.Scale * .98f) return false;
            return interaction.Begin(request);
        }
        public void Fire(RecoilImpulse impulse) => recoil.Fire(settings, impulse);
        public void Hit(CharacterFrame frame, Vector3 direction, float strength = 1, HitRegion region = HitRegion.Torso) => hit.Hit(frame, direction, strength, region);
        public void UpdateInteractionTarget(Pose target) => interaction.SetTarget(target);
        public void CancelInteraction() => interaction.Cancel();
        public void TranslateWorld(Vector3 delta)
        {
            if (!AnimationMath.Finite(delta)) throw new ArgumentException("Invalid world translation.");
            gait.TranslateWorld(delta); kneeling.TranslateWorld(delta);
            pose.LeftFoot = pose.LeftFoot.Translated(delta); pose.RightFoot = pose.RightFoot.Translated(delta);
            pose.LeftHand = pose.LeftHand.Translated(delta); pose.RightHand = pose.RightHand.Translated(delta);
            pose.WeaponPose = new Pose(pose.WeaponPose.position + delta, pose.WeaponPose.rotation);
            pose.KneeContact += delta;
        }
        public bool BeginThrow(ThrowRequest request) => !interaction.Active && throwing.Begin(request);
        public void CancelThrow(bool immediate = false) => throwing.Cancel(immediate);
        public bool ConsumeThrowRelease(out ThrowRequest request) => throwing.ConsumeRelease(out request);
        public bool ConsumeThrowFinished(out bool cancelled) => throwing.ConsumeFinished(out cancelled);
        public void Reset()
        {
            gait.Reset(); body.Reset(); upper.Reset(); carryMotion.Reset(); recoil.Reset(); hit.Reset(); interaction.Reset(); motion.Reset(); look.Reset(); secondary.Reset(); crouch = aim = sprint = 0;
            kneeling.Reset(); pose.KneelWeight = pose.KneeContactWeight = 0;
            throwing.Reset();
            pose.HipsOffset = Vector3.zero;
            pose.WeaponRecoilPosition = pose.WeaponRecoilEuler = Vector3.zero;
            pose.WeaponCarryEuler = Vector3.zero;
            pose.RunArmSwing = 0;
            pose.HipsRotation = pose.SpineRotation = pose.ChestRotation = pose.HeadRotation = Quaternion.identity;
            pose.NeckRotation = pose.LeftShoulderRotation = pose.RightShoulderRotation = pose.LeftToesRotation = pose.RightToesRotation = Quaternion.identity;
            pose.Breath = pose.SuggestedTurnDegrees = 0;
            pose.Crouch = pose.GaitPhase = pose.Speed = pose.GaitFlight = 0; pose.WeaponVisible = false;
        }
    }
}
