using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class ProceduralAnimationTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        static SkeletonMetrics Metrics() => new SkeletonMetrics(new Vector3(0, .98f, 0), new Vector3(0, 1.16f, 0),
            new Vector3(0, 1.34f, 0), new Vector3(0, 1.55f, 0), new Vector3(.19f, 1.445f, 0), new Vector3(-.19f, 1.445f, 0),
            new Vector3(.097f, .94f, 0), new Vector3(-.097f, .94f, 0), new Vector3(.112f, .105f, .004f),
            new Vector3(-.112f, .105f, .004f), .55f, .55f, .836f, .836f);
        static CharacterFrame Frame(Vector3 position = default) => new CharacterFrame(position, Quaternion.identity);
        static ProceduralAnimationController Controller(AnimationSettings settings = null) =>
            new ProceduralAnimationController(Metrics(), settings ?? new AnimationSettings(), new Ground(), WeaponGripData.Rifle);

        [TestCase(.3f, .2f, .45f)] [TestCase(.3f, .2f, 3f)] [TestCase(.3f, .2f, 0f)]
        public void SolverPreservesLengthsWithReachableAndClampedTargets(float a, float b, float distance)
        {
            TwoBoneSolution result = new TwoBoneIKSolver().Solve(Vector3.zero, a, b, Vector3.forward * distance, Vector3.up, Vector3.forward);
            Assert.That(result.Joint.magnitude, Is.EqualTo(a).Within(.00001));
            Assert.That(Vector3.Distance(result.Joint, result.Tip), Is.EqualTo(b).Within(.00001));
            Assert.That(AnimationMath.Finite(result.Tip));
            if (distance == .45f) Assert.That(Vector3.Distance(result.Tip, Vector3.forward * distance), Is.LessThan(.00001));
            else Assert.That(result.ReachClamped);
        }
        [Test]
        public void CollinearPoleHasFiniteStableFallback()
        {
            var solver = new TwoBoneIKSolver();
            var a = solver.Solve(Vector3.zero, .5f, .5f, Vector3.up * .8f, Vector3.up * 3, Vector3.up);
            var b = solver.Solve(Vector3.zero, .5f, .5f, Vector3.up * .8f, Vector3.up * 3, Vector3.up);
            Assert.That(AnimationMath.Finite(a.Joint)); Assert.That(a.Joint, Is.EqualTo(b.Joint));
        }
        [Test]
        public void PlantedFeetStayInWorldSpaceDuringLocomotion()
        {
            var controller = Controller(); var input = AnimationInput.Idle(new Vector3(0, 1.3f, 10));
            input.Velocity = Vector3.forward * 1.25f;
            LimbTarget lastLeft = default, lastRight = default; int checks = 0;
            for (int step = 0; step < 240; step++)
            {
                var pose = controller.Evaluate(Frame(input.Velocity * step / 60), input, 1f / 60);
                if (step > 0 && lastLeft.Planted && pose.LeftFoot.Planted)
                { Assert.That(Vector3.Distance(lastLeft.Position, pose.LeftFoot.Position), Is.LessThan(.000001)); checks++; }
                if (step > 0 && lastRight.Planted && pose.RightFoot.Planted)
                { Assert.That(Vector3.Distance(lastRight.Position, pose.RightFoot.Position), Is.LessThan(.000001)); checks++; }
                lastLeft = pose.LeftFoot; lastRight = pose.RightFoot;
            }
            Assert.That(checks, Is.GreaterThan(100));
        }
        [Test]
        public void TeleportReinitializesFootPlants()
        {
            var controller = Controller(); var input = AnimationInput.Idle(Vector3.forward * 10);
            Vector3 initial = controller.Evaluate(Frame(), input, .016f).LeftFoot.Position;
            var pose = controller.Evaluate(Frame(Vector3.right * 30), input, .016f);
            Assert.That(pose.LeftFoot.Position.x, Is.EqualTo(initial.x + 30).Within(.001));
        }
        [Test]
        public void RecoilDecayIsIndependentOfFrameSubdivision()
        {
            var settings = new AnimationSettings(); var a = new RecoilModel(); var b = new RecoilModel();
            a.Fire(settings, 1); b.Fire(settings, 1);
            for (int i = 0; i < 6; i++) a.Tick(1f / 30, settings);
            for (int i = 0; i < 24; i++) b.Tick(1f / 120, settings);
            Assert.That(a.Distance, Is.EqualTo(b.Distance).Within(.000001));
            Assert.That(a.Angle, Is.EqualTo(b.Angle).Within(.00001));
        }
        [Test]
        public void InteractionCrossesAllPhasesAndContactsExactlyOnce()
        {
            var model = new InteractionModel(); int contacts = 0, completed = 0;
            model.Contact += () => contacts++; model.Completed += () => completed++;
            Assert.That(model.Begin(new InteractionRequest(HandSide.Left, new Pose(Vector3.one, Quaternion.identity), .1f, 0, .1f)));
            model.Tick(.5f); model.Tick(.5f);
            Assert.That(contacts, Is.EqualTo(1)); Assert.That(completed, Is.EqualTo(1)); Assert.That(model.Phase, Is.EqualTo(InteractionPhase.None));
        }
        [Test]
        public void CancelInteractionBlendsBackWithoutFalseContact()
        {
            var model = new InteractionModel(); int contacts = 0; model.Contact += () => contacts++;
            model.Begin(new InteractionRequest(HandSide.Left, new Pose(Vector3.one, Quaternion.identity)));
            model.Tick(.2f); float weight = model.Weight; model.Cancel(); model.Tick(.01f);
            Assert.That(model.Weight, Is.LessThan(weight)); Assert.That(model.Weight, Is.GreaterThan(0));
            model.Tick(1); Assert.That(contacts, Is.Zero); Assert.That(model.Active, Is.False);
        }
        [Test]
        public void ConfigAndSimulationStateAreNotSharedBetweenCharacters()
        {
            var settings = new AnimationSettings(); var a = Controller(settings); var b = Controller(settings);
            settings.CrouchDrop = 0; var idle = AnimationInput.Idle(Vector3.forward * 10); var crouch = idle; crouch.Crouch = 1;
            for (int i = 0; i < 120; i++) { a.Evaluate(Frame(), crouch, 1f / 60); b.Evaluate(Frame(), idle, 1f / 60); }
            Assert.That(a.CurrentPose.HipsOffset.y, Is.LessThan(b.CurrentPose.HipsOffset.y - .3f));
        }
        [Test]
        public void InvalidInputAndOutOfReachInteractionAreRejected()
        {
            var controller = Controller(); var input = AnimationInput.Idle(Vector3.forward * 10); input.Velocity.x = float.NaN;
            Assert.Throws<ArgumentException>(() => controller.Evaluate(Frame(), input, .016f));
            Assert.That(controller.BeginInteraction(new InteractionRequest(HandSide.Left, new Pose(Vector3.one * 10, Quaternion.identity)), Frame()), Is.False);
        }
        [Test]
        public void CurrentRigBakesFiniteMeshAndSettlesIntoKneelingCrouch()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab");
            Assert.That(prefab, Is.Not.Null, "Build the tactical demo first.");
            GameObject actor = Object.Instantiate(prefab); Mesh mesh = new Mesh();
            try
            {
                var animation = actor.GetComponent<ProceduralAnimator>(); animation.Initialize(new Ground());
                var input = AnimationInput.Idle(new Vector3(0, 1.3f, 10)); input.Weapon = input.Aim = 1;
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                float head = animation.Rig[BoneId.Head].Transform.position.y;
                input.Crouch = 1;
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                Assert.That(animation.Rig[BoneId.Head].Transform.position.y, Is.LessThan(head - .3f));
                Assert.That(animation.CurrentPose.KneeContactWeight, Is.EqualTo(1));
                Assert.That(animation.Rig[BoneId.RightLowerLeg].Transform.position.y, Is.LessThan(.09f));
                Assert.That(animation.Rig[BoneId.LeftFoot].Transform.position.y, Is.EqualTo(.105f).Within(.005f));
                Assert.That(Vector3.Distance(animation.Rig[BoneId.LeftHand].Transform.position, animation.CurrentPose.LeftHand.Position), Is.LessThan(.005f));
                actor.GetComponentInChildren<SkinnedMeshRenderer>().BakeMesh(mesh);
                foreach (Vector3 p in mesh.vertices) Assert.That(AnimationMath.Finite(p));
                Assert.That(mesh.triangles.Length / 3, Is.EqualTo(3284));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(mesh); }
        }
        [Test]
        public void BindingWorksAfterRenamingAndUniformScalingWithoutPoseAccumulation()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab");
            var actor = Object.Instantiate(prefab);
            try
            {
                var animation = actor.GetComponent<ProceduralAnimator>();
                foreach (var bone in animation.Rig.Bones) if (bone != null && bone.Transform) bone.Transform.name = Guid.NewGuid().ToString();
                actor.transform.localScale = Vector3.one * 1.5f;
                actor.transform.rotation = Quaternion.Euler(0, 47, 0);
                animation.Initialize(new Ground()); var input = AnimationInput.Idle(actor.transform.forward * 10 + Vector3.up * 1.9f);
                input.SuppressDetails = true; // Test accumulation without intentionally time-varying idle motion.
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                var first = animation.Rig[BoneId.LeftHand].Transform.position;
                for (int i = 0; i < 120; i++) animation.Evaluate(input, 1f / 60);
                Assert.That(Vector3.Distance(first, animation.Rig[BoneId.LeftHand].Transform.position), Is.LessThan(.0001));
                Assert.That(Vector3.Distance(animation.CurrentPose.LeftFoot.Position, animation.Rig[BoneId.LeftFoot].Transform.position), Is.LessThan(.005));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [TestCase(1.25f, 0f, 0f)] [TestCase(2.8f, 1f, 0f)] [TestCase(.65f, 0f, 1f)]
        public void LocomotionFootTargetsRemainReachableAcrossFullCycles(float speed, float sprint, float crouch)
        {
            GameObject actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            try
            {
                var animation = actor.GetComponent<ProceduralAnimator>(); animation.Initialize(new Ground());
                for (int frame = 0; frame < 240; frame++)
                {
                    actor.transform.position += Vector3.forward * speed / 60;
                    var pose = animation.Evaluate(new AnimationInput { Velocity = Vector3.forward * speed, Grounded = true,
                        Sprint = sprint, Crouch = crouch, Weapon = 1, AimPoint = actor.transform.position + new Vector3(0, 1.3f, 10) }, 1f / 60);
                    Assert.That(Vector3.Distance(animation.Rig[BoneId.LeftFoot].Transform.position, pose.LeftFoot.Position), Is.LessThan(.005), "Left foot frame " + frame);
                    Assert.That(Vector3.Distance(animation.Rig[BoneId.RightFoot].Transform.position, pose.RightFoot.Position), Is.LessThan(.005), "Right foot frame " + frame);
                }
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
