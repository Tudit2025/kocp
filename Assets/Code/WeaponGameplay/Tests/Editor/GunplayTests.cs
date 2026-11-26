using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using Kocp.WeaponGameplay.Samples;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class GunplayTests
    {
        readonly List<Object> cleanup=new List<Object>();
        WeaponDefinition Weapon(int pellets=1)
        {
            var d=ScriptableObject.CreateInstance<WeaponDefinition>();cleanup.Add(d);
            d.baseAccuracy=1;d.range=10;d.damage=10;d.pellets=pellets;d.pelletSpacingDegrees=0;d.penetration=2;d.suppressionEfficiency=.2f;return d;
        }
        DamageableTarget Target(int id=1)
        {
            var obj=new GameObject("Target "+id);cleanup.Add(obj);obj.transform.position=Vector3.forward*5;
            var t=obj.AddComponent<DamageableTarget>();t.StableId=id;t.MaximumHealth=10000;t.FallWhenKilled=false;
            foreach(var z in t.Zones){z.LocalCenter=Vector3.zero;z.InnerRadius=0;z.OuterRadius=1;z.DamageMultiplier=1;}
            t.ResetTarget();return t;
        }
        GunplayShot Fire(WeaponDefinition d,DamageableTarget[] targets,Func<float> rng,float offset=0,Func<DamageableTarget,int,bool> visible=null)
            =>GunplayResolver.Resolve(d,Vector3.zero,new Vector3(offset,0,5),Vector3.up,0,1,targets,visible,42,random:rng);
        [TearDown] public void Cleanup(){foreach(var o in cleanup)if(o)Object.DestroyImmediate(o);cleanup.Clear();}
        [TestCase(0,.8f)][TestCase(1,.6f)][TestCase(4,0)]
        public void NegativeInnerRadius(float d,float expected)=>Assert.That(GunplayMath.BaseWeight(d,-1,4),Is.EqualTo(expected).Within(.00001f));
        [TestCase(0,1)][TestCase(10,1)][TestCase(15,.5f)][TestCase(20,0)][TestCase(30,0)]
        public void RangeUsesTargetDistance(float distance,float expected)=>Assert.That(GunplayMath.RangeFactor(distance,10),Is.EqualTo(expected));
        [Test]
        public void OverflowSurvivesSortingAndClampsOnlyAtRoll()
        {
            var a=Target(2);var b=Target(1);a.HitMultiplier=2;b.HitMultiplier=1.5f;
            var shot=Fire(Weapon(),new[]{b,a},()=>0);
            Assert.That(shot.Pellets[0].Target,Is.SameAs(a));Assert.That(shot.Pellets[0].Candidates[0].Weight,Is.EqualTo(8));
            Assert.That(shot.Pellets[0].Candidates[0].Probabilities[0],Is.EqualTo(1));
            Assert.That(b.HitCount,Is.Zero);Assert.That(b.Suppression,Is.EqualTo(.8f).Within(.00001f));
        }
        [Test]
        public void FourIndependentHalfRollsProduceEightFourTwoOneAndOneMiss()
        {
            var t=Target();var d=Weapon();int[] counts=new int[5];
            for(int mask=0;mask<16;mask++)
            {
                t.ResetTarget();int bit=0;var shot=Fire(d,new[]{t},()=>((mask>>bit++)&1)==0?.25f:.75f,.5f);
                counts[shot.Hits==0?4:(int)shot.Pellets[0].Zone]++;
                Assert.That(shot.Threats[0].Threat,Is.EqualTo(.9375f));
            }
            CollectionAssert.AreEqual(new[]{8,4,2,1,1},counts);
        }
        [Test]
        public void MissStillSuppressesAndLaterCandidateCanBeHit()
        {
            var a=Target(1);var b=Target(2);var d=Weapon();int rolls=0;
            var shot=Fire(d,new[]{b,a},()=>++rolls<=4?.99f:0,.5f);
            Assert.That(shot.Pellets[0].Target,Is.SameAs(b));Assert.That(a.HitCount,Is.Zero);
            Assert.That(a.Suppression,Is.EqualTo(1-.2f*.9375f).Within(.00001f));Assert.That(shot.Threats.Count,Is.EqualTo(2));
        }
        [Test]
        public void FullyOccludedAndZeroWeightTargetsAreNotSuppressed()
        {
            var t=Target();var d=Weapon();var shot=Fire(d,new[]{t},()=>0,0,(target,zone)=>false);
            Assert.That(shot.Hits,Is.Zero);Assert.That(shot.Threats,Is.Empty);Assert.That(t.Suppression,Is.EqualTo(1));
            shot=Fire(d,new[]{t},()=>0,2);Assert.That(shot.Threats,Is.Empty);
        }
        [Test]
        public void PartialCoverOnlyExposesPermittedZones()
        {
            var t=Target();var shot=Fire(Weapon(),new[]{t},()=>0,0,(target,zone)=>zone==0);
            Assert.That(shot.Pellets[0].Zone,Is.EqualTo(HitZone.Head));
            Assert.That(shot.Pellets[0].Candidates[0].Probabilities[1],Is.Zero);
        }
        [Test]
        public void ShotgunSharesArmorAndAppliesSuppressionOnceAfterAllPellets()
        {
            var t=Target();t.MaximumTorsoArmor=20;t.TorsoArmorGrade=2;t.ResetTarget();var d=Weapon(7);
            var shot=Fire(d,new[]{t},()=>0,0,(target,zone)=>zone==1);
            Assert.That(shot.Hits,Is.EqualTo(7));Assert.That(shot.ArmorDamage,Is.EqualTo(20));Assert.That(shot.HealthDamage,Is.EqualTo(50));
            Assert.That(t.TorsoArmor,Is.Zero);Assert.That(t.Suppression,Is.EqualTo(.8f).Within(.00001f));
            foreach(var p in shot.Pellets){Assert.That(p.PreArmorDamage,Is.EqualTo(10));Assert.That(p.Candidates[0].Probabilities[1],Is.EqualTo(1));}
        }
        [Test]
        public void ShellThreatUsesUnionIncludingDifferentTargets()
        {
            var d=Weapon(2);d.pelletSpacingDegrees=20;
            var a=Target(1);var b=Target(2);a.transform.position=GunplayMath.Sample(Vector3.zero,Vector3.forward*5,Vector3.up,0,2,20);
            b.transform.position=GunplayMath.Sample(Vector3.zero,Vector3.forward*5,Vector3.up,1,2,20);
            foreach(var z in a.Zones)z.OuterRadius=.2f;foreach(var z in b.Zones)z.OuterRadius=.2f;
            var shot=Fire(d,new[]{a,b},()=>0);Assert.That(shot.Hits,Is.EqualTo(2));Assert.That(shot.Threats.Count,Is.EqualTo(2));
            Assert.That(shot.Pellets[0].Target,Is.Not.SameAs(shot.Pellets[1].Target));
        }
        [Test]
        public void OddEvenFanKeepsRadiusAndDoesNotDependOnBloom()
        {
            float[] odd={-9,-6,-3,0,3,6,9},even={-10,-6,-2,2,6,10};
            for(int i=0;i<7;i++){Assert.That(GunplayMath.FanAngle(i,7,3),Is.EqualTo(odd[i]));Assert.That(GunplayMath.Sample(Vector3.zero,Vector3.forward*5,Vector3.up,i,7,3).magnitude,Is.EqualTo(5).Within(.00001f));}
            for(int i=0;i<6;i++)Assert.That(GunplayMath.FanAngle(i,6,4),Is.EqualTo(even[i]));
            var d=Weapon(7);d.pelletSpacingDegrees=3;var t=Target();
            var a=GunplayResolver.Resolve(d,Vector3.zero,Vector3.forward*5,Vector3.up,0,1,new[]{t},null,1);
            var b=GunplayResolver.Resolve(d,Vector3.zero,Vector3.forward*5,Vector3.up,.5f,.3f,new[]{t},null,1);
            for(int i=0;i<7;i++)Assert.That(a.Pellets[i].Sample,Is.EqualTo(b.Pellets[i].Sample));
        }
        [TestCase(2,2,100,50,50)][TestCase(2,2,20,80,20)][TestCase(0,3,80,20,80)][TestCase(0,0,0,100,0)][TestCase(5,5,100,50,50)]
        public void ArmorConservation(int p,int g,float durability,float health,float armor)
        {var d=GunplayMath.SplitDamage(100,p,g,durability);Assert.That(d.Health,Is.EqualTo(health));Assert.That(d.Armor,Is.EqualTo(armor));Assert.That(d.Health+d.Armor,Is.EqualTo(100));}
        [Test]
        public void HeadIsSeparateWhileAllThreeTorsoZonesShareDurability()
        {
            var t=Target();t.MaximumHeadArmor=20;t.MaximumTorsoArmor=50;t.ResetTarget();
            t.ApplyHit(HitZone.Head,20,0);Assert.That(t.HeadArmor,Is.Zero);Assert.That(t.TorsoArmor,Is.EqualTo(50));
            t.ApplyHit(HitZone.UpperChest,10,0);t.ApplyHit(HitZone.Abdomen,10,0);t.ApplyHit(HitZone.LowerBody,10,0);
            Assert.That(t.TorsoArmor,Is.EqualTo(20));Assert.That(t.Health,Is.EqualTo(10000));
        }
        [Test]
        public void BloomRecoilAndSuppressionRecoverIndependentlyOfTickRate()
        {
            var d=Weapon();d.bloomPerShot=.4f;d.bloomRecovery=.2f;d.recoilPerShot=1;d.recoilRecovery=.5f;
            var a=new WeaponState(d);var b=new WeaponState(d);a.AddGunplayImpulse(Vector3.forward);b.AddGunplayImpulse(Vector3.forward);
            for(int i=0;i<60;i++)a.RecoverGunplay(1f/60);b.RecoverGunplay(1);
            Assert.That(a.Bloom,Is.EqualTo(b.Bloom).Within(.00001f));Assert.That(a.RecoilOffset.z,Is.EqualTo(b.RecoilOffset.z).Within(.00001f));
            var t=Target();t.ApplySuppression(.5f,.2f);t.ApplySuppression(.5f,.2f);Assert.That(t.Suppression,Is.EqualTo(.81f).Within(.00001f));
            for(int i=0;i<100;i++)t.ApplySuppression(1,1);Assert.That(t.Suppression,Is.EqualTo(.3f));t.Recover(10);Assert.That(t.Suppression,Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator DemoHasWorkingIncomingFireAndActualPlayerGunplay()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/WeaponInteractionDemo.unity");yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var overlay=Object.FindFirstObjectByType<GunplayDemoOverlay>();var demo=overlay.Demo;demo.KeyboardControls=false;demo.Player.ControlsEnabled=false;
            var player=demo.Player.Weapons;var target=demo.PracticeTargets[1];
            foreach(var station in demo.Stations)station.Automatic=false;
            player.RequestEquip(Array.FindIndex(player.Catalog.weapons,d=>d.id=="bm4"));
            for(int i=0;i<40;i++)yield return null;
            player.SetCommand(true,true,false,target.ZoneCenter(1));yield return null;player.SetCommand(false,false,false,target.ZoneCenter(1));yield return null;
            Assert.That(player.LastShot,Is.Not.Null);Assert.That(player.LastShot.Pellets.Length,Is.EqualTo(7));Assert.That(player.State.ShotCount,Is.EqualTo(1));
            Assert.That(player.LastShot.Suppression,Is.EqualTo(1));Assert.That(player.State.Bloom,Is.GreaterThan(0).And.LessThanOrEqualTo(.10001f),"Seven pellets add bloom once");
            Assert.That(player.State.RecoilOffset.magnitude,Is.LessThanOrEqualTo(.26001f),"Seven pellets add recoil once");
            overlay.Opponent.Firing=true;bool suppressed=false;
            for(int i=0;i<420;i++){suppressed|=player.ShooterSuppression<.99f;if(suppressed)break;yield return null;}
            Assert.That(suppressed,Is.True,"The demo opponent must use actual candidate suppression");
            Assert.That(overlay.Opponent.Weapons.LastShot,Is.Not.Null);
            overlay.ResetCombat();Assert.That(player.ShooterSuppression,Is.EqualTo(1));Assert.That(player.Combatant.HeadArmor,Is.EqualTo(player.Combatant.MaximumHeadArmor));
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator Exit(){Time.captureDeltaTime=0;Time.timeScale=1;if(Application.isPlaying)yield return new ExitPlayMode();}
    }
}
