using Kocp.Combat;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.ProceduralAnimation;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class TacticalWeaponRegressionTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        GameWeaponController weapons;
        ProceduralAnimator animation;
        [SetUp] public void Setup()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            weapons = GameObject.Find("Player").GetComponent<GameWeaponController>(); animation = weapons.Animation;
            animation.AutomaticEvaluation = false; animation.StateSource = null;
            animation.Initialize(new Ground()); weapons.Initialize();
            animation.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (weapons.Combatant) weapons.Combatant.ResetTarget();
        }
        [TearDown] public void Cleanup() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        AnimationInput Input => new AnimationInput { Grounded = true, Weapon = 1, AimPoint = new Vector3(0, 1.35f, 10) };
        void Step(AnimationInput input, int frames = 120)
        {
            Vector3 aimOffset = input.AimPoint - animation.transform.position;
            for (int i = 0; i < frames; i++)
            {
                animation.transform.position += input.Velocity / 60;
                input.AimPoint = animation.transform.position + aimOffset;
                weapons.SetCommand(false, false, input.Sprint > .5f, input.AimPoint); weapons.Tick(1f / 60); animation.Evaluate(input, 1f / 60);
            }
        }
        [Test] public void EveryWeaponStaysShoulderedAtRestWalkAndCrouchWithoutAimButton()
        {
            for (int i = 0; i < weapons.Catalog.weapons.Length; i++)
            {
                weapons.RequestEquip(i);
                for (int mode = 0; mode < 3; mode++)
                {
                    animation.transform.position = Vector3.zero; animation.ResetSimulation();
                    var input = Input; input.Crouch = mode == 1 ? 1 : 0; input.Velocity = mode == 2 ? Vector3.forward * 1.25f : Vector3.zero; Step(input);
                    Vector3 shoulder = WeaponPoseModel.ShoulderContact(animation.Rig.Frame, animation.Rig.CreateMetrics(), animation.CurrentPose);
                    Vector3 forward = weapons.Equipped.transform.forward;
                    float pitch = Mathf.Atan2(-forward.y, new Vector2(forward.x, forward.z).magnitude) * Mathf.Rad2Deg;
                    Assert.That(pitch, Is.EqualTo(45).Within(.1f), weapons.State.Definition.id + " unaimed shouldered ready pitch");
                    Assert.That(Vector3.Distance(weapons.Equipped.StockContact.position, shoulder), Is.LessThan(.04f), weapons.State.Definition.id + " stock contact");
                    foreach (bool left in new[] { true, false })
                    {
                        var hand = animation.Rig[left ? BoneId.LeftHand : BoneId.RightHand];
                        var lower = animation.Rig[left ? BoneId.LeftLowerArm : BoneId.RightLowerArm];
                        Vector3 grip = left ? weapons.Equipped.SupportGrip.position : weapons.Equipped.PrimaryGrip.position;
                        Assert.That(Vector3.Distance(hand.Transform.position, grip), Is.LessThan(.035f), weapons.State.Definition.id + " grip reach");
                        Vector3 fingers = hand.Transform.rotation * Quaternion.Inverse(hand.ModelRotation) * (hand.ModelPosition - lower.ModelPosition).normalized;
                        Assert.That(Vector3.Angle(fingers, hand.Transform.position - lower.Transform.position), Is.LessThan(65.1f), "Wrist bend limit");
                    }
                }
            }
        }
        [Test] public void AcceptedShotDrivesOneSharedRecoilAndDamageDrivesFlinch()
        {
            var input = Input; input.SuppressDetails = true; Step(input);
            Quaternion before = PoseComposer.ChestRotation(animation.CurrentPose);
            int fired = 0; animation.Fired += () => fired++;
            weapons.SetCommand(true, true, false, input.AimPoint); weapons.Tick(.02f);
            Assert.That(weapons.ProcessFire(), Is.True); Assert.That(fired, Is.EqualTo(1));
            var pose = animation.Evaluate(input, .05f);
            Assert.That(pose.WeaponRecoilPosition.z, Is.LessThan(-.005f));
            Assert.That(Quaternion.Angle(before, PoseComposer.ChestRotation(pose)), Is.GreaterThan(.35f));
            Assert.That(Vector3.Distance(weapons.Equipped.transform.position, pose.WeaponPose.position), Is.LessThan(.0001f));
            Step(input); before = PoseComposer.ChestRotation(animation.CurrentPose);
            Assert.That(weapons.Combatant, Is.Not.Null);
            weapons.Combatant.ApplyHit(HitZone.UpperChest, 35, 0, Vector3.right);
            pose = animation.Evaluate(input, .06f);
            Assert.That(Quaternion.Angle(before, PoseComposer.ChestRotation(pose)), Is.GreaterThan(2));
            Step(input); Assert.That(Quaternion.Angle(before, PoseComposer.ChestRotation(animation.CurrentPose)), Is.LessThan(.03f));
        }
        [Test] public void ManualCycleUsesAuthoredHandAfterWeaponIdentityChanges()
        {
            int index = System.Array.FindIndex(weapons.Catalog.weapons, definition => definition.id == "sscm");
            weapons.RequestEquip(index);
            var original = weapons.Equipped.profile;
            var profile = Object.Instantiate(original);
            weapons.Equipped.profile = profile;
            try
            {
                profile.id = "another-bolt-action";
                var action = System.Array.Find(profile.reloadStages, stage => stage.eventName == "CycleAction");
                action.hand = "Primary";
                var input = Input; Step(input);
                weapons.SetCommand(true, true, false, input.AimPoint); weapons.Tick(.02f);
                Assert.That(weapons.ProcessFire(), Is.True);
                weapons.SetCommand(false, false, false, input.AimPoint);
                weapons.Tick(weapons.State.Definition.cycleSeconds * .5f);
                var pose = animation.Evaluate(input, 1f / 60);
                var handle = System.Array.Find(weapons.Equipped.ActionHandles, marker => marker.name == action.targetMarker);
                Assert.That(Vector3.Distance(pose.RightHand.Position, handle.position), Is.LessThan(.001f));
            }
            finally { weapons.Equipped.profile = original; Object.DestroyImmediate(profile); }
        }
        [Test] public void AuthoredAimRotationIsConsumedWithoutChangingSharedProfile()
        {
            var original = weapons.Equipped.profile;
            var profile = Object.Instantiate(original);
            weapons.Equipped.profile = profile;
            try
            {
                var input = Input; input.Aim = 1; Step(input);
                var before = animation.CurrentPose.WeaponPose.rotation;
                System.Array.Find(profile.poses, value => value.name == "Aim").euler = new Vector3(0, 12, 0);
                Step(input);
                Assert.That(Quaternion.Angle(before, animation.CurrentPose.WeaponPose.rotation), Is.GreaterThan(10));
            }
            finally { weapons.Equipped.profile = original; Object.DestroyImmediate(profile); }
        }
        [TestCase(-3f)][TestCase(6f)]
        public void RestIgnoresCursorElevationAndAimRaisesTowardActualPoint(float height)
        {
            var input = Input; input.AimPoint = new Vector3(0, height, 10); Step(input);
            Assert.That(Vector3.Angle(weapons.Equipped.transform.forward, Vector3.down), Is.EqualTo(45).Within(.1f));
            input.Aim = 1; Step(input);
            Assert.That(Vector3.Angle(weapons.Equipped.transform.forward,
                input.AimPoint - weapons.Equipped.transform.position), Is.LessThan(5));
            input.Aim = 0; Step(input);
            Assert.That(Vector3.Angle(weapons.Equipped.transform.forward, Vector3.down), Is.EqualTo(45).Within(.1f));
        }
        [Test]
        public void FireIntentRaisesWeaponWithoutRightMouseAim()
        {
            var input = Input; Step(input);
            for (int i = 0; i < 90; i++)
            {
                weapons.SetCommand(true, i == 0, false, input.AimPoint); weapons.Tick(1f / 60);
                animation.Evaluate(input, 1f / 60);
            }
            Assert.That(Vector3.Angle(weapons.Equipped.transform.forward,
                input.AimPoint - weapons.Equipped.transform.position), Is.LessThan(5));
        }
    }
}
