using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    [Serializable]
    public sealed class AnimationSettings
    {
        [Header("Gait: distances relative to leg length")]
        [Range(.1f, 1.5f)] public float WalkStep = .56f;
        [Range(.1f, 1.5f)] public float RunStep = .90f;
        [Range(.1f, 1)] public float CrouchStep = .34f;
        [Range(.01f, .4f)] public float WalkLift = .09f, RunLift = .17f, CrouchLift = .055f;
        public float IdleFootTolerance = .075f, TeleportDistance = 1.8f;
        public float GroundProbeAbove = .6f, GroundProbeBelow = 1.2f;
        [Header("Body")]
        [Range(0, .65f)] public float CrouchDrop = .43f;
        public float RunLean = 10, CrouchLean = 13, BodyResponse = 12, StanceResponse = 9;
        public float WalkBob = .012f, RunBob = .045f;
        [Header("Aim")]
        public float MaximumYaw = 65, MaximumPitch = 55, AimResponse = 14;
        [Header("Weapon: metres at reference skeleton size")]
        public Vector3 WeaponOffset = new Vector3(-.12f, .02f, .25f);
        public float ReadyPitch = 23, WeaponBlendResponse = 12;
        [Header("Recoil: visual motion only")]
        public float RecoilFrequency = 22, RecoilImpulse = 1.25f, RecoilPitch = 105;
        public float MaximumRecoil = .075f, MaximumRecoilAngle = 9;
        public DetailSettings Details = new DetailSettings();
        public KneelingSettings Kneeling = new KneelingSettings();

        public AnimationSettings CopyValidated()
        {
            var copy = (AnimationSettings)MemberwiseClone();
            copy.Details = (Details ?? new DetailSettings()).CopyValidated();
            copy.Kneeling = (Kneeling ?? new KneelingSettings()).CopyValidated();
            foreach (var field in typeof(AnimationSettings).GetFields())
                if (field.FieldType == typeof(float) && !float.IsFinite((float)field.GetValue(copy)))
                    throw new ArgumentException("Animation setting is not finite: " + field.Name);
            if (!AnimationMath.Finite(copy.WeaponOffset) || Mathf.Min(WalkStep, RunStep, CrouchStep) <= 0 ||
                Mathf.Min(BodyResponse, StanceResponse, AimResponse, WeaponBlendResponse, RecoilFrequency) <= 0 ||
                GroundProbeAbove < 0 || GroundProbeBelow <= 0 || TeleportDistance <= 0 || IdleFootTolerance < 0 ||
                CrouchDrop < 0 || CrouchDrop > .65f || Mathf.Min(WalkLift, RunLift, CrouchLift) < 0 ||
                MaximumYaw < 0 || MaximumYaw > 89 || MaximumPitch < 0 || MaximumPitch > 89 ||
                Mathf.Min(MaximumRecoil, MaximumRecoilAngle, RecoilImpulse, RecoilPitch) < 0)
                throw new ArgumentException("Invalid animation settings.");
            return copy;
        }
    }
}
