using System.Collections;
using Kocp.ProceduralAnimation;
using Kocp.Throwables.Animation;
using Kocp.Throwables.Samples;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Kocp.Throwables.Tests
{
    public sealed class ProceduralThrowTests
    {
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p,Vector3 up,float a,float b,out GroundContact contact){contact=new GroundContact(new Vector3(p.x,0,p.z),Vector3.up);return true;} }
        sealed class Spawner : IThrowableSpawner
        { public int Attempts,Count; public bool Accept=true; public ThrowLaunch Last; public bool TrySpawn(ThrowLaunch launch){Attempts++;Last=launch;if(Accept)Count++;return Accept;} }
        GameObject actor; ProceduralAnimator animation; GameWeaponController weapons;
        ThrowableLauncher launcher; ProceduralThrowAdapter adapter; ThrowableDefinition definition; Spawner spawner; AnimationInput input;
        [SetUp] public void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"));actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            animation=actor.GetComponent<ProceduralAnimator>();animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize(new Ground());
            weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();weapons.Combatant.ResetTarget();
            definition=ScriptableObject.CreateInstance<ThrowableDefinition>();launcher=actor.AddComponent<ThrowableLauncher>();launcher.Definition=definition;launcher.Owner=actor;launcher.AutomaticTick=false;
            spawner=new Spawner();launcher.BindSpawner(spawner);
            adapter=actor.AddComponent<ProceduralThrowAdapter>();adapter.Animation=animation;adapter.Launcher=launcher;adapter.Initialize();
            input=new AnimationInput{Grounded=true,Weapon=1,AimPoint=new Vector3(0,1.3f,10)};Step(100);
        }
        [TearDown] public void Cleanup(){Object.DestroyImmediate(actor);Object.DestroyImmediate(definition);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);}
        void Step(int frames)
        {
            for(int i=0;i<frames;i++)
            {
                actor.transform.position+=input.Velocity/60;input.AimPoint=actor.transform.position+new Vector3(0,1.3f,10);
                launcher.Tick(1f/60);weapons.Tick(1f/60);animation.Evaluate(input,1f/60);adapter.SyncHeld();
            }
        }
        [TestCase(0f,0f)] [TestCase(1f,0f)] [TestCase(0f,2.8f)]
        public void OnlyPostIkReleaseSpawnsAndConsumesExactlyOne(float crouch,float speed)
        {
            input.Crouch=crouch;input.Velocity=Vector3.forward*speed;input.Sprint=speed>0?1:0;Step(100);
            int stock=launcher.Session.Remaining,events=0;
            animation.ThrowReleased+=release=>
            {
                events++;Assert.That(Vector3.Distance(spawner.Last.Position,animation.ReadThrowPose(release.Hand).position),Is.LessThan(.00001f));
                Assert.That(spawner.Last.Velocity,Is.EqualTo(definition.LaunchVelocity(release.Direction,input.Velocity)));
            };
            Assert.That(adapter.TryThrow(Vector3.forward),Is.True);Assert.That(adapter.TryThrow(Vector3.forward),Is.False);
            Step(10);Assert.That(spawner.Count,Is.Zero);Assert.That(launcher.Session.Remaining,Is.EqualTo(stock));
            Step(90);Assert.That(spawner.Count,Is.EqualTo(1));Assert.That(events,Is.EqualTo(1));Assert.That(launcher.Session.Remaining,Is.EqualTo(stock-1));
            Assert.That(animation.ThrowActive,Is.False);Assert.That(adapter.Busy,Is.False);
        }
        [Test] public void ReloadAndInteractionArbitrateWithThrowAndWeaponsCannotFireOrSwitchDuringIt()
        {
            Assert.That(weapons.State.TryFire(200,true),Is.True);Assert.That(weapons.RequestReload(),Is.True);
            Assert.That(adapter.TryThrow(Vector3.forward),Is.False);weapons.CancelReload();Step(30);
            Assert.That(adapter.TryThrow(Vector3.forward),Is.True);
            Assert.That(animation.BeginInteraction(default),Is.False);Assert.That(weapons.RequestReload(),Is.False);
            int index=weapons.CurrentIndex,rounds=weapons.State.Rounds;weapons.RequestEquip((index+1)%weapons.Catalog.weapons.Length);
            weapons.SetCommand(true,true,false,input.AimPoint);weapons.Tick(.02f);
            Assert.That(weapons.ProcessFire(),Is.False);Assert.That(weapons.CurrentIndex,Is.EqualTo(index));Assert.That(weapons.State.Rounds,Is.EqualTo(rounds));
        }
        [Test] public void FailedSpawnRetainsStockAndRagdollCancelsBeforeRelease()
        {
            spawner.Accept=false;int stock=launcher.Session.Remaining;Assert.That(adapter.TryThrow(Vector3.forward),Is.True);Step(90);
            Assert.That(spawner.Attempts,Is.EqualTo(1));Assert.That(spawner.Count,Is.Zero);Assert.That(launcher.Session.Remaining,Is.EqualTo(stock));
            spawner.Accept=true;Assert.That(adapter.TryThrow(Vector3.forward),Is.True);Step(6);
            var ragdoll=actor.GetComponent<HumanoidRagdoll>();ragdoll.Activate();Step(90);
            Assert.That(spawner.Count,Is.Zero);Assert.That(adapter.Busy,Is.False);Assert.That(animation.ThrowActive,Is.False);
            ragdoll.ResetToAnimation();Assert.That(adapter.TryThrow(Vector3.forward),Is.True);
        }
        [TestCase(HandSide.Right)] [TestCase(HandSide.Left)]
        public void RetainedWeaponStaysInNonThrowingHandForEveryWeapon(HandSide hand)
        {
            adapter.Hand=hand;launcher.Session.Refill(30);
            for(int weapon=0;weapon<weapons.Catalog.weapons.Length;weapon++)
            {
                weapons.RequestEquip(weapon);Step(50);Assert.That(adapter.TryThrow(Vector3.forward),Is.True);
                for(int frame=0;frame<65;frame++)
                {
                    Step(1);
                    var support=animation.Rig[hand==HandSide.Right?BoneId.LeftHand:BoneId.RightHand].Transform;
                    var retainedHand=hand==HandSide.Right?HandSide.Left:HandSide.Right;
                    var grip=retainedHand==WeaponHandRoles.PrimaryFor(animation.Rig.CreateMetrics())?weapons.Equipped.PrimaryGrip:weapons.Equipped.SupportGrip;
                    Assert.That(Vector3.Distance(support.position,grip.position),Is.LessThan(.04f),weapons.State.Definition.id+" retained grip");
                }
            }
        }
    }

    public sealed class ProceduralThrowLifecycleTests
    {
        [UnityTest] public IEnumerator DeactivatingActorDuringWindupCancelsWithoutGhostProjectileAndCanReuse()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>().SetThrowMode(true);yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;
            yield return null;var input=Object.FindFirstObjectByType<ThrowableSampleInput>();input.ControlsEnabled=false;
            var adapter=input.AnimatedThrow;int stock=input.Launcher.Session.Remaining;
            Assert.That(adapter.TryThrow(Vector3.forward),Is.True);for(int i=0;i<5;i++)yield return null;
            input.gameObject.SetActive(false);yield return null;input.gameObject.SetActive(true);yield return null;
            Assert.That(Object.FindObjectsByType<ThrowableProjectile>(FindObjectsSortMode.None).Length,Is.Zero);
            Assert.That(input.Launcher.Session.Remaining,Is.EqualTo(stock));Assert.That(adapter.HeldVisual.activeSelf,Is.False);
            Assert.That(adapter.TryThrow(Vector3.forward),Is.True);for(int i=0;i<35;i++)yield return null;
            Assert.That(input.Launcher.Session.Remaining,Is.EqualTo(stock-1));Assert.That(adapter.HeldVisual.activeSelf,Is.False);
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator LeavePlay(){Time.captureDeltaTime=0;if(Application.isPlaying)yield return new ExitPlayMode();}
    }
}
