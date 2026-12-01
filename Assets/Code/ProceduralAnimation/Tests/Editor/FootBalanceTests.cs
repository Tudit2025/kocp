using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class FootBalanceTests
    {
        GameObject actor;
        SkeletonMetrics metrics;
        [SetUp] public void Setup()
        {
            actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            metrics = actor.GetComponent<HumanoidRigBinding>().CreateMetrics();
        }
        [TearDown] public void Cleanup() => Object.DestroyImmediate(actor);
        CharacterPose Pose(CharacterFrame frame, float offset)
        {
            Vector3 shift = Vector3.right * (offset * metrics.LegLength);
            return new CharacterPose {
                HipsOffset = Vector3.down * (.15f * metrics.LegLength),
                LeftFoot = new LimbTarget(frame.Point(metrics.LeftAnkle + shift), frame.Rotation, Vector3.zero, true),
                RightFoot = new LimbTarget(frame.Point(metrics.RightAnkle + shift), frame.Rotation, Vector3.zero, true),
                LeftSupport = 1, RightSupport = 1
            };
        }
        static float Roll(CharacterPose pose)
        {
            Vector3 up = PoseComposer.ChestRotation(pose) * Vector3.up;
            return Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg;
        }
        void Tick(BodyPoseModel body, MotionContext motion, CharacterFrame frame, AnimationInput input,
            DetailSettings settings, CharacterPose pose, int count = 180)
        {
            for (int i = 0; i < count; i++)
            {
                motion.Tick(frame, input, metrics, settings, 1f / 60);
                pose.SpineRotation = Quaternion.Euler(30, 0, 0); pose.ChestRotation = Quaternion.identity;
                body.ApplyBalance(frame, input, metrics, settings, motion, 0, 1f / 60, pose);
            }
        }
        [TestCase(.25f)] [TestCase(-.25f)]
        public void TorsoCountersTheActualFootMidpoint(float offset)
        {
            var frame = new CharacterFrame(Vector3.zero, Quaternion.identity);
            var pose = Pose(frame, offset); var settings = new DetailSettings();
            Tick(new BodyPoseModel(), new MotionContext(), frame, new AnimationInput { Grounded = true }, settings, pose);
            Vector3 up = PoseComposer.ChestRotation(pose) * Vector3.up;
            Assert.That(up.x * Mathf.Sign(offset), Is.LessThan(-.08f), "Feet right must tilt the upper body left, and vice versa");
            Assert.That(Mathf.Abs(Roll(pose)), Is.InRange(5, settings.MaximumFootBalanceLean + .001f));
            Assert.That(up.z, Is.EqualTo(.5f).Within(.001f), "Keep the existing forward lean while adding lateral balance");
        }
        [Test] public void WorldRotationAndScaleDoNotChangeTheBalanceResponse()
        {
            float? reference = null;
            foreach (float scale in new[] { .65f, 1f, 1.5f })
            foreach (float yaw in new[] { 0f, 120f })
            {
                var frame = new CharacterFrame(new Vector3(12, 3, -7), Quaternion.Euler(0, yaw, 0), scale);
                var pose = Pose(frame, .1f);
                Tick(new BodyPoseModel(), new MotionContext(), frame, new AnimationInput { Grounded = true }, new DetailSettings(), pose);
                if (reference.HasValue) Assert.That(Roll(pose), Is.EqualTo(reference.Value).Within(.001f));
                else reference = Roll(pose);
            }
        }
        [Test] public void AlternatingSupportDoesNotRockASymmetricalStance()
        {
            var body = new BodyPoseModel(); var motion = new MotionContext();
            var frame = new CharacterFrame(Vector3.zero, Quaternion.identity); var pose = Pose(frame, 0);
            for (int i = 0; i < 120; i++)
            {
                pose.LeftSupport = i % 2; pose.RightSupport = 1 - pose.LeftSupport;
                Tick(body, motion, frame, new AnimationInput { Grounded = true }, new DetailSettings(), pose, 1);
                Assert.That(Mathf.Abs(Roll(pose)), Is.LessThan(.001f));
            }
        }
        [Test] public void AimAttenuationLimitAndDisableAreEffective()
        {
            var frame = new CharacterFrame(Vector3.zero, Quaternion.identity); var settings = new DetailSettings();
            float Evaluate(float aim, float weight)
            {
                settings.FootBalanceWeight = weight; var pose = Pose(frame, 2);
                Tick(new BodyPoseModel(), new MotionContext(), frame, new AnimationInput { Grounded = true, Weapon = 1, Aim = aim }, settings, pose);
                return Roll(pose);
            }
            float ready = Evaluate(0, .65f), aimed = Evaluate(1, .65f);
            Assert.That(ready, Is.InRange(4, settings.MaximumFootBalanceLean));
            Assert.That(aimed, Is.EqualTo(ready * settings.FootBalanceAimWeight).Within(.001f));
            Assert.That(Evaluate(0, 0), Is.EqualTo(0).Within(.001f));
        }
        [Test] public void BalanceSmoothlyReturnsAndResetClearsInertia()
        {
            var body = new BodyPoseModel(); var motion = new MotionContext(); var settings = new DetailSettings();
            var frame = new CharacterFrame(Vector3.zero, Quaternion.identity); var pose = Pose(frame, .2f);
            var input = new AnimationInput { Grounded = true };
            Tick(body, motion, frame, input, settings, pose, 1); float first = Roll(pose);
            Tick(body, motion, frame, input, settings, pose); float peak = Roll(pose);
            Assert.That(first, Is.GreaterThan(0)); Assert.That(first, Is.LessThan(peak * .2f));
            pose = Pose(frame, 0); Tick(body, motion, frame, input, settings, pose, 1);
            Assert.That(Roll(pose), Is.GreaterThan(peak * .8f));
            Tick(body, motion, frame, input, settings, pose); Assert.That(Mathf.Abs(Roll(pose)), Is.LessThan(.001f));
            pose = Pose(frame, .2f); Tick(body, motion, frame, input, settings, pose);
            body.Reset(); pose = Pose(frame, 0); Tick(body, motion, frame, input, settings, pose, 1);
            Assert.That(Mathf.Abs(Roll(pose)), Is.LessThan(.001f));
        }
        [Test] public void FlightReducesFeedbackAndDetailsCanSuppressIt()
        {
            var frame = new CharacterFrame(Vector3.zero, Quaternion.identity); var settings = new DetailSettings();
            float Evaluate(bool grounded, float support, bool suppress)
            {
                var pose = Pose(frame, .2f); pose.LeftSupport = pose.RightSupport = support;
                Tick(new BodyPoseModel(), new MotionContext(), frame,
                    new AnimationInput { Grounded = grounded, SuppressDetails = suppress }, settings, pose);
                return Roll(pose);
            }
            float supported = Evaluate(true, 1, false);
            Assert.That(Evaluate(true, 0, false), Is.EqualTo(supported * .35f).Within(.001f));
            Assert.That(Evaluate(false, 0, false), Is.EqualTo(0).Within(.001f));
            Assert.That(Evaluate(true, 1, true), Is.EqualTo(0).Within(.001f));
        }
    }
}
