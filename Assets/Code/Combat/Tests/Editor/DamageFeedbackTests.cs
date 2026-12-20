using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kocp.Audio;
using Kocp.Combat.Presentation;
using Kocp.Health;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Combat.Tests
{
    public sealed class DamageFeedbackTests
    {
        readonly List<GameObject> cleanup = new List<GameObject>();
        sealed class Sounds : ISoundPlayer
        {
            public readonly List<SoundRequest> Requests = new List<SoundRequest>();
            public bool TryPlay(in SoundRequest request) { Requests.Add(request); return true; }
            public void ReleaseEmitter(int emitter) { }
        }
        GameObject Make(string name) { var go = new GameObject(name); cleanup.Add(go); return go; }
        DamageableTarget Target()
        {
            var target = Make("Feedback target").AddComponent<DamageableTarget>();
            target.HealthConfiguration = HealthSettings.ForArmor(ArmorClass.Medium); target.ResetTarget(); return target;
        }
        DamageFeedbackWorld World()
        {
            var world = Make("Damage feedback").AddComponent<DamageFeedbackWorld>(); world.Initialize();
            Assert.That(world.Library, Is.Not.Null); return world;
        }
        [Test] public void ConfirmedBodyAndArmorDamageChooseDifferentEffectsAndLocalSound()
        {
            var world = World(); var target = Target(); var sounds = new Sounds();
            world.Attach(target, sounds, true);
            Vector3 point = new Vector3(2, 1, 3);
            target.ApplyHit(HitZone.UpperChest, 20, 0, Vector3.forward, new HitImpact(Vector3.forward, point));
            Assert.That(world.BodyParticles.particleCount, Is.Zero);
            Assert.That(world.ArmorParticles.particleCount, Is.EqualTo(world.Library.ArmorCount));
            Assert.That(sounds.Requests.Single().Cue, Is.SameAs(world.Library.PlayerArmorHit));
            Assert.That(sounds.Requests[0].Position, Is.EqualTo(point));
            target.ResetTarget();
            target.ApplyHit(HitZone.Head, 20, 5, Vector3.forward, new HitImpact(Vector3.forward, point));
            Assert.That(world.BodyParticles.particleCount, Is.EqualTo(world.Library.BodyCount));
            Assert.That(sounds.Requests.Last().Cue, Is.SameAs(world.Library.PlayerHurt));
            var particles = new ParticleSystem.Particle[24];
            world.BodyParticles.GetParticles(particles);
            Assert.That(Vector3.Distance(particles[0].position, point), Is.LessThan(.03f));
        }
        [Test] public void RebindingPelletsDeathAndRespawnDoNotDuplicateFeedback()
        {
            var world = World(); var target = Target(); var sounds = new Sounds();
            world.Attach(target, sounds, true); world.Attach(target, sounds, true);
            target.ApplyDamage(0); target.ApplyDamage(-1);
            Assert.That(sounds.Requests, Is.Empty);
            for (int i = 0; i < 7; i++) target.ApplyHit(HitZone.UpperChest, 1, 5);
            Assert.That(sounds.Requests.Count, Is.EqualTo(1)); Assert.That(world.ImpactsPlayed, Is.EqualTo(1));
            target.ResetTarget(); target.ApplyHit(HitZone.Head, 1000, 5); target.ApplyDamage(1000);
            Assert.That(sounds.Requests.Count, Is.EqualTo(2)); Assert.That(world.ImpactsPlayed, Is.EqualTo(2));
            target.ResetTarget(); target.ApplyHit(HitZone.Head, 1, 5);
            Assert.That(sounds.Requests.Count, Is.EqualTo(3));
        }
        [UnityTest] public IEnumerator PeriodicDamageWarnsPlayerWithoutReplayingImpactAndDisableUnsubscribes()
        {
            yield return new EnterPlayMode();
            var world = World(); var local = Target(); var npc = Target(); var sounds = new Sounds();
            var emitter = world.Attach(local, sounds, true); world.Attach(npc, sounds);
            local.ApplyStatus(HealthStatus.Poison, 100); npc.ApplyStatus(HealthStatus.Poison, 100);
            local.Advance(1); npc.Advance(1);
            Assert.That(world.ImpactsPlayed, Is.Zero);
            Assert.That(sounds.Requests.Count, Is.EqualTo(1));
            Assert.That(sounds.Requests[0].Cue, Is.SameAs(world.Library.PlayerPeriodicHurt));
            local.Advance(.1f); Assert.That(sounds.Requests.Count, Is.EqualTo(1));
            emitter.enabled = false; local.ApplyHit(HitZone.Head, 5, 5);
            Assert.That(sounds.Requests.Count, Is.EqualTo(1));
            emitter.enabled = true; local.ApplyHit(HitZone.Head, 5, 5);
            Assert.That(sounds.Requests.Count, Is.EqualTo(2));
            yield return new ExitPlayMode();
        }
        [Test] public void AssetsUseExistingVariantsAndKeepLocalHurtAudibleAtAnyDistance()
        {
            var library = World().Library;
            foreach (var cue in new[] { library.BodyHit, library.ArmorHit, library.PlayerHurt, library.PlayerArmorHit, library.PlayerPeriodicHurt })
            {
                Assert.That(cue.IsValid, Is.True); Assert.That(cue.Clips.Length, Is.EqualTo(3));
                Assert.That(cue.Clips.Distinct().Count(), Is.EqualTo(3));
            }
            Assert.That(library.PlayerHurt.SpatialBlend, Is.Zero);
            Assert.That(library.PlayerArmorHit.SpatialBlend, Is.Zero);
            Assert.That(library.BodyHit.SpatialBlend, Is.EqualTo(1));
            Assert.That(library.PlayerHurt.Priority, Is.LessThan(library.BodyHit.Priority));
        }
        [UnityTest] public IEnumerator RepeatedImpactsStayBoundedAndDoNotChangeGameplayRandomState()
        {
            yield return new EnterPlayMode();
            var world = World(); var random = Random.state;
            var hit = new TargetHit(HitZone.UpperChest, 1, 1, false, false, Vector3.forward);
            for (int i = 0; i < 100; i++) world.PlayImpact(hit, Vector3.up);
            Assert.That(world.GetComponentsInChildren<ParticleSystem>().Length, Is.EqualTo(2));
            Assert.That(world.BodyParticles.particleCount, Is.InRange(1, world.BodyParticles.main.maxParticles));
            Assert.That(world.ArmorParticles.particleCount, Is.InRange(1, world.ArmorParticles.main.maxParticles));
            Assert.That(Random.state, Is.EqualTo(random));
            world.enabled = false;
            Assert.That(world.BodyParticles.particleCount, Is.Zero);
            Assert.That(world.ArmorParticles.particleCount, Is.Zero);
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator ParkSceneBindsPlayerAndGuardsAndPlaysRealAudio()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            yield return new EnterPlayMode();
            yield return null;
            var world = Object.FindFirstObjectByType<DamageFeedbackWorld>();
            Assert.That(world, Is.Not.Null);
            var emitters = Object.FindObjectsByType<DamageFeedbackEmitter>(FindObjectsSortMode.None);
            Assert.That(emitters.Length, Is.GreaterThanOrEqualTo(4));
            var player = emitters.Single(e => e.LocalPlayer);
            var sounds = world.GetComponent<SoundPlaybackSystem>();
            player.Target.ResetTarget(); int played = sounds.Played;
            player.Target.ApplyHit(HitZone.UpperChest, 10, 5);
            Assert.That(sounds.Played, Is.EqualTo(played + 1));
            Assert.That(sounds.LastVoice.spatialBlend, Is.Zero);
            Assert.That(sounds.LastVoice.isPlaying, Is.True);
            Assert.That(world.BodyParticles.particleCount, Is.GreaterThan(0));
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator TrainingSceneBindsOneLocalPlayerAndAllActiveTargets()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode();
            yield return null;
            var emitters = Object.FindObjectsByType<DamageFeedbackEmitter>(FindObjectsSortMode.None);
            Assert.That(emitters.Count(e => e.LocalPlayer), Is.EqualTo(1));
            foreach (var target in DamageableTarget.Active)
                Assert.That(target.GetComponent<DamageFeedbackEmitter>(), Is.Not.Null, target.name);
            var npc = emitters.First(e => !e.LocalPlayer);
            var world = npc.World; var sounds = world.GetComponent<SoundPlaybackSystem>();
            npc.Target.ResetTarget(); npc.Target.ApplyHit(HitZone.UpperChest, 10, 5);
            Assert.That(sounds.LastVoice.spatialBlend, Is.EqualTo(1));
            var modes = Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>();
            modes.SetThrowMode(true); yield return null;
            var throwing = Object.FindObjectsByType<DamageFeedbackEmitter>(FindObjectsSortMode.None).Single(e => e.LocalPlayer);
            Assert.That(throwing.World.isActiveAndEnabled, Is.True);
            throwing.Target.ResetTarget(); throwing.Target.ApplyHit(HitZone.UpperChest, 10, 5);
            Assert.That(throwing.World.GetComponent<SoundPlaybackSystem>().LastVoice.spatialBlend, Is.Zero);
            modes.SetThrowMode(false); yield return null;
            var weaponPlayer = Object.FindObjectsByType<DamageFeedbackEmitter>(FindObjectsSortMode.None).Single(e => e.LocalPlayer);
            Assert.That(weaponPlayer.World.isActiveAndEnabled, Is.True);
            yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator TearDown()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            foreach (var go in cleanup) if (go) Object.DestroyImmediate(go);
            cleanup.Clear(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }
}
