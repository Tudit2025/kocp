using System;
using System.Collections;
using System.Linq;
using Kocp.PlayerControl;
using Kocp.ProceduralAnimation;
using Kocp.WeaponAssets;
using Kocp.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class Slot23WeaponTests
    {
        static readonly string[] Ids={"glock18","m9a3","sw686","m72","nlaw","chinalake","m32a1","r10","repeater"};
        static WeaponDefinition Definition(string id)=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_"+id+".asset");
        sealed class World:IWeaponShotWorld
        {
            public int Calls;
            public GunplayShot Resolve(WeaponFireContext context){Calls++;return new GunplayShot{Pellets=new[]{new PelletResolution{End=context.Cursor}}};}
        }
        [Test]
        public void AssetPackHasCorrectSlotsBindingsIconsAndIndependentParts()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");catalog.Validate();
            Assert.That(catalog.weapons.Length,Is.EqualTo(21));
            Assert.That(catalog.weapons.Count(d=>d.slot==WeaponSlot.Primary),Is.EqualTo(12));
            Assert.That(catalog.weapons.Count(d=>d.slot==WeaponSlot.Secondary),Is.EqualTo(3));
            Assert.That(catalog.weapons.Count(d=>d.slot==WeaponSlot.Heavy),Is.EqualTo(6));
            Assert.That(catalog.weapons[12].id,Is.EqualTo("glock18"),"Replacement keeps its catalog index");
            Assert.That(catalog.weapons.Any(d=>d.id=="93r"),Is.False);
            Assert.That(Definition("93r"),Is.Null,"Retired definition cannot be re-imported");
            foreach(var id in Ids)
            {
                var d=Definition(id);d.Validate();Assert.That(d.hudIcon,Is.Not.Null,id);Assert.That(d.hudIcon.width,Is.EqualTo(512));Assert.That(d.hudIcon.height,Is.EqualTo(256));
                var b=d.visualPrefab.GetComponent<WeaponAssetBinding>();
                Assert.That(b.movingParts.Length,Is.GreaterThan(0));
                foreach(var p in b.movingParts){Assert.That(p.part,Is.Not.Null);Assert.That(p.handle.IsChildOf(p.part),Is.True,p.role);}
                if(d.slot==WeaponSlot.Secondary)Assert.That(b.StockContact,Is.Null);
                d.shotAudio.Validate();Assert.That(d.shotAudio.shots.Length,Is.GreaterThanOrEqualTo(2));
                foreach(var r in d.visualPrefab.GetComponentsInChildren<MeshRenderer>())Assert.That(AssetDatabase.GetAssetPath(r.sharedMaterial),Does.StartWith("Assets/Art/PixelMaterials/Materials/"));
            }
        }
        [TestCaseSource(nameof(Ids))]
        public void NewReloadsConserveRoundsAndResumeAfterCancellation(string id)
        {
            var d=Definition(id);var state=new WeaponState(d,0,d.capacity*3);var reload=new WeaponReloadSession(state);
            int total=state.Rounds+state.Reserve;Assert.That(reload.Begin(),Is.True);
            reload.Tick(.8f);reload.Cancel(true);
            Assert.That(state.Rounds+state.Reserve,Is.EqualTo(total));Assert.That(reload.Begin(),Is.True,id);
            reload.Tick(30);Assert.That(reload.Active,Is.False);Assert.That(state.Rounds,Is.EqualTo(d.capacity));
            Assert.That(state.Rounds+state.Reserve,Is.EqualTo(total));Assert.That(state.MechanismReady,Is.True,id);
            reload.Tick(30);Assert.That(state.Rounds+state.Reserve,Is.EqualTo(total));
        }
        [Test]
        public void BurstCompletesThreeShotsOnceAndInterruptsForSprint()
        {
            var definition=Object.Instantiate(Definition("glock18"));definition.fireMode=WeaponFireMode.Burst;
            try
            {
            var system=new WeaponSystem(new[]{definition});var world=new World();
            system.SetCommand(true,true,false,Vector3.forward*10);system.Tick(0);
            for(int i=0;i<120;i++){system.ProcessFire(world,Vector3.zero,Vector3.zero);system.Tick(1f/60);}
            Assert.That(world.Calls,Is.EqualTo(3));Assert.That(system.State.Rounds,Is.EqualTo(definition.capacity-3));
            system.SetCommand(false,false,false,Vector3.forward*10);system.Tick(.1f);
            system.SetCommand(true,true,false,Vector3.forward*10);system.Tick(0);system.ProcessFire(world,Vector3.zero,Vector3.zero);
            system.SetCommand(false,false,true,Vector3.forward*10);system.Tick(.2f);
            system.SetCommand(false,false,false,Vector3.forward*10);system.Tick(.5f);system.ProcessFire(world,Vector3.zero,Vector3.zero);
            Assert.That(world.Calls,Is.EqualTo(4),"Sprinting cancels unfinished burst");
            }
            finally{Object.DestroyImmediate(definition);}
        }
        [Test]
        public void GlockAutomaticFireContinuesWhileHeldAndStopsOnReleaseSprintReloadAndEmpty()
        {
            var definition=Definition("glock18");Assert.That(definition.fireMode,Is.EqualTo(WeaponFireMode.Automatic));
            Assert.That(definition.capacity,Is.EqualTo(33));Assert.That(definition.secondsPerShot,Is.EqualTo(.05f));
            var system=new WeaponSystem(new[]{definition});var world=new World();int events=0;system.ShotFired+=_=>events++;
            void Step(int frames){for(int i=0;i<frames;i++){system.Tick(1f/120);system.ProcessFire(world,Vector3.zero,Vector3.zero);}}
            system.SetCommand(true,true,false,Vector3.forward*10);Step(48);
            Assert.That(world.Calls,Is.GreaterThan(3),"Held trigger must continue beyond the retired three-shot burst");
            int fired=world.Calls;system.SetCommand(false,false,false,Vector3.forward*10);Step(60);Assert.That(world.Calls,Is.EqualTo(fired));
            system.SetCommand(true,true,true,Vector3.forward*10);Step(60);Assert.That(world.Calls,Is.EqualTo(fired));
            system.SetCommand(false,false,false,Vector3.forward*10);Step(12);Assert.That(system.RequestReload(),Is.True);
            system.SetCommand(true,true,false,Vector3.forward*10);Step(30);Assert.That(world.Calls,Is.EqualTo(fired));
            system.SetCommand(false,false,false,Vector3.forward*10);Step(600);
            Assert.That(system.State.Rounds,Is.EqualTo(33));
            system.SetCommand(true,true,false,Vector3.forward*10);Step(480);
            Assert.That(system.State.Rounds,Is.Zero);Assert.That(world.Calls,Is.EqualTo(fired+33));
            Step(120);Assert.That(world.Calls,Is.EqualTo(fired+33));Assert.That(events,Is.EqualTo(world.Calls),"One feedback event per accepted shot");
        }
        [Test]
        public void LoadoutSelectionUpdatesOnlyMatchingSlotAndKeepsAmmoState()
        {
            var definitions=AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset").weapons;
            var slots=new WeaponLoadout(definitions,0,"m9a3","chinalake");int primary=slots.IndexAt(0),secondary=slots.IndexAt(1);
            int heavy=Array.FindIndex(definitions,d=>d.id=="r10");slots.Select(heavy);
            Assert.That(slots.IndexAt(0),Is.EqualTo(primary));Assert.That(slots.IndexAt(1),Is.EqualTo(secondary));Assert.That(slots.IndexAt(2),Is.EqualTo(heavy));
            Assert.That(slots.IndexAt(-1),Is.EqualTo(-1));
        }
        [Test]
        public void BackCarryKeepsAllPrimaryAndHeavyWeaponsParallelWithBranchesBehindAcrossPoses()
        {
            var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab"));
            try
            {
                actor.GetComponent<WeaponGameInput>().enabled=false;
                var weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();var animation=weapons.Animation;
                animation.StateSource=null;animation.AutomaticEvaluation=false;
                var carry=actor.GetComponent<WeaponBackCarry>();Assert.That(carry.PrimaryTilt,Is.Zero);Assert.That(carry.HeavyTilt,Is.Zero);
                var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=new Vector3(0,1.4f,15)};
                void Step(){for(int f=0;f<65;f++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}carry.Refresh();}
                for(int i=0;i<weapons.Catalog.weapons.Length;i++)
                {
                    var definition=weapons.Catalog.weapons[i];if(definition.slot==WeaponSlot.Secondary)continue;
                    weapons.RequestEquip(i);Step();weapons.RequestEquipSlot(1);Step();
                    foreach(int pose in new[]{0,1,2})
                    {
                        actor.transform.rotation=Quaternion.Euler(0,pose*67,0);
                        input.Sprint=pose==1?1:0;input.Crouch=pose==2?1:0;input.Aim=pose==1?0:1;
                        input.Velocity=pose==1?actor.transform.forward*4:Vector3.zero;Step();
                        var chest=animation.Rig[BoneId.Chest];var frame=chest.Transform.rotation*Quaternion.Inverse(chest.ModelRotation);
                        int slot=definition.slot==WeaponSlot.Primary?0:2;var visual=carry.VisualAt(slot);Assert.That(visual.activeSelf,Is.True);
                        Assert.That(Vector3.Dot(visual.transform.forward,frame*Vector3.up),Is.GreaterThan(.999f),definition.id+" torso parallel");
                        Assert.That(Vector3.Dot(-visual.transform.up,frame*Vector3.back),Is.GreaterThan(.999f),definition.id+" branches rearward");
                        float nearest=slot==0?carry.PrimaryOffset.z:carry.HeavyOffset.z;
                        foreach(var filter in visual.GetComponentsInChildren<MeshFilter>())
                        {
                            var b=filter.sharedMesh.bounds;
                            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                            {
                                var world=filter.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));
                                float front=(Quaternion.Inverse(frame)*(world-chest.Transform.position)).z;
                                Assert.That(front,Is.LessThanOrEqualTo(nearest+.001f),definition.id+" nearest surface stays behind torso plane");
                            }
                        }
                    }
                }
            }
            finally{Object.DestroyImmediate(actor);}
        }
        [Test]
        public void BallisticLaunchReachesGroundPoint()
        {
            var origin=new Vector3(0,1.5f,0);var target=new Vector3(2,0,22);float time=WeaponBallistics.FlightTime(origin,target,22);
            var velocity=Kocp.Projectiles.ProjectileMotion.BallisticVelocity(origin,target,time,1);
            Assert.That(Vector3.Distance(origin+velocity*time+Physics.gravity*(.5f*time*time),target),Is.LessThan(.001f));
            Assert.That(WeaponBallistics.IsProjectile(Definition("r10").delivery),Is.False);
            Assert.That(WeaponBallistics.IsProjectile(Definition("nlaw").delivery),Is.True);
        }
        [UnityTest]
        public IEnumerator HeavyImpactIsDelayedDeduplicatedAndGuidanceFollowsCursor()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            yield return new EnterPlayMode();
            var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab"));
            var targetObject=new GameObject("Heavy target",typeof(BoxCollider),typeof(DamageableTarget));
            var guidedObject=new GameObject("Guided target",typeof(BoxCollider),typeof(DamageableTarget));
            var world=WeaponProjectileWorld.Ensure();
            try
            {
                var weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();
                actor.GetComponent<WeaponGameInput>().ControlsEnabled=false;
                var target=targetObject.GetComponent<DamageableTarget>();var guided=guidedObject.GetComponent<DamageableTarget>();
                foreach(var t in new[]{target,guided}){t.MaximumHealth=500;t.MaximumArmor=0;t.ResetTarget();foreach(var zone in t.Zones)zone.LocalCenter=Vector3.zero;}
                CollectionAssert.Contains(DamageableTarget.Active,target);
                targetObject.transform.position=new Vector3(0,1,10);guidedObject.transform.position=new Vector3(8,1,10);
                targetObject.AddComponent<SphereCollider>().radius=.45f;Physics.SyncTransforms();
                Vector3 origin=new Vector3(0,1.5f,0);float before=target.Health;
                world.Launch(weapons,new WeaponFireContext(Definition("m72"),origin,origin,target.transform.position,0,1,42));
                Assert.That(target.Health,Is.EqualTo(before));Assert.That(world.ActiveCount,Is.EqualTo(1));
                for(int i=0;i<60;i++)world.Tick(.02f);
                Assert.That(target.Health,Is.LessThan(before));Assert.That(target.HitCount,Is.EqualTo(1),"Multiple colliders share one hit");
                Assert.That(world.ActiveCount,Is.Zero);
                weapons.Runtime.SetAimPoint(guided.transform.position);
                world.Launch(weapons,new WeaponFireContext(Definition("nlaw"),origin,origin,target.transform.position,0,1,43));
                for(int i=0;i<60;i++)world.Tick(.02f);
                Assert.That(guided.HitCount,Is.EqualTo(1));Assert.That(target.HitCount,Is.EqualTo(1),"Guidance follows the new cursor point");
            }
            finally{Object.DestroyImmediate(actor);Object.DestroyImmediate(targetObject);Object.DestroyImmediate(guidedObject);Object.DestroyImmediate(world.gameObject);if(WeaponParticleWorld.Current)Object.DestroyImmediate(WeaponParticleWorld.Current.gameObject);}
            yield return new ExitPlayMode();
        }
        [UnityTearDown]public IEnumerator ExitPlay(){if(Application.isPlaying)yield return new ExitPlayMode();}
        [Test]
        public void AllNewWeaponsReachBothHandsAndBackCarryFollowsChest()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");var actor=Object.Instantiate(prefab);
            try
            {
                actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var controls=actor.GetComponent<WeaponGameInput>();controls.enabled=false;
                var weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();var animation=weapons.Animation;animation.StateSource=null;animation.AutomaticEvaluation=false;
                var carry=actor.GetComponent<WeaponBackCarry>();Assert.That(carry,Is.Not.Null);
                var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=new Vector3(0,1.4f,15)};
                var metrics=animation.Rig.CreateMetrics();var primary=WeaponHandRoles.PrimaryFor(metrics)==HandSide.Left?BoneId.LeftHand:BoneId.RightHand;var support=primary==BoneId.LeftHand?BoneId.RightHand:BoneId.LeftHand;
                foreach(var id in Ids)
                {
                    int index=Array.FindIndex(weapons.Catalog.weapons,d=>d.id==id);weapons.RequestEquip(index);
                    for(int f=0;f<50;f++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}carry.Refresh();
                    Assert.That(Vector3.Distance(animation.Rig[primary].Transform.position,weapons.Equipped.PrimaryGrip.position),Is.LessThan(.04f),id+" primary");
                    Assert.That(Vector3.Distance(animation.Rig[support].Transform.position,weapons.Equipped.SupportGrip.position),Is.LessThan(.04f),id+" support");
                    Assert.That(carry.VisualAt(0).activeSelf,Is.True);Assert.That(carry.VisualAt(2).activeSelf,Is.EqualTo(weapons.State.Definition.slot!=WeaponSlot.Heavy));
                    foreach(int slot in new[]{0,2})foreach(var col in carry.VisualAt(slot).GetComponentsInChildren<Collider>(true))Assert.That(col.enabled,Is.False);
                }
                weapons.RequestEquipSlot(1);for(int f=0;f<35;f++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}carry.Refresh();
                var first=carry.VisualAt(0);var chest=animation.Rig[BoneId.Chest].Transform;Vector3 before=chest.InverseTransformPoint(first.transform.position);
                chest.rotation=Quaternion.Euler(14,43,9)*chest.rotation;carry.Refresh();
                Assert.That(Vector3.Distance(before,chest.InverseTransformPoint(first.transform.position)),Is.LessThan(.001f));
                weapons.enabled=false;carry.Refresh();Assert.That(first.activeSelf,Is.False);Assert.That(carry.VisualAt(2).activeSelf,Is.False);
            }
            finally{Object.DestroyImmediate(actor);}
        }
    }
}
