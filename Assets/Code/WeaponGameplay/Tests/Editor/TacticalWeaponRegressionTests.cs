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
        [TestCase(30)][TestCase(60)][TestCase(120)]
        public void SwitchingRunsThroughPosePipelineAndRestoresGripTargets(int fps)
        {
            var input = Input; Step(input);
            foreach (int target in new[] { weapons.SlotIndex(1), weapons.SlotIndex(2), weapons.SlotIndex(0) })
            {
                Vector3 start = animation.CurrentPose.LeftHand.Position;
                weapons.RequestEquip(target); bool lowered = false, raised = false; float movement = 0;
                for (int i = 0; i < fps; i++)
                {
                    weapons.Tick(1f / fps); animation.Evaluate(input, 1f / fps);
                    lowered |= weapons.Runtime.SwitchPhase == WeaponSwitchPhase.Lowering;
                    raised |= weapons.Runtime.SwitchPhase == WeaponSwitchPhase.Raising;
                    movement = Mathf.Max(movement, Vector3.Distance(start, animation.CurrentPose.LeftHand.Position));
                    Assert.That(float.IsFinite(animation.CurrentPose.WeaponPose.position.x), Is.True);
                    Assert.That(Vector3.Distance(animation.Rig[BoneId.LeftHand].Transform.position, animation.CurrentPose.LeftHand.Position), Is.LessThan(.04f), "Left wrist reach during switch");
                    Assert.That(Vector3.Distance(animation.Rig[BoneId.RightHand].Transform.position, animation.CurrentPose.RightHand.Position), Is.LessThan(.04f), "Right wrist reach during switch");
                }
                Assert.That(lowered && raised, Is.True); Assert.That(movement, Is.GreaterThan(.03f));
                Assert.That(weapons.CurrentIndex, Is.EqualTo(target)); Assert.That(weapons.IsSwitching, Is.False);
                Assert.That(Vector3.Distance(animation.CurrentPose.LeftHand.Position, weapons.Animation.Weapon.LeftGrip.position), Is.LessThan(.04f));
                Assert.That(Vector3.Distance(animation.CurrentPose.RightHand.Position, weapons.Animation.Weapon.RightGrip.position), Is.LessThan(.04f));
            }
        }

        [Test] public void EveryWeaponKeepsRightShoulderAndRightTriggerAcrossStances()
        {
            var rig = animation.Rig;
            // Independent anatomical reference: the character faces +Z; its right is +X.
            bool primaryInLeftSlot = rig[BoneId.LeftUpperArm].ModelPosition.x > rig[BoneId.RightUpperArm].ModelPosition.x;
            var rightShoulder = rig[primaryInLeftSlot ? BoneId.LeftUpperArm : BoneId.RightUpperArm];
            var leftShoulder = rig[primaryInLeftSlot ? BoneId.RightUpperArm : BoneId.LeftUpperArm];
            for (int i = 0; i < weapons.Catalog.weapons.Length; i++)
            {
                // Check serialized defaults as well: equipping repairs runtime mappings and
                // could otherwise hide a broken standalone prefab or generator.
                var prefab = weapons.Catalog.weapons[i].visualPrefab.GetComponent<Kocp.WeaponAssets.WeaponAssetBinding>();
                var defaults = prefab.GetComponent<WeaponRig>();
                Assert.That(primaryInLeftSlot ? defaults.LeftGrip : defaults.RightGrip, Is.SameAs(prefab.PrimaryGrip));
                Assert.That(primaryInLeftSlot ? defaults.RightGrip : defaults.LeftGrip, Is.SameAs(prefab.SupportGrip));
                weapons.RequestEquip(i); Step(Input, 30);
                var weaponRig = weapons.Equipped.GetComponent<WeaponRig>();
                Assert.That(primaryInLeftSlot ? weaponRig.LeftGrip : weaponRig.RightGrip, Is.SameAs(weapons.Equipped.PrimaryGrip));
                Assert.That(primaryInLeftSlot ? weaponRig.RightGrip : weaponRig.LeftGrip, Is.SameAs(weapons.Equipped.SupportGrip));
                for (int mode = 0; mode < 5; mode++)
                {
                    animation.transform.position = Vector3.zero; animation.ResetSimulation();
                    var input = Input; input.Crouch = mode == 1 || mode == 4 ? 1 : 0; input.Aim = mode >= 3 ? 1 : 0;
                    input.Velocity = mode == 2 ? Vector3.forward * 1.25f : Vector3.zero; Step(input);
                    Vector3 shoulder = WeaponPoseModel.ShoulderContact(animation.Rig.Frame, animation.Rig.CreateMetrics(), animation.CurrentPose);
                    if(weapons.Equipped.StockContact)
                    {
                    Vector3 stock = weapons.Equipped.StockContact.position;
                    Assert.That(Vector3.Distance(stock, rightShoulder.Transform.position),
                        Is.LessThan(Vector3.Distance(stock, leftShoulder.Transform.position)), "Stock must contact the anatomical right shoulder");
                    Vector3 torsoRight = rig.Frame.Rotation * PoseComposer.ChestRotation(animation.CurrentPose) * Vector3.right;
                    Assert.That(Vector3.Dot(stock - rig[BoneId.Chest].Transform.position, torsoRight), Is.GreaterThan(.08f), "Stock must be on character-right, irrespective of rig slot labels");
                    Vector3 forward = weapons.Equipped.transform.forward;
                    float pitch = Mathf.Atan2(-forward.y, new Vector2(forward.x, forward.z).magnitude) * Mathf.Rad2Deg;
                    if (input.Aim == 0) Assert.That(pitch, Is.EqualTo(45).Within(.1f), weapons.State.Definition.id + " unaimed shouldered ready pitch");
                    Assert.That(Vector3.Distance(weapons.Equipped.StockContact.position, shoulder), Is.LessThan(.04f), weapons.State.Definition.id + " mode " + mode + " stock contact");
                    }
                    else
                    {
                        Assert.That(weapons.State.Definition.slot,Is.EqualTo(WeaponSlot.Secondary));
                        Assert.That(weaponRig.ReadGrips().HasStock,Is.False,"Pistols must not invent a shoulder contact");
                    }
                    foreach (bool left in new[] { true, false })
                    {
                        var hand = animation.Rig[left ? BoneId.LeftHand : BoneId.RightHand];
                        var lower = animation.Rig[left ? BoneId.LeftLowerArm : BoneId.RightLowerArm];
                        Vector3 grip = left == primaryInLeftSlot ? weapons.Equipped.PrimaryGrip.position : weapons.Equipped.SupportGrip.position;
                        Assert.That(Vector3.Distance(hand.Transform.position, grip), Is.LessThan(.035f), weapons.State.Definition.id + " grip reach");
                        Vector3 fingers = hand.Transform.rotation * Quaternion.Inverse(hand.ModelRotation) * (hand.ModelPosition - lower.ModelPosition).normalized;
                        Assert.That(Vector3.Angle(fingers, hand.Transform.position - lower.Transform.position), Is.LessThan(65.1f), "Wrist bend limit");
                    }
                }
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void ReloadKeepsStockOnRightAndFetchesFromSupportSide(bool crouched)
        {
            var rig=animation.Rig;
            bool rightInLeft=rig[BoneId.LeftUpperArm].ModelPosition.x>rig[BoneId.RightUpperArm].ModelPosition.x;
            var rightShoulder=rig[rightInLeft?BoneId.LeftUpperArm:BoneId.RightUpperArm].Transform;
            var rightHand=rig[rightInLeft?BoneId.LeftHand:BoneId.RightHand].Transform;
            var leftHand=rig[rightInLeft?BoneId.RightHand:BoneId.LeftHand].Transform;
            for(int weapon=0;weapon<weapons.Catalog.weapons.Length;weapon++)
            {
                weapons.RequestEquip(weapon);animation.ResetSimulation();
                var input=Input;input.Aim=1;input.Crouch=crouched?1:0;Step(input,150);
                string id=weapons.State.Definition.id;
                bool primaryAction=System.Array.Exists(weapons.Equipped.profile.reloadStages,s=>s.hand=="Primary");
                if(weapons.Equipped.StockContact)
                {
                    Vector3 forward=rig.Frame.Rotation*PoseComposer.ChestRotation(animation.CurrentPose)*Vector3.forward;
                    Assert.That(Vector3.Dot(weapons.Equipped.StockContact.position-rightShoulder.position,forward),
                        Is.GreaterThan(.025f),id+" aimed butt must sit ahead of the shoulder joint");
                }
                for(int shot=0;weapons.State.Rounds>0;shot++)
                {weapons.State.CompleteCycle();Assert.That(weapons.State.TryFire(200+shot*2,true),Is.True,id);}
                weapons.State.CompleteCycle();int reserve=weapons.State.Reserve;
                Assert.That(weapons.RequestReload(),Is.True,id);
                int fetched=0;
                for(int frame=0;frame<1800&&weapons.IsReloading;frame++)
                {
                    Step(input,1);
                    Vector3 supportTarget=rightInLeft?animation.CurrentPose.RightHand.Position:animation.CurrentPose.LeftHand.Position;
                    Assert.That(Vector3.Distance(leftHand.position,supportTarget),Is.LessThan(.04f),
                        id+" support wrist reach during "+weapons.Reload?.Stage?.name);
                    Quaternion torso=rig.Frame.Rotation*PoseComposer.ChestRotation(animation.CurrentPose);
                    Vector3 chest=rig[BoneId.Chest].Transform.position;
                    if(weapons.Equipped.StockContact)
                        Assert.That(Vector3.Dot(weapons.Equipped.StockContact.position-chest,torso*Vector3.right),
                            Is.GreaterThan(.08f),id+" reload must not transfer the stock across the chest");
                    if(!primaryAction)
                        Assert.That(Vector3.Distance(rightHand.position,weapons.Equipped.PrimaryGrip.position),Is.LessThan(.04f),id+" trigger grip");
                    var stage=weapons.Reload?.Stage;
                    if(weapons.Equipped.Magazine&&stage!=null&&weapons.Reload.Progress>.9f&&
                        (stage.eventName=="DetachMagazine"||stage.eventName=="InsertMagazine"))
                    {
                        Pose hand=rig.ReadHandPose(rightInLeft?HandSide.Right:HandSide.Left);
                        Vector3 palm=hand.position+hand.rotation*Vector3.forward*.065f*rig.Frame.Scale;
                        float gap=float.PositiveInfinity;
                        foreach(var mesh in weapons.Equipped.Magazine.GetComponentsInChildren<MeshFilter>())
                        {
                            Vector3 point=mesh.transform.InverseTransformPoint(palm);
                            Vector3 closest=mesh.transform.TransformPoint(mesh.sharedMesh.bounds.ClosestPoint(point));
                            gap=Mathf.Min(gap,Vector3.Distance(palm,closest));
                        }
                        Assert.That(gap,Is.LessThan(.035f),id+" actual support palm must touch the magazine");
                    }
                    if(stage?.targetMarker=="Character.Equipment.AmmunitionSource"&&weapons.Reload.Progress>.9f)
                    {
                        fetched++;
                        Assert.That(Vector3.Dot(leftHand.position-chest,torso*Vector3.right),Is.LessThan(-.07f),id+" support-side ammunition pouch");
                    }
                }
                Assert.That(weapons.IsReloading,Is.False,id);
                Assert.That(fetched,Is.GreaterThan(0),id+" must exercise the equipment fetch path");
                Assert.That(weapons.State.Rounds+weapons.State.Reserve,Is.EqualTo(reserve),id+" reload conservation");
                Step(input,90);
            }
        }
        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void EveryWeaponKeepsBothHandsOnGripsThroughSprintAndTurns(int fps)
        {
            var rig = animation.Rig;
            bool primaryInLeftSlot = rig[BoneId.LeftUpperArm].ModelPosition.x > rig[BoneId.RightUpperArm].ModelPosition.x;
            for (int weapon = 0; weapon < weapons.Catalog.weapons.Length; weapon++)
            {
                weapons.RequestEquip(weapon); animation.ResetSimulation();
                animation.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Step(Input);
                for (int i = 0; i < fps * 6; i++)
                {
                    float t = (float)i / fps;
                    float speed = t < 4 ? Mathf.Min(4.2f, t * 8) : Mathf.Max(0, 4.2f - (t - 4) * 7);
                    animation.transform.rotation = Quaternion.Euler(0, Mathf.Clamp01(t - 2) * 90, 0);
                    var input = Input; input.Sprint = t < 4 ? 1 : 0;
                    input.Velocity = animation.transform.forward * speed;
                    animation.transform.position += input.Velocity / fps;
                    input.AimPoint = animation.transform.position + animation.transform.forward * 10 + Vector3.up * 1.35f;
                    weapons.SetCommand(false, false, input.Sprint > .5f, input.AimPoint);
                    weapons.Tick(1f / fps); animation.Evaluate(input, 1f / fps);
                    if(weapons.Equipped.StockContact && t>1 && t<4)
                    {
                        Vector3 stock=weapons.Equipped.StockContact.position;
                        var right=rig[primaryInLeftSlot?BoneId.LeftUpperArm:BoneId.RightUpperArm].Transform.position;
                        var left=rig[primaryInLeftSlot?BoneId.RightUpperArm:BoneId.LeftUpperArm].Transform.position;
                        Assert.That(Vector3.Distance(stock,right),Is.LessThan(Vector3.Distance(stock,left)),weapons.State.Definition.id+" sprint must retain anatomical right shoulder");
                        Assert.That(Vector3.Distance(stock,WeaponPoseModel.ShoulderContact(rig.Frame,rig.CreateMetrics(),animation.CurrentPose)),
                            Is.LessThan(.04f),weapons.State.Definition.id+" sprint stock contact at "+t);
                    }
                    foreach (bool left in new[] { true, false })
                    {
                        Vector3 hand = rig[left ? BoneId.LeftHand : BoneId.RightHand].Transform.position;
                        Vector3 grip = left == primaryInLeftSlot ? weapons.Equipped.PrimaryGrip.position : weapons.Equipped.SupportGrip.position;
                        Assert.That(Vector3.Distance(hand, grip), Is.LessThan(.015f), weapons.State.Definition.id + " sprint grip at " + t);
                    }
                }
            }
        }
        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void RifleRunArmsSwingWithStrideWhileRightStockStaysSeated(int fps)
        {
            weapons.RequestEquip(System.Array.FindIndex(weapons.Catalog.weapons,w=>w.id=="hka"));
            var input=Input;input.Sprint=1;input.Velocity=Vector3.forward*4.2f;Step(input);
            var rig=animation.Rig;
            bool rightInLeft=rig[BoneId.LeftUpperArm].ModelPosition.x>0;
            var hand=rig[rightInLeft?BoneId.LeftHand:BoneId.RightHand].Transform;
            var elbow=rig[rightInLeft?BoneId.LeftLowerArm:BoneId.RightLowerArm].Transform;
            var shoulder=rig[rightInLeft?BoneId.LeftUpperArm:BoneId.RightUpperArm].Transform;
            float handMin=99,handMax=-99,elbowMin=99,elbowMax=-99;
            for(int i=0;i<fps*3;i++)
            {
                animation.transform.position+=input.Velocity/fps;
                input.AimPoint=animation.transform.position+new Vector3(0,1.35f,10);
                weapons.SetCommand(false,false,true,input.AimPoint);weapons.Tick(1f/fps);animation.Evaluate(input,1f/fps);
                float x=animation.transform.InverseTransformVector(hand.position-shoulder.position).x;
                float e=animation.transform.InverseTransformVector(elbow.position-shoulder.position).x;
                handMin=Mathf.Min(handMin,x);handMax=Mathf.Max(handMax,x);
                elbowMin=Mathf.Min(elbowMin,e);elbowMax=Mathf.Max(elbowMax,e);
            }
            TestContext.WriteLine($"{fps}fps right wrist lateral excursion={handMax-handMin:F3}, elbow={elbowMax-elbowMin:F3}");
            Assert.That(handMax-handMin,Is.InRange(.05f,.20f),"Visible held-rifle sweep about the right shoulder");
            // Retargeting to the anterior shoulder pocket changes the bend-circle radius.
            // Require visible coordinated movement without forcing the imported clip's reach.
            Assert.That(elbowMax-elbowMin,Is.InRange(.05f,.30f),"Retargeted elbow motion must survive grip IK");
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
            weapons.RequestEquip(index); Step(Input, 30);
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
                bool leftSlotIsAnatomicalLeft = animation.Rig[BoneId.LeftUpperArm].ModelPosition.x < animation.Rig[BoneId.RightUpperArm].ModelPosition.x;
                Assert.That(Vector3.Distance(leftSlotIsAnatomicalLeft ? pose.RightHand.Position : pose.LeftHand.Position, handle.position), Is.LessThan(.001f));
            }
            finally { weapons.Equipped.profile = original; Object.DestroyImmediate(profile); }
        }
        [Test] public void MagazineReloadUsesLeftSupportWhileRightHandRetainsTriggerGrip()
        {
            weapons.RequestEquip(System.Array.FindIndex(weapons.Catalog.weapons, w => w.id == "hka"));
            var input = Input; input.Aim = 1; Step(input);
            var rig = animation.Rig;
            bool rightInLeftSlot = rig[BoneId.LeftUpperArm].ModelPosition.x > rig[BoneId.RightUpperArm].ModelPosition.x;
            var rightHand = rig[rightInLeftSlot ? BoneId.LeftHand : BoneId.RightHand].Transform;
            var leftHand = rig[rightInLeftSlot ? BoneId.RightHand : BoneId.LeftHand].Transform;
            weapons.SetCommand(true, true, false, input.AimPoint); weapons.Tick(.02f);
            Assert.That(weapons.ProcessFire(), Is.True);
            weapons.SetCommand(false, false, false, input.AimPoint);
            Step(input, 12); // Finish the shot's mechanical cycle before requesting reload.
            Assert.That(weapons.RequestReload(), Is.True);
            int leftMagazineFrames = 0;
            for (int i = 0; i < 360; i++)
            {
                Step(input, 1);
                Assert.That(Vector3.Distance(rightHand.position, weapons.Equipped.PrimaryGrip.position), Is.LessThan(.035f), "Right hand retains pistol grip through support-hand reload");
                var stage = weapons.Reload?.Stage;
                if (weapons.IsReloading && stage?.eventName == "DetachMagazine")
                {
                    leftMagazineFrames++;
                    Assert.That(Vector3.Distance(leftHand.position, weapons.Equipped.MagazineGrip.position), Is.LessThan(.04f), "The anatomical left hand removes the magazine");
                }
            }
            Assert.That(leftMagazineFrames, Is.GreaterThan(0));
            Assert.That(weapons.IsReloading, Is.False);
            Assert.That(Vector3.Distance(leftHand.position, weapons.Equipped.SupportGrip.position), Is.LessThan(.025f));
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
