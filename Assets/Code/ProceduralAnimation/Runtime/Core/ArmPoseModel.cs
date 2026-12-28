using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class ArmPoseModel
    {
        PoseSpring swing;
        Vector3 leftHint, rightHint;
        bool hintsInitialized;
        Quaternion leftWrist = Quaternion.identity, rightWrist = Quaternion.identity;
        bool wristsInitialized;
        public void Evaluate(CharacterFrame frame, AnimationInput input, SkeletonMetrics m, DetailSettings settings, MotionContext motion,
            GaitPlanner gait, RecoilModel recoil, InteractionModel interaction, float weaponWeight, float dt, CharacterPose pose,
            out LimbTarget left, out LimbTarget right)
        {
            float run = input.Sprint * (1 - input.Crouch) * motion.Movement;
            float angle = Mathf.Lerp(settings.WalkArmSwing, settings.RunArmSwing, run);
            swing.Tick(gait.Stride * angle * motion.Movement, settings.ArmFrequency, dt, .72f);
            float shoulderBreath = pose.Breath * .5f;
            Quaternion Shoulder(bool isLeft)
            {
                float sign = Mathf.Sign(isLeft ? m.LeftShoulder.x : m.RightShoulder.x);
                float reaching = interaction.Active && (interaction.Hand == HandSide.Left) == isLeft ? interaction.BodyWeight : 0;
                float protract = weaponWeight * Mathf.Lerp(4, 7, input.Aim) + reaching * settings.ShoulderReach;
                float swingFollow = (isLeft ? -1 : 1) * swing.Value * .11f * (1 - weaponWeight);
                return Quaternion.Euler(-recoil.BodyAngle * weaponWeight * .35f,
                    -sign * (protract + swingFollow) * motion.DetailWeight,
                    -sign * (shoulderBreath + run * 1.4f) * motion.DetailWeight);
            }
            pose.LeftShoulderRotation = Shoulder(true); pose.RightShoulderRotation = Shoulder(false);
            left = FreeHand(HandSide.Left, -swing.Value, run, frame, m, motion, settings, pose);
            right = FreeHand(HandSide.Right, swing.Value, run, frame, m, motion, settings, pose);
            Quaternion inverseFrame = Quaternion.Inverse(frame.Rotation);
            Quaternion lRotation = inverseFrame * left.Rotation;
            Quaternion rRotation = inverseFrame * right.Rotation;
            if (!wristsInitialized) { leftWrist = lRotation; rightWrist = rRotation; wristsInitialized = true; }
            float wristResponse = 1 - Mathf.Exp(-22 * dt);
            leftWrist = Quaternion.Slerp(leftWrist, lRotation, wristResponse);
            rightWrist = Quaternion.Slerp(rightWrist, rRotation, wristResponse);
            Vector3 HeldHint(bool isLeft)
            {
                Vector3 origin = isLeft ? m.LeftShoulder : m.RightShoulder;
                float sign = Mathf.Sign(origin.x);
                Vector3 point = origin + new Vector3(sign * Mathf.Lerp(.20f, .12f, input.Aim),
                    isLeft ? -.25f : -.22f, Mathf.Lerp(-.08f, .015f, input.Aim)) * m.Size;
                HandSide side=isLeft?HandSide.Left:HandSide.Right;
                Vector3 runHint=PoseComposer.ArmOrigin(side,m,pose)+RunCycle.ElbowDirection(gait.Phase,origin.x>0)*
                    (isLeft?m.LeftUpperArmLength:m.RightUpperArmLength);
                return Vector3.Lerp(PoseComposer.ArmPoint(side, point, m, pose),runHint,pose.RunArmSwing);
            }
            Vector3 l = Vector3.Lerp(frame.InversePoint(left.Hint), HeldHint(true), weaponWeight);
            Vector3 r = Vector3.Lerp(frame.InversePoint(right.Hint), HeldHint(false), weaponWeight);
            if (!hintsInitialized) { leftHint = l; rightHint = r; hintsInitialized = true; }
            leftHint = AnimationMath.Damp(leftHint, l, settings.ElbowResponse, dt);
            rightHint = AnimationMath.Damp(rightHint, r, settings.ElbowResponse, dt);
            left = new LimbTarget(left.Position, frame.Rotation * leftWrist, frame.Point(leftHint), curl: .15f);
            right = new LimbTarget(right.Position, frame.Rotation * rightWrist, frame.Point(rightHint), curl: .15f);
        }
        static LimbTarget FreeHand(HandSide side, float swing, float run, CharacterFrame frame,
            SkeletonMetrics m, MotionContext motion, DetailSettings settings, CharacterPose pose)
        {
            bool left = side == HandSide.Left;
            Vector3 shoulder = left ? m.LeftShoulder : m.RightShoulder;
            float sign = Mathf.Sign(shoulder.x);
            float length = left ? m.LeftArmLength : m.RightArmLength;
            float upperLength = left ? m.LeftUpperArmLength : m.RightUpperArmLength;
            float detail = motion.DetailWeight;
            float elbow = Mathf.Lerp(9, Mathf.Lerp(settings.WalkElbow, settings.RunElbow, run), motion.Movement) * detail + 5;
            float a = (swing * detail - 4) * Mathf.Deg2Rad, b = a + elbow * Mathf.Deg2Rad;
            float lateral = .08f + Mathf.Clamp(Mathf.Abs(motion.YawRate) / 360, 0, .12f) * detail;
            Vector3 upper = new Vector3(sign * lateral, -Mathf.Cos(a), Mathf.Sin(a)).normalized;
            Vector3 forearm = new Vector3(sign * .035f, -Mathf.Cos(b), Mathf.Sin(b)).normalized;
            Vector3 elbowPoint = shoulder + upper * upperLength;
            Vector3 point = elbowPoint + forearm * (length - upperLength);
            Vector3 handPoint = PoseComposer.ArmPoint(side, point, m, pose);
            Vector3 handForward = frame.Rotation * (handPoint - PoseComposer.ArmPoint(side, elbowPoint, m, pose));
            Vector3 palm = frame.Rotation * PoseComposer.ChestRotation(pose) * (Vector3.right * -sign);
            Quaternion rotation = Quaternion.LookRotation(handForward, palm);
            return new LimbTarget(frame.Point(handPoint), rotation,
                frame.Point(PoseComposer.ArmPoint(side, elbowPoint + Vector3.right * sign * .025f * m.Size, m, pose)));
        }
        public void Reset() { swing.Reset(); hintsInitialized = wristsInitialized = false; }
    }
}
