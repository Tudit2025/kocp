using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    // All distances in the core are model units; targets and measured velocity are world space.
    public enum HandSide { Left, Right }

    [Serializable]
    public struct AnimationInput
    {
        public Vector3 Velocity;
        public bool Grounded;
        [Range(0, 1)] public float Crouch;
        [Range(0, 1)] public float Sprint;
        [Range(0, 1)] public float Aim;
        [Range(0, 1)] public float Weapon;
        public Vector3 AimPoint;

        public static AnimationInput Idle(Vector3 aimPoint) => new AnimationInput
        { Grounded = true, AimPoint = aimPoint };
    }

    public readonly struct CharacterFrame
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly float Scale;
        public Vector3 Up => Rotation * Vector3.up;
        public Vector3 Forward => Rotation * Vector3.forward;
        public CharacterFrame(Vector3 position, Quaternion rotation, float scale = 1)
        {
            if (!AnimationMath.Finite(position) || !AnimationMath.Finite(rotation) || !float.IsFinite(scale) || scale <= 0)
                throw new ArgumentException("Invalid character frame.");
            Position = position; Rotation = rotation.normalized; Scale = scale;
        }
        public Vector3 Point(Vector3 local) => Position + Rotation * (local * Scale);
        public Vector3 InversePoint(Vector3 world) => Quaternion.Inverse(Rotation) * (world - Position) / Scale;
        public Vector3 LocalVector(Vector3 world) => Quaternion.Inverse(Rotation) * world / Scale;
    }

    public readonly struct GroundContact
    {
        public readonly Vector3 Point, Normal;
        public GroundContact(Vector3 point, Vector3 normal)
        { Point = point; Normal = normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up; }
    }

    public interface IGroundProbe
    {
        bool Sample(Vector3 reference, Vector3 up, float above, float below, out GroundContact contact);
    }

    public interface IAnimationStateSource
    {
        AnimationInput ReadAnimationState();
    }

    public interface ICharacterPoseSink
    {
        void ApplyPose(CharacterFrame frame, CharacterPose pose);
        void RestorePose();
    }

    public interface ITwoBoneSolver
    {
        TwoBoneSolution Solve(Vector3 origin, float firstLength, float secondLength,
            Vector3 target, Vector3 hint, Vector3 fallbackDirection);
    }

    public readonly struct LimbTarget
    {
        public readonly Vector3 Position, Hint;
        // Canonical character-frame rotation. The rig adapter adds the bone's bind orientation.
        public readonly Quaternion Rotation;
        public readonly bool Planted;
        public LimbTarget(Vector3 position, Quaternion rotation, Vector3 hint, bool planted = false)
        { Position = position; Rotation = rotation; Hint = hint; Planted = planted; }
    }

    public sealed class CharacterPose
    {
        public Vector3 HipsOffset;
        public Quaternion HipsRotation = Quaternion.identity, SpineRotation = Quaternion.identity;
        public Quaternion ChestRotation = Quaternion.identity, HeadRotation = Quaternion.identity;
        public LimbTarget LeftFoot, RightFoot, LeftHand, RightHand;
        public Pose WeaponPose;
        public float Crouch, GaitPhase, Speed;
        public bool WeaponVisible;
    }

    public sealed class SkeletonMetrics
    {
        public readonly Vector3 Hips, Spine, Chest, Head;
        public readonly Vector3 LeftShoulder, RightShoulder, LeftHip, RightHip, LeftAnkle, RightAnkle;
        public readonly float LeftArmLength, RightArmLength, LeftLegLength, RightLegLength;
        public float LegLength => (LeftLegLength + RightLegLength) * .5f;
        public float Size => LegLength / .835f;
        public SkeletonMetrics(Vector3 hips, Vector3 spine, Vector3 chest, Vector3 head,
            Vector3 leftShoulder, Vector3 rightShoulder, Vector3 leftHip, Vector3 rightHip,
            Vector3 leftAnkle, Vector3 rightAnkle, float leftArmLength, float rightArmLength,
            float leftLegLength, float rightLegLength)
        {
            if (Mathf.Min(leftArmLength, rightArmLength, leftLegLength, rightLegLength) < .001f)
                throw new ArgumentException("Limb lengths must be positive.");
            Hips = hips; Spine = spine; Chest = chest; Head = head;
            LeftShoulder = leftShoulder; RightShoulder = rightShoulder;
            LeftHip = leftHip; RightHip = rightHip; LeftAnkle = leftAnkle; RightAnkle = rightAnkle;
            LeftArmLength = leftArmLength; RightArmLength = rightArmLength;
            LeftLegLength = leftLegLength; RightLegLength = rightLegLength;
        }
    }

    [Serializable]
    public struct WeaponGripData
    {
        public Vector3 RightPosition, LeftPosition;
        public Quaternion RightRotation, LeftRotation;
        public static WeaponGripData Rifle => new WeaponGripData
        {
            RightPosition = new Vector3(-.035f, -.045f, -.065f), LeftPosition = new Vector3(.04f, -.04f, .16f),
            RightRotation = Quaternion.Euler(0, 90, 0), LeftRotation = Quaternion.Euler(0, -90, 0)
        };
    }

    [Serializable]
    public struct InteractionRequest
    {
        public HandSide Hand;
        public Pose Target;
        public float ReachTime, HoldTime, ReturnTime;
        public InteractionRequest(HandSide hand, Pose target, float reachTime = .3f, float holdTime = .35f, float returnTime = .3f)
        { Hand = hand; Target = target; ReachTime = reachTime; HoldTime = holdTime; ReturnTime = returnTime; }
    }

    public static class AnimationMath
    {
        public static float Damp(float from, float to, float response, float dt) => Mathf.Lerp(from, to, 1 - Mathf.Exp(-response * dt));
        public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        public static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        public static bool Finite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w) && Quaternion.Dot(q, q) > .0001f;
        public static LimbTarget Blend(LimbTarget from, LimbTarget to, float weight) => new LimbTarget(
            Vector3.Lerp(from.Position, to.Position, weight), Quaternion.Slerp(from.Rotation, to.Rotation, weight),
            Vector3.Lerp(from.Hint, to.Hint, weight));
    }
}
