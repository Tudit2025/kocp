using System.Collections;
using Kocp.PlayerControl;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Tests
{
    public sealed class ParkCombatHudTests
    {
        Keyboard keyboard;
        Mouse mouse;
        InputSettings originalSettings, settings;
        sealed class TestPointer : IPlayerPointerCapture
        {
            public bool IsCaptured { get; private set; }
            public void Capture() => IsCaptured = true;
            public void Release() => IsCaptured = false;
        }

        [UnityTest]
        public IEnumerator HudTracksGameplayAndWeaponKeysPreserveFollowCamera()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            originalSettings = InputSystem.settings;
            settings = Object.Instantiate(originalSettings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            InputSystem.settings = settings;
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            for (int frame = 0; frame < 12; frame++) yield return null;
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var player = review.Player; var weapons = player.Weapons; var hud = review.CombatHud;
            foreach (var other in Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None))
                if (other != weapons) other.FireAuthorization = () => false;
            Assert.That(review.ShowHelp, Is.False);
            Assert.That(hud.HasActor, Is.True);
            Assert.That(hud.SkillDetailsVisible, Is.False);
            Assert.That(hud.Vitals.Value.Health, Is.EqualTo(weapons.Combatant.Health));
            Assert.That(hud.Vitals.Value.Armor, Is.EqualTo(weapons.Combatant.Armor));
            var enemyMarker = review.VisualHints.GetComponent<Kocp.PlayerVisualHints.Combat.EnemyMarkerHint>();
            Assert.That(enemyMarker, Is.Not.Null);
            Assert.That(enemyMarker.Observer, Is.EqualTo(weapons.Combatant));
            Assert.That(enemyMarker.ViewCamera, Is.EqualTo(review.View));
            Assert.That(enemyMarker.Visibility, Is.EqualTo(review.VisualHints.GetComponent<Kocp.PlayerVisualHints.Combat.CombatVisionPresentation>()));
            Assert.That(enemyMarker.IsShowing, Is.True);
            foreach (var definition in weapons.Catalog.weapons)
            {
                var icon = Resources.Load<Texture2D>("CombatHud/Weapons/" + definition.id);
                Assert.That(icon, Is.Not.Null, definition.id + " must have a HUD icon");
                Assert.That(icon.width, Is.EqualTo(512)); Assert.That(icon.height, Is.EqualTo(256));
            }
            player.ReleasePointer(); player.PointerCapture = new TestPointer();
            player.SendMessage("OnApplicationFocus", true); Assert.That(player.CapturePointer(), Is.True);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
            for (int frame = 0; frame < 45; frame++) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
            Assert.That(weapons.State.Definition.id, Is.EqualTo("m9a3"));
            Assert.That(hud.EquippedWeapon.Id, Is.EqualTo("m9a3"));
            Assert.That(hud.EquippedWeapon.Capacity, Is.EqualTo(weapons.State.Definition.capacity));
            Assert.That(hud.DockRect.center.x * hud.Scale, Is.EqualTo(Screen.width * .5f).Within(.01f));
            Assert.That(hud.RemainingSeconds, Is.InRange(0, 1500));
            Assert.That(hud.Heading, Is.EqualTo(review.View.transform.eulerAngles.y).Within(.01f));
            Assert.That(hud.Slot(1).Selected, Is.True);
            Assert.That(review.FollowPlayer, Is.True, "Weapon keys must not change camera presets");

            int before = weapons.State.Rounds;
            Assert.That(weapons.State.TryFire(100, true), Is.True);
            yield return null; yield return null;
            Assert.That(hud.EquippedWeapon.Rounds, Is.EqualTo(before - 1));
            Assert.That(hud.Slot(1).Rounds, Is.EqualTo(before - 1));
            Assert.That(weapons.RequestReload(), Is.True);
            yield return null; yield return null;
            Assert.That(hud.WeaponStatus, Is.EqualTo("换弹中"));
            for (int frame = 0; frame < 300 && weapons.IsReloading; frame++) yield return null;
            yield return null;
            Assert.That(weapons.IsReloading, Is.False);
            Assert.That(hud.EquippedWeapon.Rounds, Is.EqualTo(weapons.State.Rounds));
            Assert.That(hud.EquippedWeapon.Reserve, Is.EqualTo(weapons.State.Reserve));

            player.ReleasePointer();
            var dock = hud.DockRect;
            Vector2 screen = new Vector2((dock.x + 45) * hud.Scale, Screen.height - dock.center.y * hud.Scale);
            Assert.That(hud.ContainsScreenPoint(screen), Is.True);
            int shots = weapons.State.ShotCount;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, buttons = 1 });
            for (int frame = 0; frame < 4; frame++) yield return null;
            Assert.That(player.ExternalPointerOverUI, Is.True);
            Assert.That(player.PointerCaptured, Is.False, "HUD clicks must not capture the pointer");
            Assert.That(weapons.State.ShotCount, Is.EqualTo(shots));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }); yield return null;
            review.CombatHudAdapter.SelectSlot(2);
            for (int frame = 0; frame < 45; frame++) yield return null;
            Assert.That(hud.EquippedWeapon.Id, Is.EqualTo("chinalake"));
            review.enabled = false; yield return null;
            Assert.That(hud.HasActor, Is.False);
            Assert.That(enemyMarker.IsShowing, Is.False);
            Assert.That(hud.ContainsScreenPoint(screen), Is.False);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (originalSettings) InputSystem.settings = originalSettings;
            if (settings) Object.DestroyImmediate(settings);
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
