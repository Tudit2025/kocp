using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Closed-form critically damped springs. No frame-rate dependent Euler integration.</summary>
    public sealed class RecoilModel
    {
        float distance, velocity, angle, angularVelocity;
        PoseSpring body;
        public float Distance => distance;
        public float Angle => angle;
        public float BodyAngle => body.Value;
        public void Fire(AnimationSettings settings, float strength)
        {
            strength = Mathf.Clamp(strength, 0, 4);
            velocity = Mathf.Min(velocity + settings.RecoilImpulse * strength, settings.RecoilImpulse * 4);
            angularVelocity = Mathf.Min(angularVelocity + settings.RecoilPitch * strength, settings.RecoilPitch * 4);
            body.Velocity = Mathf.Min(body.Velocity + settings.Details.BodyRecoilImpulse * strength, settings.Details.BodyRecoilImpulse * 4);
        }
        public void Tick(float dt, AnimationSettings settings)
        {
            Step(ref distance, ref velocity, settings.RecoilFrequency, dt);
            Step(ref angle, ref angularVelocity, settings.RecoilFrequency, dt);
            body.Tick(0, settings.Details.BodyRecoilFrequency, dt, .85f);
            if (distance > settings.MaximumRecoil) { distance = settings.MaximumRecoil; velocity = Mathf.Min(velocity, 0); }
            if (angle > settings.MaximumRecoilAngle) { angle = settings.MaximumRecoilAngle; angularVelocity = Mathf.Min(angularVelocity, 0); }
        }
        static void Step(ref float position, ref float speed, float frequency, float dt)
        {
            float c = speed + frequency * position, decay = Mathf.Exp(-frequency * dt);
            position = (position + c * dt) * decay;
            speed = (speed - frequency * c * dt) * decay;
        }
        public void Reset() { distance = velocity = angle = angularVelocity = 0; body.Reset(); }
    }
}
