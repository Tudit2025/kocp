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
            EditorSceneManager.OpenScene("Assets/Scenes/WeaponsGameplay.unity");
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
    }
}
