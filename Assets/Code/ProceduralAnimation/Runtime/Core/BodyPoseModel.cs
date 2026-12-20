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
            float run = gait.RunWeight;
            float stability = Mathf.Lerp(1, .18f, input.Weapon * (1 - run * .5f));
            float leftSign = Mathf.Sign(m.LeftHip.x);
            float support = (gait.LeftSupport - gait.RightSupport) * leftSign;
            shift = AnimationMath.Damp(shift, support * d.WeightShift * (1 + input.Crouch * .3f) * movement * stability,
                settings.BodyResponse, dt);
            float reach = interaction.BodyWeight * detail;
            Vector3 reachDirection = interaction.Active ? frame.LocalVector(interaction.Target.position - frame.Point(m.Chest)).normalized : Vector3.zero;
            float x = (shift + secondary.IdleShift + reachDirection.x * d.InteractionShift * reach) * m.Size * detail;
            float z = (-.06f * input.Crouch + reachDirection.z * d.InteractionShift * reach) * m.Size;
            float swingHeight = Mathf.Max(Mathf.Sin(gait.LeftSwing * Mathf.PI), Mathf.Sin(gait.RightSwing * Mathf.PI));
            float bob = (swingHeight - .5f) * settings.WalkBob * (1 - run) * movement;
            float drop = Mathf.Lerp(settings.StandingDrop, settings.RunDrop, run);
            float desiredY = (-drop - input.Crouch * settings.CrouchDrop + bob - gait.LandingImpact * .012f * detail * (1 - run)) * m.LegLength;
            float hipYaw = -leftSign * gait.Stride * d.PelvisTwist * movement * stability * detail;
            float pelvisPitch = (settings.RunPelvisLean + RunCycle.PelvisPitch(gait.Phase)) * run;
            pose.HipsRotation = Quaternion.Euler(pelvisPitch, hipYaw, -support * 1.4f * movement * (1 - input.Crouch) * stability * detail);
            Vector3 leftHip = m.Hips + pose.HipsRotation * (m.LeftHip - m.Hips);
            Vector3 rightHip = m.Hips + pose.HipsRotation * (m.RightHip - m.Hips);
            // Ground support may lower the pelvis on uneven terrain. An airborne recovery
            // foot must not pull the whole body down to compensate for a stale target.
            float runBob = gait.VerticalOffset * m.LegLength;
            if (gait.Left.Planted) desiredY = LimitHeight(frame, gait.Left, leftHip, m.LeftLegLength, x, z, desiredY + runBob) - runBob;
            if (gait.Right.Planted) desiredY = LimitHeight(frame, gait.Right, rightHip, m.RightLegLength, x, z, desiredY + runBob) - runBob;
            pelvisY = desiredY < pelvisY ? desiredY : AnimationMath.Damp(pelvisY, desiredY, settings.BodyResponse, dt);
            // Filter stance/terrain changes, not the already continuous stride signal. Filtering
            // the latter twice erased the reference's rise and delayed it past foot contact.
            pose.HipsOffset = new Vector3(x, pelvisY + runBob, z);
            forwardLean.Tick(Mathf.Clamp(motion.LocalAcceleration.z / m.Size * d.AccelerationLean, -d.MaximumLean, d.MaximumLean),
                d.BodyInertiaFrequency, dt);
            float stanceLean = settings.StandingLean * (1 - input.Crouch * .6f) + settings.CrouchLean * input.Crouch;
            float lean = Mathf.Lerp(stanceLean, settings.RunLean + RunCycle.ChestPitch(gait.Phase), run) - pelvisPitch + forwardLean.Value * detail +
                reach * d.InteractionLean * Mathf.Clamp01(reachDirection.z);
            float twist = leftSign * gait.Stride * d.ChestCounterTwist * movement * stability * detail;
            float recoilPitch = recoil.BodyAngle;
            pose.SpineRotation = Quaternion.Euler(lean + look.TorsoPitch * .35f - recoilPitch * .35f,
                look.TorsoYaw * .4f - hipYaw * .4f, 0);
            // StandingLean and RunLean describe absolute torso lean; do not cancel it at the chest.
            pose.ChestRotation = Quaternion.Euler(look.TorsoPitch * .65f + secondary.Breath - recoilPitch * .65f,
                look.TorsoYaw * .6f + twist - hipYaw * .6f, 0);
            pose.Crouch = input.Crouch; pose.GaitPhase = gait.Phase; pose.Speed = gait.Speed;
            pose.LeftSupport = gait.LeftSupport; pose.RightSupport = gait.RightSupport; pose.Breath = secondary.Breath;
            pose.GaitFlight = gait.FlightWeight;
            pose.LeftToesRotation = Quaternion.Euler(-gait.LeftToePitch - Mathf.Sin(gait.LeftSwing * Mathf.PI) * d.ToeFlex * detail, 0, 0);
            pose.RightToesRotation = Quaternion.Euler(-gait.RightToePitch - Mathf.Sin(gait.RightSwing * Mathf.PI) * d.ToeFlex * detail, 0, 0);
        }
        // Resolve lateral balance once, after gait/kneeling have chosen the displayed feet and hips,
        // and before head stabilization, shoulder contact and hand IK targets are computed.
        public void ApplyBalance(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, DetailSettings d,
            MotionContext motion, float run, float dt, CharacterPose pose)
        {
            Vector3 hips = m.Hips + pose.HipsOffset + pose.HipsRotation * ((m.LeftHip + m.RightHip) * .5f - m.Hips);
            Vector3 feet = frame.InversePoint((pose.LeftFoot.Position + pose.RightFoot.Position) * .5f);
            // Use both feet's geometric midpoint. Alternating stance-foot weights would introduce
            // a left/right wobble even when the two legs are evenly distributed around the body.
            float offset = (feet.x - hips.x) / m.LegLength;
            offset = Mathf.Sign(offset) * Mathf.Max(0, Mathf.Abs(offset) - d.FootBalanceDeadZone);
            float counterLean = Mathf.Clamp(Mathf.Atan(offset) * Mathf.Rad2Deg * d.FootBalanceWeight,
                -d.MaximumFootBalanceLean, d.MaximumFootBalanceLean);
            float contact = input.Grounded ? Mathf.Lerp(.35f, 1, Mathf.Clamp01(pose.LeftSupport + pose.RightSupport)) : 0;
            float gripStability = Mathf.Lerp(1, .75f, input.Weapon * (1 - run)) * Mathf.Lerp(1, d.FootBalanceAimWeight, input.Aim);
            float stability = Mathf.Lerp(1, .18f, input.Weapon * (1 - run * .5f));
            float inertia = Mathf.Clamp(-motion.YawRate * motion.LocalVelocity.magnitude / m.Size * d.TurnLean -
                motion.LocalAcceleration.x / m.Size * .7f, -d.MaximumLean, d.MaximumLean) * stability;
            float limit = Mathf.Max(d.MaximumLean * stability, d.MaximumFootBalanceLean * gripStability);
            // The existing lateral spring owns both inputs; no second sway oscillator or bone writer.
            sideLean.Tick(Mathf.Clamp(inertia + counterLean * gripStability * contact, -limit, limit), d.BodyInertiaFrequency, dt);
            float roll = Mathf.Clamp(sideLean.Value, -limit, limit) * motion.DetailWeight;
            Vector3 spineAxis = Quaternion.Inverse(pose.HipsRotation) * Vector3.forward;
            pose.SpineRotation = Quaternion.AngleAxis(roll * .65f, spineAxis) * pose.SpineRotation;
            Vector3 chestAxis = Quaternion.Inverse(pose.HipsRotation * pose.SpineRotation) * Vector3.forward;
            pose.ChestRotation = Quaternion.AngleAxis(roll * .35f, chestAxis) * pose.ChestRotation;
        }
        static float LimitHeight(CharacterFrame frame, LimbTarget foot, Vector3 hip, float length, float xShift, float zShift, float height)
        {
            Vector3 target = frame.InversePoint(foot.Position);
            float x = target.x - hip.x - xShift, z = target.z - hip.z - zShift;
            float reach = length * .985f;
            float vertical = Mathf.Sqrt(Mathf.Max(.025f * length * length, reach * reach - x * x - z * z));
            return Mathf.Max(-length * .68f, Mathf.Min(height, target.y + vertical - hip.y));
        }
    }
}
