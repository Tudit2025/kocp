using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    [Serializable]
    public sealed class DetailSettings
    {
        [Range(0, 1)] public float Weight = 1;
        [Header("Balance / inertia")]
        public float WeightShift = .014f, PelvisTwist = 2, ChestCounterTwist = 2.5f;
        public float AccelerationLean = 1.1f, MaximumLean = 9, TurnLean = .012f;
        public float MotionResponse = 10, MaximumAcceleration = 9, BodyInertiaFrequency = 11;
        [Tooltip("Oppose the actual foot midpoint's lateral displacement from the hips. Zero disables foot-driven balance.")]
        [Range(0, 1)] public float FootBalanceWeight = .65f;
        public float MaximumFootBalanceLean = 8;
        [Tooltip("Ignore small foot-midpoint offsets, in leg lengths, to avoid rocking on each step.")]
        public float FootBalanceDeadZone = .025f;
        [Range(0, 1)] public float FootBalanceAimWeight = .4f;
        [Header("Look / head stabilization")]
        public float HeadResponse = 18, TorsoResponse = 7, MaximumHeadYaw = 55, MaximumHeadPitch = 35;
        [Range(0, 1)] public float NeckShare = .3f;
        public float IdleLookAngle = 18, BreathAngle = .65f, BreathPeriod = 4;
        [Header("Arms / shoulders")]
        public float WalkArmSwing = 24, RunArmSwing = 43, WalkElbow = 22, RunElbow = 88;
        public float ArmFrequency = 15, ShoulderReach = 9, ElbowResponse = 15;
        [Header("Weapon / recoil")]
        public Vector3 AimOffset = new Vector3(0, .025f, -.015f);
        public Vector3 CarryOffset = new Vector3(.025f, -.09f, -.025f);
        public float CarryPitch = 20, CarryYaw = 50, CarryRoll = 15;
        [Tooltip("Sprint weapon motion in degrees, driven by the existing foot phase and filtered motion context.")]
        public float CarryStepPitch = 2.5f, CarryStepYaw = 1.2f, CarryMotionResponse = 18;
        [Tooltip("Reference rifle-run wrist sweep and elbow motion, synchronized to the stride.")]
        [Range(0, 1)] public float RunArmSwingWeight = 1;
        public float BodyRecoilImpulse = 75, BodyRecoilFrequency = 10;
        [Header("Contact / feet")]
        public float InteractionLean = 7, InteractionShift = .018f, SwingFootRoll = 18, ToeFlex = 12;

        public DetailSettings CopyValidated()
        {
            foreach (var field in typeof(DetailSettings).GetFields())
                if (field.FieldType == typeof(float) && (!float.IsFinite((float)field.GetValue(this)) || (float)field.GetValue(this) < 0))
                    throw new ArgumentException("Invalid detail setting: " + field.Name);
            if (Weight > 1 || RunArmSwingWeight > 1 || NeckShare > 1 || FootBalanceWeight > 1 || FootBalanceAimWeight > 1 || MaximumFootBalanceLean > 20 || FootBalanceDeadZone > .25f ||
                Mathf.Min(MotionResponse, BodyInertiaFrequency, HeadResponse, TorsoResponse,
                ArmFrequency, ElbowResponse, BodyRecoilFrequency, BreathPeriod, CarryMotionResponse) <= 0 ||
                CarryStepPitch > 6 || CarryStepYaw > 4 ||
                !AnimationMath.Finite(AimOffset) || !AnimationMath.Finite(CarryOffset) || MaximumHeadYaw > 85 || MaximumHeadPitch > 80)
                throw new ArgumentException("Invalid animation detail settings.");
            return (DetailSettings)MemberwiseClone();
        }
    }
}
