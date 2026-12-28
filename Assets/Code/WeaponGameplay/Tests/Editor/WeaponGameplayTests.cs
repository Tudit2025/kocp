using Kocp.PlayerControl;
using Kocp.CharacterMotion;
using Kocp.Combat;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kocp.WeaponAssets;
using Kocp.ProceduralAnimation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponGameplayTests
    {
        static readonly string[] Ids={"300ss","bcar","bm4","gali","hka","hks","hkt","m500","rambo","sbar","sr25sr93j1","sscm"};
        static int actualShots;
        static void CountShot(WeaponShot shot){actualShots++;}
        static WeaponDefinition Definition(string id)=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_"+id+".asset");
        static void AdvanceTo(WeaponReloadSession reload,string eventName)
        {
            for(int i=0;i<1000&&reload.Active&&reload.Stage.eventName!=eventName;i++)reload.Tick(.01f);
            Assert.That(reload.Active&&reload.Stage.eventName==eventName,Is.True,"Missing stage "+eventName);
        }
        [TestCaseSource(nameof(Ids))]
        public void FireGatesAndReloadConserveAmmunition(string id)
        {
            var d=Definition(id);d.Validate();var state=new WeaponState(d);int total=state.Rounds+state.Reserve;
            Assert.That(state.TryFire(0,false),Is.False);Assert.That(state.Rounds+state.Reserve,Is.EqualTo(total));
            Assert.That(state.TryFire(0,true),Is.True);Assert.That(state.TryFire(0,true),Is.False);
            state.CompleteCycle();Assert.That(state.TryFire(d.secondsPerShot*.5f,true),Is.False);
            Assert.That(state.ShotCount,Is.EqualTo(1));
            var reload=new WeaponReloadSession(state);var commits=new HashSet<int>();var events=new List<string>();
            reload.EventCommitted+=stage=>{Assert.That(commits.Add(reload.StageIndex),Is.True,"Duplicate stage commit");events.Add(stage.eventName);};
            Assert.That(reload.Begin(),Is.True);Assert.That(state.TryFire(20,true),Is.False);
            reload.Tick(100);reload.Tick(100);
            Assert.That(state.Rounds,Is.EqualTo(d.capacity));Assert.That(state.Rounds+state.Reserve,Is.EqualTo(total-1));
            Assert.That(state.MechanismReady,Is.True);Assert.That(events.Contains("CycleAction"),Is.False,"Normal reload should omit unnecessary action");
            Assert.That(reload.Begin(),Is.False,"Full ready weapon cannot reload");
        }
        [TestCaseSource(nameof(Ids))]
        public void EmptyReloadClosesMechanismAndCommitsExactlyOnce(string id)
        {
            var d=Definition(id);var state=new WeaponState(d,0,d.capacity+2);var reload=new WeaponReloadSession(state);int cycles=0;
            reload.EventCommitted+=stage=>{if(stage.eventName=="CycleAction")cycles++;};
            Assert.That(reload.Begin(),Is.True);
            for(int i=0;i<3000&&reload.Active;i++)reload.Tick(1f/60);
            Assert.That(reload.Active,Is.False);Assert.That(cycles,Is.EqualTo(1));
            Assert.That(state.MechanismReady,Is.True);Assert.That(state.Rounds,Is.EqualTo(d.capacity));Assert.That(state.Reserve,Is.EqualTo(2));
            Assert.That(state.TryFire(100,true),Is.True);
        }
        [Test]
        public void DetachedMagazineSurvivesCancellationAndResume()
        {
            var d=Definition("300ss");var state=new WeaponState(d,4,10);var reload=new WeaponReloadSession(state);
            reload.Begin();AdvanceTo(reload,"DetachMagazine");reload.Tick(reload.Stage.seconds*.86f);
            Assert.That(state.MagazineInstalled,Is.False);Assert.That(reload.Cancel(),Is.True);Assert.That(state.TryFire(100,true),Is.False);
            Assert.That(state.Rounds+state.Reserve,Is.EqualTo(14));int detach=0;
            var resume=new WeaponReloadSession(state);resume.EventCommitted+=s=>{if(s.eventName=="DetachMagazine")detach++;};resume.Begin();resume.Tick(100);
            Assert.That(detach,Is.Zero);Assert.That(state.MagazineInstalled,Is.True);Assert.That(state.Rounds,Is.EqualTo(14));Assert.That(state.Reserve,Is.Zero);
        }
        [Test]
        public void NonInterruptibleInsertionFinishesBeforeCancellation()
        {
            var state=new WeaponState(Definition("300ss"),1,40);var reload=new WeaponReloadSession(state);reload.Begin();AdvanceTo(reload,"InsertMagazine");
            Assert.That(reload.Cancel(),Is.False);Assert.That(state.MagazineInstalled,Is.False);
            reload.Tick(100);Assert.That(reload.Active,Is.False);Assert.That(state.MagazineInstalled,Is.True);
            Assert.That(state.Rounds,Is.EqualTo(30));Assert.That(state.Reserve,Is.EqualTo(11));reload.Tick(100);Assert.That(state.Reserve,Is.EqualTo(11));
        }
        [TestCase("bm4")][TestCase("m500")]
        public void TubeCancellationRetainsExactlyOneInsertedShell(string id)
        {
            var state=new WeaponState(Definition(id),0,3);var reload=new WeaponReloadSession(state);reload.Begin();AdvanceTo(reload,"InsertShell");
            Assert.That(reload.Cancel(),Is.False);reload.Tick(100);Assert.That(state.Rounds,Is.EqualTo(1));Assert.That(state.Reserve,Is.EqualTo(2));
            Assert.That(state.NeedsCycle,Is.True);var resume=new WeaponReloadSession(state);resume.Begin();resume.Tick(100);
            Assert.That(state.Rounds,Is.EqualTo(3));Assert.That(state.Reserve,Is.Zero);Assert.That(state.MechanismReady,Is.True);
        }
        [Test]
        public void OpenBeltCoverSurvivesCancellationAndBlocksShooting()
        {
            var state=new WeaponState(Definition("rambo"),12,80);var reload=new WeaponReloadSession(state);reload.Begin();AdvanceTo(reload,"OpenCover");reload.Tick(reload.Stage.seconds*.86f);reload.Cancel();
            Assert.That(state.CoverOpen,Is.True);Assert.That(state.TryFire(100,true),Is.False);int opens=0;
            var resume=new WeaponReloadSession(state);resume.EventCommitted+=s=>{if(s.eventName=="OpenCover")opens++;};resume.Begin();resume.Tick(100);
            Assert.That(opens,Is.Zero);Assert.That(state.CoverOpen,Is.False);Assert.That(state.Rounds+state.Reserve,Is.EqualTo(92));Assert.That(state.Rounds,Is.EqualTo(60));
        }
        [Test]
        public void ManualActionCanRecoverWithoutReserveOrMagazineTransfer()
        {
            var state=new WeaponState(Definition("sscm"),2,0);Assert.That(state.TryFire(0,true),Is.True);
            var reload=new WeaponReloadSession(state);var events=new List<string>();reload.EventCommitted+=s=>events.Add(s.eventName);Assert.That(reload.Begin(),Is.True);reload.Tick(100);
            Assert.That(events,Does.Contain("CycleAction"));Assert.That(events,Does.Not.Contain("DetachMagazine"));Assert.That(state.Rounds,Is.EqualTo(1));Assert.That(state.Reserve,Is.Zero);Assert.That(state.MechanismReady,Is.True);
        }
        [Test]
        public void WeaponAndPlayerStatesAreIndependent()
        {
            var d=Definition("300ss");var a=new WeaponState(d);var b=new WeaponState(d);a.TryFire(0,true);
            Assert.That(b.Rounds,Is.EqualTo(d.capacity));Assert.That(d.initialReserve,Is.EqualTo(d.capacity*3));
        }
        [Test]
        public void VisualsUseOnlyExistingSharedMaterialsAndMetreScale()
        {
            foreach(string id in Ids)
            {
                var d=Definition(id);var binding=d.visualPrefab.GetComponent<WeaponAssetBinding>();
                Assert.That(binding.profile,Is.SameAs(d.animationProfile));Assert.That(d.visualPrefab.transform.localScale,Is.EqualTo(Vector3.one));
                Assert.That(d.visualPrefab.GetComponent<WeaponRig>().MatchCharacterSize,Is.False);
                foreach(var r in d.visualPrefab.GetComponentsInChildren<Renderer>(true))foreach(var material in r.sharedMaterials)
                    Assert.That(AssetDatabase.GetAssetPath(material),Does.StartWith("Assets/Art/PixelMaterials/Materials/"));
            }
            Assert.That(Array.Exists(EditorBuildSettings.scenes,s=>s.enabled&&s.path=="Assets/Scenes/CharacterDemo.unity"),Is.True);
        }
        [UnityTest]
        public IEnumerator AllTwelveWeaponsEquipHoldFireDamageAndPreserveAmmo()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var actor=GameObject.Find("Player");var controls=actor.GetComponent<WeaponGameInput>();controls.ControlsEnabled=false;
            var animation=actor.GetComponent<ProceduralAnimator>();animation.StateSource=null;
            var motor=actor.GetComponent<CharacterMotor>();motor.SetCommand(Vector3.zero,Vector3.forward,false,false);
            var weapons=actor.GetComponent<GameWeaponController>();Assert.That(weapons,Is.Not.Null);actualShots=0;weapons.ShotFired+=CountShot;
            var targetObject=new GameObject("TestTarget",typeof(BoxCollider),typeof(DamageableTarget));targetObject.GetComponent<BoxCollider>().size=new Vector3(1.5f,2,.3f);
            var target=targetObject.GetComponent<DamageableTarget>();target.MaximumHealth=10000;target.ResetTarget();
            // This integration test checks accepted fire/damage, not random odds (covered by GunplayTests).
            foreach(var zone in target.Zones){zone.LocalCenter=Vector3.zero;zone.InnerRadius=3;zone.OuterRadius=4;}
            Vector3 aim=actor.transform.position+new Vector3(0,1.25f,2.5f);targetObject.transform.position=aim;Physics.SyncTransforms();
            var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=aim};
            for(int n=0;n<Ids.Length;n++)
            {
                weapons.SetCommand(false,false,false,aim);weapons.RequestEquip(n);animation.SetInput(input);
                for(int f=0;f<35;f++)yield return null;
                Assert.That(weapons.CurrentIndex,Is.EqualTo(n));Assert.That(weapons.Equipped.transform.localScale,Is.EqualTo(Vector3.one));
                bool leftSlotIsAnatomicalLeft=animation.Rig[BoneId.LeftUpperArm].ModelPosition.x<animation.Rig[BoneId.RightUpperArm].ModelPosition.x;
                float error=Mathf.Max(Vector3.Distance(animation.Rig[leftSlotIsAnatomicalLeft?BoneId.RightHand:BoneId.LeftHand].Transform.position,weapons.Equipped.PrimaryGrip.position),Vector3.Distance(animation.Rig[leftSlotIsAnatomicalLeft?BoneId.LeftHand:BoneId.RightHand].Transform.position,weapons.Equipped.SupportGrip.position));
                Assert.That(error,Is.LessThan(.04f),Ids[n]+" hand reach");
                foreach(var collider in weapons.Equipped.GetComponentsInChildren<Collider>(true))Assert.That(collider.enabled,Is.False);
                int rounds=weapons.State.Rounds,beforeShots=actualShots;float health=target.Health;
                weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(false,false,false,aim);yield return null;
                Assert.That(actualShots,Is.EqualTo(beforeShots+1),Ids[n]+" accepted shot event");Assert.That(weapons.State.Rounds,Is.EqualTo(rounds-1));Assert.That(target.Health,Is.LessThan(health),Ids[n]+" damage");
                weapons.ToggleHolster();weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(false,false,false,aim);
                Assert.That(weapons.State.Rounds,Is.EqualTo(rounds-1),"Holstered shot rejected");weapons.ToggleHolster();
            }
            weapons.RequestEquip(0);for(int f=0;f<35;f++)yield return null;Assert.That(weapons.State.Rounds,Is.EqualTo(Definition("300ss").capacity-1),"Switching must preserve ammo");
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [UnityTearDown]
        public IEnumerator CleanupPlayMode(){Time.captureDeltaTime=0;if(Application.isPlaying)yield return new ExitPlayMode();}

        [UnityTest]
        public IEnumerator TriggerModesSprintAndNearWallAreEnforced()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var actor=GameObject.Find("Player");actor.GetComponent<WeaponGameInput>().ControlsEnabled=false;
            var animation=actor.GetComponent<ProceduralAnimator>();animation.StateSource=null;
            actor.GetComponent<CharacterMotor>().SetCommand(Vector3.zero,Vector3.forward,false,false);
            var weapons=actor.GetComponent<GameWeaponController>();actualShots=0;weapons.ShotFired+=CountShot;
            Vector3 aim=actor.transform.position+new Vector3(0,1.25f,4);animation.SetInput(new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=aim});
            for(int f=0;f<35;f++)yield return null;
            weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(true,false,false,aim);
            for(int f=0;f<35;f++)yield return null;Assert.That(actualShots,Is.GreaterThan(2),"Automatic hold repeats");
            weapons.SetCommand(false,false,false,aim);weapons.RequestEquip(10);for(int f=0;f<35;f++)yield return null;
            int before=actualShots;weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(true,false,false,aim);
            for(int f=0;f<60;f++)yield return null;Assert.That(actualShots,Is.EqualTo(before+1),"Semi-auto hold fires once");
            weapons.SetCommand(false,false,false,aim);yield return null;before=actualShots;
            weapons.SetCommand(true,true,true,aim);for(int f=0;f<30;f++)yield return null;Assert.That(actualShots,Is.EqualTo(before),"Sprint rejects shot");
            weapons.SetCommand(false,false,false,aim);yield return null;
            var targetObject=new GameObject("OccludedTarget",typeof(BoxCollider),typeof(DamageableTarget));targetObject.transform.position=aim;targetObject.GetComponent<BoxCollider>().size=new Vector3(2,2,.2f);
            var target=targetObject.GetComponent<DamageableTarget>();float health=target.Health;
            animation.AutomaticEvaluation=false;
            var wall=new GameObject("NearWall",typeof(BoxCollider));wall.GetComponent<BoxCollider>().size=Vector3.one*.16f;
            wall.transform.position=Vector3.Lerp(weapons.Equipped.AimFrame.position,weapons.Equipped.Muzzle.position,.5f);Physics.SyncTransforms();
            weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(false,false,false,aim);yield return null;
            Assert.That(actualShots,Is.EqualTo(before+1),"Blocked shot still consumes one round");Assert.That(target.Health,Is.EqualTo(health),"Muzzle cannot shoot through near wall");
            for(int f=0;f<20;f++)yield return null;
            weapons.SetCommand(true,true,false,aim);weapons.Tick(.4f);
            Assert.That(weapons.ProcessFire(),Is.True,"A long frame must not erase a fresh semi-auto press");
            weapons.SetCommand(false,false,false,aim);
            weapons.ShotFired-=CountShot;Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SwitchingDuringReloadAndDisablePreserveMechanismState()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var actor=GameObject.Find("Player");actor.GetComponent<WeaponGameInput>().ControlsEnabled=false;
            var animation=actor.GetComponent<ProceduralAnimator>();animation.StateSource=null;
            actor.GetComponent<CharacterMotor>().SetCommand(Vector3.zero,Vector3.forward,false,false);
            var weapons=actor.GetComponent<GameWeaponController>();Vector3 aim=actor.transform.position+new Vector3(0,1.25f,4);
            animation.SetInput(new AnimationInput{Grounded=true,Weapon=1,AimPoint=aim});
            for(int f=0;f<35;f++)yield return null;
            weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(false,false,false,aim);for(int f=0;f<10;f++)yield return null;
            int rounds=weapons.State.Rounds,total=rounds+weapons.State.Reserve;Assert.That(weapons.RequestReload(),Is.True);
            for(int f=0;f<300&&weapons.State.MagazineInstalled;f++)yield return null;
            Assert.That(weapons.State.MagazineInstalled,Is.False);weapons.RequestEquip(2);
            for(int f=0;f<120&&weapons.IsActionBusy;f++)yield return null;
            Assert.That(weapons.IsActionBusy,Is.False,"Reload recovery and both switch phases must finish before switching back");
            Assert.That(weapons.CurrentIndex,Is.EqualTo(2));Assert.That(weapons.StateAt(0).Rounds,Is.EqualTo(rounds));Assert.That(weapons.StateAt(0).MagazineInstalled,Is.False);
            weapons.RequestEquip(0);for(int f=0;f<35;f++)yield return null;
            weapons.enabled=false;Assert.That(weapons.Equipped.gameObject.activeSelf,Is.False);Assert.That(animation.PoseModifier,Is.Null);
            weapons.enabled=true;yield return null;Assert.That(weapons.State.MagazineInstalled,Is.False);Assert.That(animation.PoseModifier,Is.SameAs(weapons));
            Assert.That(weapons.RequestReload(),Is.True);for(int f=0;f<400&&weapons.IsReloading;f++)yield return null;
            Assert.That(weapons.IsReloading,Is.False);Assert.That(weapons.State.MechanismReady,Is.True);Assert.That(weapons.State.Rounds+weapons.State.Reserve,Is.EqualTo(total));
            Assert.That(weapons.Equipped.Magazine.parent,Is.Not.SameAs(weapons.AmmunitionCarry));Assert.That(weapons.Equipped.Magazine.gameObject.activeSelf,Is.True);
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
    }
}
