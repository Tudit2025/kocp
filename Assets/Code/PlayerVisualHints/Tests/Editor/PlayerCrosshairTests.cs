using System.Collections.Generic;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.WeaponGameplay;
using Kocp.Combat;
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

        [Test]
        public void WaitingFollowsReloadRecoverySwitchAndVisibilityWithoutChangingTargetDot()
        {
            var source = Source(); var weapons = source.Weapons;
            var hint = Create("Waiting crosshair").AddComponent<PlayerCrosshairHint>();
            weapons.State.TryFire(0, true); Assert.That(weapons.RequestReload(), Is.True);
            source.TryGetVisualState(out var state); hint.Present(state);
            Assert.That(hint.IsWaiting, Is.True); Assert.That(hint.IsSpreadVisible, Is.False);
            weapons.CancelReload(); source.TryGetVisualState(out state); hint.Present(state);
            Assert.That(hint.IsWaiting, Is.True, "Hand recovery still blocks actions");
            var input = new Kocp.ProceduralAnimation.AnimationInput { Grounded = true, Weapon = 1, AimPoint = weapons.InputAimPoint };
            for (int i = 0; i < 20; i++) weapons.Animation.Evaluate(input, 1f / 60);
            source.TryGetVisualState(out state); hint.Present(state); Assert.That(hint.IsWaiting, Is.False);
            weapons.RequestEquip((weapons.CurrentIndex + 1) % weapons.Runtime.Count);
            source.TryGetVisualState(out state); hint.Present(state); Assert.That(hint.IsWaiting, Is.True);
            weapons.Tick(.2f); source.TryGetVisualState(out state); hint.Present(state);
            Assert.That(hint.IsWaiting, Is.True, "Raising the new weapon is still busy");
            weapons.Tick(1); source.TryGetVisualState(out state); hint.Present(state);
            Assert.That(hint.IsWaiting, Is.False); Assert.That(hint.IsSpreadVisible, Is.True);
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(Vector2.one, 1, PlayerCrosshairTarget.Enemy, busy: true)));
            Assert.That(hint.DotColor, Is.EqualTo(Color.red)); Assert.That(hint.IsSpreadVisible, Is.False);
            hint.Hide(); Assert.That(hint.IsWaiting, Is.False);
            weapons.enabled = false; source.TryGetVisualState(out state); hint.Present(state);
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
        public void OrthographicRingUsesDistanceFromMuzzleAndCameraScaleWithoutPixelClamps()
        {
            var source = Source();
            var camera = source.ViewCamera;
            var weapons = source.Weapons;
            camera.orthographic = true;
            camera.rect = new Rect(.1f, .1f, .8f, .8f);
            camera.orthographicSize = 5;
            var muzzle = weapons.MuzzlePosition;
            camera.transform.SetPositionAndRotation(muzzle + Vector3.up * 20, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            foreach (float distance in new[] { 1f, 4f, 20f })
            {
                var aim = muzzle + Vector3.forward * distance;
                camera.transform.position = aim + Vector3.up * 20;
                weapons.SetCommand(false, false, false, aim);
                source.TryGetVisualState(out var state);
                var ring = state.Crosshair.Value;
                Assert.That(ring.SpreadHalfAngleDegrees, Is.EqualTo(3.52f).Within(.00001f));
                float radius = distance * Mathf.Tan(3.52f * Mathf.Deg2Rad) * camera.pixelHeight / (2 * camera.orthographicSize);
                Assert.That(ring.RadiusPixels.Value, Is.EqualTo(radius).Within(.01f));
                camera.orthographicSize *= 2;
                source.TryGetVisualState(out var zoomed);
                Assert.That(zoomed.Crosshair.Value.RadiusPixels.Value, Is.EqualTo(radius * .5f).Within(.01f));
                camera.orthographicSize = 5;
            }
        }

        [TestCase(30f)][TestCase(75f)]
        public void PerspectiveRingMatchesConeAtAimDepthAndIncludesShotgunFan(float fov)
        {
            var source = Source();
            var camera = source.ViewCamera;
            var weapons = source.Weapons;
            camera.orthographic = false;
            camera.rect = new Rect(.1f, .1f, .8f, .8f);
            camera.fieldOfView = fov;
            foreach (string id in new[] { "hka", "bm4" })
            {
                weapons.RequestEquip(System.Array.FindIndex(weapons.Catalog.weapons, d => d.id == id)); weapons.Tick(1);
                var muzzle = weapons.MuzzlePosition;
                camera.transform.SetPositionAndRotation(muzzle - Vector3.forward * 5, Quaternion.identity);
                foreach (float distance in new[] { 5f, 25f })
                {
                    var aim = muzzle + Vector3.forward * distance;
                    weapons.SetCommand(false, false, false, aim, aiming: true);
                    weapons.Tick(10);
                    source.TryGetVisualState(out var state);
                    var ring = state.Crosshair.Value;
                    Assert.That(ring.SpreadHalfAngleDegrees, Is.EqualTo(.88f).Within(.00001f));
                    float outerAngle = .88f + (id == "bm4" ? 9 : 0);
                    float width = distance * Mathf.Tan(outerAngle * Mathf.Deg2Rad);
                    float pixels = width * camera.pixelHeight * .5f / ((distance + 5) * Mathf.Tan(fov * .5f * Mathf.Deg2Rad));
                    Assert.That(ring.RadiusPixels.Value, Is.EqualTo(pixels).Within(.02f), id);
                }
            }
        }

        [Test]
        public void ActualWeaponBloomRecoversAndSwitchesWithoutMutatingGameplay()
        {
            var source = Source(); var weapons = source.Weapons; var state = weapons.State;
            int rounds = state.Rounds; float tuning = state.Definition.bloomPerShotDegrees;
            Assert.That(source.TryGetVisualState(out var tight), Is.True);
            Assert.That(tight.Crosshair.Value.Spread, Is.EqualTo(state.Definition.SpreadFraction(state.Definition.unaimedHalfAngleDegrees)).Within(.00001f));
            state.AddGunplayImpulse(Vector3.up);
            source.TryGetVisualState(out var expanded);
            Assert.That(expanded.Crosshair.Value.Spread, Is.GreaterThan(tight.Crosshair.Value.Spread));
            Assert.That(Vector2.Distance(expanded.Crosshair.Value.ScreenPoint,
                source.ViewCamera.WorldToScreenPoint(weapons.EffectiveAimPoint)), Is.LessThan(.001f));
            state.RecoverGunplay(.1f); source.TryGetVisualState(out var recovering);
            Assert.That(recovering.Crosshair.Value.Spread, Is.LessThan(expanded.Crosshair.Value.Spread));
            weapons.RequestEquip((weapons.CurrentIndex + 1) % weapons.Catalog.weapons.Length); weapons.Tick(1);
            source.TryGetVisualState(out var switched);
            Assert.That(switched.Crosshair.Value.Spread, Is.EqualTo(weapons.State.Definition.SpreadFraction(weapons.State.Definition.unaimedHalfAngleDegrees)).Within(.00001f));
            Assert.That(state.Rounds, Is.EqualTo(rounds)); Assert.That(state.Definition.bloomPerShotDegrees, Is.EqualTo(tuning));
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
        public void ReloadKeepsDotWhileHolsterDeathCameraAndHostVisibilityHideTheCrosshair()
        {
            var source = Source(); var weapons = source.Weapons;
            source.TryGetVisualState(out var visible); Assert.That(visible.Crosshair.HasValue, Is.True);
            source.ShowCrosshair = false; source.TryGetVisualState(out var hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            source.ShowCrosshair = true;
            weapons.ToggleHolster(); source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            weapons.ToggleHolster(); weapons.State.TryFire(0, true); weapons.RequestReload();
            source.TryGetVisualState(out var reloading);
            Assert.That(weapons.IsReloading, Is.True);
            Assert.That(reloading.Crosshair.HasValue, Is.True); Assert.That(reloading.Crosshair.Value.DotOnly, Is.True);
            weapons.CancelReload();
            source.ViewCamera.enabled = false; source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            source.ViewCamera.enabled = true;
            weapons.Combatant.ApplyDamage(100000); source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
            weapons.Combatant.ResetTarget(); source.TryGetVisualState(out visible); Assert.That(visible.Crosshair.HasValue, Is.True);
            source.ViewCamera.transform.Rotate(0, 180, 0); source.TryGetVisualState(out hidden); Assert.That(hidden.Crosshair.HasValue, Is.False);
        }

        [Test]
        public void SprintAndReloadKeepMovingTargetDotAndRestoreSpreadAfterwards()
        {
            var source = Source(); var weapons = source.Weapons;
            var hint = Create("Dot-only crosshair").AddComponent<PlayerCrosshairHint>();
            weapons.SetCommand(false, false, true, weapons.InputAimPoint);
            source.TryGetVisualState(out var sprinting); hint.Present(sprinting);
            Assert.That(weapons.IsSprinting, Is.True);
            Assert.That(hint.IsShowing, Is.True); Assert.That(hint.IsSpreadVisible, Is.False);
            Vector2 oldPoint = hint.Crosshair.Value.ScreenPoint;
            weapons.SetCommand(false, false, true, weapons.InputAimPoint + Vector3.right);
            source.TryGetVisualState(out sprinting); hint.Present(sprinting);
            Assert.That(Vector2.Distance(oldPoint, hint.Crosshair.Value.ScreenPoint), Is.GreaterThan(1));
            Assert.That(hint.IsSpreadVisible, Is.False);
            weapons.SetCommand(false, false, false, weapons.InputAimPoint);
            source.TryGetVisualState(out var standing); hint.Present(standing);
            Assert.That(hint.IsSpreadVisible, Is.True);
            weapons.State.TryFire(0, true); Assert.That(weapons.RequestReload(), Is.True);
            weapons.Runtime.SetAimPoint(weapons.InputAimPoint + Vector3.up);
            source.TryGetVisualState(out var reloading); hint.Present(reloading);
            Assert.That(hint.IsShowing, Is.True); Assert.That(hint.IsSpreadVisible, Is.False);
            Assert.That(Vector2.Distance(hint.Crosshair.Value.ScreenPoint, source.ViewCamera.WorldToScreenPoint(weapons.InputAimPoint)), Is.LessThan(.001f));
            weapons.Tick(30);
            for (int i = 0; i < 20; i++) weapons.Animation.Evaluate(new Kocp.ProceduralAnimation.AnimationInput
                { Grounded = true, Weapon = 1, AimPoint = weapons.InputAimPoint }, 1f / 60);
            source.TryGetVisualState(out var complete); hint.Present(complete);
            Assert.That(weapons.IsReloading, Is.False); Assert.That(hint.IsSpreadVisible, Is.True);
            foreach (var target in new[] { PlayerCrosshairTarget.Enemy, PlayerCrosshairTarget.Friendly, PlayerCrosshairTarget.Other })
            {
                hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(oldPoint, 1, target, dotOnly: true)));
                Assert.That(hint.IsShowing, Is.True); Assert.That(hint.IsSpreadVisible, Is.False);
                Assert.That(hint.DotColor, Is.EqualTo(target == PlayerCrosshairTarget.Enemy ? Color.red : target == PlayerCrosshairTarget.Friendly ? Color.green : Color.white));
            }
        }

        [Test]
        public void CentreDotUsesFirstVisibleTargetsTeamAndDoesNotRecognizeThroughCover()
        {
            var source = Source(); source.Weapons.HitMask = 1 << 31;
            source.Weapons.gameObject.AddComponent<CombatAffiliation>().Team = 0;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(body); body.layer = 31;
            body.transform.position = source.Weapons.EffectiveAimPoint;
            var target = body.AddComponent<DamageableTarget>(); var team = body.AddComponent<CombatAffiliation>(); team.Team = 1;
            target.ResetTarget();
            Physics.SyncTransforms(); source.TryGetVisualState(out var state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Enemy));
            source.TargetVisibility = _ => false; source.TryGetVisualState(out state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Other), "Unrecognized targets cannot reveal their team");
            source.TargetVisibility = null;
            team.Team = 0; source.TryGetVisualState(out state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Friendly));
            team.Team = -1; source.TryGetVisualState(out state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Other));
            team.Team = 1;
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(cover); cover.layer = 31;
            cover.transform.position = Vector3.Lerp(source.ViewCamera.transform.position, body.transform.position, .5f);
            Physics.SyncTransforms(); source.TryGetVisualState(out state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Other));
            cover.GetComponent<Collider>().isTrigger = true; Physics.SyncTransforms(); source.TryGetVisualState(out state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Enemy));
            target.ApplyDamage(10000); source.TryGetVisualState(out state);
            Assert.That(state.Crosshair.Value.Target, Is.EqualTo(PlayerCrosshairTarget.Other));
        }

        [Test]
        public void DotColorIsIndependentOfAccuracyAndSuppressionAlsoReducesDisplayedAccuracy()
        {
            var hint = Create("Colour crosshair").AddComponent<PlayerCrosshairHint>();
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(Vector2.zero, 0, PlayerCrosshairTarget.Enemy)));
            Assert.That(hint.LineColor, Is.EqualTo(Color.white)); Assert.That(hint.DotColor, Is.EqualTo(Color.red));
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(Vector2.zero, 1, PlayerCrosshairTarget.Friendly)));
            Assert.That(hint.LineColor, Is.EqualTo(Color.red)); Assert.That(hint.DotColor, Is.EqualTo(Color.green));
            hint.Present(new PlayerVisualState(Vector3.zero, crosshair: new PlayerCrosshairState(Vector2.zero, .5f)));
            Assert.That(hint.LineColor.g, Is.EqualTo(.5f)); Assert.That(hint.DotColor, Is.EqualTo(Color.white));
            var source = Source(); var weapons = source.Weapons;
            weapons.SetCommand(false, false, false, weapons.InputAimPoint, aiming: true); weapons.Tick(10);
            weapons.Combatant.ApplySuppression(1, .7f); source.TryGetVisualState(out var state);
            Assert.That(state.Crosshair.Value.Spread, Is.EqualTo(.7f).Within(.00001f));
        }
    }
}
