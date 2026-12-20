using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    [Serializable]
    public sealed class AnimationSettings
    {
        [Header("Gait: distances relative to leg length")]
        [Range(.1f, 1.5f)] public float WalkStep = .70f;
        [Range(.1f, 1.5f)] public float RunStep = 1.12f;
        [Range(.1f, 1)] public float CrouchStep = .34f;
        [Range(.01f, .4f)] public float WalkLift = .09f, RunLift = .38f, CrouchLift = .055f;
        [Tooltip("Walk/crouch gait and stationary foot recovery speed; does not change character movement speed.")]
        public float GaitSpeedMultiplier = 1.5f;
        [Tooltip("Sprint-only gait multiplier, blended with GaitSpeedMultiplier using the current run weight.")]
        public float RunGaitSpeedMultiplier = .9375f;
        [Tooltip("Base foot contacts per second before the walk/run gait multiplier, not strides. Speed / step length determines the base cadence.")]
        public float MaximumStepsPerSecond = 3.2f;
        [Tooltip("Fraction of a stride spent supporting weight. Below 0.5 creates flight; walking must stay at or above 0.5.")]
        public float WalkDutyFactor = .62f, RunDutyFactor = .32f;
        [Tooltip("Full distance between the two travel-relative foot lanes, in leg lengths.")]
        public float WalkStepWidth = .14f, RunStepWidth = .10f, CrouchStepWidth = .18f;
        [Tooltip("Full lateral and fore/aft separation at rest. Separate from the moving foot lanes.")]
        public float IdleStepWidth = .20f, IdleStepStagger = .42f;
        [Tooltip("Minimum knee flexion reserved by the measured thigh/shin workspace, in degrees.")]
        public float MinimumKneeBend = 30;
        [Tooltip("Maximum trailing ankle distance from its own hip, in leg lengths. Applies to support and recovery.")]
        public float MaximumFootTrail = .43f;
        [Tooltip("Sprint heel-recovery allowance behind the hip, in leg lengths. Still constrained by measured leg reach.")]
        public float RunMaximumFootTrail = .65f;
        [Tooltip("Predict support-leg reach until scheduled lift-off, up to this many seconds. Never resets the stride clock.")]
        public float FootReleaseLookAhead = .10f;
        [Tooltip("Release a planted foot when its ground-facing direction differs this far from the body, in degrees.")]
        public float MaximumPlantedTurn = 55;
        [Tooltip("Maximum retargeting speed of a landing offset, in leg lengths per second. Root movement is handled separately.")]
        public float LandingRetargetSpeed = 2;
        public float IdleFootTolerance = .075f, TeleportDistance = 1.8f;
        public float GroundProbeAbove = .6f, GroundProbeBelow = 1.2f;
        [Header("Body")]
        [Range(0, .65f)] public float CrouchDrop = .43f;
        [Tooltip("Absolute steady sprint torso lean, not an addition to StandingLean. Acceleration still adds inertia.")]
        public float RunLean = 37;
        [Tooltip("Sprint pelvis-to-spine forward tilt. Included in RunLean, never added on top of it.")]
        public float RunPelvisLean = 23.5f;
        [Range(0, .3f), Tooltip("Sprint pelvis drop in leg lengths, blended from StandingDrop.")]
        public float RunDrop = .125f;
        public float CrouchLean = 13, BodyResponse = 12, StanceResponse = 9;
        public float StandingDrop = .15f, StandingLean = 30;
        public float WalkBob = .012f, RunFlightLift = .035f, RunCompression = .035f;
        [Header("Aim")]
        public float MaximumYaw = 65, MaximumPitch = 55, AimResponse = 14;
        [Header("Weapon: metres at reference skeleton size")]
        public Vector3 WeaponOffset = new Vector3(-.12f, .02f, .25f);
        [Tooltip("Downward angle from horizontal while holding without aiming; horizontal turning still follows the target.")]
        public float ReadyPitch = 45, WeaponBlendResponse = 12;
        [Header("Recoil: visual motion only")]
        [Tooltip("Applied once to weapon displacement, rotation, torso response and their accumulation limits. Does not alter fire rate or ballistic recoil.")]
        public float VisualRecoilMultiplier = 1.5f;
        public float RecoilFrequency = 22, RecoilImpulse = 1.25f, RecoilPitch = 105;
        public float MaximumRecoil = .075f, MaximumRecoilAngle = 9;
        public DetailSettings Details = new DetailSettings();
        public KneelingSettings Kneeling = new KneelingSettings();
        public ThrowAnimationSettings Throwing = new ThrowAnimationSettings();

        public AnimationSettings CopyValidated()
        {
            var copy = (AnimationSettings)MemberwiseClone();
            copy.Details = (Details ?? new DetailSettings()).CopyValidated();
            copy.Kneeling = (Kneeling ?? new KneelingSettings()).CopyValidated();
            copy.Throwing = (Throwing ?? new ThrowAnimationSettings()).CopyValidated();
            foreach (var field in typeof(AnimationSettings).GetFields())
                if (field.FieldType == typeof(float) && !float.IsFinite((float)field.GetValue(copy)))
                    throw new ArgumentException("Animation setting is not finite: " + field.Name);
            if (!AnimationMath.Finite(copy.WeaponOffset) || Mathf.Min(WalkStep, RunStep, CrouchStep) <= 0 ||
                Mathf.Min(BodyResponse, StanceResponse, AimResponse, WeaponBlendResponse, RecoilFrequency) <= 0 ||
                GroundProbeAbove < 0 || GroundProbeBelow <= 0 || TeleportDistance <= 0 || IdleFootTolerance < 0 ||
                CrouchDrop < 0 || CrouchDrop > .65f || Mathf.Min(WalkLift, RunLift, CrouchLift) < 0 ||
                MaximumYaw < 0 || MaximumYaw > 89 || MaximumPitch < 0 || MaximumPitch > 89 || ReadyPitch < 0 || ReadyPitch > 89 ||
                Mathf.Min(MaximumRecoil, MaximumRecoilAngle, RecoilImpulse, RecoilPitch, StandingDrop, StandingLean, RunFlightLift, RunCompression) < 0 ||
                StandingDrop > .3f || RunDrop < 0 || RunDrop > .3f || RunLean < 0 || RunLean > 60 || GaitSpeedMultiplier <= 0 || RunGaitSpeedMultiplier <= 0 || VisualRecoilMultiplier < 0 || MaximumStepsPerSecond <= 0 || WalkDutyFactor < .5f || WalkDutyFactor > .8f || RunDutyFactor < .25f || RunDutyFactor >= .5f ||
                MinimumKneeBend < 5 || MinimumKneeBend > 60 || MaximumFootTrail < .1f || MaximumFootTrail > .8f || FootReleaseLookAhead < 0 || FootReleaseLookAhead > .3f ||
                RunMaximumFootTrail < .1f || RunMaximumFootTrail > .8f || RunPelvisLean < 0 || RunPelvisLean > 45 ||
                MaximumPlantedTurn < 10 || MaximumPlantedTurn > 90 || LandingRetargetSpeed <= 0 ||
                Mathf.Min(WalkStepWidth, RunStepWidth, CrouchStepWidth, IdleStepWidth, IdleStepStagger) <= 0)
                throw new ArgumentException("Invalid animation settings.");
            return copy;
        }
    }
}
