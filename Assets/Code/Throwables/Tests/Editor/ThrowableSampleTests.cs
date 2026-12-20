using System.Collections;
using System.Linq;
using Kocp.Throwables.Samples;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Trajectory;
using Kocp.PlayerVisualHints.Throwables;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kocp.Throwables.Tests
{
    public sealed class ThrowableSampleTests
    {
        sealed class Spawner : IThrowableSpawner
        {
            public int Count;
            public ThrowLaunch Last;
            public bool TrySpawn(ThrowLaunch launch) { Count++; Last = launch; return true; }
        }

        [UnityTest]
        public IEnumerator MousePressStartsAnimationAndHoldingOrReleasingDoesNotRepeat()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>().SetThrowMode(true);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60; Time.timeScale = 1;
            yield return null;
            var input = Object.FindFirstObjectByType<ThrowableSampleInput>();
            var visualHints = input.GetComponent<PlayerVisualHintSystem>();
            var throwHint = input.GetComponent<PlayerThrowPreviewHint>();
            input.Launcher.AutomaticTick = false;
            input.AnimatedThrow.Animation.AutomaticEvaluation = false;
            var spawner = new Spawner(); input.Launcher.BindSpawner(spawner);
            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditorInput = settings.editorInputBehaviorInPlayMode;
            var previousUpdateMode = settings.updateMode;
            // Batchmode has no focused Game View; deliver the virtual devices to the running game.
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            void Step(MouseState? next = null)
            {
                if (next.HasValue) InputSystem.QueueStateEvent(mouse, next.Value);
                InputSystem.Update();
                input.SendMessage("Update");
                input.Launcher.Tick(1f / 60);
                input.AnimatedThrow.Animation.Evaluate(input.ReadAnimationState(),1f/60);
                visualHints.Tick();
            }
            try
            {
                // Batch mode has no focused Game view; explicitly focus the synthetic input adapter too.
                input.SendMessage("OnApplicationFocus", true);
                var state = new MouseState { position = new Vector2(Screen.width * .75f, Screen.height * .4f) };
                Step(state);
                Assert.That(input.TryGetThrowAim(out _), Is.True, "Synthetic input supplies an available aim");
                Assert.That(throwHint.IsShowing, Is.True, "ReleaseBlocked=" + throwHint.Model.ReleaseBlocked);
                Assert.That(throwHint.Model.HasImpact, Is.True);
                Assert.That(throwHint.Landing.enabled, Is.True);
                Step(new MouseState { position = new Vector2(40, Screen.height - 40) });
                Assert.That(throwHint.IsShowing, Is.False, "HUD hover hides the curve");
                Assert.That(throwHint.Landing.enabled, Is.False);
                Step(state);
                input.SendMessage("OnApplicationFocus", false); Step(state);
                Assert.That(throwHint.IsShowing, Is.False, "Focus loss hides the preview");
                input.SendMessage("OnApplicationFocus", true); Step(state);
                Assert.That(throwHint.IsShowing, Is.True);
                input.ControlsEnabled = false; Step(state); Assert.That(throwHint.IsShowing, Is.False);
                input.ControlsEnabled = true; Step(state); Assert.That(throwHint.IsShowing, Is.True);
                input.enabled = false; visualHints.Tick(); Assert.That(throwHint.IsShowing, Is.False);
                input.enabled = true; Step(state); Assert.That(throwHint.IsShowing, Is.True);
                Step(state.WithButton(MouseButton.Left));
                Assert.That(throwHint.IsShowing, Is.False, "Windup hides both preview renderers");
                Assert.That(throwHint.Landing.enabled, Is.False);
                Assert.That(mouse.leftButton.isPressed, Is.True);
                Assert.That(spawner.Count, Is.Zero, "Windup precedes projectile release.");
                Assert.That(input.AnimatedThrow.Busy, Is.True);
                for (int i = 0; i < 35; i++) Step();
                Assert.That(spawner.Count, Is.EqualTo(1), "Spawn must occur while the button is still down.");
                Assert.That(Vector3.ProjectOnPlane(spawner.Last.Velocity, Vector3.up).magnitude,
                    Is.EqualTo(input.Launcher.Definition.ThrowSpeed).Within(.001f));
                for (int i = 0; i < 40; i++) Step();
                Assert.That(input.Launcher.Session.CanThrow, Is.True);
                Assert.That(throwHint.IsShowing, Is.True, "Preview resumes after recovery and cooldown");
                Assert.That(spawner.Count, Is.EqualTo(1), "Holding through cooldown must not repeat.");
                Step(state.WithButton(MouseButton.Left, false));
                Assert.That(spawner.Count, Is.EqualTo(1), "Releasing must not throw.");
                Step(state.WithButton(MouseButton.Left));
                Assert.That(spawner.Count, Is.EqualTo(1));
                for (int i = 0; i < 35; i++) Step();
                Assert.That(spawner.Count, Is.EqualTo(2));
            }
            finally
            {
                if (mouse.added) InputSystem.RemoveDevice(mouse);
                if (keyboard.added) InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditorInput;
                settings.updateMode = previousUpdateMode;
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PlayerCommandsProduceFlyingProjectileThenFuseDamageAndCleanup()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>().SetThrowMode(true);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60; Time.timeScale = 1;
            yield return null;
            yield return VerifyProjectileLifecycle();
            yield return new ExitPlayMode();
        }

        // Create the release-event closure after EnterPlayMode's domain reload.
        // Unity serializes the outer test iterator across that boundary, but not its closure object.
        static IEnumerator VerifyProjectileLifecycle()
        {
            var input = Object.FindFirstObjectByType<ThrowableSampleInput>();
            Assert.That(input, Is.Not.Null, "Sample input survives entering Play Mode");
            input.enabled = false;
            var launcher = input.Launcher;
            Assert.That(launcher, Is.Not.Null, "Sample launcher is assigned");
            Assert.That(input.AnimatedThrow, Is.Not.Null, "Sample animation adapter is assigned");
            input.AnimatedThrow.Initialize();
            Assert.That(launcher.Session, Is.Not.Null, "Adapter initializes the assigned launcher session");
            int initialCount = launcher.Session.Remaining;
            ThrowableProjectile projectile = null;
            launcher.Released += release =>
            {
                projectile = Object.FindFirstObjectByType<ThrowableProjectile>();
                Assert.That(projectile.GetComponent<Rigidbody>().linearVelocity, Is.EqualTo(release.Velocity));
            };
            Assert.That(input.AnimatedThrow.TryThrow(Vector3.forward), Is.True);
            for (int i = 0; i < 60 && !projectile; i++) yield return null;
            Assert.That(projectile, Is.Not.Null);
            Assert.That(projectile.Owner, Is.EqualTo(input.gameObject));
            Assert.That(launcher.Session.Remaining, Is.EqualTo(initialCount - 1));
            Vector3 before = projectile.transform.position;
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(projectile.transform.position.z, Is.GreaterThan(before.z + .5f));
            // Use a nearby receiver to check the real FixedUpdate fuse/physics chain independently of aim.
            var targetObject = new GameObject("Runtime receiver");
            var target = targetObject.AddComponent<ThrowableSampleTarget>();
            targetObject.AddComponent<SphereCollider>().radius = .3f;
            targetObject.transform.position = projectile.transform.position + Vector3.right;
            projectile.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
            projectile.Tick(projectile.RemainingFuse - .04f);
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(projectile, Is.Not.Null, "Detonated throwables remain in the bounded pool");
            Assert.That(projectile.gameObject.activeSelf, Is.False);
            Assert.That(projectile.Armed, Is.False);
            Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(target.Health, Is.LessThan(target.MaximumHealth));
            Assert.That(launcher.Session.Remaining, Is.EqualTo(initialCount - 1));
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            Time.captureDeltaTime = 0; Time.timeScale = 1;
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        [Test]
        public void GeneratedSceneHasPlayableInputTargetsAndCompletePrefabReferences()
        {
            const string root = "Assets/Game/Throwables/";
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/Player_ThrowableSample.prefab");
            Assert.That(player, Is.Not.Null);
            var launcher = player.GetComponent<ThrowableLauncher>();
            Assert.That(launcher.Owner, Is.EqualTo(player)); Assert.That(launcher.ReleasePoint, Is.Not.Null);
            Assert.That(launcher.Definition, Is.Not.Null); launcher.Definition.Validate();
            var spawner = launcher.SpawnProvider as RigidbodyThrowableSpawner;
            Assert.That(spawner, Is.Not.Null); Assert.That(spawner.Prefab, Is.Not.Null);
            Assert.That(spawner.Prefab.GetComponent<RadialDamageEffect>(), Is.Null, "The shared payload adapter owns damage.");
            Assert.That(spawner.Prefab.Profile.Payload, Is.Not.Null);
            Assert.That(spawner.Prefab.Profile, Is.Not.Null);
            Assert.That(spawner.Prefab.Profile.ExplosionPrefab, Is.Not.Null);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity", OpenSceneMode.Single);
            Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>().SetThrowMode(true);
            try
            {
                var input = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ThrowableSampleInput>()).Single();
                Assert.That(input.ViewCamera, Is.Not.Null);
                var visualHints = input.GetComponent<PlayerVisualHintSystem>();
                var preview = input.GetComponent<PlayerThrowPreviewHint>();
                Assert.That(visualHints.SourceComponent, Is.SameAs(input.GetComponent<ThrowablePlayerVisualSource>()));
                Assert.That(visualHints.HintComponents, Does.Contain(preview));
                Assert.That(preview.SharedMaterial, Is.Not.Null);
                Assert.That(preview.IgnoreRoot, Is.SameAs(input.transform));
                Assert.That(input.GetComponentsInChildren<LineRenderer>(true), Is.Empty, "Preview renderers are owned by the hint at runtime; no legacy trajectory child remains");
                Assert.That(typeof(ThrowableSampleInput).GetField("Trajectory"), Is.Null);
                Assert.That(input.Targets.Length, Is.EqualTo(3)); Assert.That(input.Targets.All(t => t), Is.True);
                Assert.That(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Any(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0), Is.False);
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }
    }
}
