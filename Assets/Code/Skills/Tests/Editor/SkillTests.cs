using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.Health;
using Kocp.PlayerControl;
using Kocp.Skills.Characters;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.Skills.Tests
{
    public sealed class SkillTests
    {
        [Test] public void FailedOrThrowingDeploymentDoesNotSpendOrActivate()
        {
            var s=new SkillSession();s.Prepare();
            Assert.False(s.Activate(20,()=>false));Assert.AreEqual(100,s.Battery);
            Assert.Throws<InvalidOperationException>(()=>s.Activate(20,()=>throw new InvalidOperationException()));
            Assert.AreEqual(100,s.Battery);Assert.AreEqual(SkillPhase.Prepared,s.Phase);
        }
        [Test] public void RecallRefundsRemainingDurabilityExactlyOnce()
        {
            var s=new SkillSession();s.Prepare();Assert.True(s.Activate(40,()=>true));Assert.True(s.Effect(12,()=>true));
            Assert.AreEqual(30,s.Recall(.75f));Assert.AreEqual(78,s.Battery);Assert.AreEqual(0,s.Recall(1));
            Assert.False(s.Prepare());s.Advance(2);Assert.True(s.Prepare());
        }
        [Test] public void EmptyBatteryCannotExecuteAndNestedCommandsCannotDoubleSpend()
        {
            var s=new SkillSession(20);s.Prepare();
            Assert.True(s.Activate(20,()=>{Assert.False(s.Activate(20,()=>true));return true;}));
            bool fired=false;Assert.False(s.Effect(1,()=>{fired=true;return true;}));Assert.False(fired);
            Assert.AreEqual(SkillPhase.Active,s.Phase);
        }
        [Test] public void HammerHasNoDepositAndCancelledPreparationIsFree()
        {
            var s=new SkillSession();s.Prepare();s.Cancel();Assert.AreEqual(100,s.Battery);
            s.Prepare();Assert.True(s.UseOnce(12,()=>true));Assert.AreEqual(88,s.Battery);Assert.AreEqual(0,s.Deposit);
            Assert.AreEqual(0,s.Recall(1));Assert.False(s.UseOnce(12,()=>true));
        }
        [Test] public void MultipleInputOwnersCannotClearEachOthersBlock()
        {
            var go=new GameObject();try{var p=go.AddComponent<WeaponGameInput>();var a=new object();var b=new object();
            p.SetActionBlock(a,true);p.SetActionBlock(a,true);p.SetActionBlock(b,true);p.SetActionBlock(a,false);
            Assert.True(p.ExternalActionActive);p.SetActionBlock(b,false);Assert.False(p.ExternalActionActive);}
            finally{Object.DestroyImmediate(go);}
        }
        readonly List<GameObject> objects=new List<GameObject>();
        [SetUp] public void Setup()=>EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        static void Lifecycle(DamageableTarget target,string method)
        {typeof(DamageableTarget).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(target,null);}
        [TearDown] public void Cleanup(){foreach(var o in objects)if(o){var target=o.GetComponent<DamageableTarget>();if(target)Lifecycle(target,"OnDisable");Object.DestroyImmediate(o);}objects.Clear();}
        DamageableTarget Target(Vector3 position,int team)
        {
            var go=new GameObject("Test target");objects.Add(go);go.transform.position=position;go.AddComponent<CombatAffiliation>().Team=team;
            var t=go.AddComponent<DamageableTarget>();t.HealthConfiguration=new HealthSettings{MaximumHealth=100,RegenerationPerSecond=0,CombatRestorationPerSecond=0};t.ResetTarget();
            // EditMode does not run ordinary MonoBehaviour lifecycle callbacks.
            Lifecycle(t,"OnEnable");return t;
        }
        SkillActor Actor(string id)
        {
            var t=Target(Vector3.zero,0);var a=t.gameObject.AddComponent<SkillActor>();a.Owner=t;
            var d=AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/Game/Skills/Definitions/SD_"+id+".asset");Assert.NotNull(d);d.Validate();a.Definitions=new[]{d};a.Initialize();return a;
        }
        [TestCase("shield")][TestCase("station")][TestCase("turret")][TestCase("drone")][TestCase("hive")]
        public void DevicesDeployRecallAndDeathClearsTheirInstance(string id)
        {
            var a=Actor(id);if(id=="station"){a.Owner.ApplyDamage(30);a.SetAim(Vector3.zero);}
            Assert.True(a.Prepare());Assert.True(a.Use(false));Assert.NotNull(a.Device);Assert.AreEqual(SkillPhase.Active,a.Session.Phase);
            a.DeviceHealth.ApplyHit(HitZone.UpperChest,a.Definition.Durability*.25f,5);
            float battery=a.Session.Battery;a.Recall();Assert.AreEqual(battery+a.Definition.Deposit*.75f,a.Session.Battery,.001f);Assert.IsNull(a.Device);
            a.Advance(2);Assert.True(a.Prepare());Assert.True(a.Use(false));a.Owner.ApplyHit(HitZone.UpperChest,1000,5);
            Assert.IsNull(a.Device);Assert.AreEqual(SkillPhase.Cooling,a.Session.Phase);
        }
        [Test] public void InvalidPlacementKeepsPreparationAndBattery()
        {var a=Actor("turret");a.SetAim(new Vector3(100,0,0));a.Prepare();Assert.False(a.Use(true));Assert.AreEqual(100,a.Session.Battery);Assert.AreEqual(SkillPhase.Prepared,a.Session.Phase);}
        [Test] public void TurretHonorsWallsAndTeamThenSpendsOnlyForARealShot()
        {
            var a=Actor("turret");var enemy=Target(new Vector3(0,0,6),1);var ally=Target(new Vector3(0,0,3),0);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);objects.Add(wall);wall.transform.position=new Vector3(0,1,4);wall.transform.localScale=new Vector3(4,4,.3f);
            Physics.SyncTransforms();a.Prepare();a.Use(false);float battery=a.Session.Battery;a.Advance(1);
            Assert.AreEqual(100,enemy.Health);Assert.AreEqual(battery,a.Session.Battery);
            Object.DestroyImmediate(wall);Physics.SyncTransforms();Assert.Contains(enemy,(System.Collections.ICollection)DamageableTarget.Active);a.Advance(1);
            Assert.Less(enemy.Health,100);Assert.AreEqual(100,ally.Health);Assert.AreEqual(battery-a.Definition.Cost,a.Session.Battery);
        }
        [Test] public void HandServiceCanHealAgainAfterItsInterval()
        {var a=Actor("station");a.Owner.ApplyDamage(65);a.SetAim(Vector3.zero);a.Prepare();Assert.True(a.Use(false));Assert.AreEqual(55,a.Owner.Health);a.Advance(1.1f);Assert.True(a.Use(false));Assert.AreEqual(75,a.Owner.Health);}
        [TestCase("shield")][TestCase("station")][TestCase("turret")][TestCase("drone")][TestCase("hive")]
        public void GroundOrStationDeploymentRequiresClearGround(string id)
        {
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);objects.Add(floor);floor.transform.position=new Vector3(0,-.5f,0);floor.transform.localScale=new Vector3(30,1,30);
            var a=Actor(id);a.SetAim(new Vector3(0,0,4));Physics.SyncTransforms();Assert.True(a.Prepare());Assert.True(a.Use(true),a.Notice);
            Assert.NotNull(a.Device);a.Recall();Assert.AreEqual(100,a.Session.Battery,.001f);
        }
    }
}
