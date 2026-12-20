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
        public Vector3 LookPoint;
        [Range(0, 1)] public float LookWeight;
        public bool SuppressDetails;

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

    // Optional gameplay layer, evaluated after locomotion and before the single bone write.
    public interface ICharacterPoseModifier
    {
        void ModifyPose(CharacterFrame frame, AnimationInput input, float deltaTime, CharacterPose pose);
    }

    // Weapon owners replace built-in weapon/hand targets instead of evaluating both implementations.
    public interface IWeaponPoseModifier : ICharacterPoseModifier
    {
        // Prepare torso before head stabilization and shoulder/arm targets are computed.
        void PrepareBody(CharacterFrame frame, AnimationInput input, float deltaTime, CharacterPose pose);
    }

    // Optional gameplay permission; the animation core never depends on weapon inventory/reload classes.
    public interface IUpperBodyActionGate { bool CanBeginUpperBodyAction { get; } }

    public readonly struct RecoilImpulse
    {
        public readonly Vector3 Position, Euler;
        public readonly float Frequency, MaximumDistance, MaximumAngle, ShoulderFraction;
        public RecoilImpulse(Vector3 position, Vector3 euler, float frequency, float maximumDistance,
            float maximumAngle, float shoulderFraction = 1)
        {
            if (!AnimationMath.Finite(position) || !AnimationMath.Finite(euler) || !float.IsFinite(frequency) || frequency <= 0 ||
                !float.IsFinite(maximumDistance) || maximumDistance < 0 || !float.IsFinite(maximumAngle) || maximumAngle < 0 ||
                !float.IsFinite(shoulderFraction) || shoulderFraction < 0)
                throw new ArgumentException("Invalid recoil impulse.");
            Position = position; Euler = euler; Frequency = frequency;
            MaximumDistance = maximumDistance; MaximumAngle = maximumAngle; ShoulderFraction = shoulderFraction;
        }
    }

    public enum HitRegion { Torso, Head, LowerBody }

    public interface ITwoBoneSolver
    {
        TwoBoneSolution Solve(Vector3 origin, float firstLength, float secondLength,
            Vector3 target, Vector3 hint, Vector3 fallbackDirection);
    }

    public readonly struct LimbTarget
    {
        public readonly Vector3 Position, Hint;
        // World rotation. Hands: +Z wrist-to-fingers, +Y palm normal. Feet: character reference axes.
        // Only the rig adapter converts these canonical frames to bone axes.
        public readonly Quaternion Rotation;
        public readonly bool Planted;
        public readonly float Curl;
        public LimbTarget(Vector3 position, Quaternion rotation, Vector3 hint, bool planted = false, float curl = 0)
        { Position = position; Rotation = rotation; Hint = hint; Planted = planted; Curl = Mathf.Clamp01(curl); }
        public LimbTarget Translated(Vector3 delta) => new LimbTarget(Position + delta, Rotation, Hint + delta, Planted, Curl);
    }

    public sealed class CharacterPose
    {
        public Vector3 HipsOffset;
        public Quaternion HipsRotation = Quaternion.identity, SpineRotation = Quaternion.identity;
        public Quaternion ChestRotation = Quaternion.identity, HeadRotation = Quaternion.identity;
        public Quaternion NeckRotation = Quaternion.identity;
        public Quaternion LeftShoulderRotation = Quaternion.identity, RightShoulderRotation = Quaternion.identity;
        public Quaternion LeftToesRotation = Quaternion.identity, RightToesRotation = Quaternion.identity;
        public LimbTarget LeftFoot, RightFoot, LeftHand, RightHand;
        public Pose WeaponPose;
        public Vector3 WeaponRecoilPosition, WeaponRecoilEuler;
        // Shared, character-local sprint inertia. Weapon owners consume it before resolving grips.
        public Vector3 WeaponCarryEuler;
        public float RunArmSwing;
        public float Crouch, GaitPhase, Speed, GaitFlight;
        public bool WeaponVisible;
        public float LeftSupport, RightSupport, SuggestedTurnDegrees, Breath;
        public float KneelWeight, KneeContactWeight;
        public bool LeftKneeDown;
        public Vector3 KneeContact;
    }

    public sealed class SkeletonMetrics
    {
        public readonly Vector3 Hips, Spine, Chest, Head;
        public readonly Vector3 LeftShoulder, RightShoulder, LeftHip, RightHip, LeftAnkle, RightAnkle;
        public readonly float LeftArmLength, RightArmLength, LeftLegLength, RightLegLength;
        public readonly Vector3 Neck, LeftClavicle, RightClavicle;
        public readonly float LeftUpperArmLength, RightUpperArmLength;
        public readonly bool HasNeck, HasLeftShoulder, HasRightShoulder;
        public readonly float LeftUpperLegLength, RightUpperLegLength;
        public readonly Vector3 LeftToes, RightToes;
        public readonly bool HasLeftToes, HasRightToes;
        public float LegLength => (LeftLegLength + RightLegLength) * .5f;
        public float Size => LegLength / .835f;
        public SkeletonMetrics(Vector3 hips, Vector3 spine, Vector3 chest, Vector3 head,
            Vector3 leftShoulder, Vector3 rightShoulder, Vector3 leftHip, Vector3 rightHip,
            Vector3 leftAnkle, Vector3 rightAnkle, float leftArmLength, float rightArmLength,
            float leftLegLength, float rightLegLength, Vector3? neck = null,
            Vector3? leftClavicle = null, Vector3? rightClavicle = null,
            float leftUpperArmLength = 0, float rightUpperArmLength = 0,
            float leftUpperLegLength = 0, float rightUpperLegLength = 0,
            Vector3? leftToes = null, Vector3? rightToes = null)
        {
            if (Mathf.Min(leftArmLength, rightArmLength, leftLegLength, rightLegLength) < .001f)
                throw new ArgumentException("Limb lengths must be positive.");
            Hips = hips; Spine = spine; Chest = chest; Head = head;
            LeftShoulder = leftShoulder; RightShoulder = rightShoulder;
            LeftHip = leftHip; RightHip = rightHip; LeftAnkle = leftAnkle; RightAnkle = rightAnkle;
            LeftArmLength = leftArmLength; RightArmLength = rightArmLength;
            LeftLegLength = leftLegLength; RightLegLength = rightLegLength;
            HasNeck = neck.HasValue; Neck = neck ?? head;
            HasLeftShoulder = leftClavicle.HasValue; LeftClavicle = leftClavicle ?? leftShoulder;
            HasRightShoulder = rightClavicle.HasValue; RightClavicle = rightClavicle ?? rightShoulder;
            LeftUpperArmLength = leftUpperArmLength > 0 ? leftUpperArmLength : leftArmLength * .545f;
            RightUpperArmLength = rightUpperArmLength > 0 ? rightUpperArmLength : rightArmLength * .545f;
            LeftUpperLegLength = leftUpperLegLength > 0 ? leftUpperLegLength : leftLegLength * .49f;
            RightUpperLegLength = rightUpperLegLength > 0 ? rightUpperLegLength : rightLegLength * .49f;
            HasLeftToes = leftToes.HasValue; HasRightToes = rightToes.HasValue;
            LeftToes = leftToes ?? leftAnkle; RightToes = rightToes ?? rightAnkle;
        }
    }

    [Serializable]
    public struct WeaponGripData
    {
        public float LeftCurl, RightCurl;
        public Vector3 RightPosition, LeftPosition;
        public Quaternion RightRotation, LeftRotation;
        public Vector3 StockPosition;
        public bool HasStock;
        public static WeaponGripData Rifle => new WeaponGripData
        {
            // Defaults target Prototype03's legacy rig slots (Left is anatomical right).
            LeftCurl = .85f, RightCurl = .55f,
            LeftPosition = new Vector3(.035f, -.045f, -.065f), RightPosition = new Vector3(-.04f, -.04f, .16f),
            LeftRotation = Quaternion.Euler(-12, 0, -12), RightRotation = Quaternion.Euler(8, 0, 30),
            HasStock = true, StockPosition = new Vector3(0, -.012f, -.205f)
        };
    }

    [Serializable]
    public struct InteractionRequest
    {
        public HandSide Hand;
        public Pose Target;
        public float ReachTime, HoldTime, ReturnTime, PrepareTime;
        // Target-local approach arc and contact motion; gameplay owns the interacted object's movement.
        public Vector3 ApproachOffset, ContactOffset;
        [Range(0, 1)] public float Curl;
        public InteractionRequest(HandSide hand, Pose target, float reachTime = .3f, float holdTime = .35f,
            float returnTime = .3f, float prepareTime = .1f)
        {
            Hand = hand; Target = target; ReachTime = reachTime; HoldTime = holdTime; ReturnTime = returnTime;
            PrepareTime = prepareTime; ApproachOffset = new Vector3(0, .045f, -.04f); ContactOffset = Vector3.zero; Curl = 0;
        }
    }

    public static class AnimationMath
    {
        public static float Damp(float from, float to, float response, float dt) => Mathf.Lerp(from, to, 1 - Mathf.Exp(-response * dt));
        public static Vector3 Damp(Vector3 from, Vector3 to, float response, float dt) => Vector3.Lerp(from, to, 1 - Mathf.Exp(-response * dt));
        public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        public static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        public static bool Finite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w) && Quaternion.Dot(q, q) > .0001f;
        public static LimbTarget Blend(LimbTarget from, LimbTarget to, float weight) => new LimbTarget(
            Vector3.Lerp(from.Position, to.Position, weight), Quaternion.Slerp(from.Rotation, to.Rotation, weight),
            Vector3.Lerp(from.Hint, to.Hint, weight), curl: Mathf.Lerp(from.Curl, to.Curl, weight));
    }

}
