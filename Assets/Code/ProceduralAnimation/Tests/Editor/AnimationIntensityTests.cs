using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class AnimationIntensityTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        GameObject actor;
        SkeletonMetrics metrics;
        [SetUp] public void Setup()
        {
            actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            metrics = actor.GetComponent<HumanoidRigBinding>().CreateMetrics();
        }
        [TearDown] public void Cleanup() => Object.DestroyImmediate(actor);
        [TestCase(1.25f, 0f, 0f)] [TestCase(2.8f, 1f, 0f)] [TestCase(.65f, 0f, 1f)]
        public void FootContactFrequencyIncreasesByOneAndAHalf(float speed, float sprint, float crouch)
        {
            var normal = new GaitPlanner(metrics, new AnimationSettings { GaitSpeedMultiplier = 1, RunGaitSpeedMultiplier = 1 }, new Ground());
            var faster = new GaitPlanner(metrics, new AnimationSettings { GaitSpeedMultiplier = 1.5f, RunGaitSpeedMultiplier = 1.5f }, new Ground());
            var input = new AnimationInput { Grounded = true, Velocity = Vector3.forward * speed, Sprint = sprint, Crouch = crouch };
            int normalContacts = 0, fasterContacts = 0;
            for (int i = 0; i < 120 * 12; i++)
            {
                var frame = new CharacterFrame(input.Velocity * i / 120, Quaternion.identity);
                normal.Tick(frame, input, 1f / 120); faster.Tick(frame, input, 1f / 120);
                if (i < 120 * 2) continue;
                if (normal.LeftLanded) normalContacts++; if (normal.RightLanded) normalContacts++;
                if (faster.LeftLanded) fasterContacts++; if (faster.RightLanded) fasterContacts++;
            }
            Assert.That((float)fasterContacts / normalContacts, Is.EqualTo(1.5f).Within(.08f), "Actual foot contacts, not just the phase rate");
            Assert.That(faster.StepsPerSecond / normal.StepsPerSecond, Is.EqualTo(1.5f).Within(.001f));
        }
        [TestCase(1.25f, 0f)] [TestCase(.65f, 1f)]
        public void RunCadenceDoesNotChangeWalkingCrouchingOrStopping(float speed, float crouch)
        {
            var original = new GaitPlanner(metrics, new AnimationSettings { RunGaitSpeedMultiplier = 1.5f }, new Ground());
            var adjusted = new GaitPlanner(metrics, new AnimationSettings { RunGaitSpeedMultiplier = 1.2f }, new Ground());
            Vector3 position = Vector3.zero;
            for (int i = 0; i < 300; i++)
            {
                var input = new AnimationInput { Grounded = true, Crouch = crouch, Velocity = Vector3.forward * (i < 180 ? speed : 0) };
                position += input.Velocity / 60;
                var frame = new CharacterFrame(position, Quaternion.identity);
                original.Tick(frame, input, 1f / 60); adjusted.Tick(frame, input, 1f / 60);
                Assert.That(Vector3.Distance(original.Left.Position, adjusted.Left.Position), Is.LessThan(.00001f));
                Assert.That(Vector3.Distance(original.Right.Position, adjusted.Right.Position), Is.LessThan(.00001f));
            }
        }
        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void SprintUsesIndependentPostureAndCarryMotionWithoutMovingPlantedFeet(int fps)
        {
            var settings = new AnimationSettings();
            var controller = new ProceduralAnimationController(metrics, settings, new Ground(), WeaponGripData.Rifle);
            var input = new AnimationInput { Grounded = true, Weapon = 1, Sprint = 1, Velocity = Vector3.forward * 4.2f };
            Vector3 previousLeft = Vector3.zero, previousRight = Vector3.zero;
            bool leftPlanted = false, rightPlanted = false;
            float pitchMin = 99, pitchMax = -99, hipDropSum = 0; int flightFrames = 0, measuredFrames = 0;
            for (int i = 0; i < fps * 5; i++)
            {
                var frame = new CharacterFrame(input.Velocity * i / fps, Quaternion.identity);
                input.AimPoint = frame.Position + new Vector3(0, 1.35f, 10);
                var pose = controller.Evaluate(frame, input, 1f / fps);
                if (i > fps)
                {
                    measuredFrames++;
                    if (pose.LeftSupport + pose.RightSupport == 0) flightFrames++;
                    Vector3 up = PoseComposer.ChestRotation(pose) * Vector3.up;
                    Assert.That(Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg, Is.InRange(34, 40), "Reference chest lean, including pelvis tilt exactly once");
                    hipDropSum += pose.HipsOffset.y / metrics.LegLength;
                    if (leftPlanted && pose.LeftFoot.Planted) Assert.That(Vector3.Distance(previousLeft, pose.LeftFoot.Position), Is.LessThan(.0001f));
                    if (rightPlanted && pose.RightFoot.Planted) Assert.That(Vector3.Distance(previousRight, pose.RightFoot.Position), Is.LessThan(.0001f));
                    pitchMin = Mathf.Min(pitchMin, pose.WeaponCarryEuler.x); pitchMax = Mathf.Max(pitchMax, pose.WeaponCarryEuler.x);
                }
                previousLeft = pose.LeftFoot.Position; previousRight = pose.RightFoot.Position;
                leftPlanted = pose.LeftFoot.Planted; rightPlanted = pose.RightFoot.Planted;
            }
            Assert.That(pitchMax - pitchMin, Is.InRange(15, 24), "Reference wrist-axis pitch excursion, with filtered foot-contact motion");
            TestContext.WriteLine("Sprint " + fps + " FPS: flight=" + (float)flightFrames / measuredFrames + ", mean hip drop=" + hipDropSum / measuredFrames);
            Assert.That((float)flightFrames / measuredFrames, Is.InRange(.2f, .45f), "Real 4.2 m/s sprint retains meaningful support, not prolonged early-release flight");
            Assert.That(hipDropSum / measuredFrames, Is.GreaterThan(-.145f), "Raised mean sprint pelvis including compression");
            var finalFrame = new CharacterFrame(input.Velocity * 5, Quaternion.identity);
            input.AimPoint = finalFrame.Position + new Vector3(0, 1.35f, 10); input.Aim = 1;
            for (int i = 0; i < fps * 2; i++) controller.Evaluate(finalFrame, input, 1f / fps);
            Assert.That(controller.CurrentPose.WeaponCarryEuler.magnitude, Is.LessThan(.001f), "No sprint carry motion when aiming");
            input.Aim = 0; input.SuppressDetails = true;
            for (int i = 0; i < fps * 2; i++) controller.Evaluate(finalFrame, input, 1f / fps);
            Assert.That(controller.CurrentPose.WeaponCarryEuler.magnitude, Is.LessThan(.001f));
            controller.Reset(); Assert.That(controller.CurrentPose.WeaponCarryEuler, Is.EqualTo(Vector3.zero));
        }
        [TestCase(false)] [TestCase(true)]
        public void RecoilPositionRotationAndTorsoScaleOnceIncludingSustainedFire(bool authored)
        {
            var normalSettings = new AnimationSettings { VisualRecoilMultiplier = 1 };
            var strongerSettings = new AnimationSettings { VisualRecoilMultiplier = 1.5f };
            var normal = new RecoilModel(); var stronger = new RecoilModel();
            var impulse = new RecoilImpulse(new Vector3(.01f, .005f, -.055f), new Vector3(-4, .6f, 1), 18, .06f, 5, .25f);
            float bodyPeak = 0, positionPeak = 0;
            for (int i = 0; i < 240; i++)
            {
                if (i < 120 && i % 3 == 0)
                {
                    if (authored) { normal.Fire(normalSettings, impulse); stronger.Fire(strongerSettings, impulse); }
                    else { normal.Fire(normalSettings, 1); stronger.Fire(strongerSettings, 1); }
                }
                normal.Tick(1f / 120, normalSettings); stronger.Tick(1f / 120, strongerSettings);
                Assert.That(Vector3.Distance(stronger.Position, normal.Position * 1.5f), Is.LessThan(.00001f));
                Assert.That(Vector3.Distance(stronger.Euler, normal.Euler * 1.5f), Is.LessThan(.0001f));
                Assert.That(stronger.BodyAngle, Is.EqualTo(normal.BodyAngle * 1.5f).Within(.0001f));
                bodyPeak = Mathf.Max(bodyPeak, stronger.BodyAngle); positionPeak = Mathf.Max(positionPeak, normal.Position.magnitude);
            }
            Assert.That(bodyPeak, Is.GreaterThan(1), "Sustained fire must visibly drive the torso");
            float cap = authored ? impulse.MaximumDistance : normalSettings.MaximumRecoil;
            Assert.That(positionPeak, Is.EqualTo(cap).Within(.0001f), "The test must exercise the accumulation limit as well as isolated impulses");
        }
        [Test] public void AimedFireMovesTheActualChestWithoutMovingFootPlants()
        {
            float Fire(float scale)
            {
                var settings = new AnimationSettings { VisualRecoilMultiplier = scale };
                var rig = actor.GetComponent<HumanoidRigBinding>();
                var controller = new ProceduralAnimationController(metrics, settings, new Ground(), WeaponGripData.Rifle);
                var writer = new TransformPoseWriter(rig, new TwoBoneIKSolver());
                var input = new AnimationInput { Grounded = true, Weapon = 1, Aim = 1, SuppressDetails = true, AimPoint = new Vector3(0, 1.35f, 10) };
                for (int i = 0; i < 180; i++) writer.ApplyPose(rig.Frame, controller.Evaluate(rig.Frame, input, 1f / 60));
                Quaternion chest = rig[BoneId.Chest].Transform.rotation;
                Vector3 left = rig[BoneId.LeftFoot].Transform.position, right = rig[BoneId.RightFoot].Transform.position;
                controller.Fire(new RecoilImpulse(new Vector3(0, 0, -.015f), new Vector3(-2, 0, 0), 18, .06f, 8, .25f));
                writer.ApplyPose(rig.Frame, controller.Evaluate(rig.Frame, input, .08f));
                Assert.That(Vector3.Distance(left, rig[BoneId.LeftFoot].Transform.position), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(right, rig[BoneId.RightFoot].Transform.position), Is.LessThan(.0001f));
                float reaction = Quaternion.Angle(chest, rig[BoneId.Chest].Transform.rotation);
                Assert.That(reaction, Is.GreaterThan(.5f)); writer.RestorePose(); return reaction;
            }
            float normal = Fire(1), stronger = Fire(1.5f);
            Assert.That(stronger / normal, Is.EqualTo(1.5f).Within(.025f));
        }
    }
}
