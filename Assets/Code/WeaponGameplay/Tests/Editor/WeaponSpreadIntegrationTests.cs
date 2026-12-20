using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.Combat;
using Kocp.PlayerControl;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponSpreadIntegrationTests
    {
        readonly List<Object> cleanup = new List<Object>();
        GameObject Make(string name) { var obj = new GameObject(name); cleanup.Add(obj); return obj; }
        [TearDown] public void Cleanup() { foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear(); }

        [TestCase(false, false)][TestCase(true, false)][TestCase(false, true)][TestCase(true, true)]
        public void PlayerAngularRaysIgnoreCameraAndSurfaceChangesAfterAimIsFixed(bool orthographic, bool aimed)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab")); cleanup.Add(actor);
            actor.transform.position = new Vector3(2000, 0, 2000);
            var weapons = actor.GetComponent<GameWeaponController>(); weapons.Initialize(); weapons.Combatant.ResetTarget(); weapons.HitMask = 1 << 31;
            var input = actor.GetComponent<WeaponGameInput>();
            var camera = Make("Spread camera").AddComponent<Camera>(); input.Camera = camera;
            camera.orthographic = orthographic; camera.pixelRect = new Rect(113, 37, 800, 600);
            camera.transform.position = actor.transform.position + new Vector3(2, 8, -10);
            var surface = Make("Raised sloped spread surface"); surface.layer = 31;
            surface.transform.SetPositionAndRotation(actor.transform.position + new Vector3(0, 4, 10), Quaternion.Euler(15, 20, 0));
            var collider = surface.AddComponent<BoxCollider>(); collider.size = new Vector3(20, 20, .3f);
            camera.transform.LookAt(surface.transform.position); Physics.SyncTransforms();
            input.UpdateAimPoint(camera.WorldToScreenPoint(surface.transform.position));
            weapons.SetCommand(false, false, false, weapons.InputAimPoint, aiming: aimed); weapons.Tick(3);
            var source = Make("Spread visual source").AddComponent<WeaponPlayerVisualSource>(); source.Weapons = weapons; source.ViewCamera = camera;
            Assert.That(source.TryGetVisualState(out var state), Is.True);
            var reticle = state.Crosshair.Value;
            var hint = Make("Spread hint").AddComponent<PlayerCrosshairHint>(); hint.Present(state);
            Assert.That(hint.ScreenRadius, Is.EqualTo(reticle.RadiusPixels.Value));
            Vector3 cursor = weapons.EffectiveAimPoint, raw = weapons.InputAimPoint, origin = weapons.MuzzlePosition;
            var world = new PhysicsWeaponShotWorld { Targets = Array.Empty<DamageableTarget>(), HitMask = weapons.HitMask, ShooterRoot = actor.transform };
            for (uint seed = 1; seed <= 16; seed++)
            {
                var context = new WeaponFireContext(weapons.State.Definition, origin, origin, cursor, weapons.State.BloomDegrees,
                    weapons.ShooterAccuracyMultiplier, seed, weapons.State.StanceSpreadDegrees);
                var shot = world.Resolve(context);
                Assert.That(shot.SpreadHalfAngleDegrees, Is.EqualTo(reticle.SpreadHalfAngleDegrees).Within(.00001f));
                foreach (var pellet in shot.Pellets)
                {
                    Assert.That(Vector3.Angle(pellet.NominalDirection, pellet.Direction), Is.EqualTo(pellet.AngularOffsetDegrees.magnitude).Within(.02f));
                    Assert.That(pellet.AngularOffsetDegrees.magnitude, Is.LessThanOrEqualTo(shot.SpreadHalfAngleDegrees));
                    Assert.That(pellet.HasSurfaceHit, Is.True);
                    Assert.That(Vector3.Distance(pellet.End, collider.ClosestPoint(pellet.End)), Is.LessThan(.001f));
                    Assert.That(Vector3.Cross((pellet.End - origin).normalized, pellet.Direction).magnitude, Is.LessThan(.0001f));
                }
                // The screen indicator is not a landing constraint. Once the aim is fixed, changing
                // projection, zoom, viewport or the surface behind it cannot re-aim a dispersed ray.
                Vector3 cameraPosition = camera.transform.position;
                float fieldOfView = camera.fieldOfView, size = camera.orthographicSize;
                Rect viewport = camera.pixelRect;
                camera.fieldOfView = 20; camera.orthographicSize = .5f; camera.pixelRect = new Rect(0, 0, 1920, 1080);
                camera.transform.position += Vector3.right * 8;
                collider.enabled = false; Physics.SyncTransforms();
                var air = world.Resolve(context);
                for (int i = 0; i < shot.Pellets.Length; i++)
                {
                    Assert.That(air.Pellets[i].Direction, Is.EqualTo(shot.Pellets[i].Direction));
                    Assert.That(air.Pellets[i].AngularOffsetDegrees, Is.EqualTo(shot.Pellets[i].AngularOffsetDegrees));
                    Assert.That(air.Pellets[i].HasSurfaceHit, Is.False);
                    Assert.That(Vector3.Distance(air.Pellets[i].End, origin), Is.EqualTo(context.Definition.range * 2).Within(.001f));
                }
                camera.fieldOfView = fieldOfView; camera.orthographicSize = size; camera.pixelRect = viewport;
                camera.transform.position = cameraPosition; collider.enabled = true; Physics.SyncTransforms();
            }
            Assert.That(weapons.InputAimPoint, Is.EqualTo(raw)); Assert.That(weapons.EffectiveAimPoint, Is.EqualTo(cursor));
            input.SetControlsEnabled(false);
            Assert.That(weapons.Runtime.AimPointResolver, Is.Null);
        }

        [Test]
        public void TuningUpgradeConvertsCustomRatesToDegreesExactlyOnce()
        {
            var definition = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_hka.asset")); cleanup.Add(definition);
            definition.gunplayVersion = 4; definition.bloomPerShot = .123f; definition.bloomRecovery = .456f;
            float baseline = definition.baseAccuracy, low = definition.unaimedAccuracyMultiplier;
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Kocp.Weapons.Editor.WeaponGunplaySetup")).First(t => t != null);
            var upgrade = type.GetMethod("Upgrade"); upgrade.Invoke(null, new object[] { definition });
            Assert.That(definition.gunplayVersion, Is.EqualTo(6));
            Assert.That(definition.bloomPerShotDegrees, Is.EqualTo(.246f * 5.28f / baseline).Within(.00001f));
            Assert.That(definition.spreadRecoveryRate, Is.EqualTo(.912f * 6 / baseline).Within(.00001f));
            upgrade.Invoke(null, new object[] { definition });
            Assert.That(definition.bloomPerShotDegrees, Is.EqualTo(.246f * 5.28f / baseline).Within(.00001f));
            Assert.That(definition.spreadRecoveryRate, Is.EqualTo(.912f * 6 / baseline).Within(.00001f));
            Assert.That(definition.unaimedHalfAngleDegrees, Is.EqualTo(6.16f - 5.28f * low).Within(.00001f));
        }
    }
}
