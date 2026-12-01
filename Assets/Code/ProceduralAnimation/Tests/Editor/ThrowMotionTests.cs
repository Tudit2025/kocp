using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class ThrowMotionTests
    {
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p,Vector3 up,float a,float b,out GroundContact contact) { contact=new GroundContact(new Vector3(p.x,0,p.z),Vector3.up);return true; } }
        SkeletonMetrics Metrics() => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab").GetComponent<HumanoidRigBinding>().CreateMetrics();
        [TestCase(30,HandSide.Right,0f)] [TestCase(60,HandSide.Right,1f)] [TestCase(120,HandSide.Left,0f)] [TestCase(10,HandSide.Left,1f)]
        public void ThrowPassesAllPhasesOnceAndKeepsHandsWithinMeasuredReach(int fps,HandSide hand,float crouch)
        {
            var m=Metrics();var controller=new ProceduralAnimationController(m,new AnimationSettings(),new Ground(),WeaponGripData.Rifle);
            var frame=new CharacterFrame(Vector3.zero,Quaternion.identity);
            var input=AnimationInput.Idle(new Vector3(0,1.3f,10)); input.Crouch=crouch;
            for(int i=0;i<100;i++)controller.Evaluate(frame,input,1f/60);
            Assert.That(controller.BeginThrow(new ThrowRequest(Vector3.forward,hand)),Is.True);
            Assert.That(controller.BeginThrow(new ThrowRequest(Vector3.forward,hand)),Is.False);
            var phases=new HashSet<ThrowPhase>();int releases=0,finishes=0;float bodyMotion=0;Quaternion before=PoseComposer.ChestRotation(controller.CurrentPose);
            for(int i=0;i<fps*2;i++)
            {
                var pose=controller.Evaluate(frame,input,1f/fps);phases.Add(controller.ThrowPhase);
                bodyMotion=Mathf.Max(bodyMotion,Quaternion.Angle(before,PoseComposer.ChestRotation(pose)));
                var target=hand==HandSide.Left?pose.LeftHand:pose.RightHand;
                float length=hand==HandSide.Left?m.LeftArmLength:m.RightArmLength;
                Assert.That(Vector3.Distance(target.Position,frame.Point(PoseComposer.ArmOrigin(hand,m,pose))),Is.LessThan(length*1.01f));
                if(controller.ConsumeThrowRelease(out var released))
                {
                    releases++;Assert.That(released.Hand,Is.EqualTo(hand));
                    Vector3 shoulder=frame.Point(PoseComposer.ArmOrigin(hand,m,pose));
                    Assert.That(Vector3.Dot(target.Position-shoulder,Vector3.forward),Is.GreaterThan(length*.8f));
                    Assert.That(target.Curl,Is.LessThan(.65f));
                    Assert.That(controller.ConsumeThrowRelease(out _),Is.False);
                }
                if(controller.ConsumeThrowFinished(out bool cancelled)){Assert.That(cancelled,Is.False);finishes++;}
            }
            Assert.That(releases,Is.EqualTo(1));Assert.That(finishes,Is.EqualTo(1));Assert.That(bodyMotion,Is.GreaterThan(10));
            foreach(var phase in new[]{ThrowPhase.Windup,ThrowPhase.Swing,ThrowPhase.FollowThrough,ThrowPhase.Recover,ThrowPhase.None})Assert.That(phases,Does.Contain(phase));
        }
        [Test] public void CrossingShortPhasesRendersReleaseBeforeAdvancingAndCannotRepeatIt()
        {
            var settings=new AnimationSettings { Throwing=new ThrowAnimationSettings{WindupSeconds=.02f,SwingSeconds=.02f,FollowThroughSeconds=.02f,RecoverSeconds=.02f} };
            var controller=new ProceduralAnimationController(Metrics(),settings,new Ground(),WeaponGripData.Rifle);
            controller.BeginThrow(new ThrowRequest(Vector3.forward));var frame=new CharacterFrame(Vector3.zero,Quaternion.identity);var input=AnimationInput.Idle(Vector3.forward*10);
            controller.Evaluate(frame,input,.1f);Assert.That(controller.ThrowPhase,Is.EqualTo(ThrowPhase.FollowThrough));
            Assert.That(controller.ConsumeThrowRelease(out _),Is.True);
            controller.Evaluate(frame,input,.1f);Assert.That(controller.ThrowActive,Is.False);Assert.That(controller.ConsumeThrowRelease(out _),Is.False);
            Assert.That(controller.ConsumeThrowFinished(out bool cancelled),Is.True);Assert.That(cancelled,Is.False);
        }
        [TestCase(false)] [TestCase(true)]
        public void CancelBeforeReleaseNeverProducesAReleaseAndDoesNotBlockNextThrow(bool immediate)
        {
            var model=new ThrowMotionModel(new ThrowAnimationSettings());model.Begin(new ThrowRequest(Vector3.forward));model.Tick(.1f);model.Cancel(immediate);
            for(int i=0;i<100;i++){model.Tick(.02f);Assert.That(model.ConsumeRelease(out _),Is.False);}
            Assert.That(model.ConsumeFinished(out bool cancelled),Is.True);Assert.That(cancelled,Is.True);
            Assert.That(model.Begin(new ThrowRequest(Vector3.forward)),Is.True);
        }
    }
}
