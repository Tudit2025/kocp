using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class SecondaryMotionModel
    {
        readonly uint seed;
        uint random;
        float phase, scanTime, scanTarget, scanPitch;
        public float Breath { get; private set; }
        public float IdleYaw { get; private set; }
        public float IdlePitch { get; private set; }
        public float IdleShift { get; private set; }
        public SecondaryMotionModel(int variationSeed) { seed = (uint)variationSeed + 1; Reset(); }
        float Next() { random = random * 1664525u + 1013904223u; return (random >> 8) / 16777216f; }
        public void Tick(AnimationInput input, MotionContext motion, InteractionModel interaction, DetailSettings settings, float dt)
        {
            phase = Mathf.Repeat(phase + dt / settings.BreathPeriod * Mathf.Lerp(1, 1.7f, motion.Effort), 1);
            float attention = Mathf.Max(Mathf.Max(input.Aim, input.LookWeight), interaction.AttentionWeight);
            Breath = Mathf.Sin(phase * Mathf.PI * 2) * settings.BreathAngle * (1 + motion.Effort * .6f) *
                (1 - input.Aim * .8f) * (1 - interaction.BodyWeight * .7f) * motion.DetailWeight;
            scanTime -= dt;
            if (scanTime <= 0) { scanTime = 2.5f + Next() * 3.5f; scanTarget = (Next() * 2 - 1) * settings.IdleLookAngle; scanPitch = (Next() * 2 - 1) * 3; }
            float idle = (1 - motion.Movement) * (1 - attention) * motion.DetailWeight;
            IdleYaw = AnimationMath.Damp(IdleYaw, scanTarget * idle, 4, dt);
            IdlePitch = AnimationMath.Damp(IdlePitch, scanPitch * idle, 4, dt);
            IdleShift = Mathf.Sin(phase * Mathf.PI * 2 + .8f) * .004f * idle;
        }
        public void Reset()
        { random = seed; phase = Next(); scanTime = .7f + Next(); scanTarget = scanPitch = Breath = IdleYaw = IdlePitch = IdleShift = 0; }
    }
}
