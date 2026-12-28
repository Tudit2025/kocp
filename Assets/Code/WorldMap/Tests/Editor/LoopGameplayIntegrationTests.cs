using System.Collections;
using System.Linq;
using Kocp.AI;
using Kocp.AI.Characters;
using Kocp.AI.ParkDemo;
using Kocp.Combat;
using Kocp.Consumables.Characters;
using Kocp.SceneReview;
using Kocp.Skills.Characters;
using Kocp.Skills.Samples;
using Kocp.Throwables;
using Kocp.WeaponGameplay;
using Kocp.WorldMap.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.WorldMap.Tests
{
    public sealed class LoopGameplayIntegrationTests
    {
        [UnityTest]
        public IEnumerator ProductionModulesShareTheNewMapAcrossItsSeam()
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            yield return new EnterPlayMode();
            yield return VerifyPlay();
            yield return new ExitPlayMode();
        }
        static IEnumerator VerifyPlay()
        {
            Time.captureDeltaTime=1f/60; yield return null; yield return null;
            var review=Object.FindFirstObjectByType<ParkVisualReview>();
            var encounter=Object.FindFirstObjectByType<ParkAiEncounter>();
            var setup=Object.FindFirstObjectByType<MapScene>(); var world=setup.World;
            var player=review.Player; player.ControlsEnabled=false;
            player.GetComponent<Kocp.Consumables.Samples.ConsumablePlayerInput>().enabled=false;
            var skills=player.GetComponent<SkillActor>(); player.GetComponent<SkillPlayerInput>().enabled=false;
            foreach(var brain in encounter.Guards) { brain.enabled=false; brain.GetComponent<CharacterAiAdapter>().Motor.Stop(); }
            var guard=encounter.Guards[0]; var adapter=guard.GetComponent<CharacterAiAdapter>();
            var target=adapter.Weapons.Combatant; var pe=player.GetComponent<MapEntity>(); var ge=guard.GetComponent<MapEntity>();
            pe.Translate(new Vector3(799,.1f,400)-player.transform.position);
            ge.Translate(new Vector3(2,.1f,400)-guard.transform.position);
            guard.transform.rotation=Quaternion.LookRotation(Vector3.left);
            player.transform.rotation=Quaternion.LookRotation(Vector3.right);
            setup.Replicas.Refresh(); Physics.SyncTransforms(); yield return null;
            var footsteps=Object.FindObjectsByType<Kocp.Audio.Footsteps.PhysicsFootstepSurfaceResolver>(FindObjectsSortMode.None)
                .First(r=>r.IgnoreRoot==player.transform);
            Assert.That(footsteps.TryResolve(new Vector3(800.5f,.1f,400),out var surface),Is.True);
            Assert.That(surface,Is.EqualTo(Kocp.Audio.Footsteps.FootstepSurfaceKind.Grass));
            var sight=guard.GetComponent<AiPerception>(); sight.Bind(adapter);
            Assert.That(sight.CanSee(player.GetComponent<CharacterAiAdapter>(),out var visible),Is.True);
            Assert.That(visible.x,Is.LessThan(0));
            var shotWorld=new PhysicsWeaponShotWorld{ShooterRoot=player.transform,Targets=new[]{target}};
            GunplayShot Fire()
            {
                var muzzle=player.transform.position+Vector3.up*1.4f;
                return shotWorld.Resolve(new WeaponFireContext(player.Weapons.State.Definition,muzzle,muzzle,
                    world.Nearest(muzzle,target.ZoneCenter(0)),0,1,17,spreadRandom:()=>0));
            }
            Assert.That(Fire().Hits,Is.GreaterThan(0));
            var wall=new GameObject("Seam occlusion check"); wall.transform.position=new Vector3(.5f,1.5f,400);
            wall.AddComponent<BoxCollider>().size=new Vector3(.3f,4,3); var wallEntity=wall.AddComponent<MapEntity>(); wallEntity.Bind(world);
            Physics.SyncTransforms(); Assert.That(Fire().Hits,Is.Zero);
            Object.Destroy(wall); yield return null; Physics.SyncTransforms();
            // Each existing skill uses the same owner, health and map; no training supply/input.
            for(int i=0;i<6;i++)
            {
                skills.Recall(); skills.Advance(3); skills.Session.Supply(100); target.ResetTarget();
                Assert.That(skills.Select(i),Is.True); skills.SetAim(target.transform.position);
                if(i==2) { player.Weapons.Combatant.ApplyHit(HitZone.UpperChest,30,5); skills.SetAim(player.transform.position); }
                Assert.That(skills.Prepare(),Is.True);
                if(i==1) { ge.Translate(new Vector3(1,.1f,400)-guard.transform.position); skills.SetAim(target.transform.position); }
                float health=player.Weapons.Combatant.Health;
                Assert.That(skills.Use(false),Is.True,skills.Notice);
                if(i==1) Assert.That(target.HitCount,Is.GreaterThan(0),"Hammer must strike through the seam.");
                else
                {
                    Assert.That(skills.Device.GetComponent<MapEntity>().World,Is.SameAs(world));
                    if(i==2) Assert.That(player.Weapons.Combatant.Health,Is.GreaterThan(health));
                    if(i>=3)
                    {
                        if(i==3)
                        {
                            var other=new GameObject("Isolated test world").AddComponent<MapWorld>();
                            other.UseSceneBounds=true; other.SceneSize=new Vector2(800,800); other.Build();
                            ge.Bind(other); skills.Advance(1); Assert.That(target.HitCount,Is.Zero,"Skills must not target another world.");
                            ge.Bind(world); Object.Destroy(other.gameObject);
                        }
                        skills.Advance(1); Assert.That(target.HitCount,Is.GreaterThan(0),"Skill "+i+" must find the nearest enemy image.");
                    }
                    if(i==0)
                    {
                        skills.DeviceHealth.ApplyHit(HitZone.UpperChest,25,5);
                        Assert.That(skills.RemainingFraction,Is.LessThan(1));
                        int hits=skills.DeviceHealth.HitCount;
                        var blast=new GameObject("Cross-seam device blast").AddComponent<RadialDamageEffect>();
                        blast.Radius=3; blast.MaximumDamage=10; blast.RequireLineOfSight=false;
                        blast.gameObject.AddComponent<MapEntity>().Bind(world); Physics.SyncTransforms();
                        blast.Execute(new ThrowableDetonation(player.gameObject,new Vector3(0,1,400)));
                        Assert.That(skills.DeviceHealth.HitCount,Is.EqualTo(hits+1),"A device has one durability authority for blast damage too.");
                        Object.Destroy(blast.gameObject);
                    }
                }
                skills.Recall(); Assert.That(skills.Device,Is.Null);
            }
            skills.Advance(3); skills.Select(0); skills.SetAim(new Vector3(.3f,0,405));
            Assert.That(skills.Prepare(),Is.True);
            bool placed=skills.Use(true);
            if(!placed)
            {
                skills.Placement(out var point);
                var origin=world.Nearest(player.transform.position,skills.AimPoint);
                var hits=world.RaycastAll(origin+Vector3.up*.4f,Vector3.down,1.2f,~0,QueryTriggerInteraction.Ignore)
                    .Select(h=>$"{h.collider.name}: {h.point}, normal={h.normal}");
                Assert.Fail(skills.Notice+" ground="+point+" rays="+string.Join("; ",hits));
            }
            Assert.That(skills.Device.transform.position.x,Is.InRange(0,5)); skills.Recall();
            var consumables=player.GetComponent<ConsumableController>();
            consumables.SetAimPoint(new Vector3(2,0,400));
            Assert.That(consumables.AimPoint.x,Is.GreaterThan(800),"Throw aim must use the nearby image.");
            pe.Translate(Vector3.right*2); pe.WrapNow();
            var velocity=consumables.SolveVelocity(player.transform.position+Vector3.up,Vector3.right,Vector3.zero);
            Assert.That(velocity.x,Is.GreaterThan(0),"Crossing during preparation must preserve the aimed destination.");
            pe.Translate(new Vector3(799.8f,.1f,400)-player.transform.position);
            var medical=consumables.Catalog.Find("first_aid");
            player.Weapons.Combatant.ApplyHit(HitZone.UpperChest,30,5);
            float injured=player.Weapons.Combatant.Health;
            Assert.That(consumables.Inventory.Add(medical,1),Is.EqualTo(1));
            Assert.That(consumables.Prepare(medical)&&consumables.Confirm(),Is.True);
            int medicalWraps=pe.WrapCount; player.Motor.SetCommand(Vector3.right,Vector3.right,false,false);
            for(int f=0;f<240&&consumables.Busy;f++) yield return null;
            player.Motor.Stop();
            Assert.That(pe.WrapCount,Is.GreaterThan(medicalWraps),"The real character must cross while using first aid.");
            Assert.That(consumables.Inventory.Count(medical),Is.Zero);
            Assert.That(player.Weapons.Combatant.Health,Is.GreaterThan(injured));
            pe.Translate(new Vector3(799,.1f,400)-player.transform.position);
            var item=consumables.Catalog.Items.First(v=>v.IsThrowable);
            var pickup=ConsumablePickup.Create(item,1,new Vector3(.5f,.15f,400),player.transform);
            int count=consumables.Inventory.Count(item);
            Assert.That(pickup.TryTake(consumables),Is.EqualTo(1));
            Assert.That(consumables.Inventory.Count(item),Is.EqualTo(count+1));
            var spawner=consumables.Spawner; spawner.Prefab=item.ThrowablePrefab;
            ThrowableProjectile projectile=null; spawner.Spawned+=p=>projectile=p;
            Assert.That(spawner.TrySpawn(new ThrowLaunch(player.gameObject,new Vector3(800.1f,2,400),new Vector3(8,2,0))),Is.True);
            Assert.That(projectile.GetComponent<MapEntity>().World,Is.SameAs(world));
            Assert.That(projectile.transform.position.x,Is.LessThan(1));
            Assert.That(projectile.GetComponent<Rigidbody>().linearVelocity.x,Is.EqualTo(8).Within(.01f));
            float fuse=projectile.RemainingFuse; projectile.Tick(.1f);
            Assert.That(projectile.RemainingFuse,Is.LessThan(fuse)); projectile.Detonate();
            yield return null;
            // Real AI steering crosses the seam while keeping its native NavMeshAgent attached.
            target.ResetTarget(); ge.Translate(new Vector3(799,.1f,400)-guard.transform.position);
            pe.Translate(new Vector3(20,.1f,400)-player.transform.position);
            setup.Replicas.Refresh(); Physics.SyncTransforms(); adapter.TakeControl();
            var navigation=guard.GetComponent<AiNavigation>(); navigation.Bind(adapter);
            navigation.Agent.enabled=true; navigation.Relocate(Vector3.zero);
            yield return null;
            var route=new UnityEngine.AI.NavMeshPath();
            Assert.That(navigation.Agent.CalculatePath(new Vector3(803,.1f,400),route),Is.True);
            Assert.That(route.status,Is.EqualTo(UnityEngine.AI.NavMeshPathStatus.PathComplete),"The actual encounter row must have a continuous seam route.");
            Assert.That(navigation.MoveTo(new Vector3(3,.1f,400),Time.time),Is.True);
            int before=ge.WrapCount;
            yield return null;
            for(int f=0;f<300&&navigation.Status!=AiNavigationStatus.Arrived;f++)
            {
                adapter.Command(navigation.Steering(Time.time,false,false),Vector3.right,false,false,guard.transform.position+Vector3.right*5,false,false);
                yield return null;
            }
            Assert.That(ge.WrapCount,Is.GreaterThan(before),$"AI position={guard.transform.position}, status={navigation.Status}, velocity={adapter.Velocity}, alive={adapter.Alive}, path={navigation.Agent.pathStatus}, next={navigation.Agent.nextPosition}, desired={navigation.Agent.desiredVelocity}");
            Assert.That(navigation.Agent.isOnNavMesh,Is.True);
            Assert.That(navigation.Status,Is.EqualTo(AiNavigationStatus.Arrived));
            target.ApplyHit(HitZone.UpperChest,10000,5,Vector3.right);
            Assert.That(ge.WrapAnchor,Is.Not.Null);
            encounter.ResetEncounter(); yield return null;
            Assert.That(target.Alive,Is.True); Assert.That(player.Weapons.Combatant.Alive,Is.True);
            Assert.That(world.Entities.Count(e=>e.GetComponent<GameWeaponController>()),Is.EqualTo(20));
            Assert.That(setup.Replicas.Replicas.All(r=>!r.GetComponent<AiBrain>()&&!r.GetComponent<DamageableTarget>()),Is.True);
            Capture(review.View);
        }
        static void Capture(Camera camera)
        {
            var previous=RenderTexture.active; var old=camera.targetTexture;
            var target=new RenderTexture(1280,720,24); var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1280,720),0,0); image.Apply();
                System.IO.Directory.CreateDirectory("Logs/LoopGameplay");
                System.IO.File.WriteAllBytes("Logs/LoopGameplay/Playing.png",image.EncodeToPNG());
            }
            finally { camera.targetTexture=old; RenderTexture.active=previous; Object.DestroyImmediate(target); Object.DestroyImmediate(image); }
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.captureDeltaTime=0; Time.timeScale=1;
            if(Application.isPlaying)yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }
}
