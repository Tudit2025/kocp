using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kocp.Combat;
using Kocp.Health;
using Kocp.Projectiles.Combat;
using Kocp.Spatial;
using Kocp.Vision;
using Kocp.Throwables;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Tests
{
    public sealed class ProjectileDesignTests
    {
        readonly List<Object> created = new List<Object>();
        [SetUp] public void Setup() { if(!Application.isPlaying)EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); }
        [TearDown] public void Cleanup()
        {
            foreach(var p in ProjectileInstance.Active.ToArray())p.Cancel();
            if(ProjectileSimulation.Current)Object.DestroyImmediate(ProjectileSimulation.Current.gameObject);
            if(ProjectileEffectWorld.Current)Object.DestroyImmediate(ProjectileEffectWorld.Current.gameObject);
            if(ProjectileVisualWorld.Current)Object.DestroyImmediate(ProjectileVisualWorld.Current.gameObject);
            for(int i=created.Count-1;i>=0;i--)if(created[i])Object.DestroyImmediate(created[i]);created.Clear();
        }
        [UnityTearDown] public IEnumerator LeavePlay(){if(Application.isPlaying)yield return new ExitPlayMode();}
        GameObject Actor(string name,Vector3 position,int team)
        {var go=new GameObject(name);created.Add(go);go.transform.position=position;go.AddComponent<CombatAffiliation>().Team=team;return go;}
        DamageableTarget Character(string name,Vector3 position,int team)
        {
            var go=Actor(name,position,team);go.AddComponent<BoxCollider>();var target=go.AddComponent<DamageableTarget>();
            target.MaximumArmor=0;target.MaximumHealth=500;target.HealthConfiguration.RegenerationPerSecond=0;
            foreach(var zone in target.Zones)zone.LocalCenter=Vector3.zero;target.ResetTarget();return target;
        }
        ProjectileInstance Spawn(string id,Transform owner,Vector3 position,ProjectileLaunchSettings? settings=null)
        {var recipe=ProjectileCatalog.Load().Find(id);return new ProjectileInstance(recipe.Profile,settings??recipe.Launch,owner,position,Vector3.forward*10);}
        [Test] public void RuntimeAssembliesHaveIndependentPresentationAndCombatAdapters()
        {
            var refs=typeof(ProjectileInstance).Assembly.GetReferencedAssemblies().Select(a=>a.Name).ToArray();
            Assert.That(refs.Where(n=>n.StartsWith("Kocp.")),Is.EquivalentTo(new[]{"Kocp.Spatial"}));
            Assert.That(typeof(ProjectileVisualWorld).Assembly,Is.Not.EqualTo(typeof(ProjectileInstance).Assembly));
            Assert.That(typeof(ProjectileProfile).GetField("Trigger"),Is.Null);
            Assert.That(typeof(ThrowableProjectile).Assembly.GetReferencedAssemblies().Any(a=>a.Name=="Kocp.Projectiles.Presentation"),Is.False);
        }
        [Test] public void SameProfileHasIndependentInstanceTriggersAndPayloadSnapshots()
        {
            var profile=Object.Instantiate(ProjectileCatalog.Load().Find("grenade_he").Profile);created.Add(profile);
            profile.Payload=Object.Instantiate(profile.Payload);created.Add(profile.Payload);
            var timed=new ProjectileInstance(profile,ProjectileLaunchSettings.Timed(1),null,Vector3.zero,Vector3.zero);
            var contact=new ProjectileInstance(profile,ProjectileLaunchSettings.Contact(),null,Vector3.zero,Vector3.zero);
            float damage=timed.Payload.Damage;profile.Payload.Damage=999;
            Assert.That(timed.Payload.Damage,Is.EqualTo(damage));Assert.That(timed.Contact(),Is.False);Assert.That(contact.Contact(),Is.True);
            Assert.That(timed.IsActive,Is.True);Assert.That(timed.Advance(1),Is.EqualTo(ProjectileResolution.Detonate));
            Assert.That(contact.Detonate(),Is.False);Assert.That(ProjectileInstance.Active,Is.Empty);
        }
        [Test] public void CompleteDesignRosterHasDistinctIconsBodiesAndCorrectBounceDefaults()
        {
            var catalog=ProjectileCatalog.Load();Assert.That(catalog.Entries.Length,Is.EqualTo(27));
            Assert.That(catalog.Entries.Count(e=>e.Profile.Family==ProjectileFamily.HandGrenade),Is.EqualTo(8));
            Assert.That(catalog.Entries.Count(e=>e.Profile.Family==ProjectileFamily.Rocket),Is.EqualTo(4));
            Assert.That(catalog.Entries.Count(e=>e.Profile.Family==ProjectileFamily.LauncherRound),Is.EqualTo(5));
            Assert.That(catalog.Entries.Count(e=>e.Profile.Family==ProjectileFamily.Bolt),Is.EqualTo(5));
            foreach(var entry in catalog.Entries){entry.Profile.Validate();entry.Launch.Validate();Assert.That(entry.Profile.HudIcon,Is.Not.Null);Assert.That(entry.Profile.BodyPrefab,Is.Not.Null);}
            var hands=catalog.Entries.Where(e=>e.Profile.Family==ProjectileFamily.HandGrenade).ToArray();
            Assert.That(hands.Select(e=>e.Profile.BodyPrefab).Distinct().Count(),Is.EqualTo(8));
            Assert.That(hands.Select(e=>e.Profile.HudIcon).Distinct().Count(),Is.EqualTo(8));
            foreach(var entry in hands)
            {
                Assert.That(entry.Launch.Trigger,Is.EqualTo(ProjectileTrigger.Timer));
                bool bounces=new[]{"grenade_he","grenade_frag","grenade_concussion","grenade_smoke"}.Contains(entry.Id);
                Assert.That(entry.Profile.Bounce>0,Is.EqualTo(bounces),entry.Id);
                var prefab=Resources.Load<ThrowableProjectile>("Projectiles/Throwables/"+entry.Id);
                Assert.That(prefab,Is.Not.Null);Assert.That(prefab.GetComponent<RadialDamageEffect>(),Is.Null,"Shared payload must not double damage");
            }
        }
        [Test] public void WarningRegistrySurvivesMissingPresentationAndContactSafetyExpiry()
        {
            var p=Spawn("grenade_emp",null,Vector3.up,ProjectileLaunchSettings.Contact(.2f));
            Assert.That(ProjectileVisualWorld.Current,Is.Null);Assert.That(ProjectileInstance.Active.Contains(p),Is.True);
            Assert.That(p.Advance(.2f),Is.EqualTo(ProjectileResolution.Expire));Assert.That(ProjectileInstance.Active,Is.Empty);
        }
        [UnityTest] public IEnumerator ClusterHasThreePhysicalStagesAndFragmentsDoNotBounce()
        {yield return new EnterPlayMode();CheckCluster();yield return new ExitPlayMode();}
        void CheckCluster()
        {
            ProjectileEffectWorld.Ensure();var owner=Actor("Owner",Vector3.left*20,0);
            var parent=Spawn("rocket_cluster",owner.transform,Vector3.up*3);parent.Detonate();
            var children=ProjectileInstance.Active.ToArray();Assert.That(children.Length,Is.EqualTo(6));
            Assert.That(children.All(p=>p.Profile.Family==ProjectileFamily.Submunition&&p.Trigger==ProjectileTrigger.Timer),Is.True);
            Assert.That(children.Select(p=>p.Velocity).Distinct().Count(),Is.EqualTo(6));
            foreach(var child in children)child.Detonate();
            Assert.That(ProjectileInstance.Active.Count,Is.EqualTo(72));
            Assert.That(ProjectileInstance.Active.All(p=>p.Profile.Family==ProjectileFamily.Fragment&&p.Trigger==ProjectileTrigger.Contact),Is.True);
            ProjectileSimulation.Ensure().Tick(1);Assert.That(ProjectileInstance.Active,Is.Empty);
        }
        [UnityTest] public IEnumerator EmpDamagesOnlyDevicesAndHealingOnlyFriendlyCharacters()
        {yield return new EnterPlayMode();CheckEmpAndHeal();yield return new ExitPlayMode();}
        void CheckEmpAndHeal()
        {
            ProjectileEffectWorld.Ensure();var owner=Actor("Owner",Vector3.left*20,0);
            var enemy=Character("Enemy",new Vector3(1,1,0),1);var ally=Character("Ally",new Vector3(-1,1,0),0);
            var device=Actor("Device",new Vector3(0,1,1),1).AddComponent<ProjectileDeviceTarget>();
            Physics.SyncTransforms();Spawn("grenade_emp",owner.transform,Vector3.up).Detonate();
            Assert.That(enemy.Health,Is.EqualTo(500));Assert.That(enemy.Vitals.Statuses.Concussion,Is.Zero);
            Assert.That(device.Emp,Is.GreaterThan(0));device.Tick(1);Assert.That(device.Durability,Is.LessThan(250));Assert.That(device.enabled,Is.True);
            ally.ApplyDamage(100);enemy.ApplyDamage(100);Spawn("round_healing",owner.transform,Vector3.up).Detonate();
            Assert.That(ally.Health,Is.EqualTo(440));Assert.That(enemy.Health,Is.EqualTo(400));
        }
        [UnityTest] public IEnumerator SmokeBlocksOpticalQueriesButNotProjectileCollisionsAndExpires()
        {yield return new EnterPlayMode();CheckSmoke();yield return new ExitPlayMode();}
        void CheckSmoke()
        {
            var world=ProjectileEffectWorld.Ensure();var owner=Actor("Owner",new Vector3(-10,1,0),0);
            Spawn("grenade_smoke",owner.transform,Vector3.zero).Detonate();
            var query=new PhysicsVisionQuery{IgnoreRoot=owner.transform};
            Assert.That(query.Clear(new Vector3(-8,1,0),new Vector3(8,1,0)),Is.False);
            Assert.That(new Kocp.Spatial.SphereCollisionQuery().Sweep(owner.transform,new Vector3(-8,1,0),new Vector3(8,1,0),.1f,~0,out _),Is.False);
            Assert.That(ProjectileArea.Active.Count,Is.EqualTo(1));world.Tick(8.1f);
            Assert.That(query.Clear(new Vector3(-8,1,0),new Vector3(8,1,0)),Is.True);Assert.That(ProjectileArea.Active,Is.Empty);
        }
        [UnityTest] public IEnumerator ConcussionPoisonBurningPulseAndDartApplyDesignedStatuses()
        {yield return new EnterPlayMode();CheckStatuses();yield return new ExitPlayMode();}
        void CheckStatuses()
        {
            ProjectileEffectWorld.Ensure();var owner=Actor("Owner",Vector3.left*20,0);var enemy=Character("Enemy",new Vector3(0,1,2),1);
            Physics.SyncTransforms();
            Spawn("grenade_concussion",owner.transform,Vector3.up).Detonate();Assert.That(enemy.MovementMultiplier,Is.LessThan(1));
            Spawn("grenade_gas",owner.transform,Vector3.up).Detonate();Assert.That(enemy.Vitals.Statuses.Poison,Is.GreaterThan(0));
            Spawn("grenade_incendiary",owner.transform,Vector3.up).Detonate();Assert.That(enemy.Vitals.Statuses.Burning,Is.GreaterThan(0));
            Spawn("grenade_pulse",owner.transform,Vector3.up).Detonate();Assert.That(enemy.EffectiveHitMultiplier,Is.GreaterThan(1));
            var dart=ProjectileCatalog.Load().Find("skill_trapdart");ProjectileSimulation.Ensure().Launch(dart.Profile,dart.Launch,owner.transform,Vector3.up,Vector3.forward*80,enemy.transform.position);
            ProjectileSimulation.Ensure().Tick(.1f);Assert.That(enemy.Vitals.Statuses.Bleeding,Is.GreaterThan(0));
        }
        [UnityTest] public IEnumerator SolidCoverBlocksStatusAreaAndHealing()
        {yield return new EnterPlayMode();CheckCover();yield return new ExitPlayMode();}
        void CheckCover()
        {
            ProjectileEffectWorld.Ensure();var owner=Actor("Owner",Vector3.left*20,0);var enemy=Character("Enemy",new Vector3(0,1,3),1);
            var wall=Actor("Wall",new Vector3(0,1,1.5f),-1);wall.AddComponent<BoxCollider>().size=new Vector3(4,3,.1f);Physics.SyncTransforms();
            Spawn("grenade_concussion",owner.transform,Vector3.up).Detonate();Spawn("grenade_pulse",owner.transform,Vector3.up).Detonate();
            Assert.That(enemy.Vitals.Statuses.Concussion,Is.Zero);Assert.That(enemy.Vitals.Statuses.Revealed,Is.Zero);
            enemy.GetComponent<CombatAffiliation>().Team=0;enemy.ApplyDamage(100);Spawn("round_healing",owner.transform,Vector3.up).Detonate();Assert.That(enemy.Health,Is.EqualTo(400));
        }
        [UnityTest] public IEnumerator SceneChangesRebindPresentationAndEffects()
        {
            yield return new EnterPlayMode();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("CharacterDemo");
            Assert.That(ProjectileEffectWorld.Current,Is.Not.Null);Assert.That(ProjectileVisualWorld.Current,Is.Not.Null);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("WorldMapDemo");
            Assert.That(ProjectileEffectWorld.Current,Is.Not.Null);Assert.That(ProjectileVisualWorld.Current,Is.Not.Null);
            yield return new ExitPlayMode();
        }
    }
}
