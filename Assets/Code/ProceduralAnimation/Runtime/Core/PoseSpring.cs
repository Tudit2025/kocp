using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Analytic damped spring, with an explicit clock and no engine lifecycle dependency.</summary>
    public struct PoseSpring
    {
        public float Value, Velocity;
        public void Tick(float target, float frequency, float dt, float damping = .8f)
        {
            if (dt <= 0) return;
            float offset = Value - target;
            if (damping >= .999f)
            {
                float c = Velocity + frequency * offset, decay = Mathf.Exp(-frequency * dt);
                Value = target + (offset + c * dt) * decay;
                Velocity = (Velocity - frequency * c * dt) * decay;
            }
            else
            {
                float f = frequency * Mathf.Sqrt(1 - damping * damping), d = frequency * damping;
                float decay = Mathf.Exp(-d * dt), c = Mathf.Cos(f * dt), s = Mathf.Sin(f * dt);
                Value = target + decay * (offset * c + (Velocity + d * offset) / f * s);
                Velocity = decay * (Velocity * c - (d * Velocity + frequency * frequency * offset) / f * s);
            }
        }
        public void Reset(float value = 0) { Value = value; Velocity = 0; }
    }
}
