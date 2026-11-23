using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Closed-form critically damped springs. No frame-rate dependent Euler integration.</summary>
    public sealed class RecoilModel
    {
        float distance, velocity, angle, angularVelocity;
        public float Distance => distance;
        public float Angle => angle;
        public void Fire(AnimationSettings settings, float strength)
        {
            strength = Mathf.Clamp(strength, 0, 4);
            velocity = Mathf.Min(velocity + settings.RecoilImpulse * strength, settings.RecoilImpulse * 4);
            angularVelocity = Mathf.Min(angularVelocity + settings.RecoilPitch * strength, settings.RecoilPitch * 4);
        }
        public void Tick(float dt, AnimationSettings settings)
        {
            Step(ref distance, ref velocity, settings.RecoilFrequency, dt);
            Step(ref angle, ref angularVelocity, settings.RecoilFrequency, dt);
            if (distance > settings.MaximumRecoil) { distance = settings.MaximumRecoil; velocity = Mathf.Min(velocity, 0); }
            if (angle > settings.MaximumRecoilAngle) { angle = settings.MaximumRecoilAngle; angularVelocity = Mathf.Min(angularVelocity, 0); }
        }
        static void Step(ref float position, ref float speed, float frequency, float dt)
        {
            float c = speed + frequency * position, decay = Mathf.Exp(-frequency * dt);
            position = (position + c * dt) * decay;
            speed = (speed - frequency * c * dt) * decay;
        }
        public void Reset() { distance = velocity = angle = angularVelocity = 0; }
    }
}
