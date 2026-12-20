using System.Collections.Generic;
using Kocp.Combat;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class AimObstructionTests
    {
        const int Layer=31;
        readonly List<GameObject> objects=new List<GameObject>();
        readonly Vector3 offset=new Vector3(2000,0,2000);
        GameObject Create(string name){var obj=new GameObject(name);objects.Add(obj);return obj;}
        BoxCollider Box(Vector3 position,Vector3 size)
        {
            var box=Create("Aim obstacle").AddComponent<BoxCollider>();box.gameObject.layer=Layer;
            box.transform.position=position;box.size=size;return box;
        }
        Camera Camera(bool orthographic=false)
        {
            var camera=Create("Aim obstruction camera").AddComponent<Camera>();camera.orthographic=orthographic;
            camera.orthographicSize=8;camera.pixelRect=new Rect(40,30,800,600);
            camera.transform.position=offset+new Vector3(5,6,-8);camera.transform.LookAt(offset+new Vector3(0,1,10));return camera;
        }
        [TearDown] public void Cleanup()
        {for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);objects.Clear();}

        [Test]
        public void EnvironmentQueryFindsNearestCoverAndIgnoresSelfCharactersTriggersAndEndpoint()
        {
            Vector3 aimOrigin=offset+Vector3.up,muzzle=aimOrigin+Vector3.forward,target=aimOrigin+Vector3.forward*10;
            var shooter=Create("Shooter");var own=Box(aimOrigin+Vector3.forward*2,Vector3.one*.3f);own.transform.SetParent(shooter.transform,true);
            var character=Box(aimOrigin+Vector3.forward*3,Vector3.one*.3f).gameObject.AddComponent<DamageableTarget>();character.ResetTarget();
            var trigger=Box(aimOrigin+Vector3.forward*3.5f,Vector3.one*.3f);trigger.isTrigger=true;
            var filtered=Box(aimOrigin+Vector3.forward*4,Vector3.one*.3f);filtered.gameObject.layer=30;
            var near=Box(aimOrigin+Vector3.forward*5,Vector3.one);var far=Box(aimOrigin+Vector3.forward*7,Vector3.one);
            Box(target+Vector3.forward*.5f,Vector3.one);Physics.SyncTransforms();
            var world=new PhysicsWeaponShotWorld {ShooterRoot=shooter.transform,HitMask=1<<Layer};
            float health=character.Health;
            Assert.That(world.TryGetAimObstruction(aimOrigin,muzzle,target,out var hit),Is.True);
            Assert.That(hit.collider,Is.SameAs(near));Assert.That(hit.point.z,Is.EqualTo(aimOrigin.z+4.5f).Within(.001f));
            near.enabled=false;Assert.That(world.TryGetAimObstruction(aimOrigin,muzzle,target,out hit),Is.True);Assert.That(hit.collider,Is.SameAs(far));
            far.enabled=false;Assert.That(world.TryGetAimObstruction(aimOrigin,muzzle,target,out _),Is.False,"The surface at the requested endpoint is not intervening cover");
            Assert.That(character.Health,Is.EqualTo(health));Assert.That(character.HitCount,Is.Zero,"A preview never resolves a shot");
        }

        [Test]
        public void BarrelCrossingCoverIsReportedEvenWhenTheMuzzleIsAlreadyPastIt()
        {
            Vector3 origin=offset+Vector3.up,muzzle=origin+Vector3.forward,target=origin+Vector3.forward*10;
            var wall=Box(origin+Vector3.forward*.6f,new Vector3(1,1,.2f));Physics.SyncTransforms();
            var world=new PhysicsWeaponShotWorld {HitMask=1<<Layer};
            Assert.That(world.TryGetAimObstruction(origin,muzzle,target,out var hit),Is.True);
            Assert.That(hit.collider,Is.SameAs(wall));Assert.That(hit.point.z,Is.LessThan(muzzle.z));
            Assert.That(world.TryGetAimObstruction(origin,muzzle,hit.point,out _),Is.False,"Aiming at the blocking surface leaves no hidden segment beyond it");
        }

        [TestCase(false)][TestCase(true)]
        public void ActualAimingSourceReportsOnlyCoverToLandingPointAndClearsOutsideAim(bool orthographic)
        {
            var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab"));objects.Add(actor);
            actor.transform.position=offset;
            var weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();weapons.HitMask=1<<Layer;
            if(weapons.Combatant)weapons.Combatant.ResetTarget();
            Vector3 target=offset+new Vector3(0,1,10);
            Box(target+Vector3.forward*.3f,new Vector3(6,6,.6f));
            weapons.SetCommand(false,false,false,target,aiming:true);
            var pose=new AnimationInput {Grounded=true,Weapon=1,Aim=1,AimPoint=target};weapons.Animation.Evaluate(pose,0);
            Vector3 muzzle=weapons.Equipped.Muzzle.position;
            var wall=Box(Vector3.Lerp(muzzle,target,.5f),Vector3.one*.5f);
            var view=Camera(orthographic);var source=Create("Weapon hints").AddComponent<WeaponPlayerVisualSource>();source.Weapons=weapons;source.ViewCamera=view;
            var hint=source.gameObject.AddComponent<PlayerAimObstructionHint>();
            Physics.SyncTransforms();
            var cameraRay=view.ScreenPointToRay(view.WorldToScreenPoint(target));
            Assert.That(WeaponAimRaycast.TryHit(cameraRay,view.farClipPlane,1<<Layer,out var cameraHit,weapons.transform),Is.True);
            Assert.That(cameraHit.collider,Is.Not.SameAs(wall),"The camera sees the requested landing point over the low cover");
            var world=new PhysicsWeaponShotWorld {ShooterRoot=weapons.transform,HitMask=1<<Layer};
            Assert.That(world.TryGetAimObstruction(weapons.Equipped.AimFrame.position,muzzle,target,out var hit),Is.True);
            int rounds=weapons.State.Rounds;source.TryGetVisualState(out var state);hint.Present(state);
            Assert.That(hint.IsShowing,Is.True);
            var line=hint.Obstruction.Value;
            Assert.That(Vector2.Distance(line.ScreenStart,view.WorldToScreenPoint(hit.point)),Is.LessThan(.03f));
            Assert.That(Vector2.Distance(line.ScreenEnd,state.Crosshair.Value.ScreenPoint),Is.LessThan(.03f));
            Assert.That(Vector2.Distance(line.ScreenStart,view.WorldToScreenPoint(muzzle)),Is.GreaterThan(5),"No line is drawn along the clear muzzle-to-cover section");
            Assert.That(weapons.State.Rounds,Is.EqualTo(rounds));Assert.That(weapons.LastShot,Is.Null);
            wall.enabled=false;source.TryGetVisualState(out state);hint.Present(state);Assert.That(hint.IsShowing,Is.False);
            wall.enabled=true;source.ShowAimObstruction=false;source.TryGetVisualState(out state);hint.Present(state);Assert.That(hint.IsShowing,Is.False);
            source.ShowAimObstruction=true;
            weapons.SetCommand(false,false,true,target);source.TryGetVisualState(out state);hint.Present(state);
            Assert.That(state.Crosshair.Value.DotOnly,Is.True);Assert.That(hint.IsShowing,Is.False);
            weapons.SetCommand(false,false,false,target,aiming:true);weapons.State.TryFire(0,true);Assert.That(weapons.RequestReload(),Is.True);
            source.TryGetVisualState(out state);hint.Present(state);Assert.That(state.Crosshair.Value.DotOnly,Is.True);Assert.That(hint.IsShowing,Is.False);
            weapons.Tick(30);pose.Aim=0;weapons.Animation.Evaluate(pose,0);source.TryGetVisualState(out state);hint.Present(state);
            Assert.That(hint.IsShowing,Is.False,"Low-ready has no aiming obstruction line");
            source.ShowCrosshair=false;source.TryGetVisualState(out state);hint.Present(state);Assert.That(hint.IsShowing,Is.False);
        }

        [TestCase(false)][TestCase(true)]
        public void ProjectionClipsOffscreenAndBehindCameraSegmentsToTheVisibleViewport(bool orthographic)
        {
            var camera=Camera(orthographic);camera.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            Vector3 a=camera.ViewportToWorldPoint(new Vector3(-1,.4f,10)),b=camera.ViewportToWorldPoint(new Vector3(.8f,.6f,10));
            Assert.That(PlayerAimObstructionState.TryProject(camera,a,b,out var line),Is.True);
            Assert.That(line.ScreenStart.x,Is.EqualTo(camera.pixelRect.xMin).Within(.001f));
            Assert.That(Vector2.Distance(line.ScreenEnd,camera.WorldToScreenPoint(b)),Is.LessThan(.001f));
            Assert.That(PlayerAimObstructionState.TryProject(camera,new Vector3(-20,1,-3),b,out line),Is.True);
            Assert.That(line.IsValid,Is.True);Assert.That(line.ScreenStart.x,Is.InRange(camera.pixelRect.xMin-.01f,camera.pixelRect.xMax+.01f));
            Assert.That(PlayerAimObstructionState.TryProject(camera,Vector3.back,Vector3.back*3,out _),Is.False);
            Assert.That(PlayerAimObstructionState.TryProject(camera,b,b,out _),Is.False);
        }

        [Test]
        public void HintClearsStaleSegmentsOnDotOnlyMissingInvalidAndUnselectedStates()
        {
            var hint=Create("Obstruction view").AddComponent<PlayerAimObstructionHint>();
            var segment=new PlayerAimObstructionState(new Vector2(50,50),new Vector2(200,200),new Rect(0,0,800,600));
            var crosshair=new PlayerCrosshairState(segment.ScreenEnd,0,obstruction:segment);
            hint.Present(new PlayerVisualState(Vector3.zero,crosshair:crosshair));Assert.That(hint.IsShowing,Is.True);
            hint.Present(new PlayerVisualState(Vector3.zero,crosshair:new PlayerCrosshairState(segment.ScreenEnd,0,dotOnly:true,obstruction:segment)));Assert.That(hint.IsShowing,Is.False);
            hint.Present(new PlayerVisualState(Vector3.zero,crosshair:crosshair));hint.Present(new PlayerVisualState(Vector3.zero));Assert.That(hint.IsShowing,Is.False);
            hint.Present(new PlayerVisualState(Vector3.zero,false,crosshair:crosshair));Assert.That(hint.IsShowing,Is.False);
            var invalid=new PlayerAimObstructionState(new Vector2(float.NaN,0),segment.ScreenEnd,segment.Viewport);
            hint.Present(new PlayerVisualState(Vector3.zero,crosshair:new PlayerCrosshairState(segment.ScreenEnd,0,obstruction:invalid)));Assert.That(hint.IsShowing,Is.False);
            hint.Present(new PlayerVisualState(Vector3.zero,crosshair:crosshair));hint.Hide();Assert.That(hint.IsShowing,Is.False);
        }
    }
}
