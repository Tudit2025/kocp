using System.Collections.Generic;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class PlayerCrosshairTests
    {
        readonly List<Object> cleanup = new List<Object>();
        GameObject Create(string name) { var obj = new GameObject(name); cleanup.Add(obj); return obj; }
        [TearDown] public void Cleanup()
        { for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i]) Object.DestroyImmediate(cleanup[i]); cleanup.Clear(); }

        [Test]
        public void CrosshairExpandsWithSpreadWithoutMovingItsCentreAndHidesMissingData()
        {
            var hint = Create("Crosshair").AddComponent<PlayerCrosshairHint>();
            var point = new Vector2(320, 180);
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(point, 0)));
            float tight = hint.Radius;
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(point, .5f)));
            float medium = hint.Radius;
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(point, 1)));
            Assert.That(hint.Radius, Is.GreaterThan(medium)); Assert.That(medium, Is.GreaterThan(tight));
            Assert.That(hint.Crosshair.Value.ScreenPoint, Is.EqualTo(point));
            hint.Present(new PlayerVisualState(Vector3.zero)); Assert.That(hint.IsShowing, Is.False);
            hint.Present(new PlayerVisualState(Vector3.zero, false, crosshair: new PlayerCrosshairState(point, 1)));
            Assert.That(hint.IsShowing, Is.False);
        }

        [TestCase(float.NaN)][TestCase(float.PositiveInfinity)][TestCase(-.1f)][TestCase(1.1f)]
        public void InvalidSpreadDoesNotReachRendering(float spread)
        {
            var hint = Create("Crosshair").AddComponent<PlayerCrosshairHint>();
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(Vector2.zero, spread)));
            Assert.That(hint.IsShowing, Is.False);
        }

        WeaponPlayerVisualSource Source()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");
            var actor = Object.Instantiate(prefab); cleanup.Add(actor);
            var weapons = actor.GetComponent<GameWeaponController>(); weapons.Initialize();
            if (weapons.Combatant) weapons.Combatant.ResetTarget();
            weapons.SetCommand(false, false, false, new Vector3(0, 1, 5));
            var camera = Create("Crosshair camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 3, -10); camera.transform.LookAt(weapons.EffectiveAimPoint);
            var source = Create("Weapon visual source").AddComponent<WeaponPlayerVisualSource>();
            source.Weapons = weapons; source.ViewCamera = camera;
            return source;
        }

        [Test]
        public void ActualWeaponBloomRecoversAndSwitchesWithoutMutatingGameplay()
        {
            var source = Source(); var weapons = source.Weapons; var state = weapons.State;
            int rounds = state.Rounds; float tuning = state.Definition.bloomPerShot;
            Assert.That(source.TryGetVisualState(out var tight), Is.True);
            Assert.That(tight.Crosshair.Value.Spread, Is.EqualTo(1 - state.Definition.unaimedAccuracyMultiplier).Within(.00001f));
            state.AddGunplayImpulse(Vector3.up);
            source.TryGetVisualState(out var expanded);
            Assert.That(expanded.Crosshair.Value.Spread, Is.GreaterThan(tight.Crosshair.Value.Spread));
            Assert.That(Vector2.Distance(expanded.Crosshair.Value.ScreenPoint,
                source.ViewCamera.WorldToScreenPoint(weapons.EffectiveAimPoint)), Is.LessThan(.001f));
            state.RecoverGunplay(.1f); source.TryGetVisualState(out var recovering);
            Assert.That(recovering.Crosshair.Value.Spread, Is.LessThan(expanded.Crosshair.Value.Spread));
            weapons.RequestEquip((weapons.CurrentIndex + 1) % weapons.Catalog.weapons.Length);
            source.TryGetVisualState(out var switched);
            Assert.That(switched.Crosshair.Value.Spread, Is.EqualTo(1 - weapons.State.Definition.unaimedAccuracyMultiplier).Within(.00001f));
            Assert.That(state.Rounds, Is.EqualTo(rounds)); Assert.That(state.Definition.bloomPerShot, Is.EqualTo(tuning));
        }

        [Test]
        public void CrosshairTightensDuringAimRecoveryAndWidensImmediatelyWhenAimIsReleased()
        {
            var source = Source(); var weapons = source.Weapons;
            source.TryGetVisualState(out var low);
            weapons.SetCommand(false, false, false, weapons.InputAimPoint, aiming: true);
            source.TryGetVisualState(out var initial);
            Assert.That(initial.Crosshair.Value.Spread, Is.EqualTo(low.Crosshair.Value.Spread));
            weapons.Tick(.25f); source.TryGetVisualState(out var partial);
            Assert.That(partial.Crosshair.Value.Spread, Is.LessThan(initial.Crosshair.Value.Spread).And.GreaterThan(0));
            weapons.Tick(2); source.TryGetVisualState(out var aimed);
            Assert.That(aimed.Crosshair.Value.Spread, Is.EqualTo(0).Within(.00001f));
            weapons.SetCommand(false, false, false, weapons.InputAimPoint);
            source.TryGetVisualState(out var released);
            Assert.That(released.Crosshair.Value.Spread, Is.EqualTo(low.Crosshair.Value.Spread).Within(.00001f));
        }

        [Test]
        public void HolsterReloadDeathCameraAndHostVisibilityHideTheCrosshair()
        {
            var source = Source(); var weapons = source.Weapons;
            source.TryGetVisualState(out var visible); Assert.That(visible.Crosshair.HasValue, Is.True);
            source.ShowCrosshair = false; source.TryGetVisualState(out var hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            source.ShowCrosshair = true;
            weapons.ToggleHolster(); source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            weapons.ToggleHolster(); weapons.State.TryFire(0, true); weapons.RequestReload();
            source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            weapons.CancelReload();
            source.ViewCamera.enabled = false; source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            source.ViewCamera.enabled = true;
            weapons.Combatant.ApplyDamage(100000); source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            weapons.Combatant.ResetTarget(); source.TryGetVisualState(out visible); Assert.That(visible.Crosshair.HasValue, Is.True);
            source.ViewCamera.transform.Rotate(0, 180, 0); source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
        }
    }
}
