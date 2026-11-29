using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Single visual recoil state for weapon, hands and shoulder. Accuracy belongs to gameplay.</summary>
    public sealed class RecoilModel
    {
        PoseSpring x, y, z, pitch, yaw, roll, body;
        float frequency = 22, maximumDistance = .075f, maximumAngle = 9;
        public Vector3 Position => new Vector3(x.Value, y.Value, z.Value);
        public Vector3 Euler => new Vector3(pitch.Value, yaw.Value, roll.Value);
        public float Distance => -z.Value;
        public float Angle => -pitch.Value;
        public float BodyAngle => body.Value;
        public void Fire(AnimationSettings settings, float strength)
        {
            strength = Mathf.Clamp(strength, 0, 4);
            float peak = settings.RecoilFrequency * Mathf.Exp(1);
            Fire(settings, new RecoilImpulse(new Vector3(0, 0, -settings.RecoilImpulse * strength / peak),
                new Vector3(-settings.RecoilPitch * strength / peak, 0, 0), settings.RecoilFrequency,
                settings.MaximumRecoil, settings.MaximumRecoilAngle, strength));
        }
        public void Fire(AnimationSettings settings, RecoilImpulse impulse)
        {
            if (impulse.Frequency <= 0) throw new System.ArgumentException("RecoilImpulse must be constructed with a positive frequency.");
            float scale = settings.VisualRecoilMultiplier;
            frequency = impulse.Frequency; maximumDistance = impulse.MaximumDistance * scale; maximumAngle = impulse.MaximumAngle * scale;
            // Authored displacement is the isolated shot's peak, converted to spring velocity.
            Vector3 v = impulse.Position * scale * frequency * Mathf.Exp(1), a = impulse.Euler * scale * frequency * Mathf.Exp(1);
            x.Velocity += v.x; y.Velocity += v.y; z.Velocity += v.z;
            pitch.Velocity += a.x; yaw.Velocity += a.y; roll.Velocity += a.z;
            Limit(ref x, ref y, ref z, maximumDistance); Limit(ref pitch, ref yaw, ref roll, maximumAngle);
            // Shoulder/spine/chest consume this same scaled reaction, including during aimed fire.
            body.Velocity = Mathf.Min(body.Velocity + settings.Details.BodyRecoilImpulse * impulse.ShoulderFraction * scale,
                settings.Details.BodyRecoilImpulse * 4 * scale);
        }
        public void Tick(float dt, AnimationSettings settings)
        {
            x.Tick(0, frequency, dt, 1); y.Tick(0, frequency, dt, 1); z.Tick(0, frequency, dt, 1);
            pitch.Tick(0, frequency, dt, 1); yaw.Tick(0, frequency, dt, 1); roll.Tick(0, frequency, dt, 1);
            body.Tick(0, settings.Details.BodyRecoilFrequency, dt, .85f);
            Limit(ref x, ref y, ref z, maximumDistance); Limit(ref pitch, ref yaw, ref roll, maximumAngle);
        }
        void Limit(ref PoseSpring a, ref PoseSpring b, ref PoseSpring c, float maximum)
        {
            Vector3 value = new Vector3(a.Value, b.Value, c.Value), velocity = new Vector3(a.Velocity, b.Velocity, c.Velocity);
            if (value.magnitude > maximum)
            {
                value = Vector3.ClampMagnitude(value, maximum);
                velocity -= value.normalized * Mathf.Max(0, Vector3.Dot(velocity, value.normalized));
            }
            velocity = Vector3.ClampMagnitude(velocity, maximum * frequency * Mathf.Exp(1) * 4);
            a.Value = value.x; b.Value = value.y; c.Value = value.z;
            a.Velocity = velocity.x; b.Velocity = velocity.y; c.Velocity = velocity.z;
        }
        public void Reset() { x.Reset(); y.Reset(); z.Reset(); pitch.Reset(); yaw.Reset(); roll.Reset(); body.Reset(); }
    }
}
