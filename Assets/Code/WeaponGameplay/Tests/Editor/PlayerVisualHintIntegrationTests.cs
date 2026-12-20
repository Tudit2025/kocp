using System.Collections;
using System.Collections.Generic;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Vision;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.WeaponGameplay.Samples;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class PlayerVisualHintIntegrationTests
    {
        [UnityTest]
        public IEnumerator ExistingDemoMigratesHealthAndFollowsViewVisibilityAndReset()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode();
            yield return null;
            var overlay = Object.FindFirstObjectByType<GunplayDemoOverlay>();
            Assert.That(overlay, Is.Not.Null, "The character demo overlay must remain in the running scene.");
            var demo = overlay.Demo; Assert.That(demo, Is.Not.Null); demo.KeyboardControls = false;
            foreach (var station in demo.Stations) station.Automatic = false;
            var system = overlay.VisualHints;
            Assert.That(system, Is.Not.Null);
            var health = system.GetComponent<PlayerHealthHint>();
            var vision = system.GetComponent<ScreenSpaceVisionHint>();
            var crosshair = system.GetComponent<PlayerCrosshairHint>();
            Assert.That(crosshair, Is.Not.Null);
            Assert.That(system.GetComponent<WeaponPlayerVisualSource>(), Is.Not.Null);
            Assert.That(vision.IsShowing, Is.True);
            Assert.That(health.AutomaticDraw, Is.False, "The existing overlay owns the layout, so there is only one label");
            Assert.That(health.Vitals.Value.Health, Is.EqualTo(demo.Player.Weapons.Combatant.Health));

            Assert.That(system.GetComponent<PlayerCombatHud>(), Is.Not.Null);
            Assert.That(system.GetComponent<PlayerVitalsRingHint>(), Is.Not.Null);
            Assert.That(overlay.ShowZones, Is.False);
            overlay.ShowZones = true; yield return null;
            var regions = new List<HitZoneDebugOverlay.Region>();
            Assert.That(overlay.HitZones.Observer, Is.SameAs(demo.Player.Weapons.Combatant));
            overlay.HitZones.CollectRegions(regions);
            // Avoid captured iterator locals across EnterPlayMode's domain reload.
            bool includesPracticeTarget = false;
            foreach (var region in regions)
            {
                includesPracticeTarget |= region.Target == demo.PracticeTargets[0];
                Assert.That(overlay.HitZones.IsEnemy(region.Target), Is.True);
            }
            Assert.That(includesPracticeTarget, Is.True);
            overlay.ShowZones = false; yield return null;
            overlay.HitZones.CollectRegions(regions); Assert.That(regions, Is.Empty);
            overlay.ShowZones = true; yield return null;

            demo.Player.Weapons.Combatant.ApplyDamage(400);
            yield return null; yield return null;
            Assert.That(health.Vitals.Value.Health, Is.EqualTo(demo.Player.Weapons.Combatant.Health));
            overlay.ResetCombat(); yield return null; yield return null;
            Assert.That(health.Vitals.Value.Health, Is.EqualTo(demo.Player.Weapons.Combatant.MaximumHealth));

            demo.SetView(1); yield return null; yield return null;
            Assert.That(vision.IsShowing, Is.False, "Only the controlled player view receives the vision overlay");
            Assert.That(crosshair.IsShowing, Is.False, "Observer views have no player crosshair");
            Assert.That(system.CurrentState.Value.FeetPosition, Is.EqualTo(demo.Observed.transform.position));
            if (demo.Observed.Combatant)
                Assert.That(health.Vitals.Value.Health, Is.EqualTo(demo.Observed.Combatant.Health));
            else Assert.That(health.Vitals.HasValue, Is.False);

            demo.SetView(0); demo.ShowInterface = false; yield return null; yield return null;
            Assert.That(health.Vitals.HasValue, Is.False);
            Assert.That(vision.IsShowing, Is.True, "Hiding the HUD must not reveal unseen enemies or remove distance fog");
            demo.ShowInterface = true; demo.SetView(0); yield return null; yield return null;
            Assert.That(health.Vitals.HasValue, Is.True);
            Assert.That(vision.IsShowing, Is.True);
            overlay.enabled = false; Assert.That(health.Vitals.HasValue, Is.False);
            overlay.HitZones.CollectRegions(regions); Assert.That(regions, Is.Empty);
            Assert.That(crosshair.IsShowing, Is.False);
            overlay.enabled = true; yield return null; yield return null;
            Assert.That(health.Vitals.HasValue, Is.True);
            Assert.That(overlay.GetComponentsInChildren<PlayerVisualHintSystem>().Length, Is.EqualTo(1));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
