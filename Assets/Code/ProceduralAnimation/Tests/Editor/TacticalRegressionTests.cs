using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class TacticalRegressionTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        GameObject actor;
        ProceduralAnimator animation;
        [SetUp] public void Setup()
        {
            actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false;
            animation.Initialize(new Ground());
        }
        [TearDown] public void Cleanup() { Object.DestroyImmediate(actor); }
        AnimationInput Input => new AnimationInput { Grounded = true, Weapon = 1, AimPoint = actor.transform.position + new Vector3(0, 1.35f, 10) };
        void Settle(AnimationInput input) { for (int i = 0; i < 180; i++) animation.Evaluate(input, 1f / 60); }
        [TestCase(false)] [TestCase(true)]
        public void WorldTranslationPreservesGaitOrKneelingInsteadOfRestarting(bool crouched)
        {
            var input = Input; input.Crouch = crouched ? 1 : 0; input.Velocity = crouched ? Vector3.zero : Vector3.forward * 2;
            Settle(input);
            var foot = animation.CurrentPose.LeftFoot.Position; float phase = animation.CurrentPose.GaitPhase;
            float kneel = animation.CurrentPose.KneelWeight;
            var delta = new Vector3(-76, 0, 64); actor.transform.position += delta; input.AimPoint += delta;
            animation.TranslateWorld(delta); animation.Evaluate(input, 0);
            Assert.That(Vector3.Distance(animation.CurrentPose.LeftFoot.Position, foot + delta), Is.LessThan(.01f));
            Assert.That(animation.CurrentPose.GaitPhase, Is.EqualTo(phase).Within(.0001f));
            Assert.That(animation.CurrentPose.KneelWeight, Is.EqualTo(kneel).Within(.0001f));
        }
        [TestCase(false)] [TestCase(true)]
        public void AnatomicalRightShoulderAndRightPrimaryIgnoreRigSlotNames(bool reversedNames)
        {
            float leftX = reversedNames ? .2f : -.2f;
            var m = new SkeletonMetrics(Vector3.up, Vector3.up * 1.2f, Vector3.up * 1.4f, Vector3.up * 1.7f,
                new Vector3(leftX, 1.5f, 0), new Vector3(-leftX, 1.5f, 0),
                new Vector3(-.1f, 1, 0), new Vector3(.1f, 1, 0), new Vector3(-.1f, 0, 0), new Vector3(.1f, 0, 0), .55f, .55f, .835f, .835f);
            var rotation = Quaternion.Euler(0, 137, 0); var origin = new Vector3(4, 0, -2);
            var frame = new CharacterFrame(origin, rotation, 1);
            Vector3 contact = WeaponPoseModel.ShoulderContact(frame, m, new CharacterPose());
            Assert.That((Quaternion.Inverse(rotation) * (contact - origin)).x, Is.EqualTo(.165f).Within(.0001f));
            Assert.That((Quaternion.Inverse(rotation) * (contact - origin)).z, Is.GreaterThan(.04f), "The pocket is in front of the shoulder joint, not inside the back");
            HandSide primary = WeaponHandRoles.PrimaryFor(m), support = WeaponHandRoles.SupportFor(m);
            Assert.That((primary == HandSide.Left ? m.LeftShoulder : m.RightShoulder).x, Is.GreaterThan(0), "Trigger hand must be character-right, independently of rig slot names");
            Assert.That((support == HandSide.Left ? m.LeftShoulder : m.RightShoulder).x, Is.LessThan(0), "Support hand must be character-left");
        }
        [Test] public void StandaloneRifleUsesRightTriggerWithoutEquipmentController()
        {
            Settle(Input); var rig = animation.Rig;
            bool rightInLeftSlot = rig[BoneId.LeftUpperArm].ModelPosition.x > rig[BoneId.RightUpperArm].ModelPosition.x;
            var primary = rightInLeftSlot ? animation.Weapon.LeftGrip : animation.Weapon.RightGrip;
            var support = rightInLeftSlot ? animation.Weapon.RightGrip : animation.Weapon.LeftGrip;
            Assert.That(animation.Weapon.transform.InverseTransformPoint(primary.position).z,
                Is.LessThan(animation.Weapon.transform.InverseTransformPoint(support.position).z - .1f), "Right wrist holds the rear pistol grip, left wrist the fore-end");
            Assert.That(Vector3.Distance(rig[rightInLeftSlot ? BoneId.LeftHand : BoneId.RightHand].Transform.position, primary.position), Is.LessThan(.025f));
            Assert.That(rightInLeftSlot ? animation.CurrentPose.LeftHand.Curl : animation.CurrentPose.RightHand.Curl, Is.EqualTo(.85f).Within(.01f));
            Assert.That(rightInLeftSlot ? animation.CurrentPose.RightHand.Curl : animation.CurrentPose.LeftHand.Curl, Is.EqualTo(.55f).Within(.01f));
        }
        [Test] public void ReadyStanceHasBentKneesAndShoulderedWeaponWithoutAimButton()
        {
            Settle(Input); var rig = animation.Rig;
            foreach (bool left in new[] { true, false })
            {
                Vector3 hip = rig[left ? BoneId.LeftUpperLeg : BoneId.RightUpperLeg].Transform.position;
                Vector3 knee = rig[left ? BoneId.LeftLowerLeg : BoneId.RightLowerLeg].Transform.position;
                Vector3 foot = rig[left ? BoneId.LeftFoot : BoneId.RightFoot].Transform.position;
                float flex = 180 - Vector3.Angle(hip - knee, foot - knee);
                Assert.That(flex, Is.InRange(45, 80), "Lower ready stance knee flexion");
            }
            Vector3 torsoUp = PoseComposer.ChestRotation(animation.CurrentPose) * Vector3.up;
            Assert.That(Vector3.Angle(Vector3.up, torsoUp), Is.InRange(28, 33), "Thirty degree base torso lean, including small breathing/aim adjustments");
            Assert.That(torsoUp.z, Is.GreaterThan(.45f), "Lean must be forward");
            Assert.That(animation.CurrentPose.HipsOffset.y / rig.CreateMetrics().LegLength, Is.InRange(-.18f, -.13f), "Lower pelvis without moving the root");
            var grips = animation.Weapon.ReadGrips(); var p = animation.CurrentPose.WeaponPose;
            Assert.That(Vector3.Angle(p.rotation * Vector3.forward, Vector3.down), Is.EqualTo(45).Within(.1f));
            Vector3 stock = p.position + p.rotation * grips.StockPosition * rig.CreateMetrics().Size;
            Assert.That(Vector3.Distance(stock, WeaponPoseModel.ShoulderContact(rig.Frame, rig.CreateMetrics(), animation.CurrentPose)), Is.LessThan(.015f));
        }
        [Test] public void ArmedWalkKeepsTorsoSteady()
        {
            float yawMin = 999, yawMax = -999, maximumShift = 0;
            for (int i = 0; i < 300; i++)
            {
                actor.transform.position += Vector3.forward * 1.25f / 60;
                var input = Input; input.Velocity = Vector3.forward * 1.25f;
                var pose = animation.Evaluate(input, 1f / 60);
                if (i < 90) continue;
                float yaw = Mathf.DeltaAngle(0, PoseComposer.ChestRotation(pose).eulerAngles.y);
                yawMin = Mathf.Min(yawMin, yaw); yawMax = Mathf.Max(yawMax, yaw); maximumShift = Mathf.Max(maximumShift, Mathf.Abs(pose.HipsOffset.x));
            }
            Assert.That(yawMax - yawMin, Is.LessThan(3)); Assert.That(maximumShift, Is.LessThan(.008f));
        }
        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void RunRecoversTrailingFootAndLiftsHeel(int fps)
        {
            float trail = 0, height = 0; var metrics = animation.Rig.CreateMetrics();
            for (int i = 0; i < fps * 4; i++)
            {
                actor.transform.position += Vector3.forward * 2.8f / fps;
                var input = Input; input.Velocity = Vector3.forward * 2.8f; input.Sprint = 1;
                var pose = animation.Evaluate(input, 1f / fps);
                if (i < fps) continue;
                trail = Mathf.Max(trail, actor.transform.position.z - Mathf.Min(pose.LeftFoot.Position.z, pose.RightFoot.Position.z));
                height = Mathf.Max(height, Mathf.Max(pose.LeftFoot.Position.y, pose.RightFoot.Position.y) - metrics.LeftAnkle.y);
            }
            Assert.That(trail / metrics.LegLength, Is.LessThan(.60f), "Rearward reach remains bounded at the slower running cadence");
            Assert.That(height, Is.GreaterThan(.14f), "Heel must clear the ground during recovery");
        }
        [Test] public void RecoilAndDirectionalHitWorkWithDecorativeDetailsDisabledAndReset()
        {
            var input = Input; input.SuppressDetails = true; Settle(input);
            Quaternion baseline = PoseComposer.ChestRotation(animation.CurrentPose);
            animation.Fire(); var pose = animation.Evaluate(input, .05f);
            Assert.That(pose.WeaponRecoilPosition.z, Is.LessThan(-.01f));
            Assert.That(Quaternion.Angle(baseline, PoseComposer.ChestRotation(pose)), Is.GreaterThan(1));
            Settle(input); baseline = PoseComposer.ChestRotation(animation.CurrentPose);
            animation.Hit(Vector3.left, 1, HitRegion.Head); pose = animation.Evaluate(input, .06f);
            Assert.That(Quaternion.Angle(baseline, PoseComposer.ChestRotation(pose)), Is.GreaterThan(1));
            Assert.That(Quaternion.Angle(pose.HeadRotation, Quaternion.identity), Is.GreaterThan(2));
            Settle(input); Assert.That(Quaternion.Angle(baseline, PoseComposer.ChestRotation(animation.CurrentPose)), Is.LessThan(.01f));
            animation.Hit(Vector3.back); animation.ResetSimulation(); animation.Evaluate(input, .02f);
            Assert.That(animation.CurrentPose.WeaponRecoilPosition, Is.EqualTo(Vector3.zero));
        }
        [TestCase(0)] [TestCase(40)] [TestCase(-40)]
        public void WristExtendsFromForearmWithoutBreakingGripPosition(float yaw)
        {
            var input = Input; input.AimPoint = Quaternion.Euler(0, yaw, 0) * Vector3.forward * 10 + Vector3.up * 1.35f;
            Settle(input); var rig = animation.Rig;
            foreach (bool left in new[] { true, false })
            {
                var hand = rig[left ? BoneId.LeftHand : BoneId.RightHand]; var lower = rig[left ? BoneId.LeftLowerArm : BoneId.RightLowerArm];
                Vector3 bind = (hand.ModelPosition - lower.ModelPosition).normalized;
                Vector3 fingers = hand.Transform.rotation * Quaternion.Inverse(hand.ModelRotation) * bind;
                Assert.That(Vector3.Angle(fingers, hand.Transform.position - lower.Transform.position), Is.LessThan(65.1f));
                Vector3 target = left ? animation.CurrentPose.LeftHand.Position : animation.CurrentPose.RightHand.Position;
                Assert.That(Vector3.Distance(hand.Transform.position, target), Is.LessThan(.015f));
            }
        }
        sealed class WeaponOwner : IWeaponPoseModifier
        {
            public int PrepareCount, WeaponCount;
            public Vector3 HeadForward;
            public void PrepareBody(CharacterFrame frame, AnimationInput input, float dt, CharacterPose pose)
            { PrepareCount++; pose.ChestRotation *= Quaternion.Euler(0, 20, 0); }
            public void ModifyPose(CharacterFrame frame, AnimationInput input, float dt, CharacterPose pose)
            {
                WeaponCount++; HeadForward = PoseComposer.ChestRotation(pose) * pose.NeckRotation * pose.HeadRotation * Vector3.forward;
                pose.LeftHand = new LimbTarget(new Vector3(.2f, 1.2f, .2f), Quaternion.identity, Vector3.left);
            }
        }
        [Test] public void ExternalWeaponRunsOnceBeforeInteractionAndHeadCompensationUsesFinalTorso()
        {
            var owner = new WeaponOwner(); var input = Input; input.Aim = 1;
            for (int i = 0; i < 120; i++) animation.Controller.Evaluate(animation.Rig.Frame, input, 1f / 60, owner);
            Assert.That(owner.PrepareCount, Is.EqualTo(120)); Assert.That(owner.WeaponCount, Is.EqualTo(120));
            Assert.That(Mathf.Abs(Mathf.Atan2(owner.HeadForward.x, owner.HeadForward.z) * Mathf.Rad2Deg), Is.LessThan(1));
            Vector3 target = animation.Rig.Frame.Point(PoseComposer.ArmOrigin(HandSide.Left, animation.Rig.CreateMetrics(), animation.CurrentPose)) + new Vector3(0, -.15f, .25f);
            Assert.That(animation.BeginInteraction(new InteractionRequest(HandSide.Left, new Pose(target, Quaternion.identity), .1f, .5f, .1f, 0)), Is.True);
            var pose = animation.Controller.Evaluate(animation.Rig.Frame, input, .1f, owner);
            Assert.That(Vector3.Distance(pose.LeftHand.Position, target), Is.LessThan(.001f), "Interaction must retain final hand ownership");
            Assert.That(owner.PrepareCount, Is.EqualTo(121)); Assert.That(owner.WeaponCount, Is.EqualTo(121));
        }
        [Test] public void DefaultRecoilImpulseIsRejectedWithoutPoisoningState()
        {
            Assert.Throws<System.ArgumentException>(() => animation.Fire(default(RecoilImpulse)));
            var pose = animation.Evaluate(Input, .02f);
            Assert.That(AnimationMath.Finite(pose.WeaponRecoilPosition));
        }
        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void RunningHasSustainedFlightWithoutRapidStepResets(int fps)
        {
            var m = animation.Rig.CreateMetrics(); var settings = new AnimationSettings(); var gait = new GaitPlanner(m, settings, new Ground());
            var input = Input; input.Sprint = 1; input.Velocity = Vector3.forward * 2.8f;
            int landings = 0, flight = 0; float longest = 0, current = 0;
            for (int i = 0; i < fps * 6; i++)
            {
                gait.Tick(new CharacterFrame(input.Velocity * i / fps, Quaternion.identity), input, 1f / fps);
                if (i < fps) continue;
                if (gait.LeftLanded) landings++; if (gait.RightLanded) landings++;
                if (gait.LeftSupport + gait.RightSupport == 0)
                { flight++; current += 1f / fps; longest = Mathf.Max(current, longest); }
                else current = 0;
            }
            Assert.That(landings / 5f, Is.InRange(2.6f * settings.RunGaitSpeedMultiplier, 3.2f * settings.RunGaitSpeedMultiplier), "Foot contacts per second");
            Assert.That(flight / (fps * 5f), Is.InRange(.2f, .42f), "Reference has roughly 36% double-swing time");
            Assert.That(longest, Is.InRange(.05f / settings.RunGaitSpeedMultiplier, .14f / settings.RunGaitSpeedMultiplier), "Flight scales with cadence while retaining a double-swing interval");
        }
        [TestCase(0, false)] [TestCase(45, false)] [TestCase(90, false)] [TestCase(180, false)]
        [TestCase(0, true)] [TestCase(90, true)] [TestCase(180, true)]
        public void MovingFeetFollowNarrowLanesRelativeToTravel(float yaw, bool run)
        {
            var m = animation.Rig.CreateMetrics(); var settings = new AnimationSettings(); var gait = new GaitPlanner(m, settings, new Ground());
            var input = Input; input.Sprint = run ? 1 : 0;
            input.Velocity = Quaternion.Euler(0, yaw, 0) * Vector3.forward * (run ? 2.8f : 1.25f);
            Vector3 lateral = Vector3.Cross(Vector3.up, input.Velocity.normalized);
            float expected = (run ? settings.RunStepWidth : settings.WalkStepWidth) * m.LegLength;
            int checks = 0, flights = 0;
            for (int i = 0; i < 300; i++)
            {
                gait.Tick(new CharacterFrame(input.Velocity * i / 60, Quaternion.identity), input, 1f / 60);
                if (i < 120) continue;
                if (!gait.Left.Planted && !gait.Right.Planted) flights++;
                if (gait.LeftLanded || gait.RightLanded)
                {
                    Assert.That(Mathf.Abs(Vector3.Dot(gait.Left.Position - gait.Right.Position, lateral)), Is.EqualTo(expected).Within(.005)); checks++;
                }
            }
            Assert.That(checks, Is.GreaterThan(4));
            if (!run) Assert.That(flights, Is.Zero, "Walking must retain ground support");
        }
        [Test] public void StoppingReturnsToStaggeredReadyStance()
        {
            var input = Input; input.Velocity = Vector3.forward * 2.8f; input.Sprint = 1;
            for (int i = 0; i < 150; i++) { actor.transform.position += input.Velocity / 60; animation.Evaluate(input, 1f / 60); }
            Settle(Input); var pose = animation.CurrentPose;
            Vector3 l = animation.Rig.Frame.InversePoint(pose.LeftFoot.Position), r = animation.Rig.Frame.InversePoint(pose.RightFoot.Position);
            Assert.That(l.z, Is.GreaterThan(.1f)); Assert.That(r.z, Is.LessThan(-.1f));
            Assert.That(l.z - r.z, Is.GreaterThan(.3f));
            Assert.That(pose.LeftFoot.Planted && pose.RightFoot.Planted);
        }
        [TestCase(true)] [TestCase(false)] public void HandCurlDeformsFingersWithoutMovingWristOrChangingTopology(bool left)
        {
            Settle(Input); var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(skin.sharedMesh.triangles.Length / 3, Is.EqualTo(3284));
            var writer = new TransformPoseWriter(animation.Rig, new TwoBoneIKSolver());
            var pose = animation.CurrentPose; var hand = left ? pose.LeftHand : pose.RightHand;
            var wristBone = animation.Rig[left ? BoneId.LeftHand : BoneId.RightHand].Transform;
            void SetCurl(float curl)
            {
                var target = new LimbTarget(hand.Position, hand.Rotation, hand.Hint, curl: curl);
                if (left) pose.LeftHand = target; else pose.RightHand = target;
                writer.ApplyPose(animation.Rig.Frame, pose);
            }
            var open = new Mesh(); var closed = new Mesh();
            try
            {
                SetCurl(0); skin.BakeMesh(open); Vector3 wrist = wristBone.position;
                SetCurl(1); skin.BakeMesh(closed);
                Assert.That(Vector3.Distance(wrist, wristBone.position), Is.LessThan(.000001));
                float maximum = 0; int changed = 0;
                var a = open.vertices; var b = closed.vertices;
                for (int i = 0; i < a.Length; i++) { float d = Vector3.Distance(a[i], b[i]); maximum = Mathf.Max(maximum, d); if (d > .00001f) changed++; }
                int channel = skin.sharedMesh.GetBlendShapeIndex(left ? HandShapeChannels.LeftCurl : HandShapeChannels.RightCurl);
                var authored = new Vector3[skin.sharedMesh.vertexCount];
                skin.sharedMesh.GetBlendShapeFrameVertices(channel,skin.sharedMesh.GetBlendShapeFrameCount(channel)-1,authored,null,null);
                int expectedChanged = 0;
                foreach(var delta in authored) if(delta.sqrMagnitude > .0000000001f) expectedChanged++;
                Assert.That(maximum, Is.GreaterThan(.06f));
                Assert.That(changed, Is.EqualTo(expectedChanged), "Only vertices in the current body's authored hand shape should move.");
                Assert.That(skin.GetBlendShapeWeight(channel), Is.EqualTo(100));
                writer.RestorePose(); Assert.That(skin.GetBlendShapeWeight(channel), Is.Zero);
            }
            finally { Object.DestroyImmediate(open); Object.DestroyImmediate(closed); }
        }
        [Test] public void HandWeightsArePerActorAndMeshReplacementCanOmitShapes()
        {
            Settle(Input); var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(); var original = skin.sharedMesh;
            var other = Object.Instantiate(actor); var otherSkin = other.GetComponentInChildren<SkinnedMeshRenderer>();
            var withoutShapes = Object.Instantiate(original); withoutShapes.ClearBlendShapes();
            try
            {
                int channel = original.GetBlendShapeIndex(HandShapeChannels.LeftCurl);
                otherSkin.SetBlendShapeWeight(channel, 0);
                animation.Evaluate(Input, .02f);
                Assert.That(skin.GetBlendShapeWeight(channel), Is.GreaterThan(40));
                Assert.That(otherSkin.GetBlendShapeWeight(channel), Is.Zero);
                skin.sharedMesh = withoutShapes;
                Assert.DoesNotThrow(() => animation.Evaluate(Input, .02f));
                skin.sharedMesh = original; animation.Evaluate(Input, .02f);
                Assert.That(skin.GetBlendShapeWeight(channel), Is.GreaterThan(40));
            }
            finally { skin.sharedMesh = original; Object.DestroyImmediate(other); Object.DestroyImmediate(withoutShapes); }
        }
        [Test] public void InteractionOpensOneHandAndReturnsToAuthoredGrip()
        {
            // Prototype03's legacy Right slot is the anatomical left/support hand.
            Settle(Input); float original = animation.CurrentPose.RightHand.Curl;
            Assert.That(original, Is.GreaterThan(.4f));
            var hand = animation.CurrentPose.RightHand;
            Assert.That(animation.BeginInteraction(new InteractionRequest(HandSide.Right, new Pose(hand.Position, hand.Rotation), .1f, 1, .1f, 0) { Curl = 0 }));
            for (int i = 0; i < 45; i++) animation.Evaluate(Input, 1f / 60);
            Assert.That(animation.CurrentPose.RightHand.Curl, Is.LessThan(.01f));
            Assert.That(animation.CurrentPose.LeftHand.Curl, Is.GreaterThan(.8f));
            Settle(Input); Assert.That(animation.CurrentPose.RightHand.Curl, Is.EqualTo(original).Within(.001));
        }
    }
}
