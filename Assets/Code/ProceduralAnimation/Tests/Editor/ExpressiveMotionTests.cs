using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class ExpressiveMotionTests
    {
        const string Prefab = "Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab";
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        static float Yaw(Quaternion q) => Mathf.DeltaAngle(0, q.eulerAngles.y);
        static AnimationInput Idle => AnimationInput.Idle(new Vector3(0, 1.4f, 10));
        static GameObject Actor(out ProceduralAnimator animator)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            animator = actor.GetComponent<ProceduralAnimator>(); animator.Initialize(new Ground()); return actor;
        }
        static ProceduralAnimationController Core(SkeletonMetrics m, int seed = 0) =>
            new ProceduralAnimationController(m, new AnimationSettings(), new Ground(), WeaponGripData.Rifle, seed);

        [Test]
        public void HeadLeadsChestAndNeckSharesTheResidualLook()
        {
            var actor = Actor(out var animation);
            try
            {
                var input = Idle; input.LookWeight = 1; input.LookPoint = new Vector3(5, 1.5f, 6);
                for (int i = 0; i < 6; i++) animation.Evaluate(input, 1f / 60);
                var pose = animation.CurrentPose;
                float head = Yaw(PoseComposer.ChestRotation(pose) * pose.NeckRotation * pose.HeadRotation);
                float chest = Yaw(PoseComposer.ChestRotation(pose));
                Assert.That(head, Is.GreaterThan(chest + 8));
                Assert.That(Quaternion.Angle(pose.NeckRotation, Quaternion.identity), Is.GreaterThan(1));
                input.LookPoint = new Vector3(10, 1.5f, -10);
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                Assert.That(Mathf.Abs(Yaw(pose.NeckRotation * pose.HeadRotation)), Is.LessThanOrEqualTo(55.1f));
                Assert.That(Mathf.Abs(pose.SuggestedTurnDegrees), Is.GreaterThan(20));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void HeadRemainsLevelInKneelingCrouchAndSupportFootStaysPlanted()
        {
            var actor = Actor(out var animation);
            try
            {
                var input = Idle; input.LookWeight = 1; input.LookPoint = new Vector3(0, 1.55f, 1000);
                for (int i = 0; i < 90; i++) animation.Evaluate(input, 1f / 60);
                input.Crouch = 1;
                for (int i = 0; i < 90; i++) animation.Evaluate(input, 1f / 60);
                Vector3 foot = animation.Rig[BoneId.LeftFoot].Transform.position;
                for (int i = 0; i < 60; i++) animation.Evaluate(input, 1f / 60);
                Vector3 forward = animation.Rig[BoneId.Head].Transform.rotation * Vector3.forward;
                Assert.That(Mathf.Abs(forward.y), Is.LessThan(.035f));
                Assert.That(Vector3.Distance(foot, animation.Rig[BoneId.LeftFoot].Transform.position), Is.LessThan(.002f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [TestCase(-50)] [TestCase(0)] [TestCase(50)]
        public void ShoulderAndTorsoMotionPreserveBothWeaponGrips(float degrees)
        {
            var actor = Actor(out var animation);
            try
            {
                var input = Idle; input.Weapon = input.Aim = 1;
                input.AimPoint = Quaternion.Euler(0, degrees, 0) * Vector3.forward * 10 + Vector3.up * 1.35f;
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                Assert.That(Vector3.Distance(animation.Rig[BoneId.LeftHand].Transform.position, animation.Weapon.LeftGrip.position), Is.LessThan(.005f));
                Assert.That(Vector3.Distance(animation.Rig[BoneId.RightHand].Transform.position, animation.Weapon.RightGrip.position), Is.LessThan(.005f));
                Assert.That(Quaternion.Angle(animation.CurrentPose.LeftShoulderRotation, Quaternion.identity), Is.GreaterThan(3));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void BreathingIsSeededRepeatableAndReducedWhileAiming()
        {
            var actor = Actor(out var animation);
            try
            {
                var metrics = animation.Rig.CreateMetrics(); var idle = Idle; var aim = idle; aim.Aim = 1;
                var a = Core(metrics, 17); var b = Core(metrics, 17); var c = Core(metrics, 19); var aimed = Core(metrics, 17);
                var frame = new CharacterFrame(Vector3.zero, Quaternion.identity);
                float idlePeak = 0, aimedPeak = 0, different = 0;
                for (int i = 0; i < 300; i++)
                {
                    var pa = a.Evaluate(frame, idle, 1f / 60); var pb = b.Evaluate(frame, idle, 1f / 60);
                    var pc = c.Evaluate(frame, idle, 1f / 60); var pd = aimed.Evaluate(frame, aim, 1f / 60);
                    Assert.That(pa.Breath, Is.EqualTo(pb.Breath));
                    if (i > 60) { idlePeak = Mathf.Max(idlePeak, Mathf.Abs(pa.Breath)); aimedPeak = Mathf.Max(aimedPeak, Mathf.Abs(pd.Breath)); }
                    different += Mathf.Abs(pa.Breath - pc.Breath);
                }
                Assert.That(different, Is.GreaterThan(.1f)); Assert.That(idlePeak, Is.GreaterThan(.5f));
                Assert.That(aimedPeak, Is.LessThan(idlePeak * .25f));
                a.Reset(); b.Reset();
                Assert.That(a.Evaluate(frame, idle, .1f).HeadRotation, Is.EqualTo(b.Evaluate(frame, idle, .1f).HeadRotation));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void InteractionPreparesContactsOnceAndReturnsSmoothlyFromMovedContact()
        {
            var model = new InteractionModel(); int contacts = 0; model.Contact += () => contacts++;
            var request = new InteractionRequest(HandSide.Left, new Pose(new Vector3(.2f, 1.2f, .4f), Quaternion.identity), .3f, .4f, .3f, .12f)
            { ContactOffset = new Vector3(0, 0, -.12f) };
            model.Begin(request); model.Tick(.06f);
            Assert.That(model.Phase, Is.EqualTo(InteractionPhase.Prepare)); Assert.That(model.Weight, Is.Zero); Assert.That(model.BodyWeight, Is.GreaterThan(0));
            model.Tick(.5f); Assert.That(contacts, Is.EqualTo(1));
            Assert.That(model.Target.position.z, Is.LessThan(request.Target.position.z));
            Pose last = model.Target; float weight = model.Weight; model.Cancel(); model.Tick(.001f);
            Assert.That(model.Target.position, Is.EqualTo(last.position)); Assert.That(model.Weight, Is.GreaterThan(weight - .001f));
            model.Tick(1); Assert.That(contacts, Is.EqualTo(1)); Assert.That(model.Active, Is.False);
        }
        [Test]
        public void FiringMovesChestWhileHeadCompensates()
        {
            var actor = Actor(out var animation);
            try
            {
                var input = Idle; input.Aim = input.Weapon = 1;
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                Quaternion head = animation.Rig[BoneId.Head].Transform.rotation, chest = animation.Rig[BoneId.Chest].Transform.rotation;
                animation.Fire(); for (int i = 0; i < 6; i++) animation.Evaluate(input, 1f / 60);
                Assert.That(Quaternion.Angle(chest, animation.Rig[BoneId.Chest].Transform.rotation), Is.GreaterThan(.4f));
                Assert.That(Quaternion.Angle(head, animation.Rig[BoneId.Head].Transform.rotation), Is.LessThan(.7f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void WeightTransferAndCounterTwistFollowActualFootPositions()
        {
            var actor = Actor(out var animation);
            try
            {
                var input = Idle; input.Velocity = Vector3.forward * 1.25f;
                float minShift = 0, maxShift = 0, twist = 0, handArc = 0;
                for (int i = 0; i < 180; i++)
                {
                    actor.transform.position += input.Velocity / 60;
                    var pose = animation.Evaluate(input, 1f / 60);
                    minShift = Mathf.Min(minShift, pose.HipsOffset.x); maxShift = Mathf.Max(maxShift, pose.HipsOffset.x);
                    if (i > 60 && Mathf.Abs(Yaw(pose.HipsRotation)) > 1)
                    { Assert.That(Yaw(pose.HipsRotation) * Yaw(pose.ChestRotation), Is.LessThan(0)); twist++; }
                    handArc = Mathf.Max(handArc, Mathf.Abs(pose.LeftHand.Position.z - pose.RightHand.Position.z));
                }
                Assert.That(minShift, Is.LessThan(-.008f)); Assert.That(maxShift, Is.GreaterThan(.008f));
                Assert.That(twist, Is.GreaterThan(20)); Assert.That(handArc, Is.GreaterThan(.15f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void OptionalBonesAndLegacySixteenSlotBindingsRemainUsable()
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            try
            {
                var animation = actor.GetComponent<ProceduralAnimator>();
                Array.Resize(ref animation.Rig.Bones, 16);
                animation.Initialize(new Ground());
                var input = Idle; input.LookWeight = 1; input.LookPoint = new Vector3(4, 1.5f, 5);
                for (int i = 0; i < 90; i++) animation.Evaluate(input, 1f / 60);
                Assert.That(animation.Rig.Bones.Length, Is.EqualTo((int)BoneId.Count));
                Assert.That(animation.Rig.HasBone(BoneId.Neck), Is.False);
                Assert.That(Quaternion.Angle(animation.CurrentPose.NeckRotation, Quaternion.identity), Is.LessThan(.001f));
                Assert.That(AnimationMath.Finite(animation.Rig[BoneId.LeftHand].Transform.position));
                Assert.That(Yaw(animation.Rig[BoneId.Head].Transform.rotation), Is.GreaterThan(20));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void MotionFilteringBoundsAccelerationAndTurningAndResetClearsIt()
        {
            var actor = Actor(out var animation);
            try
            {
                var motion = new MotionContext(); var metrics = animation.Rig.CreateMetrics(); var settings = new DetailSettings(); var input = Idle;
                motion.Tick(new CharacterFrame(Vector3.zero, Quaternion.identity), input, metrics, settings, .016f);
                input.Velocity = new Vector3(1000, 0, 1000);
                motion.Tick(new CharacterFrame(Vector3.zero, Quaternion.Euler(0, 160, 0)), input, metrics, settings, .016f);
                Assert.That(motion.LocalAcceleration.magnitude, Is.LessThanOrEqualTo(settings.MaximumAcceleration * metrics.Size));
                Assert.That(Mathf.Abs(motion.YawRate), Is.LessThanOrEqualTo(360));
                motion.Reset(); Assert.That(motion.LocalAcceleration, Is.EqualTo(Vector3.zero)); Assert.That(motion.YawRate, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void SpringSettlesConsistentlyAtDifferentFrameRates()
        {
            PoseSpring a = default, b = default; a.Velocity = b.Velocity = 20;
            for (int i = 0; i < 30; i++) a.Tick(0, 12, 1f / 30);
            for (int i = 0; i < 120; i++) b.Tick(0, 12, 1f / 120);
            Assert.That(a.Value, Is.EqualTo(b.Value).Within(.00001f));
            Assert.That(Mathf.Abs(a.Value), Is.LessThan(.001f));
        }
        [Test]
        public void AirborneStateReleasesBothSupportWeights()
        {
            var actor = Actor(out var animation);
            try
            {
                animation.Evaluate(Idle, .016f);
                var airborne = Idle; airborne.Grounded = false;
                var pose = animation.Evaluate(airborne, .016f);
                Assert.That(pose.LeftSupport + pose.RightSupport, Is.Zero);
                Assert.That(pose.LeftFoot.Planted || pose.RightFoot.Planted, Is.False);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
