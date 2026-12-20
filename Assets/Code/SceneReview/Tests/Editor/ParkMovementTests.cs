using Kocp.PlayerControl;
using Kocp.WeaponGameplay;
using System.Collections;
using Kocp.Appearance;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Vision;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Tests
{
    [TestFixture("Assets/Scenes/ParkPrototype03.unity")]
    public sealed class ParkMovementTests
    {
        readonly string ScenePath;
        public ParkMovementTests(string scenePath) { ScenePath = scenePath; }
        Keyboard keyboard;
        Mouse mouse;
        InputSettings originalInputSettings, testInputSettings;
        sealed class TestPointer : IPlayerPointerCapture
        {
            public bool IsCaptured {get;private set;}
            public void Capture()=>IsCaptured=true;
            public void Release()=>IsCaptured=false;
        }

        [Test]
        public void SavedCameraAndAllPresetsKeepThirtyDegreeYaw()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            Assert.That(review, Is.Not.Null);
            Assert.That(Mathf.DeltaAngle(review.View.transform.eulerAngles.y, 30), Is.EqualTo(0).Within(.001));
            Assert.That(review.PlayerPrefab, Is.Not.Null);
            Assert.That(review.SelectionMarker, Is.Not.Null);
            Assert.That(review.PlayerActionPoints, Is.Not.Null);
            Assert.That(review.ScenePlayer, Is.Not.Null, "Player must exist before entering Play mode");
            Assert.That(review.ScenePlayer.Motor.RunSpeed, Is.EqualTo(4.2f).Within(.001f), "The saved player must use the increased sprint speed");
            Assert.That(Object.FindObjectsByType<WeaponGameInput>(FindObjectsSortMode.None).Count(i => i.enabled && i.ControlsEnabled), Is.EqualTo(1), "Exactly one character accepts player controls");
            Assert.That(Vector2.Distance(new Vector2(review.ScenePlayer.transform.position.x,review.ScenePlayer.transform.position.z),Vector2.zero), Is.LessThan(.001f));
            Assert.That(review.GrassField.TuftCount, Is.InRange(6500,24000));
            Assert.That(review.GrassField.Patches.Select(p=>p.Mesh).Distinct().Count(), Is.EqualTo(8));
            foreach(var patch in review.GrassField.Patches)
            {
                Assert.That(patch.Positions.Length, Is.EqualTo(patch.Yaws.Length).And.LessThanOrEqualTo(1023));
                var blade=new System.Collections.Generic.List<Vector4>(); var roots=new System.Collections.Generic.List<Vector4>();
                patch.Mesh.GetUVs(2,blade); patch.Mesh.GetUVs(3,roots);
                Assert.That(blade.Count, Is.EqualTo(patch.Mesh.vertexCount));
                Assert.That(roots.Count, Is.EqualTo(patch.Mesh.vertexCount));
            }
            for (int i = 0; i < 3; i++)
            {
                review.SetView(i);
                Assert.That(Mathf.DeltaAngle(review.View.transform.eulerAngles.y, 30), Is.EqualTo(0).Within(.001));
                Assert.That(Mathf.DeltaAngle(review.View.transform.eulerAngles.x, 65), Is.EqualTo(0).Within(.001));
                Assert.That(review.View.orthographic, Is.False);
                Vector3 focus = i == 0 ? review.ScenePlayer.transform.position + review.FollowOffset : review.ViewTargets[i];
                Assert.That(Vector3.Distance(review.View.transform.position + review.View.transform.forward * review.CurrentArmLength, focus), Is.LessThan(.001));
            }
        }

        [UnityTest]
        public IEnumerator KeyboardMovesPlayerInScreenDirectionsAndMarkersFollow()
        {
            EditorSceneManager.OpenScene(ScenePath);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            // Batch mode has no focused Game view. Route synthetic input to the player only for this test.
            originalInputSettings = InputSystem.settings;
            testInputSettings = Object.Instantiate(originalInputSettings);
            testInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            testInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testInputSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            testInputSettings.scrollDeltaBehavior = InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms;
            InputSystem.settings = testInputSettings;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width*.6f, Screen.height*.6f) });
            for (int i = 0; i < 12; i++) yield return null;
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var player = review.Player;
            Assert.That(player, Is.Not.Null);
            // This test waits through input/camera transitions; incoming AI fire has its own encounter tests.
            foreach (var weapons in Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None))
                if (weapons != player.Weapons) weapons.FireAuthorization = () => false;
            player.ReleasePointer();player.PointerCapture=new TestPointer();
            player.SendMessage("OnApplicationFocus",true);
            Assert.That(player.CapturePointer(),Is.True,"Synthetic input explicitly captures the batch-mode game view");
            Assert.That(review.VisualHints, Is.Not.Null);
            Assert.That(review.VisualHints.GetComponent<PlayerAimObstructionHint>(), Is.Not.Null);
            var ringHint = review.VisualHints.GetComponent<PlayerVitalsRingHint>();
            var healthHint = review.CombatHud;
            var visionHint = review.VisualHints.GetComponent<ScreenSpaceVisionHint>();
            Assert.That(visionHint.IsShowing, Is.True);
            Assert.That(visionHint.ViewCamera, Is.SameAs(review.View));
            Assert.That(visionHint.IgnoreRoot, Is.SameAs(player.transform));
            Assert.That(visionHint.Model.Distance, Is.EqualTo(15));
            Assert.That(review.View.orthographic, Is.False);
            Assert.That(review.VisualHints.GetComponent<Kocp.PlayerVisualHints.Combat.CombatVisionPresentation>(), Is.Not.Null);
            Assert.That(ringHint.ViewCamera, Is.SameAs(review.View));
            Assert.That(review.SelectionMarker.gameObject.activeSelf, Is.False);
            Assert.That(healthHint.Vitals.HasValue, Is.True);
            Assert.That(healthHint.Vitals.Value.Health, Is.EqualTo(player.Weapons.Combatant.Health));
            Assert.That(player, Is.SameAs(review.ScenePlayer), "Play must use the authored player without spawning a duplicate");
            Assert.That(review.PlayerPreview.gameObject.activeSelf, Is.False);
            Assert.That(review.PreviewRoute.activeSelf, Is.False);
            Assert.That(player.Camera, Is.SameAs(review.View));
            Assert.That(player.Weapons.State.Definition.id, Is.EqualTo("hka"));
            Assert.That(player.GetComponent<CharacterAppearance>().Selection.head.id, Is.EqualTo("head_helmet"));
            Assert.That(player.Motor.Grounded, Is.True);
            Assert.That(player.Camera, Is.SameAs(review.View), "Aim rays use the active park camera");
            float initialArm = review.CameraArmLength;
            string weaponBeforeScroll = player.Weapons.State.Definition.id;
            LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = " + (initialArm - review.ScrollMetersPerNotch).ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " m");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width*.6f, Screen.height*.6f), scroll = new Vector2(0, 1) });
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(review.CameraArmLength, Is.EqualTo(initialArm - review.ScrollMetersPerNotch).Within(.001f), "Scroll is applied once and is not overwritten by following");
            Assert.That(player.Weapons.State.Definition.id, Is.EqualTo(weaponBeforeScroll), "Scrolling must not also switch weapons");
            Assert.That(Vector3.Distance(review.View.transform.position, player.transform.position + review.FollowOffset), Is.EqualTo(review.CameraArmLength).Within(.001f));
            review.SetView(1); review.SetView(0);
            Assert.That(review.CurrentArmLength, Is.EqualTo(initialArm - review.ScrollMetersPerNotch).Within(.001f), "Returning to follow preserves the tuned length");
            Vector3 actorStart = player.transform.position, ringStart = ringHint.FeetPosition, dotsStart = review.PlayerActionPoints.position;

            var keys = new[] { Key.W, Key.D, Key.S, Key.A };
            var screenDirections = new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            var worldDirections = new[] { new Vector3(.5f,0,.8660254f), new Vector3(.8660254f,0,-.5f), new Vector3(-.5f,0,-.8660254f), new Vector3(-.8660254f,0,.5f) };
            for (int direction = 0; direction < keys.Length; direction++)
            {
                Vector3 before = player.transform.position;
                Vector3 screenBefore = review.View.WorldToViewportPoint(before);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys[direction]));
                for (int frame = 0; frame < 24; frame++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                // Let braking finish before checking another independent screen direction.
                for (int frame = 0; frame < 15; frame++) yield return null;
                Vector3 delta = Vector3.ProjectOnPlane(player.transform.position-before, Vector3.up);
                Vector2 screenDelta = review.View.WorldToViewportPoint(player.transform.position)-review.View.WorldToViewportPoint(before);
                Vector3 centered=review.View.WorldToViewportPoint(player.transform.position+review.FollowOffset);
                Assert.That(Vector2.Distance(new Vector2(centered.x,centered.y),new Vector2(.5f,.5f)), Is.LessThan(.003f), "Follow camera keeps the player centered");
                Assert.That(delta.magnitude, Is.GreaterThan(.35f), keys[direction] + " must move the actual controller");
                Assert.That(Vector3.Dot(delta.normalized, worldDirections[direction]), Is.GreaterThan(.99f), keys[direction] + " world direction");
                Assert.That(Vector2.Dot(screenDelta.normalized, screenDirections[direction]), Is.GreaterThan(.99f), keys[direction] + " screen direction");
                Vector3 moved = player.transform.position-actorStart;
                Assert.That(Vector3.Distance(ringHint.FeetPosition-ringStart, moved), Is.LessThan(.03f), "Selection follows the player");
                Assert.That(Vector3.Distance(review.PlayerActionPoints.position-dotsStart, moved), Is.LessThan(.03f), "Action points follow the player");
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
            for (int frame = 0; frame < 12; frame++) yield return null;
            float speed = Vector3.ProjectOnPlane(player.Motor.Velocity, Vector3.up).magnitude;
            Assert.That(speed, Is.EqualTo(player.Motor.WalkSpeed).Within(.04f), "Diagonal motion must not be faster");
            Assert.That(player.Weapons.Animation.CurrentPose, Is.Not.Null);

            Assert.That(review.Grass, Is.Not.Null);
            Assert.That(review.Grass.ActiveInteractorCount, Is.EqualTo(1));
            var grassMaterial = review.Grass.RuntimeMaterial;
            Assert.That(grassMaterial, Is.Not.Null);
            Assert.That(review.GrassField.TuftCount, Is.InRange(6500,24000));
            Assert.That(review.Grass.GetComponentsInChildren<MeshRenderer>().Length, Is.Zero, "Dense grass uses instanced batches");
            Vector4 feet = grassMaterial.GetVectorArray("_GrassActors")[0];
            Assert.That(Vector3.Distance(new Vector3(feet.x,feet.y,feet.z),player.transform.position), Is.LessThan(.04f), "Grass receives current feet position");
            Assert.That(feet.w, Is.EqualTo(.65f).Within(.001f));
            Assert.That(grassMaterial.GetVectorArray("_GrassActorMotion")[0].z, Is.GreaterThan(.9f));
            Assert.That(grassMaterial.GetInt("_GrassActorCount"), Is.EqualTo(1));
            float grassTime = grassMaterial.GetFloat("_GrassClock");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            review.enabled = false;
            Assert.That(review.SelectionMarker.gameObject.activeSelf, Is.False);
            Assert.That(healthHint.Vitals.HasValue, Is.False);
            Assert.That(visionHint.IsShowing, Is.False);
            for (int frame = 0; frame < 50; frame++) yield return null;
            Assert.That(review.Grass.ActiveInteractorCount, Is.Zero, "Removing the player influence lets grass recover");
            Assert.That(grassMaterial.GetInt("_GrassActorCount"), Is.Zero);
            Assert.That(grassMaterial.GetFloat("_GrassClock"), Is.GreaterThan(grassTime), "Wind keeps advancing without a player influence");
            review.enabled = true;
            for (int frame = 0; frame < 3; frame++) yield return null;
            Assert.That(ringHint.IsShowing, Is.True);
            Assert.That(review.SelectionMarker.gameObject.activeSelf, Is.False);
            Assert.That(visionHint.IsShowing, Is.True);
            Assert.That(healthHint.Vitals.HasValue, Is.True);
            Assert.That(review.GetComponentsInChildren<PlayerVisualHintSystem>().Length, Is.EqualTo(1));
            Assert.That(review.Grass.ActiveInteractorCount, Is.EqualTo(1));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Home));
            for(int frame=0;frame<3;frame++) yield return null;
            Assert.That(Vector3.ProjectOnPlane(player.transform.position-actorStart,Vector3.up).magnitude,Is.LessThan(.02f));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            if (ScenePath.EndsWith("ParkPrototype03.unity"))
            {
                review.ShowHelp = true; // The optional wardrobe panel is now behind F1.
                player.ReleasePointer();
                int shots = player.Weapons.State.ShotCount;
                InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(Screen.width-160,Screen.height-130),buttons=1});
                for(int frame=0;frame<8;frame++) yield return null;
                Assert.That(player.ExternalPointerOverUI,Is.True);
                Assert.That(player.Weapons.State.ShotCount,Is.EqualTo(shots),"Wardrobe clicks must not also fire the gun");
                InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(Screen.width*.25f,Screen.height*.5f)});
                yield return null;
            }
            // Aim through the world portion of the viewport, outside the optional wardrobe panel.
            InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(Screen.width*.25f,Screen.height*.5f),buttons=1});
            yield return null; yield return null;
            Assert.That(player.PointerCaptured,Is.True);
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState {buttons=1});
            for(int frame=0;frame<20;frame++) yield return null;
            Assert.That(player.Weapons.State.ShotCount,Is.GreaterThan(0),"Scene player can fire through the real mouse input");
            var accuracy = player.Weapons.State;
            Assert.That(accuracy.AccuracyState, Is.EqualTo(WeaponAccuracyState.Unaimed), "Left mouse raises the weapon without granting aimed accuracy");
            Vector2 cursor = new Vector2(Screen.width*.25f, Screen.height*.5f);
            InputSystem.QueueStateEvent(mouse,new MouseState {position=cursor,buttons=2});
            yield return null; yield return null;
            Assert.That(accuracy.AccuracyState, Is.EqualTo(WeaponAccuracyState.Aimed));
            Assert.That(accuracy.SpreadHalfAngleDegrees, Is.GreaterThan(accuracy.Definition.aimedHalfAngleDegrees), "Right mouse starts recovery instead of snapping to full accuracy");
            for(int frame=0;frame<150;frame++) yield return null;
            Assert.That(accuracy.SpreadHalfAngleDegrees, Is.EqualTo(accuracy.Definition.aimedHalfAngleDegrees).Within(.00001f));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return null; yield return null;
            Assert.That(accuracy.AccuracyState, Is.EqualTo(WeaponAccuracyState.Unaimed), "Walking keeps the lower baseline even with right mouse held");
            Assert.That(accuracy.SpreadHalfAngleDegrees, Is.EqualTo(accuracy.Definition.unaimedHalfAngleDegrees).Within(.00001f));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            for(int frame=0;frame<90;frame++) yield return null;
            Assert.That(accuracy.SpreadHalfAngleDegrees, Is.EqualTo(accuracy.Definition.aimedHalfAngleDegrees).Within(.00001f));
            InputSystem.QueueStateEvent(mouse,new MouseState {position=cursor});
            yield return null; yield return null;
            Assert.That(accuracy.AccuracyState,Is.EqualTo(WeaponAccuracyState.Unaimed));
            Assert.That(accuracy.AimAngularSpeed,Is.LessThanOrEqualTo(accuracy.Definition.rotationAccuracyFreeSpeed),"Lowering the weapon alone does not cause horizontal turning loss");
            Assert.That(accuracy.SpreadHalfAngleDegrees, Is.EqualTo(accuracy.Definition.unaimedHalfAngleDegrees).Within(.00001f));
        }

        [UnityTest]
        public IEnumerator CameraWheelLimitsAndDampedOrbitUseActualInput()
        {
            EditorSceneManager.OpenScene(ScenePath);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            originalInputSettings = InputSystem.settings;
            testInputSettings = Object.Instantiate(originalInputSettings);
            testInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            testInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testInputSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            testInputSettings.scrollDeltaBehavior = InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms;
            InputSystem.settings = testInputSettings;
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            for (int frame = 0; frame < 12; frame++) yield return null;
            var review = Object.FindFirstObjectByType<ParkVisualReview>(); var player = review.Player;
            Assert.That(review.View.orthographic, Is.False);
            LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 14.000 m");
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 1) });
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(review.CurrentArmLength, Is.EqualTo(14));
            LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 10.000 m");
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 1000) });
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(review.CurrentArmLength, Is.EqualTo(10));
            LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 15.000 m");
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, -1000) });
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(review.CurrentArmLength, Is.EqualTo(15));
            // Camera input remains usable without requiring native pointer locking in batch mode.
            string weaponBeforeOrbit = player.Weapons.State.Definition.id;
            float yawBeforeOrbit = review.ViewYaw;
            float heightBeforeOrbit = review.View.transform.position.y - player.transform.position.y;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            for (float elapsed = 0; elapsed < .35f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.That(Mathf.DeltaAngle(yawBeforeOrbit, review.ViewYaw), Is.GreaterThan(5));
            Assert.That(review.View.transform.position.y - player.transform.position.y, Is.EqualTo(heightBeforeOrbit).Within(.02f));
            Assert.That(Vector3.Distance(review.View.transform.position, player.transform.position + review.FollowOffset), Is.EqualTo(review.CurrentArmLength).Within(.001f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            for (float elapsed = 0; elapsed < 2; elapsed += Time.unscaledDeltaTime) yield return null;
            float settledYaw = review.ViewYaw;
            for (int frame = 0; frame < 12; frame++) yield return null;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(settledYaw, review.ViewYaw)), Is.LessThan(.05f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
            for (float elapsed = 0; elapsed < .35f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.That(Mathf.DeltaAngle(settledYaw, review.ViewYaw), Is.LessThan(-5));
            Assert.That(player.Weapons.State.Definition.id, Is.EqualTo(weaponBeforeOrbit));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            keyboard = null; mouse = null;
            if (originalInputSettings) InputSystem.settings = originalInputSettings;
            if (testInputSettings) Object.DestroyImmediate(testInputSettings);
            originalInputSettings = null; testInputSettings = null;
            Time.captureDeltaTime = 0;
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
