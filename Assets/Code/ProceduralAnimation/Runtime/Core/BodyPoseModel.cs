using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class BodyPoseModel
    {
        float pelvisY, shift;
        PoseSpring forwardLean, sideLean;
        public void Reset() { pelvisY = shift = 0; forwardLean.Reset(); sideLean.Reset(); }
        public void Evaluate(CharacterFrame frame, AnimationInput input, GaitPlanner gait, SkeletonMetrics m,
            AnimationSettings settings, MotionContext motion, LookPoseModel look, SecondaryMotionModel secondary,
            RecoilModel recoil, InteractionModel interaction, float dt, CharacterPose pose)
        {
            DetailSettings d = settings.Details;
            float detail = motion.DetailWeight, movement = motion.Movement;
            float run = input.Sprint * (1 - input.Crouch) * movement;
            float leftSign = Mathf.Sign(m.LeftHip.x);
            float support = (gait.LeftSupport - gait.RightSupport) * leftSign;
            shift = AnimationMath.Damp(shift, support * d.WeightShift * (1 + input.Crouch * .3f) * movement,
                settings.BodyResponse, dt);
            float reach = interaction.BodyWeight * detail;
            Vector3 reachDirection = interaction.Active ? frame.LocalVector(interaction.Target.position - frame.Point(m.Chest)).normalized : Vector3.zero;
            float x = (shift + secondary.IdleShift + reachDirection.x * d.InteractionShift * reach) * m.Size * detail;
            float z = (-.06f * input.Crouch + reachDirection.z * d.InteractionShift * reach) * m.Size;
            float swingHeight = Mathf.Max(Mathf.Sin(gait.LeftSwing * Mathf.PI), Mathf.Sin(gait.RightSwing * Mathf.PI));
            float bob = (swingHeight - .5f) * Mathf.Lerp(settings.WalkBob, settings.RunBob, run) * movement;
            float desiredY = (-.035f - input.Crouch * settings.CrouchDrop + bob - gait.LandingImpact * .012f * detail) * m.LegLength;
            float hipYaw = -leftSign * gait.Stride * d.PelvisTwist * movement * (1 - input.Aim * .65f) * detail;
            pose.HipsRotation = Quaternion.Euler(0, hipYaw, -support * 1.4f * movement * (1 - input.Crouch) * detail);
            Vector3 leftHip = m.Hips + pose.HipsRotation * (m.LeftHip - m.Hips);
            Vector3 rightHip = m.Hips + pose.HipsRotation * (m.RightHip - m.Hips);
            desiredY = LimitHeight(frame, gait.Left, leftHip, m.LeftLegLength, x, z, desiredY);
            desiredY = LimitHeight(frame, gait.Right, rightHip, m.RightLegLength, x, z, desiredY);
            pelvisY = desiredY < pelvisY ? desiredY : AnimationMath.Damp(pelvisY, desiredY, settings.BodyResponse, dt);
            pose.HipsOffset = new Vector3(x, pelvisY, z);
            forwardLean.Tick(Mathf.Clamp(motion.LocalAcceleration.z / m.Size * d.AccelerationLean, -d.MaximumLean, d.MaximumLean),
                d.BodyInertiaFrequency, dt);
            float turnLean = -motion.YawRate * motion.LocalVelocity.magnitude / m.Size * d.TurnLean;
            sideLean.Tick(Mathf.Clamp(turnLean - motion.LocalAcceleration.x / m.Size * .7f, -d.MaximumLean, d.MaximumLean), d.BodyInertiaFrequency, dt);
            float lean = settings.CrouchLean * input.Crouch + settings.RunLean * run + forwardLean.Value * detail +
                reach * d.InteractionLean * Mathf.Clamp01(reachDirection.z);
            float twist = leftSign * gait.Stride * d.ChestCounterTwist * movement * (1 - input.Aim * .85f) * detail;
            float recoilPitch = recoil.BodyAngle * detail;
            pose.SpineRotation = Quaternion.Euler(lean + look.TorsoPitch * .35f - recoilPitch * .35f,
                look.TorsoYaw * .4f - hipYaw * .4f, sideLean.Value * .65f * detail);
            pose.ChestRotation = Quaternion.Euler(look.TorsoPitch * .65f - lean * .25f + secondary.Breath - recoilPitch * .65f,
                look.TorsoYaw * .6f + twist - hipYaw * .6f, sideLean.Value * .35f * detail);
            pose.Crouch = input.Crouch; pose.GaitPhase = gait.Phase; pose.Speed = gait.Speed;
            pose.LeftSupport = gait.LeftSupport; pose.RightSupport = gait.RightSupport; pose.Breath = secondary.Breath;
            pose.LeftToesRotation = Quaternion.Euler(-Mathf.Sin(gait.LeftSwing * Mathf.PI) * d.ToeFlex * detail, 0, 0);
            pose.RightToesRotation = Quaternion.Euler(-Mathf.Sin(gait.RightSwing * Mathf.PI) * d.ToeFlex * detail, 0, 0);
        }
        static float LimitHeight(CharacterFrame frame, LimbTarget foot, Vector3 hip, float length, float xShift, float zShift, float height)
        {
            Vector3 target = frame.InversePoint(foot.Position);
            float x = target.x - hip.x - xShift, z = target.z - hip.z - zShift;
            float reach = length * .985f;
            float vertical = Mathf.Sqrt(Mathf.Max(.025f * length * length, reach * reach - x * x - z * z));
            return Mathf.Max(-length * .68f, Mathf.Min(height, target.y + vertical - hip.y));
        }
        public static Vector3 UpperPoint(Vector3 point, SkeletonMetrics m, CharacterPose pose) => PoseComposer.UpperPoint(point, m, pose);
    }
}
