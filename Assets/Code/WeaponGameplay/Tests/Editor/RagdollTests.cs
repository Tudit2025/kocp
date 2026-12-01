using Kocp.Combat.ProceduralAnimation;
using Kocp.CharacterMotion;
using Kocp.Combat;
using System;
using System.Linq;
using Kocp.ProceduralAnimation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class RagdollTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x,0,p.z),Vector3.up); return true; }
        }
        Scene scene;
        SimulationMode previousSimulation;
        GameObject actor;
        ProceduralAnimator animation;
        GameWeaponController weapons;
        DamageableTarget target;
        HumanoidRagdoll ragdoll;
        AnimationInput input;
        [SetUp] public void Setup()
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            previousSimulation = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script;
            actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"),scene);
            actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            animation = actor.GetComponent<ProceduralAnimator>(); weapons = actor.GetComponent<GameWeaponController>();
            animation.AutomaticEvaluation = false; animation.Initialize(new Ground()); weapons.Initialize();
            target = weapons.Combatant; target.ResetTarget();
            ragdoll = actor.GetComponent<HumanoidRagdoll>(); Assert.That(ragdoll,Is.Not.Null,"Authored prefab must include ragdoll");
            actor.GetComponent<RagdollDamageAdapter>().Bind();
            input = new AnimationInput { Grounded = true, Weapon = 1, AimPoint = new Vector3(0,1.3f,10) };
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); SceneManager.MoveGameObjectToScene(floor,scene);
            floor.transform.position = new Vector3(0,-.15f,0); floor.transform.localScale = new Vector3(30,.3f,30);
        }
        [TearDown] public void Cleanup()
        {
            if (actor) Object.DestroyImmediate(actor);
            Physics.simulationMode = previousSimulation;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        void Pose(int mode = 0)
        {
            ragdoll.Initialize();
            input.Crouch = mode == 1 ? 1 : 0; input.Sprint = mode == 2 ? 1 : 0; input.Velocity = mode == 2 ? Vector3.forward * 2.8f : Vector3.zero;
            for (int i=0;i<90;i++)
            {
                actor.transform.position += input.Velocity/60;
                input.AimPoint = actor.transform.position + new Vector3(0,1.3f,10);
                weapons.Tick(1f/60); animation.Evaluate(input,1f/60);
            }
        }
        void Kill() => target.ApplyHit(HitZone.UpperChest,target.Health+target.TorsoArmor+1,5,Vector3.back);
        [Test] public void NonlethalHitKeepsAnimationAndLethalHitHandsOffExactPoseOnce()
        {
            Pose(); target.ApplyHit(HitZone.UpperChest,15,5,Vector3.right);
            Assert.That(ragdoll.IsRagdoll,Is.False);
            var bones = animation.Rig.Bones.Where(b=>b?.Transform).Select(b=>b.Transform).ToArray();
            var positions = bones.Select(b=>b.position).ToArray(); var rotations = bones.Select(b=>b.rotation).ToArray();
            int events=0; ragdoll.StateChanged+=_=>events++; var root = actor.transform.rotation;
            Kill(); Kill(); Assert.That(events,Is.EqualTo(1)); Assert.That(ragdoll.IsRagdoll,Is.True);
            animation.Evaluate(input,1); animation.ResetSimulation();
            Assert.That(animation.PhysicsOwnsPose,Is.True); Assert.That(actor.transform.rotation,Is.EqualTo(root));
            Assert.That(actor.GetComponent<CharacterMotor>().enabled,Is.False);
            Assert.That(actor.GetComponent<CharacterController>().enabled,Is.False);
            Assert.That(weapons.enabled,Is.False); Assert.That(weapons.Equipped.gameObject.activeSelf,Is.True);
            Assert.That(weapons.Equipped.transform.parent,Is.EqualTo(animation.Rig.transform));
            for(int i=0;i<bones.Length;i++)
            { Assert.That(Vector3.Distance(positions[i],bones[i].position),Is.LessThan(.0001f)); Assert.That(Quaternion.Angle(rotations[i],bones[i].rotation),Is.LessThan(.05f)); }
        }
        [TestCase(0,1f)] [TestCase(1,1f)] [TestCase(2,1f)] [TestCase(1,1.35f)]
        public void FallsOntoGroundWithoutJointStretchOrExplosiveVelocity(int mode,float scale)
        {
            actor.transform.localScale=Vector3.one*scale; Pose(mode);
            Vector3 root=actor.transform.position; float start=animation.Rig[BoneId.Chest].Transform.position.y;
            Kill(); Physics.SyncTransforms(); var world=scene.GetPhysicsScene(); float maxError=0,maxSpeed=0;
            for(int i=0;i<300;i++)
            {
                world.Simulate(.02f);
                foreach(var joint in ragdoll.Joints)
                    maxError=Mathf.Max(maxError,Vector3.Distance(joint.transform.TransformPoint(joint.anchor),joint.connectedBody.transform.TransformPoint(joint.connectedAnchor)));
                foreach(var body in ragdoll.Bodies)
                {Assert.That(float.IsFinite(body.position.y));maxSpeed=Mathf.Max(maxSpeed,body.linearVelocity.magnitude);}
            }
            float chest=animation.Rig[BoneId.Chest].Transform.position.y;
            TestContext.WriteLine($"mode={mode}, scale={scale}, startChest={start:F3}, endChest={chest:F3}, maxJointGap={maxError:F4}, maxSpeed={maxSpeed:F3}");
            Assert.That(chest,Is.LessThan(start-.18f*scale)); Assert.That(chest,Is.GreaterThan(.04f*scale));
            Assert.That(maxError,Is.LessThan(.09f*scale)); Assert.That(maxSpeed,Is.LessThan(15));
            foreach(var body in ragdoll.Bodies)Assert.That(body.position.y,Is.GreaterThan(-.09f*scale));
            Assert.That(actor.transform.position,Is.EqualTo(root));
        }
        [Test] public void ResetRestoresOriginalEnableStatesAndReusesPhysicsRig()
        {
            var motor=actor.GetComponent<CharacterMotor>(); motor.enabled=false;
            Pose(); var bodies=ragdoll.Bodies.ToArray();
            for(int repeat=0;repeat<3;repeat++)
            {
                Kill(); scene.GetPhysicsScene().Simulate(.02f); target.ResetTarget();
                Assert.That(target.Alive,Is.True); Assert.That(ragdoll.IsRagdoll,Is.False); Assert.That(animation.PhysicsOwnsPose,Is.False);
                Assert.That(motor.enabled,Is.False); Assert.That(weapons.enabled,Is.True); Assert.That(actor.GetComponent<CharacterController>().enabled,Is.True);
                Assert.That(weapons.Equipped.transform.parent,Is.EqualTo(animation.Rig.transform));
                Assert.That(actor.GetComponentsInChildren<Rigidbody>().Length,Is.EqualTo(15));
                foreach(var body in bodies){Assert.That(body.isKinematic,Is.True);Assert.That(body.detectCollisions,Is.False);}
                Pose(); Assert.That(animation.Rig[BoneId.Chest].Transform.position.y,Is.GreaterThan(.9));
            }
        }
        [Test] public void RagdollBlocksManualWeaponAndAnimationCallsDuringReload()
        {
            Pose(); Assert.That(weapons.State.TryFire(200,true),Is.True); Assert.That(weapons.RequestReload(),Is.True);
            Kill(); int index=weapons.CurrentIndex,rounds=weapons.State.Rounds;
            weapons.SetCommand(true,true,false,input.AimPoint); weapons.Tick(1); weapons.RequestEquip((index+1)%weapons.Catalog.weapons.Length);
            Assert.That(weapons.ProcessFire(),Is.False); Assert.That(weapons.RequestReload(),Is.False);
            Assert.That(weapons.CurrentIndex,Is.EqualTo(index)); Assert.That(weapons.State.Rounds,Is.EqualTo(rounds));
            Assert.That(ragdoll.Activate(),Is.False);
        }
        [Test] public void BusActivationAcceptsVelocityWithoutDamageAndRejectsInvalidInput()
        {
            Pose(); Assert.Throws<ArgumentException>(()=>ragdoll.Activate(new Vector3(float.NaN,0,0)));
            Assert.That(ragdoll.Activate(Vector3.right*3),Is.True);
            foreach(var body in ragdoll.Bodies)Assert.That(body.linearVelocity.x,Is.EqualTo(3).Within(.001));
            Assert.That(target.Alive,Is.True); ragdoll.ResetToAnimation();
        }
        Vector3 StepMomentum()
        {
            // Isolate the attack from gravity, damping and environmental contacts; joints stay active.
            foreach(var body in ragdoll.Bodies)
            { body.useGravity=false;body.detectCollisions=false;body.linearDamping=body.angularDamping=0; }
            scene.GetPhysicsScene().Simulate(.005f);
            Vector3 momentum=Vector3.zero;
            foreach(var body in ragdoll.Bodies)momentum+=body.mass*body.linearVelocity;
            return momentum;
        }
        [TestCase(1f,18f)] [TestCase(-1f,65f)] [TestCase(1f,1000f)]
        public void FatalAttackTransfersItsOwnImpulseExactlyOnceWithInheritedVelocityAndLimit(float sign,float strength)
        {
            Pose(2);Vector3 inherited=input.Velocity;
            Vector3 point=target.ZoneCenter((int)HitZone.Head)+Vector3.forward*.04f;
            Vector3 impulse=Vector3.right*(sign*strength);
            int transitions=0;ragdoll.StateChanged+=_=>transitions++;
            target.ApplyHit(HitZone.Head,target.Health+target.HeadArmor+1,5,Vector3.back,new HitImpact(impulse,point));
            target.ApplyHit(HitZone.Head,10000,5,Vector3.back,new HitImpact(Vector3.forward*1000,point));
            Assert.That(transitions,Is.EqualTo(1));Assert.That(target.LastHit.Impact.Value.Point,Is.EqualTo(point));
            Vector3 expected=inherited*ragdoll.TotalMass+Vector3.ClampMagnitude(impulse,ragdoll.MaximumImpulse);
            Assert.That(Vector3.Distance(StepMomentum(),expected),Is.LessThan(.1f));
            Assert.That(ragdoll.Bodies.Any(b=>b.angularVelocity.sqrMagnitude>.001f),Is.True,"Off-centre impact produces rotation");
        }
        [Test] public void NonlethalImpactDoesNotApplyPhysicsAndExplicitZeroOverridesFallbackAfterReset()
        {
            Pose();target.ApplyHit(HitZone.UpperChest,10,5,Vector3.right,new HitImpact(Vector3.right*80,target.ZoneCenter(1)));
            Assert.That(ragdoll.IsRagdoll,Is.False);
            target.ApplyHit(HitZone.UpperChest,10000,5,Vector3.right,new HitImpact(Vector3.zero,target.ZoneCenter(1)));
            Assert.That(StepMomentum().magnitude,Is.LessThan(.1f));
            target.ResetTarget();Pose();target.ApplyDamage(10000);
            Assert.That(StepMomentum().magnitude,Is.LessThan(.1f),"Unspecified attack direction must not invent a backward kick");
        }
        [Test] public void LegacyDirectionalAttackStillUsesConfiguredFallback()
        {
            Pose();actor.GetComponent<RagdollDamageAdapter>().ImpactImpulse=42;
            Kill();Assert.That(Vector3.Distance(StepMomentum(),Vector3.back*42),Is.LessThan(.1f));
        }
        [Test] public void AuthoredWeaponShotDrivesRagdollThroughCombatEvent()
        {
            Pose();
            foreach(var definition in weapons.Catalog.weapons)
                Assert.That(definition.impactImpulsePerDamage,Is.GreaterThan(0),definition.id+" existing asset default");
            target.MaximumHealth=1;target.MaximumTorsoArmor=0;target.ResetTarget();
            var weapon=weapons.State.Definition;Vector3 point=target.ZoneCenter(1),origin=point-Vector3.forward*6;
            var shot=GunplayResolver.Resolve(weapon,origin,point,0,1,new[]{target},(t,z)=>z==1,17,random:()=>0);
            Assert.That(shot.Hits,Is.GreaterThan(0));Assert.That(ragdoll.IsRagdoll,Is.True);
            Assert.That(Vector3.Distance(target.LastHit.Impact.Value.Point,point),Is.LessThan(.00001f));
            Vector3 expected=Vector3.ClampMagnitude(Vector3.forward*(weapon.damage*weapon.impactImpulsePerDamage*shot.Hits),ragdoll.MaximumImpulse);
            Assert.That(Vector3.Distance(StepMomentum(),expected),Is.LessThan(.1f));
        }
        [TestCase(HitZone.Head)] [TestCase(HitZone.UpperChest)] [TestCase(HitZone.LowerBody)]
        public void MaximumAttackImpulseKeepsJointsStableDuringFall(HitZone zone)
        {
            Pose();target.ApplyHit(zone,10000,5,Vector3.back,
                new HitImpact(Vector3.back*ragdoll.MaximumImpulse,target.ZoneCenter((int)zone)));
            float gap=0,speed=0;
            for(int i=0;i<150;i++)
            {
                scene.GetPhysicsScene().Simulate(.02f);
                foreach(var joint in ragdoll.Joints)
                    gap=Mathf.Max(gap,Vector3.Distance(joint.transform.TransformPoint(joint.anchor),joint.connectedBody.transform.TransformPoint(joint.connectedAnchor)));
                foreach(var body in ragdoll.Bodies){Assert.That(float.IsFinite(body.position.y));speed=Mathf.Max(speed,body.linearVelocity.magnitude);}
            }
            TestContext.WriteLine($"zone={zone}, maxJointGap={gap:F4}, maxSpeed={speed:F3}");
            Assert.That(gap,Is.LessThan(.09f));Assert.That(speed,Is.LessThan(20));
        }
    }
}
