using Kocp.PlayerControl;
using Kocp.CharacterMotion;
using Kocp.Combat;
using System.Collections;
using System.IO;
using System.Linq;
using Kocp.AI.Characters;
using Kocp.AI.ParkDemo;
using Kocp.Appearance;
using Kocp.ProceduralAnimation;
using Kocp.SceneReview;
using Kocp.WeaponGameplay;
using Kocp.PlayerVisualHints.Vision;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.AI.Tests
{
    [TestFixture("Assets/Scenes/ParkPrototype03.unity")]
    public sealed class ParkAiTests
    {
        readonly string ScenePath;
        public ParkAiTests(string scenePath) { ScenePath = scenePath; }
        [Test]
        public void SavedEncounterUsesExistingCharactersAndConnectedWalkableRoutes()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            Assert.That(encounter, Is.Not.Null); Assert.That(encounter.Guards.Length, Is.EqualTo(3));
            Assert.That(Object.FindObjectsByType<WeaponGameInput>(FindObjectsSortMode.None).Count(i => i.enabled && i.ControlsEnabled), Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<AiCoverPoint>(FindObjectsSortMode.None).Length, Is.GreaterThanOrEqualTo(12));
            Assert.That(encounter.transform.Find("Obstacles").GetComponentsInChildren<Collider>().Length, Is.GreaterThanOrEqualTo(14));
            foreach (var guard in encounter.Guards)
            {
                var adapter = (CharacterAiAdapter)guard.ActorSource; adapter.BindExistingCharacter();
                Assert.That(adapter.Available, Is.True); Assert.That(adapter.Motor, Is.SameAs(adapter.Weapons.GetComponent<Kocp.CharacterMotion.CharacterMotor>()));
                Assert.That(guard.GetComponent<CharacterAppearance>(), Is.Not.Null);
                foreach (var node in guard.PatrolPoints)
                {
                    var path = new NavMeshPath();
                    Assert.That(NavMesh.CalculatePath(guard.transform.position, node.position, NavMesh.AllAreas, path), Is.True);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), guard.name + " -> " + node.position);
                }
            }
        }
        [UnityTest]
        public IEnumerator ExistingMotorNavigatesAroundTheLWall()
        {
            EditorSceneManager.OpenScene(ScenePath); yield return new EnterPlayMode(); Time.captureDeltaTime = 1f / 60;
            yield return null;
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            foreach (var brain in encounter.Guards) brain.enabled = false;
            var guard = encounter.Guards[0]; var adapter = (CharacterAiAdapter)guard.ActorSource;
            var nav = guard.GetComponent<AiNavigation>();
            var capsule = adapter.Motor.GetComponent<CharacterController>();
            capsule.enabled = false; guard.transform.position = new Vector3(5.5f, .05f, 1); capsule.enabled = true;
            adapter.TakeControl(); nav.Bind(adapter);
            Assert.That(nav.MoveTo(new Vector3(5.5f, .05f, 6), Time.time), Is.True);
            Vector3 last = adapter.Position; float walked = 0;
            for (int i = 0; i < 720 && nav.Status != AiNavigationStatus.Arrived; i++)
            {
                Vector3 move = nav.Steering(Time.time, true, false);
                adapter.Command(move, move.sqrMagnitude > .001f ? move : adapter.Root.forward, true, false, adapter.Eye + adapter.Root.forward * 3, false, false);
                yield return null;
                walked += Vector3.ProjectOnPlane(adapter.Position - last, Vector3.up).magnitude; last = adapter.Position;
            }
            Assert.That(nav.Status, Is.EqualTo(AiNavigationStatus.Arrived), adapter.Position.ToString());
            Assert.That(Vector3.ProjectOnPlane(adapter.Velocity, Vector3.up).magnitude, Is.LessThan(.15f), "Arrival must wait for actual braking");
            Assert.That(walked, Is.GreaterThan(6.5f), "Route must go around the wall instead of through it.");
            Assert.That(Vector3.ProjectOnPlane(adapter.Position - new Vector3(5.5f, 0, 6), Vector3.up).magnitude, Is.LessThan(.6f));
        }
        [UnityTest]
        public IEnumerator GuardsFightAndKeepWorkingAfterAppearanceChangeAndRagdollReset()
        {
            EditorSceneManager.OpenScene(ScenePath); yield return new EnterPlayMode(); Time.captureDeltaTime = 1f / 60;
            for (int i = 0; i < 360; i++) yield return null;
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            Assert.That(encounter.Guards.Sum(g => ((CharacterAiAdapter)g.ActorSource).Weapons.State.ShotCount), Is.GreaterThan(0));
            Assert.That(encounter.Guards.Any(g => g.StateChanges > 0), Is.True);
            var brain = encounter.Guards[1]; var adapter = (CharacterAiAdapter)brain.ActorSource;
            var appearance = adapter.GetComponent<CharacterAppearance>(); appearance.Apply(appearance.Catalog.presets[1].Copy());
            var source = adapter.Weapons.Animation.StateSource;
            Assert.That(source, Is.SameAs(adapter));
            var head = adapter.Weapons.Combatant.Zones[0];
            Vector3 old = head.LocalCenter; head.LocalCenter += new Vector3(0, .12f, 0);
            Assert.That(adapter.Eye, Is.EqualTo(head.Center(adapter.Weapons.Combatant.transform)));
            head.LocalCenter = old;
            float previousSpeed = adapter.Motor.WalkSpeed; adapter.Motor.WalkSpeed += .3f;
            Assert.That(adapter.Speed(false, false), Is.EqualTo(previousSpeed + .3f));
            for (int i = 0; i < 30; i++) yield return null;
            var victim = adapter.Weapons.Combatant;
            victim.ApplyHit(HitZone.UpperChest, victim.Health + victim.TorsoArmor + 100, 5, Vector3.forward);
            for (int i = 0; i < 15; i++) yield return null;
            Assert.That(brain.State, Is.EqualTo(AiState.Dead)); Assert.That(brain.Navigation.Agent.enabled, Is.False);
            int shots = adapter.Weapons.State.ShotCount;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.That(adapter.Weapons.State.ShotCount, Is.EqualTo(shots));
            encounter.ResetEncounter();
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(adapter.Alive, Is.True); Assert.That(brain.State, Is.Not.EqualTo(AiState.Dead));
            Assert.That(adapter.Weapons.Animation.StateSource, Is.SameAs(adapter));
            Assert.That(AiWorld.Actors.Count, Is.EqualTo(4));
            Capture(encounter.Review);
        }
        [UnityTest]
        public IEnumerator ExistingPrefabCanAcquireAndReleaseAiWithoutChangingItsRig()
        {
            EditorSceneManager.OpenScene(ScenePath); yield return new EnterPlayMode(); yield return null;
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            var instance = Object.Instantiate(encounter.Review.PlayerPrefab, new Vector3(0, .05f, -2), Quaternion.identity);
            var input = instance.GetComponent<WeaponGameInput>(); var animator = instance.GetComponent<ProceduralAnimator>();
            var originalRig = animator.Rig; var oldSource = animator.StateSource;
            var adapter = instance.GetComponent<CharacterAiAdapter>();
            if (!adapter) adapter = instance.AddComponent<CharacterAiAdapter>();
            var brain = instance.AddComponent<AiBrain>(); brain.Initialize();
            Assert.That(brain.Actor, Is.SameAs(adapter)); Assert.That(input.enabled, Is.False);
            Assert.That(animator.StateSource, Is.SameAs(adapter)); Assert.That(animator.Rig, Is.SameAs(originalRig));
            brain.enabled = false;
            Assert.That(input.enabled, Is.True); Assert.That(animator.StateSource, Is.SameAs(oldSource));
            Assert.That(brain.Navigation.Agent.enabled, Is.False);
            Object.Destroy(instance); yield return null;
            Assert.That(AiWorld.Actors.Count, Is.EqualTo(4));
        }
        [UnityTest]
        public IEnumerator SuppressedGuardReservesAndReachesRealCover()
        {
            EditorSceneManager.OpenScene(ScenePath); yield return new EnterPlayMode(); Time.captureDeltaTime = 1f / 60;
            yield return null;
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            Assert.That(encounter, Is.Not.Null, "The park encounter must be loaded before testing cover movement");
            AiBrain selected = null;
            for (int i = 0; i < 360 && !selected; i++)
            {
                yield return null;
                selected = encounter.Guards.FirstOrDefault(g => g.Perception != null && g.Perception.Visible && g.State == AiState.Engage);
            }
            Assert.That(selected, Is.Not.Null, "At least one guard must acquire the player.");
            var actor = (CharacterAiAdapter)selected.ActorSource;
            actor.Weapons.Combatant.ApplySuppression(1, 1);
            bool sought = false, held = false;
            for (int i = 0; i < 600 && !held; i++)
            {
                yield return null;
                sought |= selected.State == AiState.SeekCover;
                held |= selected.State == AiState.HoldCover;
            }
            Assert.That(sought, Is.True, "Suppression must result in a cover move.");
            Assert.That(held, Is.True, "The guard must reach cover rather than repeatedly choosing blocked points.");
            AiCoverPoint reservedCover = null;
            foreach (var point in AiCoverPoint.Active) if (point.Occupant == selected) reservedCover = point;
            Assert.That(reservedCover, Is.Not.Null);
            Assert.That(Vector3.ProjectOnPlane(actor.Velocity, Vector3.up).magnitude, Is.LessThan(.15f));
            Vector3 heldPosition = actor.Position;
            for (int i = 0; i < 30; i++) yield return null;
            Assert.That(Vector3.ProjectOnPlane(actor.Position - reservedCover.transform.position, Vector3.up).magnitude, Is.LessThan(.6f));
            Assert.That(Vector3.ProjectOnPlane(actor.Position - heldPosition, Vector3.up).magnitude, Is.LessThan(.1f), "A guard must not slide out of cover after arrival");
        }
        [UnityTest]
        public IEnumerator ShotCancellationAndFactionFilteringUseTheExistingWeaponPipeline()
        {
            EditorSceneManager.OpenScene(ScenePath); yield return new EnterPlayMode(); Time.captureDeltaTime = 1f / 60; yield return null;
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            foreach (var guard in encounter.Guards) guard.enabled = false;
            var shooter = (CharacterAiAdapter)encounter.Guards[0].ActorSource;
            var friend = (CharacterAiAdapter)encounter.Guards[1].ActorSource;
            Assert.That(shooter.Weapons.TargetFilter(friend.Weapons.Combatant), Is.False);
            Assert.That(shooter.Weapons.TargetFilter(encounter.Review.Player.Weapons.Combatant), Is.True);
            shooter.TakeControl(); int before = shooter.Weapons.State.ShotCount;
            shooter.Weapons.SetCommand(true, true, false, friend.AimPoint); shooter.Weapons.Tick(.01f);
            shooter.Weapons.ClearCommand(); Assert.That(shooter.Weapons.ProcessFire(), Is.False);
            yield return null; Assert.That(shooter.Weapons.State.ShotCount, Is.EqualTo(before));
        }
        [UnityTest]
        public IEnumerator FinalWeaponExecutionRejectsUnseenTargetsAndStaleFireCommands()
        {
            EditorSceneManager.OpenScene(ScenePath); yield return new EnterPlayMode(); yield return null;
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            var playerVision = encounter.Review.VisualHints.GetComponent<ScreenSpaceVisionHint>();
            playerVision.ViewAngle = 100; playerVision.EyeHeight = 1.55f; playerVision.ViewDistance = 18;
            encounter.SyncVisionSettings();
            foreach (var guard in encounter.Guards)
            {
                Assert.That(guard.Perception.ViewAngle, Is.EqualTo(playerVision.ViewAngle));
                Assert.That(guard.Perception.EyeHeight, Is.EqualTo(playerVision.EyeHeight));
                Assert.That(guard.Perception.ViewDistance, Is.EqualTo(playerVision.ViewDistance));
                Assert.That(guard.Perception.OcclusionMask.value, Is.EqualTo(playerVision.OccluderLayers.value));
                guard.enabled = false;
            }
            var shooter = (CharacterAiAdapter)encounter.Guards[0].ActorSource;
            var target = encounter.Review.Player.GetComponent<CharacterAiAdapter>();
            target.Weapons.Combatant.ResetTarget();
            shooter.Weapons.Combatant.ResetTarget();
            shooter.Root.GetComponent<CharacterController>().enabled = false;
            target.Root.GetComponent<CharacterController>().enabled = false;
            shooter.Root.SetPositionAndRotation(new Vector3(200, 0, 200), Quaternion.identity);
            target.Root.position = shooter.Position + Vector3.forward * 8;
            shooter.Root.GetComponent<CharacterController>().enabled = true;
            target.Root.GetComponent<CharacterController>().enabled = true;
            shooter.TakeControl();
            var sight = shooter.GetComponent<AiPerception>();
            sight.Tick(Time.time, true);
            Assert.That(sight.Target, Is.SameAs(target));
            int shots = shooter.Weapons.State.ShotCount;
            ArmShot(shooter, target.AimPoint);
            shooter.Root.rotation = Quaternion.Euler(0, 180, 0);
            Assert.That(sight.Visible, Is.True);
            Assert.That(shooter.Weapons.ProcessFire(), Is.False, "Turning after Update must cancel the queued shot");
            Assert.That(shooter.Weapons.TargetFilter(target.Weapons.Combatant), Is.False);
            shooter.Root.rotation = Quaternion.identity;
            ArmShot(shooter, target.AimPoint);
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.localScale = new Vector3(4, 4, 1);
            blocker.transform.position = shooter.Position + new Vector3(0, 2, 4);
            Assert.That(shooter.Weapons.ProcessFire(), Is.False, "A new wall must block without a new perception scan");
            Assert.That(shooter.Weapons.TargetPointFilter(target.Weapons.Combatant, target.AimPoint), Is.False);
            blocker.transform.position += Vector3.right * 20;
            ArmShot(shooter, target.AimPoint);
            shooter.Weapons.SetCommand(true, true, false, shooter.Eye - Vector3.forward * 5);
            Assert.That(shooter.Weapons.ProcessFire(), Is.False, "The final aim must also be inside the cone");
            Assert.That(shooter.Weapons.State.ShotCount, Is.EqualTo(shots));
            ArmShot(shooter, target.AimPoint);
            Assert.That(shooter.Weapons.TargetPointFilter(target.Weapons.Combatant, target.AimPoint), Is.True);
            Assert.That(shooter.Weapons.ProcessFire(), Is.True, "A visible, exposed target can still be shot");
            Assert.That(shooter.Weapons.State.ShotCount, Is.EqualTo(shots + 1));
            Object.Destroy(blocker);
        }
        static void ArmShot(CharacterAiAdapter shooter, Vector3 aim)
        {
            shooter.Weapons.Tick(1);
            shooter.Command(Vector3.zero, shooter.Root.forward, false, false, aim, true, true);
            shooter.Weapons.Tick(.01f);
        }
        static void Capture(ParkVisualReview review)
        {
            var camera = review.View; Vector3 oldPosition = camera.transform.position; float oldSize = camera.orthographicSize;
            var rt = new RenderTexture(1280, 800, 24); var texture = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            var previous = RenderTexture.active; var previousTarget = camera.targetTexture;
            try
            {
                camera.orthographicSize = 15; camera.transform.position = new Vector3(2, 0, 0) - camera.transform.forward * 38;
                camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); texture.Apply();
                Directory.CreateDirectory("Logs/ParkAI"); File.WriteAllBytes("Logs/ParkAI/Encounter.png", texture.EncodeToPNG());
            }
            finally { camera.targetTexture = previousTarget; RenderTexture.active = previous; camera.transform.position = oldPosition; camera.orthographicSize = oldSize; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(texture); }
        }
        [UnityTearDown]
        public IEnumerator Cleanup() { Time.captureDeltaTime = 0; if (Application.isPlaying) yield return new ExitPlayMode(); }
    }
}
