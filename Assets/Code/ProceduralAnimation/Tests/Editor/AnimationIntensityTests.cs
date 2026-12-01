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
            var normal = new GaitPlanner(metrics, new AnimationSettings { GaitSpeedMultiplier = 1 }, new Ground());
            var faster = new GaitPlanner(metrics, new AnimationSettings { GaitSpeedMultiplier = 1.5f }, new Ground());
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
