using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.PlayerVisualHints.Vision;
using Kocp.Combat;
using Kocp.PlayerControl;
using Kocp.ProceduralAnimation;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kocp.WeaponGameplay.Samples
{
    // Explicit opt-in packaged-player verification, never active during normal designer sessions.
    public sealed class WeaponRangeSmokeTest : MonoBehaviour
    {
        string movementError;
        IEnumerator Start()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-range-smoke-test") < 0) yield break;
            yield return null;
            yield return null;
            var lab = GetComponent<WeaponTuningRange>();
            if (!lab.Player || lab.Revision != 1)
            {
                Debug.LogError("WEAPON_RANGE_SMOKE_FAIL startup: " + lab.Status);
                Application.Quit(1); yield break;
            }
            yield return VerifyMovement(lab);
            yield return VerifyAimDistance(lab);
            string path = Path.Combine(lab.ConfigurationDirectory, WeaponRangeWorkbook.TableFileName);
            byte[] original = File.ReadAllBytes(path);
            int exit = 0;
            try
            {
                if (lab.Revision != 1) throw new Exception("Startup configuration failed: " + lab.Status);
                if (movementError != null) throw new Exception(movementError);
                VerifyTargetEditing(lab);
                foreach (var target in lab.Targets)
                {
                    if (target.GetComponent<WeaponGameInput>() || target.GetComponent<GunplayOpponent>() ||
                        target.GetComponentsInChildren<MonoBehaviour>(true).Any(c => c && (c.GetType().Namespace ?? "").StartsWith("Kocp.AI", StringComparison.Ordinal)) ||
                        target.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 0 ||
                        !target.GetComponent<HumanoidRagdoll>() || target.GetComponent<ICombatAffiliation>().Team != 1)
                        throw new Exception("Enemy is missing real character components or still has an input/AI driver.");
                    if (target.GetComponent<GameWeaponController>().State.ShotCount != 0)
                        throw new Exception("An enemy fired autonomously.");
                }
                var victim = lab.Targets[0];
                victim.ApplyHit(HitZone.Head, 10000, 5);
                if (victim.Alive || !victim.GetComponent<HumanoidRagdoll>().IsRagdoll)
                    throw new Exception("Enemy did not enter real death/ragdoll state.");
                lab.ResetTargets();
                if (!victim.Alive || victim.GetComponent<HumanoidRagdoll>().IsRagdoll)
                    throw new Exception("Enemy reset did not restore health and animated body.");
                AssertVisualHints(lab);
                if (!lab.Gameplay || !lab.Gameplay.CombatHud || !lab.Gameplay.CombatHudAdapter || !lab.Gameplay.Sounds || !lab.Gameplay.Hearing ||
                    lab.Player.AllowMovementWithoutPointerCapture || !lab.VisualHints.GetComponent<EnemyMarkerHint>())
                    throw new Exception("Production HUD/audio/input/marker composition is missing.");
                if (lab.Weapons.Catalog.weapons.Length != lab.SourceCatalog.weapons.Length) throw new Exception("Catalog weapons missing from range.");
                var previousHints = lab.VisualHints;
                float sourceDamage = lab.SourceCatalog.weapons[0].damage;
                var table = WeaponRangeWorkbook.ReadTable(path, lab.SourceCatalog.weapons.Select(w => w.id));
                var p = table[lab.Weapons.State.Definition.id];
                p.capacity = 7; p.initialReserve = 11; p.damage = 137; p.secondsPerShot = .5f;
                p.viewDistanceMultiplier = 2;
                WeaponRangeWorkbook.WriteTable(path, lab.SourceCatalog.weapons, lab.References, table);
                if (!lab.ReloadParameters() || lab.Weapons.State.Rounds != 7 || lab.Weapons.State.Reserve != 11 || lab.Weapons.State.Definition.damage != 137 || lab.Weapons.State.Definition.viewDistanceMultiplier != 2)
                    throw new Exception("Valid file was not applied to live weapon state.");
                lab.Weapons.SetCommand(true, true, false, lab.Targets[0].ZoneCenter(1), true);
                lab.Weapons.Tick(.01f);
                if (!lab.Weapons.ProcessFire() || lab.Weapons.State.Rounds != 6)
                    throw new Exception("Reloaded weapon could not fire through the production controller.");
                lab.Weapons.ClearCommand();
                lab.Gameplay.CombatHudAdapter.Synchronize();
                var hud = lab.Gameplay.CombatHud.EquippedWeapon;
                if (hud.Id != p.id || hud.Rounds != 6 || hud.Reserve != 11 || hud.Capacity != 7)
                    throw new Exception("Production HUD did not follow live reloaded ammunition.");
                AssertVisualHints(lab);
                if (previousHints == lab.VisualHints || previousHints.gameObject.activeInHierarchy)
                    throw new Exception("Visual hints were not replaced with the reloaded actor.");
                var visualSource = lab.VisualHints.GetComponent<WeaponPlayerVisualSource>();
                visualSource.ShowCrosshair = true;
                lab.VisualHints.Tick();
                var crosshair = lab.VisualHints.GetComponent<PlayerCrosshairHint>();
                if (!crosshair.IsShowing || Mathf.Abs(crosshair.Crosshair.Value.SpreadHalfAngleDegrees - lab.Weapons.SpreadHalfAngleDegrees) > .0001f)
                    throw new Exception("Spread ring does not reflect the live weapon spread.");
                visualSource.ShowCrosshair = false;
                lab.VisualHints.Tick();
                if (crosshair.IsShowing) throw new Exception("Crosshair did not hide when input was released.");
                int revision = lab.Revision;
                p.viewDistanceMultiplier = .5f;
                WeaponRangeWorkbook.WriteTable(path, lab.SourceCatalog.weapons, lab.References, table);
                if (lab.ReloadParameters() || lab.Revision != revision || lab.Weapons.State.Definition.viewDistanceMultiplier != 2)
                    throw new Exception("Invalid magnification was not rejected atomically.");
                File.WriteAllText(path, "{\"damage\":1}");
                if (lab.ReloadParameters() || lab.Revision != revision || lab.Weapons.State.Definition.damage != 137)
                    throw new Exception("Invalid file changed active configuration.");
                if (lab.SourceCatalog.weapons[0].damage != sourceDamage) throw new Exception("Source asset mutated.");
                Debug.Log("WEAPON_RANGE_SMOKE_PASS unified-table/all-weapons/production-hud/audio/input/camera/startup/reload/ammo/rollback/source-isolation/visual-hints/rebind/live-spread/movement/sprint/crouch/enemy-no-ai/death-reset");
            }
            catch (Exception error) { Debug.LogException(error); exit = 1; }
            finally { File.WriteAllBytes(path, original); lab.ReloadParameters(); }
            yield return new WaitForSeconds(.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "..", "RangeSmoke.png"));
            yield return new WaitForSeconds(.5f);
            Application.Quit(exit);
        }
        IEnumerator VerifyMovement(WeaponTuningRange lab)
        {
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var oldPointer = lab.Player.PointerCapture;
            try
            {
                var player = lab.Player;
                player.SendMessage("OnApplicationFocus", true);
                player.PointerCapture = new TestPointer();
                player.CapturePointer();
                Vector3 start = player.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return new WaitForSeconds(.6f);
                float walk = Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude;
                start = player.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
                yield return new WaitForSeconds(.6f);
                float sprint = Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl));
                yield return new WaitForSeconds(.4f);
                if (walk < .15f || sprint <= walk || player.Motor.Crouch < .5f || player.Weapons.Animation.LastInput.Velocity.sqrMagnitude < .001f)
                    movementError = $"Movement failed: walk={walk}, sprint={sprint}, crouch={player.Motor.Crouch}, animationVelocity={player.Weapons.Animation.LastInput.Velocity}";
                Debug.Log($"WEAPON_RANGE_MOVEMENT walk={walk:F3} sprint={sprint:F3} crouch={player.Motor.Crouch:F2} controls={player.ControlsEnabled} inputEnabled={player.enabled} motorEnabled={player.Motor.enabled} keyboard={keyboard.enabled}/{keyboard.wKey.isPressed} current={Keyboard.current == keyboard}");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally { InputSystem.RemoveDevice(keyboard); InputSystem.settings.backgroundBehavior = background; lab.Player.ReleasePointer(); lab.Player.PointerCapture = oldPointer; }
        }
        static void AssertVisualHints(WeaponTuningRange lab)
        {
            if (!lab.VisualHints || lab.VisualHints.GetComponent<WeaponPlayerVisualSource>().Weapons != lab.Weapons)
                throw new Exception("Visual hint source is not bound to the current weapon controller.");
            lab.VisualHints.Tick();
            var rings = lab.VisualHints.GetComponent<PlayerVitalsRingHint>();
            if (!rings.IsShowing || lab.VisualHints.GetComponentsInChildren<LineRenderer>().Length != 3)
                throw new Exception("Vitals rings were not created in the packaged player.");
        }
        sealed class TestPointer : IPlayerPointerCapture
        {
            public bool IsCaptured { get; private set; }
            public void Capture() => IsCaptured = true;
            public void Release() => IsCaptured = false;
        }
        static void VerifyTargetEditing(WeaponTuningRange lab)
        {
            var old = lab.Targets.Select(t => (health: t.MaximumHealth, grade: t.ArmorGrade, armor: t.MaximumArmor)).ToArray();
            try
            {
                var target = lab.Targets[0];
                target.ApplyHit(HitZone.Head, 10000, 5);
                if (!lab.ConfigureTargets(0, 321, 5, 234, false, out var error) || !target.Alive || target.Health != 321 || target.Armor != 234 || target.ArmorGrade != 5 || target.GetComponent<HumanoidRagdoll>().IsRagdoll)
                    throw new Exception("Target edit failed to restore production health/armor/ragdoll: " + error);
                if (lab.Targets[1].MaximumHealth != old[1].health || lab.Targets[1].MaximumArmor != old[1].armor) throw new Exception("Single-target edit changed another enemy.");
                if (lab.ConfigureTargets(0, float.NaN, 2, 100, true, out _) || lab.ConfigureTargets(0, 100, 6, 100, true, out _) || lab.ConfigureTargets(0, 100, 2, -1, true, out _) || target.Health != 321)
                    throw new Exception("Invalid target edits were not rejected atomically.");
                if (!lab.ConfigureTargets(0, 456, 3, 78, true, out _) || lab.Targets.Any(t => t.Health != 456 || t.Armor != 78 || t.ArmorGrade != 3)) throw new Exception("Batch target editing failed.");
                if (!lab.ReloadParameters() || lab.Targets.Any(t => t.Health != 456 || t.Armor != 78 || t.ArmorGrade != 3)) throw new Exception("Weapon reload lost edited enemy settings.");
                Debug.Log("WEAPON_RANGE_TARGET_EDIT_PASS single/batch/invalid-rollback/revive/preserve-on-F5");
            }
            finally
            {
                for (int i = 0; i < old.Length; i++) lab.ConfigureTargets(i, old[i].health, old[i].grade, old[i].armor, false, out _);
            }
        }
        IEnumerator VerifyAimDistance(WeaponTuningRange lab)
        {
            var otherDevices = InputSystem.devices.Where(d => d.enabled && (d is Keyboard || d is Mouse)).ToArray();
            foreach (var device in otherDevices) InputSystem.DisableDevice(device);
            var input = lab.Player;
            var oldPointer = input.PointerCapture;
            var background = InputSystem.settings.backgroundBehavior;
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            float original = lab.Weapons.State.Definition.viewDistanceMultiplier;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.SendMessage("OnApplicationFocus", true);
                input.PointerCapture = new TestPointer();
                input.CapturePointer();
                TickAimInput(lab, mouse, keyboard, false);
                var baseline = lab.ViewCamera.transform.position;
                lab.Weapons.State.Definition.viewDistanceMultiplier = 2;
                TickAimInput(lab, mouse, keyboard, true);
                var view = lab.VisualHints.GetComponent<ScreenSpaceVisionHint>();
                float offset = Vector3.ProjectOnPlane(lab.ViewCamera.transform.position - baseline, Vector3.up).magnitude;
                if (!input.IsPrecisionAiming || Mathf.Abs(view.Model.Distance - 30) > .01f || Mathf.Abs(view.Model.Angle - 81.7868f) > .02f || Mathf.Abs(offset - 15) > .1f)
                    movementError = $"Aim magnification failed: active={input.IsPrecisionAiming}, distance={view.Model.Distance}, angle={view.Model.Angle}, offset={offset}";
                TickAimInput(lab, mouse, keyboard, false);
                if (Mathf.Abs(view.Model.Distance - 15) > .01f || Vector3.Distance(lab.ViewCamera.transform.position, baseline) > .1f)
                    movementError = "Releasing aim did not restore baseline view/camera.";
                lab.Weapons.State.Definition.viewDistanceMultiplier = 1;
                TickAimInput(lab, mouse, keyboard, true);
                if (Mathf.Abs(view.Model.Distance - 15) > .01f || Vector3.Distance(lab.ViewCamera.transform.position, baseline) > .1f)
                    movementError = "1x aim changed total view length/camera offset.";
                Debug.Log($"WEAPON_RANGE_AIM distance2x=30 angle2x={WeaponFollowCamera.AimViewAngle(2)} offset2x={offset} result={movementError ?? "PASS"}");
            }
            finally
            {
                lab.Weapons.State.Definition.viewDistanceMultiplier = original;
                input.ReleasePointer(); input.PointerCapture = oldPointer;
                InputSystem.RemoveDevice(mouse); InputSystem.RemoveDevice(keyboard); InputSystem.settings.backgroundBehavior = background;
                foreach (var device in otherDevices) InputSystem.EnableDevice(device);
            }
            yield break;
        }
        static void TickAimInput(WeaponTuningRange lab, Mouse mouse, Keyboard keyboard, bool right)
        {
            InputState.Change(keyboard, new KeyboardState());
            InputState.Change(mouse, right ? new MouseState().WithButton(MouseButton.Right) : new MouseState());
            keyboard.MakeCurrent(); mouse.MakeCurrent();
            lab.Player.SendMessage("OnApplicationFocus", true);
            if (!lab.Player.PointerCaptured) lab.Player.CapturePointer();
            // SendMessage would also tick every other component now sharing the production actor.
            typeof(WeaponGameInput).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(lab.Player, null);
            typeof(Kocp.SceneReview.ParkVisualReview).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(lab.Gameplay, null);
            Debug.Log($"WEAPON_RANGE_AIM_INPUT right={right}/{mouse.rightButton.isPressed} captured={lab.Player.PointerCaptured} enabled={lab.Player.PointerCaptureEnabled} blocked={lab.Player.ExternalActionActive} holstered={lab.Weapons.Holstered} reload={lab.Weapons.IsReloading} aiming={lab.Player.IsPrecisionAiming} camera={lab.ViewCamera.enabled}/{lab.ViewCamera.gameObject.activeInHierarchy}");
            lab.VisualHints.Tick();
        }
    }
}
