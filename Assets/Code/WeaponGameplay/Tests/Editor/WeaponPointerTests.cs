using System.Collections;
using System.Collections.Generic;
using Kocp.PlayerControl;
using Kocp.PlayerVisualHints.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponPointerTests
    {
        readonly List<GameObject> objects=new List<GameObject>();
        Keyboard keyboard;Mouse mouse;
        InputSettings originalSettings,testSettings;
        sealed class TestPointer : IPlayerPointerCapture
        {
            public bool IsCaptured {get;private set;}
            public void Capture()=>IsCaptured=true;
            public void Release()=>IsCaptured=false;
        }

        WeaponGameInput CreatePlayer(bool orthographic=false)
        {
            var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab"));objects.Add(actor);
            var input=actor.GetComponent<WeaponGameInput>();input.ShowHUD=false;
            input.PointerCapture=new TestPointer();
            var cameraObject=new GameObject("Pointer test camera");objects.Add(cameraObject);
            var view=cameraObject.AddComponent<Camera>();view.pixelRect=new Rect(40,30,800,600);
            view.orthographic=orthographic;view.orthographicSize=8;
            view.transform.position=new Vector3(0,3,-10);view.transform.LookAt(new Vector3(0,2,8));
            input.Camera=view;input.Weapons.Initialize();input.Weapons.HitMask=1<<31;input.Weapons.TargetFilter=_=>false;
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);objects.Add(wall);wall.layer=31;
            wall.transform.position=new Vector3(0,2,8);wall.transform.localScale=new Vector3(60,60,.5f);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);objects.Add(floor);
            floor.transform.position=new Vector3(0,-.5f,0);floor.transform.localScale=new Vector3(50,1,50);
            Physics.SyncTransforms();return input;
        }

        [TestCase(false)][TestCase(true)]
        public void MovingCursorMovesActualSurfaceRayAndPreservesRelativePositionOnResize(bool orthographic)
        {
            var input=CreatePlayer(orthographic);input.ControlsEnabled=false;
            Rect viewport=input.Camera.pixelRect;
            input.UpdateAimPoint(viewport.center);
            Vector3 previous=input.Weapons.InputAimPoint;
            input.MoveCrosshair(new Vector2(80,-45));
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,viewport.center+new Vector2(80,-45)),Is.LessThan(.001f));
            Assert.That(Vector2.Distance(input.Camera.WorldToScreenPoint(input.Weapons.InputAimPoint),input.CrosshairScreenPosition),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(previous,input.Weapons.InputAimPoint),Is.GreaterThan(.5f));
            var ray=input.Camera.ScreenPointToRay(input.CrosshairScreenPosition);
            Assert.That(Physics.Raycast(ray,out var hit,100,1<<31),Is.True);
            Assert.That(Vector3.Distance(input.Weapons.InputAimPoint,hit.point),Is.LessThan(.001f));
            Vector2 normalized=new Vector2((input.CrosshairScreenPosition.x-viewport.x)/viewport.width,(input.CrosshairScreenPosition.y-viewport.y)/viewport.height);
            input.Camera.pixelRect=new Rect(20,10,1600,1200);
            Rect resized=input.Camera.pixelRect;
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,resized.position+Vector2.Scale(normalized,resized.size)),Is.LessThan(.001f));
            input.MoveCrosshair(new Vector2(100000,-100000));
            Assert.That(input.Camera.pixelRect.Contains(input.CrosshairScreenPosition),Is.True);
            Vector2 edge=input.CrosshairScreenPosition;
            input.MoveCrosshair(new Vector2(-20,20));
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,edge+new Vector2(-20,20)),Is.LessThan(.001f),"Clamping must not retain off-screen mouse movement");
        }

        [UnityTest]
        public IEnumerator LockedRelativeInputAndRecoilMovePersistentAimWithoutCaptureClickFiring()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;
            originalSettings=InputSystem.settings;testSettings=Object.Instantiate(originalSettings);
            testSettings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            testSettings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testSettings.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;InputSystem.settings=testSettings;
            keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
            var input=CreatePlayer();input.SendMessage("OnApplicationFocus",true);
            yield return null;yield return null;
            Assert.That(input.CapturePointer(),Is.True);
            Assert.That(input.PointerCapture.IsCaptured,Is.True);
            InputSystem.QueueStateEvent(mouse,new MouseState());yield return null;
            Vector2 before=input.CrosshairScreenPosition;
            InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(2,3),delta=new Vector2(47,-23)});
            yield return null;yield return null;
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,before+new Vector2(47,-23)),Is.LessThan(.01f),"Relative input is applied once; absolute OS position is ignored");
            Assert.That(Vector2.Distance(input.Camera.WorldToScreenPoint(input.Weapons.EffectiveAimPoint),input.CrosshairScreenPosition),Is.LessThan(.01f));

            var weapons=input.Weapons;int initialShots=weapons.State.ShotCount;
            before=input.CrosshairScreenPosition;
            InputSystem.QueueStateEvent(mouse,new MouseState {buttons=1});yield return null;yield return null;
            Assert.That(weapons.State.ShotCount,Is.EqualTo(initialShots+1));
            Vector2 afterShot=input.CrosshairScreenPosition;
            float kick=Vector2.Distance(before,afterShot);
            Assert.That(kick,Is.GreaterThan(.001f).And.LessThanOrEqualTo(WeaponRecoilMath.MaximumAimPixels*input.Camera.pixelHeight/900f+.01f));
            Assert.That(weapons.State.RecoilOffset,Is.EqualTo(Vector3.zero),"The accepted impulse is consumed once by the player cursor");
            Assert.That(Vector2.Distance(input.Camera.WorldToScreenPoint(weapons.InputAimPoint),afterShot),Is.LessThan(.01f));
            InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(700,500)});
            for(int i=0;i<30;i++)yield return null;
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,afterShot),Is.LessThan(.01f),"Accuracy recovery and OS position must not undo the cursor kick");
            Assert.That(weapons.State.ShotCount,Is.EqualTo(initialShots+1));
            InputSystem.QueueStateEvent(mouse,new MouseState {delta=before-afterShot});yield return null;yield return null;
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,before),Is.LessThan(.01f),"Mouse movement can compensate recoil");

            var visualObject=new GameObject("Pointer visual state");objects.Add(visualObject);
            var visual=visualObject.AddComponent<WeaponPlayerVisualSource>();visual.Weapons=weapons;visual.ViewCamera=input.Camera;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftShift));yield return null;yield return null;
            Assert.That(weapons.IsSprinting,Is.True);Assert.That(input.CrosshairVisible,Is.True,"Sprint must retain the player cursor");
            visual.ShowCrosshair=input.CrosshairVisible;visual.TryGetVisualState(out var sprinting);
            Assert.That(sprinting.Crosshair.HasValue,Is.True);Assert.That(sprinting.Crosshair.Value.DotOnly,Is.True);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
            visual.TryGetVisualState(out var standing);Assert.That(standing.Crosshair.Value.DotOnly,Is.False);
            Assert.That(weapons.RequestReload(),Is.True);yield return null;yield return null;
            Assert.That(input.CrosshairVisible,Is.True);visual.TryGetVisualState(out var reloading);
            Assert.That(reloading.Crosshair.HasValue,Is.True);Assert.That(reloading.Crosshair.Value.DotOnly,Is.True);
            weapons.Tick(30);yield return null;
            visual.TryGetVisualState(out standing);Assert.That(standing.Crosshair.Value.DotOnly,Is.False);

            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
            Assert.That(input.PointerCaptured,Is.False);Assert.That(input.PointerCapture.IsCaptured,Is.False);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            input.ExternalPointerOverUI=true;
            InputSystem.QueueStateEvent(mouse,new MouseState {position=input.Camera.pixelRect.center,buttons=1});
            for(int i=0;i<10;i++)yield return null;
            Assert.That(input.PointerCaptured,Is.False);Assert.That(weapons.State.ShotCount,Is.EqualTo(initialShots+1));
            input.ExternalPointerOverUI=false;
            InputSystem.QueueStateEvent(mouse,new MouseState {position=input.Camera.pixelRect.center});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState {position=input.Camera.pixelRect.center,buttons=1});
            for(int i=0;i<15;i++)yield return null;
            Assert.That(input.PointerCaptured,Is.True);Assert.That(weapons.State.ShotCount,Is.EqualTo(initialShots+1),"The recapture click and its held state must not fire");
            Assert.That(Vector2.Distance(input.CrosshairScreenPosition,before),Is.LessThan(.01f),"Recapture preserves the real reticle position");
            InputSystem.QueueStateEvent(mouse,new MouseState());yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState {buttons=1});yield return null;yield return null;
            Assert.That(weapons.State.ShotCount,Is.EqualTo(initialShots+2));
            input.SendMessage("OnApplicationFocus",false);
            Assert.That(input.PointerCapture.IsCaptured,Is.False);Assert.That(weapons.ProcessFire(),Is.False);
            input.SendMessage("OnApplicationFocus",true);yield return null;
            Assert.That(input.PointerCaptured,Is.False,"Focus returning does not silently capture the pointer");
            Assert.That(input.CapturePointer(),Is.True);input.SetControlsEnabled(false);
            Assert.That(input.PointerCapture.IsCaptured,Is.False);
            input.SetControlsEnabled(true);Assert.That(input.CapturePointer(),Is.True);
            input.SetPointerCaptureEnabled(false);Assert.That(input.PointerCaptured,Is.False);
            input.SetPointerCaptureEnabled(true);Assert.That(input.CapturePointer(),Is.True);
            input.PointerCapture.Release();yield return null;yield return null;
            Assert.That(input.PointerCaptured,Is.False,"An OS/editor unlock is respected until the next capture click");
            Assert.That(input.CapturePointer(),Is.True);
            input.enabled=false;Assert.That(input.PointerCapture.IsCaptured,Is.False);
            input.enabled=true;Assert.That(input.CapturePointer(),Is.True);
            var target=weapons.Combatant;
            target.ApplyHit(Kocp.Combat.HitZone.UpperChest,target.Health+target.Armor+1,5,-input.transform.forward);
            yield return null;yield return null;
            Assert.That(input.PointerCaptured,Is.False,"Death releases the pointer");
        }

        [TestCase(false)][TestCase(true)]
        public void RecoilCursorMultiplierTriplesDisplacementAndStillCapsExtremeKicks(bool orthographic)
        {
            var input=CreatePlayer(orthographic);input.ControlsEnabled=false;
            // Leave headroom for the 3x check; the close orthographic view already reaches the cap.
            if(orthographic)input.Camera.orthographicSize=20;
            Assert.That(input.RecoilCursorMultiplier,Is.EqualTo(3));
            input.UpdateAimPoint(input.Camera.pixelRect.center);
            var state=input.Weapons.State;
            state.AddGunplayImpulse(input.Camera.transform.up,31234,1,input.Camera.transform.right);
            Vector2 centre=input.Camera.WorldToScreenPoint(input.Weapons.InputAimPoint);
            input.RecoilCursorMultiplier=1;
            Vector2 original=(Vector2)input.Camera.WorldToScreenPoint(input.Weapons.EffectiveAimPoint)-centre;
            Assert.That(original.magnitude*3,Is.LessThan(WeaponRecoilMath.MaximumAimPixels*Mathf.Max(.1f,input.Camera.pixelHeight/900f)));
            input.RecoilCursorMultiplier=3;
            Vector2 increased=(Vector2)input.Camera.WorldToScreenPoint(input.Weapons.EffectiveAimPoint)-centre;
            Assert.That(original.magnitude,Is.GreaterThan(.001f));
            Assert.That(Vector2.Distance(increased,original*3),Is.LessThan(.002f));
            input.RecoilCursorMultiplier=100000;
            float capped=Vector2.Distance(input.Camera.WorldToScreenPoint(input.Weapons.EffectiveAimPoint),centre);
            Assert.That(capped,Is.EqualTo(WeaponRecoilMath.MaximumAimPixels*Mathf.Max(.1f,input.Camera.pixelHeight/900f)).Within(.002f));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
            if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
            mouse=null;keyboard=null;
            if(originalSettings)InputSystem.settings=originalSettings;
            if(testSettings)Object.DestroyImmediate(testSettings);
            originalSettings=null;testSettings=null;
            foreach(var obj in objects)if(obj)Object.DestroyImmediate(obj);objects.Clear();
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;Time.captureDeltaTime=0;
            if(Application.isPlaying)yield return new ExitPlayMode();
        }
    }
}
