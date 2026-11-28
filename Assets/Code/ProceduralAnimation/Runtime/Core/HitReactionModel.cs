using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Directional additive flinch; never owns locomotion, feet or damage rules.</summary>
    public sealed class HitReactionModel
    {
        PoseSpring pitch, roll, headPitch, headRoll;
        public void Hit(CharacterFrame frame, Vector3 worldDirection, float strength, HitRegion region)
        {
            if (!AnimationMath.Finite(worldDirection) || !float.IsFinite(strength) || strength < 0)
                throw new ArgumentException("Invalid hit reaction.");
            Vector3 d = frame.LocalVector(worldDirection).normalized;
            if (d.sqrMagnitude < .001f) d = Vector3.back;
            strength = Mathf.Clamp(strength, 0, 2);
            float body = region == HitRegion.Head ? .55f : region == HitRegion.LowerBody ? .7f : 1;
            pitch.Velocity = Mathf.Clamp(pitch.Velocity + d.z * strength * 145 * body, -240, 240);
            roll.Velocity = Mathf.Clamp(roll.Velocity - d.x * strength * 145 * body, -240, 240);
            if (region == HitRegion.Head)
            {
                headPitch.Velocity = Mathf.Clamp(headPitch.Velocity + d.z * strength * 180, -260, 260);
                headRoll.Velocity = Mathf.Clamp(headRoll.Velocity - d.x * strength * 180, -260, 260);
            }
        }
        public void Tick(float dt)
        {
            pitch.Tick(0, 15, dt); roll.Tick(0, 15, dt);
            headPitch.Tick(0, 19, dt); headRoll.Tick(0, 19, dt);
        }
        public void ApplyBody(CharacterPose pose)
        {
            pose.SpineRotation *= Quaternion.Euler(pitch.Value * .35f, 0, roll.Value * .35f);
            pose.ChestRotation *= Quaternion.Euler(pitch.Value * .65f, 0, roll.Value * .65f);
        }
        public void ApplyHead(CharacterPose pose) => pose.HeadRotation *= Quaternion.Euler(headPitch.Value, 0, headRoll.Value);
        public void Reset() { pitch.Reset(); roll.Reset(); headPitch.Reset(); headRoll.Reset(); }
    }
}
