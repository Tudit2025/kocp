using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.WeaponAssets;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponAccuracyDynamicsTests
    {
        readonly List<Object> cleanup=new List<Object>();
        WeaponDefinition Definition()
        {
            var value=ScriptableObject.CreateInstance<WeaponDefinition>();cleanup.Add(value);
            value.animationProfile=ScriptableObject.CreateInstance<WeaponAssetProfile>();cleanup.Add(value.animationProfile);
            value.aimedHalfAngleDegrees=1;value.unaimedHalfAngleDegrees=1.5f;value.maxHalfAngleDegrees=2;
            value.spreadRecoveryRate=4;value.bloomPerShotDegrees=.2f;
            value.fireMode=WeaponFireMode.Automatic;return value;
        }
        static WeaponState Aimed(WeaponDefinition definition)
        {var state=new WeaponState(definition);state.SetAccuracyState(WeaponAccuracyState.Aimed);state.RecoverGunplay(10);return state;}
        [TearDown]public void Cleanup(){foreach(var item in cleanup)Object.DestroyImmediate(item);cleanup.Clear();}

        [Test]
        public void HorizontalSamplerHandlesYawWrapAndIgnoresPitchAndRoll()
        {
            var motion=new WeaponAimMotion();
            Assert.That(motion.Sample(Quaternion.Euler(0,359,0)*Vector3.forward,1f/60),Is.Zero);
            Assert.That(motion.Sample(Quaternion.Euler(0,1,0)*Vector3.forward,1f/60),Is.EqualTo(120).Within(.01f));
            motion.Reset();motion.Sample(Vector3.forward,.5f);
            Assert.That(motion.Sample(Quaternion.Euler(60,0,0)*Vector3.forward,.5f),Is.Zero,"Pitch alone does not change horizontal heading");
            Assert.That(motion.Sample(Quaternion.Euler(-45,30,80)*Vector3.forward,.5f),Is.EqualTo(60).Within(.001f),"Yaw speed is independent of elevation and roll");
            Assert.That(motion.Sample(Quaternion.Euler(30,0,-45)*Vector3.forward,.5f),Is.EqualTo(60).Within(.001f),"Turning left has the same cost as turning right");
            motion.Reset();motion.Sample(Vector3.forward,.1f);
            Assert.That(motion.Sample(Quaternion.Euler(0,0,90)*Vector3.forward,.1f),Is.Zero,"Roll around the barrel does not change the +Z aim direction");
            Assert.That(motion.Sample(Vector3.right,0),Is.Zero,"Paused poses rebase without a velocity spike");
            Assert.That(motion.Sample(Vector3.right,.1f),Is.Zero);
            Assert.That(motion.Sample(Vector3.zero,.1f),Is.Zero);
            Assert.That(motion.Sample(Vector3.back,.1f),Is.Zero,"An invalid sample resets tracking");
            Assert.That(motion.Sample(Vector3.up,.1f),Is.Zero,"A vertical barrel has no horizontal heading");
            Assert.That(motion.Sample(Vector3.right,.1f),Is.Zero,"Returning from vertical starts a fresh sample");
        }

        [TestCase(30)][TestCase(60)][TestCase(120)]
        public void ConstantAngularSpeedIsIndependentOfFrameRate(int fps)
        {
            var motion=new WeaponAimMotion();motion.Sample(Vector3.forward,1f/fps);
            for(int i=1;i<=fps;i++)
                Assert.That(motion.Sample(Quaternion.Euler(0,180f*i/fps,0)*Vector3.forward,1f/fps),Is.EqualTo(180).Within(.02f));
        }

        [Test]
        public void RotationPenaltyHasDeadZoneCapAndCannotRecoverAboveMovingBaseline()
        {
            var definition=Definition();var state=Aimed(definition);
            state.SetAimAngularSpeed(definition.rotationAccuracyFreeSpeed);Assert.That(state.SpreadHalfAngleDegrees,Is.EqualTo(1));
            state.SetAimAngularSpeed(180);float medium=state.SpreadHalfAngleDegrees;
            Assert.That(medium,Is.GreaterThan(1).And.LessThan(1+definition.rotationAccuracyMaxLoss));
            state.SetAimAngularSpeed(10000);Assert.That(state.SpreadHalfAngleDegrees,Is.EqualTo(1+definition.rotationAccuracyMaxLoss).Within(.00001f));
            state.RecoverGunplay(10);Assert.That(state.SpreadHalfAngleDegrees,Is.EqualTo(state.RecoveryHalfAngleDegrees).Within(.00001f));
            float turning=state.SpreadHalfAngleDegrees;state.SetAimAngularSpeed(0);
            Assert.That(state.SpreadHalfAngleDegrees,Is.EqualTo(turning),"Stopping a turn changes the recovery target, not current precision");
            state.RecoverGunplay(.1f);Assert.That(state.SpreadHalfAngleDegrees,Is.LessThan(turning).And.GreaterThan(1));
            state.RecoverGunplay(10);Assert.That(state.SpreadHalfAngleDegrees,Is.EqualTo(1));
            state.SetAccuracyState(WeaponAccuracyState.Unaimed);state.SetAimAngularSpeed(10000);
            Assert.That(state.SpreadHalfAngleDegrees,Is.EqualTo(1.5f+.5f*definition.rotationAccuracyMaxLoss).Within(.00001f));
        }

        [Test]
        public void ElasticRecoveryIsFasterWhenPrecisionIsWorseAndSlowsNearBaseline()
        {
            var definition=Definition();var poor=Aimed(definition);var good=Aimed(definition);
            for(int i=0;i<4;i++)poor.AddGunplayImpulse(Vector3.up);
            good.AddGunplayImpulse(Vector3.up);
            float poorBefore=poor.SpreadHalfAngleDegrees,goodBefore=good.SpreadHalfAngleDegrees;
            poor.RecoverGunplay(.1f);good.RecoverGunplay(.1f);
            float initialGain=poorBefore-poor.SpreadHalfAngleDegrees;
            Assert.That(initialGain,Is.EqualTo(4*(goodBefore-good.SpreadHalfAngleDegrees)).Within(.00001f));
            float next=poor.SpreadHalfAngleDegrees;poor.RecoverGunplay(.1f);
            Assert.That(next-poor.SpreadHalfAngleDegrees,Is.LessThan(initialGain));
            for(int i=0;i<100;i++)poor.RecoverGunplay(.05f);
            Assert.That(poor.SpreadHalfAngleDegrees,Is.EqualTo(1));Assert.That(poor.BloomDegrees,Is.Zero);
        }

        [TestCase(30)][TestCase(60)][TestCase(120)]
        public void BloomStanceAndTurningShareOneElasticResponse(int fps)
        {
            var definition=Definition();var a=new WeaponState(definition);var b=new WeaponState(definition);
            foreach(var state in new[]{a,b})
            {
                state.AddGunplayImpulse(Vector3.up);state.AddGunplayImpulse(Vector3.up);
                state.SetAccuracyState(WeaponAccuracyState.Aimed);state.SetAimAngularSpeed(180);
            }
            float target=a.RecoveryHalfAngleDegrees,initial=a.SpreadHalfAngleDegrees;
            for(int i=0;i<fps;i++)a.RecoverGunplay(.7f/fps);b.RecoverGunplay(.7f);
            Assert.That(a.SpreadHalfAngleDegrees,Is.EqualTo(b.SpreadHalfAngleDegrees).Within(.00001f));
            Assert.That(a.SpreadHalfAngleDegrees,Is.EqualTo(target-(target-initial)*Mathf.Exp(-4*.7f)).Within(.00001f));
            a.SetAimAngularSpeed(0);float stopped=a.SpreadHalfAngleDegrees;a.RecoverGunplay(0);
            Assert.That(a.SpreadHalfAngleDegrees,Is.EqualTo(stopped));
            definition.spreadRecoveryRate=0;a.RecoverGunplay(10);Assert.That(a.SpreadHalfAngleDegrees,Is.EqualTo(stopped));
        }

        [Test]
        public void SwitchingClearsOldAngularSpeedButPreservesAccuracyDebt()
        {
            var definition=Definition();
            // Keep turn-reduced precision below the unaimed baseline, independently of default tuning.
            definition.rotationAccuracyMaxLoss=.65f;
            var system=new WeaponSystem(new[]{definition,definition});
            system.SetCommand(false,false,false,Vector3.forward,aiming:true);system.Tick(10);
            system.SetAimAngularSpeed(10000);float before=system.State.SpreadHalfAngleDegrees;
            system.RequestEquip(1);Assert.That(system.StateAt(0).AimAngularSpeed,Is.Zero);
            definition.spreadRecoveryRate=0;
            system.Tick(.5f);system.RequestEquip(0);system.Tick(.5f);
            Assert.That(system.State.SpreadHalfAngleDegrees,Is.EqualTo(Mathf.Max(before,definition.unaimedHalfAngleDegrees)));
            definition.spreadRecoveryRate=4;
            system.Tick(10);Assert.That(system.State.SpreadHalfAngleDegrees,Is.EqualTo(1));
            system.Suspend();Assert.That(system.State.AimAngularSpeed,Is.Zero);
        }

        sealed class ShotWorld:IWeaponShotWorld
        {
            public WeaponFireContext Context;
            public GunplayShot Resolve(WeaponFireContext context)
            {
                Context=context;
                return GunplayResolver.Resolve(context.Definition,context.Origin,context.Cursor,context.BloomDegrees,context.Suppression,
                    Array.Empty<DamageableTarget>(),null,context.Seed,stanceSpreadDegrees:context.StanceSpreadDegrees);
            }
        }
        [Test]
        public void ShotSnapshotsTurnAndSuppressionBeforeAddingBloom()
        {
            var definition=Definition();var system=new WeaponSystem(new[]{definition});var world=new ShotWorld();
            system.SetCommand(false,false,false,Vector3.forward*10,aiming:true);system.Tick(10);
            system.SetAimAngularSpeed(180);float before=system.State.SpreadHalfAngleDegrees;
            system.SetCommand(true,true,false,Vector3.forward*10,aiming:true);system.Tick(0);
            Assert.That(system.ProcessFire(world,Vector3.zero,Vector3.zero,.8f,42),Is.True);
            Assert.That(system.LastShot.SpreadHalfAngleDegrees,Is.EqualTo(before*.8f+definition.maxHalfAngleDegrees*.2f).Within(.00001f));
            Assert.That(world.Context.StanceSpreadDegrees,Is.EqualTo(before-1).Within(.00001f));
            Assert.That(system.LastShot.Pellets[0].Sample,Is.Not.EqualTo(system.LastShot.Pellets[0].NominalSample));
            Assert.That(system.State.SpreadHalfAngleDegrees,Is.GreaterThan(before),"The shot adds bloom after the turning snapshot");
        }
    }
}
