using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.MatchFlow.Integration;
using Kocp.MatchFlow.Unity;
using Kocp.PlayerControl;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.MatchFlow.Tests
{
    public sealed class FlowIntegrationTests
    {
        sealed class Policy : IPlayerCommandPolicy
        {
            public bool GroundCommandsAllowed { get; set; }
            public bool TrainingCommandsAllowed { get; set; }
        }
        [Test] public void CapabilityOwnersComposeAndCannotOverrideAuthoredInputDisable()
        {
            var go = new GameObject("Capability test");
            try
            {
                var input = go.AddComponent<WeaponGameInput>(); var a = new Policy(); var b = new Policy();
                input.AddCommandPolicy(a); input.AddCommandPolicy(b); Assert.That(input.ControlsAvailable, Is.False);
                a.GroundCommandsAllowed = true; input.RemoveCommandPolicy(a); Assert.That(input.ControlsAvailable, Is.False);
                b.GroundCommandsAllowed = true; Assert.That(input.ControlsAvailable, Is.True);
                input.SetControlsEnabled(false); input.RemoveCommandPolicy(b); Assert.That(input.ControlsAvailable, Is.False);
                Assert.That(input.GroundCommandsAllowed, Is.True, "Server command eligibility is independent of local input ownership.");
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void AuthoritySinkStopsMovementWhenLifecycleDeniesCommands()
        {
            var go = new GameObject("Command admission");
            try
            {
                var motor = go.AddComponent<CharacterMotor>(); var input = go.AddComponent<WeaponGameInput>(); input.Motor = motor;
                var policy = new Policy { GroundCommandsAllowed = true }; input.AddCommandPolicy(policy);
                var sink = new LocalPlayerCommandSink(input, false);
                sink.Submit(new PlayerCommand { Movement = Vector3.forward, Facing = Vector3.forward });
                Assert.That(motor.CaptureState().Movement, Is.EqualTo(Vector3.forward));
                policy.GroundCommandsAllowed = false;
                sink.Submit(new PlayerCommand { Movement = Vector3.forward, Facing = Vector3.forward, FirePressed = true });
                Assert.That(motor.CaptureState().Movement, Is.EqualTo(Vector3.zero));
                Assert.That(sink.Request(PlayerAction.Reload), Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void CombatAdapterReportsDeathWithoutInventingScoreAndUnsubscribesOnRelease()
        {
            var go = new GameObject("Flow participant"); var hostRoot = new GameObject("Flow host");
            using var session = MatchSessionTests.Create();
            try
            {
                var target = go.AddComponent<DamageableTarget>(); var input = go.AddComponent<WeaponGameInput>();
                var binding = hostRoot.AddComponent<CombatFlowParticipant>(); var host = hostRoot.AddComponent<MatchFlowHost>();
                binding.Target = target; binding.Input = input; binding.Bind(host, session);
                Assert.That(input.TrainingCommandsAllowed, Is.False); Assert.That(input.GroundCommandsAllowed, Is.True);
                target.ApplyDamage(100000);
                session.TryGetParticipant(1, out var player); Assert.That(player.Phase, Is.EqualTo(LifePhase.DeathSettlement));
                Assert.That(input.GroundCommandsAllowed, Is.False); Assert.That(session.Snapshot.Squads.All(s => s.Score == 0), Is.True);
                binding.Dispose(); Assert.That(input.GroundCommandsAllowed, Is.True);
                Assert.That(session.CompleteDeathSettlement(player.Life), Is.True);
            }
            finally { Object.DestroyImmediate(hostRoot); Object.DestroyImmediate(go); }
        }
        [UnityTest] public IEnumerator DisablingParticipantRetainsCommandRestrictionUntilScopeReleasesIt()
        {
            yield return new EnterPlayMode();
            VerifyDisabledParticipant();
            yield return new ExitPlayMode();
        }
        static void VerifyDisabledParticipant()
        {
            var actor = new GameObject("Disconnect actor"); var composition = new GameObject("Disconnect binding");
            using var session = MatchSessionTests.Create();
            try
            {
                var binding = composition.AddComponent<CombatFlowParticipant>();
                binding.Target = actor.AddComponent<DamageableTarget>(); binding.Input = actor.AddComponent<WeaponGameInput>();
                binding.Bind(composition.AddComponent<MatchFlowHost>(), session);
                binding.enabled = false;
                session.TryGetParticipant(1, out var player);
                Assert.That(player.Phase, Is.EqualTo(LifePhase.Disconnected));
                Assert.That(binding.Input.GroundCommandsAllowed, Is.False);
                Assert.That(binding.Input.TrainingCommandsAllowed, Is.False);
                binding.enabled = true;
                Assert.That(binding.Input.GroundCommandsAllowed, Is.False, "Enabling an adapter cannot revive a disconnected life.");
                binding.Dispose(); Assert.That(binding.Input.GroundCommandsAllowed, Is.True);
            }
            finally { Object.DestroyImmediate(composition); Object.DestroyImmediate(actor); }
        }
        [Test] public void ExportedRulesResolveCurrentModeAndCoreHasNoEngineOrGameplayDependencies()
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/MatchFlow/Rules.json"); Assert.That(text, Is.Not.Null);
            var rules = MatchRuleDocument.Parse(text.text).CreateRules();
            Assert.That(rules.DurationMilliseconds, Is.EqualTo(900000)); Assert.That(rules.PreparationMilliseconds, Is.EqualTo(25000));
            Assert.That(rules.BossPoints, Is.EqualTo(80)); Assert.That(rules.OccupancyPerSecond, Is.EqualTo(.2m));
            Assert.That(rules.Rings.Single(r => r.OpensBoss).AtMilliseconds, Is.EqualTo(600000));
            Assert.That(typeof(MatchSession).Assembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("Unity") || a.Name.StartsWith("Kocp.")), Is.False);
        }
        sealed class Binding : IMatchParticipantBinding
        {
            public ParticipantRegistration Registration { get; set; }
            public bool IsReady { get; set; } = true;
            public int Disposals;
            public void Bind(MatchFlowHost host, MatchSession session) { }
            public void Dispose() => Disposals++;
        }
        sealed class Observer : IMatchFlowObserver
        {
            public MatchSnapshot Snapshot;
            public readonly List<FlowEvent> Events = new List<FlowEvent>();
            public void Present(MatchSnapshot snapshot, IReadOnlyList<FlowEvent> changes) { Snapshot = snapshot; Events.AddRange(changes); }
            public void Clear() => Snapshot = null;
        }
        [UnityTest] public IEnumerator HostReadinessClockResultsAndUnloadUseOneSession()
        {
            yield return new EnterPlayMode();
            var root = new GameObject("Host lifecycle");
            var host = root.AddComponent<MatchFlowHost>();
            var bindings = Enumerable.Range(1, 16).Select(i => new Binding { Registration = new ParticipantRegistration(i, (i - 1) / 4 + 1) }).ToArray();
            var observer = new Observer(); bindings[15].IsReady = false;
            try
            {
                host.Begin(MatchSessionTests.Rules(), bindings, new[] { observer });
                yield return null;
                Assert.That(host.ApplicationFlow.Phase, Is.EqualTo(ApplicationPhase.Loading));
                // A captured iterator-local closure would be lost across EnterPlayMode's domain reload.
                bool rejected = false;
                try { host.Begin(MatchSessionTests.Rules(), bindings, new[] { observer }); }
                catch (InvalidOperationException) { rejected = true; }
                Assert.That(rejected, Is.True);
                bindings[15].IsReady = true; yield return null;
                Assert.That(host.ApplicationFlow.Phase, Is.EqualTo(ApplicationPhase.Running));
                host.Session.AdvanceTo(900000); yield return null;
                Assert.That(host.ApplicationFlow.Phase, Is.EqualTo(ApplicationPhase.Results));
                Assert.That(observer.Snapshot.RemainingMilliseconds, Is.Zero);
                Assert.That(observer.Events.Count(e => e.Kind == FlowEventKind.Finished), Is.EqualTo(1));
                host.Leave(); Assert.That(bindings.All(b => b.Disposals == 1), Is.True);
                Assert.That(observer.Snapshot, Is.Null); Assert.That(host.ApplicationFlow.Phase, Is.EqualTo(ApplicationPhase.Frontend));
            }
            finally { Object.DestroyImmediate(root); }
            yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
