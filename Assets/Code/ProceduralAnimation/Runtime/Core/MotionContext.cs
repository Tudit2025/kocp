using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class MotionContext
    {
        Vector3 previousVelocity;
        Quaternion previousRotation;
        bool initialized;
        public Vector3 LocalVelocity { get; private set; }
        public Vector3 LocalAcceleration { get; private set; }
        public float YawRate { get; private set; }
        public float Movement { get; private set; }
        public float Effort { get; private set; }
        public float DetailWeight { get; private set; }
        public void Tick(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, DetailSettings settings, float dt)
        {
            DetailWeight = input.SuppressDetails ? 0 : settings.Weight;
            LocalVelocity = frame.LocalVector(Vector3.ProjectOnPlane(input.Velocity, frame.Up));
            if (!initialized) { previousVelocity = input.Velocity; previousRotation = frame.Rotation; initialized = true; }
            if (dt > 0)
            {
                Vector3 acceleration = frame.LocalVector((input.Velocity - previousVelocity) / dt);
                acceleration.y = 0;
                LocalAcceleration = AnimationMath.Damp(LocalAcceleration,
                    Vector3.ClampMagnitude(acceleration, settings.MaximumAcceleration * m.Size), settings.MotionResponse, dt);
                float turn = Vector3.SignedAngle(previousRotation * Vector3.forward, frame.Forward, frame.Up) / dt;
                YawRate = AnimationMath.Damp(YawRate, Mathf.Clamp(turn, -360, 360), settings.MotionResponse, dt);
                Movement = AnimationMath.Damp(Movement, Mathf.Clamp01(LocalVelocity.magnitude / (1.2f * m.Size)), 9, dt);
                float effort = Mathf.Clamp01(LocalVelocity.magnitude / (2.8f * m.Size));
                Effort = AnimationMath.Damp(Effort, effort, effort > Effort ? 1.8f : .28f, dt);
            }
            previousVelocity = input.Velocity; previousRotation = frame.Rotation;
        }
        public void Reset()
        { initialized = false; LocalVelocity = LocalAcceleration = Vector3.zero; YawRate = Movement = Effort = 0; }
    }
}
