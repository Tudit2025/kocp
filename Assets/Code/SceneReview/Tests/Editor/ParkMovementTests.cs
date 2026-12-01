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
            Assert.That(review.GrassField.TuftCount, Is.GreaterThan(12000));
            Assert.That(review.GrassField.Patches.Select(p=>p.Mesh).Distinct().Count(), Is.EqualTo(5));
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
                Assert.That(Mathf.DeltaAngle(review.View.transform.eulerAngles.x, 55), Is.EqualTo(0).Within(.001));
                Assert.That(Vector3.Distance(review.View.transform.position + review.View.transform.forward * 34, review.ViewTargets[i]), Is.LessThan(.001));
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
            InputSystem.settings = testInputSettings;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width*.6f, Screen.height*.6f) });
            for (int i = 0; i < 12; i++) yield return null;
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var player = review.Player;
            Assert.That(player, Is.Not.Null);
            Assert.That(review.VisualHints, Is.Not.Null);
            var ringHint = review.VisualHints.GetComponent<PlayerSelectionRingHint>();
            var healthHint = review.VisualHints.GetComponent<PlayerHealthHint>();
            var visionHint = review.VisualHints.GetComponent<ScreenSpaceVisionHint>();
            Assert.That(visionHint.IsShowing, Is.True);
            Assert.That(visionHint.ViewCamera, Is.SameAs(review.View));
            Assert.That(visionHint.IgnoreRoot, Is.SameAs(player.transform));
            Assert.That(ringHint.Marker, Is.SameAs(review.SelectionMarker));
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
            Vector3 actorStart = player.transform.position, ringStart = review.SelectionMarker.position, dotsStart = review.PlayerActionPoints.position;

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
                Assert.That(Vector3.Distance(review.SelectionMarker.position-ringStart, moved), Is.LessThan(.03f), "Selection follows the player");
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
            Assert.That(review.GrassField.TuftCount, Is.GreaterThan(12000));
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
            Assert.That(review.SelectionMarker.gameObject.activeSelf, Is.True);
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
            for(int frame=0;frame<20;frame++) yield return null;
            Assert.That(player.Weapons.State.ShotCount,Is.GreaterThan(0),"Scene player can fire through the real mouse input");
            var accuracy = player.Weapons.State;
            Assert.That(accuracy.AccuracyState, Is.EqualTo(WeaponAccuracyState.Unaimed), "Left mouse raises the weapon without granting aimed accuracy");
            Vector2 cursor = new Vector2(Screen.width*.25f, Screen.height*.5f);
            InputSystem.QueueStateEvent(mouse,new MouseState {position=cursor,buttons=2});
            yield return null; yield return null;
            Assert.That(accuracy.AccuracyState, Is.EqualTo(WeaponAccuracyState.Aimed));
            Assert.That(accuracy.Accuracy, Is.LessThan(accuracy.Definition.baseAccuracy), "Right mouse starts recovery instead of snapping to full accuracy");
            for(int frame=0;frame<150;frame++) yield return null;
            Assert.That(accuracy.Accuracy, Is.EqualTo(accuracy.Definition.baseAccuracy).Within(.00001f));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return null; yield return null;
            Assert.That(accuracy.AccuracyState, Is.EqualTo(WeaponAccuracyState.Unaimed), "Walking keeps the lower baseline even with right mouse held");
            Assert.That(accuracy.Accuracy, Is.EqualTo(accuracy.Definition.baseAccuracy*accuracy.Definition.unaimedAccuracyMultiplier).Within(.00001f));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            for(int frame=0;frame<90;frame++) yield return null;
            Assert.That(accuracy.Accuracy, Is.EqualTo(accuracy.Definition.baseAccuracy).Within(.00001f));
            InputSystem.QueueStateEvent(mouse,new MouseState {position=cursor});
            yield return null; yield return null;
            Assert.That(accuracy.Accuracy, Is.EqualTo(accuracy.Definition.baseAccuracy*accuracy.Definition.unaimedAccuracyMultiplier).Within(.00001f));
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
