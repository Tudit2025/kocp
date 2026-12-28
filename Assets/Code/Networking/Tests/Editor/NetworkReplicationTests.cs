using System;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.Consumables;
using Kocp.Health;
using Kocp.Networking.Scenes;
using Kocp.PlayerControl;
using Kocp.Skills;
using Kocp.Skills.Characters;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Networking.Tests
{
    public sealed class NetworkReplicationTests
    {
        [Test] public void ServerActorAcceleratesAtSmallHeadlessFrameSteps()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var source = new GameObject("small-step server actor");
            try
            {
                floor.transform.position = Vector3.down * .5f;
                floor.transform.localScale = new Vector3(20, 1, 20);
                source.transform.position = Vector3.up * .03f;
                var controller = source.AddComponent<CharacterController>();
                controller.radius = .25f; controller.skinWidth = .02f; controller.minMoveDistance = .001f;
                var motor = source.AddComponent<CharacterMotor>();
                var actor = new NetworkActor(source, 1, 0, "player", true, true);
                Physics.SyncTransforms();
                motor.SetCommand(Vector3.forward, Vector3.forward, false, false);
                for (int i = 0; i < 1000; i++) motor.Simulate(.001f);
                Assert.That(motor.Velocity.z, Is.EqualTo(motor.WalkSpeed).Within(.03f));
                Assert.That(source.transform.position.z, Is.GreaterThan(1));
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(floor); }
        }
        [Test] public void ExplicitTeleportSnapsWhileOrdinarySnapshotsInterpolate()
        {
            var source = new GameObject("source"); var target = new GameObject("replica");
            try
            {
                source.AddComponent<CharacterMotor>(); target.AddComponent<CharacterMotor>();
                var server = new NetworkActor(source, 1, 0, "player", true, true);
                var replica = new NetworkActor(target, 1, 0, "player", true, false);
                replica.Apply(server.Capture(true));
                source.transform.position = Vector3.right * 100;
                replica.Apply(server.Capture(true)); replica.Present(.01f);
                Assert.That(target.transform.position.x, Is.InRange(1, 99));
                source.transform.position = Vector3.right * 200; server.MarkTeleport();
                replica.Apply(server.Capture(true)); replica.Present(.01f);
                Assert.That(target.transform.position.x, Is.EqualTo(200));
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(target); }
        }
        [Test] public void PublicActorWireSnapshotOmitsPrivateAmmunitionAndStillApplies()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");
            var source = Object.Instantiate(prefab); var target = Object.Instantiate(prefab);
            try
            {
                var server = new NetworkActor(source, 1, 0, "player", true, true);
                var replica = new NetworkActor(target, 1, 0, "player", true, false);
                var state = NetworkWire.Decode<NetworkActorState>(NetworkWire.Encode(server.Capture(false)));
                Assert.That(state.Ammunition == null || state.Ammunition.Length == 0, Is.True);
                Assert.That(state.Weapon.Reserve, Is.Zero);
                replica.Apply(state);
                Assert.That(replica.Weapons.State.Reserve, Is.Zero);
                Assert.That(replica.Weapons.State.Rounds, Is.EqualTo(server.Weapons.State.Rounds));
                foreach (var collider in source.GetComponents<Collider>()) collider.enabled = false;
                replica.Apply(NetworkWire.Decode<NetworkActorState>(NetworkWire.Encode(server.Capture(false))));
                foreach (var collider in target.GetComponents<Collider>()) Assert.That(collider.enabled, Is.False, "A dead actor's disabled root must not keep occluding client aim.");
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(target); }
        }
        [TestCase("shield")][TestCase("station")][TestCase("turret")][TestCase("drone")][TestCase("hive")][TestCase("hammer")]
        public void SkillRequestsAndReplicaCoverEveryExistingDefinition(string id)
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var source = new GameObject("skill authority"); var target = new GameObject("skill replica");
            try
            {
                var health = source.AddComponent<DamageableTarget>(); health.ApplyHit(HitZone.UpperChest, 30, 5);
                var skill = source.AddComponent<SkillActor>();
                skill.Definitions = new[] { AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/Game/Skills/Definitions/SD_" + id + ".asset") };
                var server = new NetworkActor(source, 1, 0, "skill", true, true);
                skill.SetAim(Vector3.zero);
                Assert.That(server.Request(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Prepare }), Is.True);
                Assert.That(server.Request(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Use, Argument = 2 }), Is.False);
                Assert.That(server.Request(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Use }), Is.True, skill.Notice);
                target.AddComponent<DamageableTarget>(); var display = target.AddComponent<SkillActor>(); display.Definitions = skill.Definitions;
                var replica = new NetworkActor(target, 1, 0, "skill", true, false);
                var state = NetworkWire.Decode<NetworkActorState>(NetworkWire.Encode(server.Capture(true)));
                replica.Apply(state);
                float battery = skill.Session.Battery;
                display.Advance(100);
                Assert.That(display.Session.Phase, Is.EqualTo(skill.Session.Phase));
                Assert.That(display.Session.Battery, Is.EqualTo(battery));
                Assert.That((bool)display.Device, Is.EqualTo((bool)skill.Device));
                Assert.That(replica.Request(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Use }), Is.False);
                if (display.DeviceHealth) Assert.That(display.DeviceHealth.HasSimulationAuthority, Is.False);
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(target); }
        }
        [Test] public void AllWeaponAmmunitionRestoresAtomicallyWithoutEquipmentChanges()
        {
            var definitions = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab").GetComponent<GameWeaponController>().Catalog.weapons;
            using var server = new WeaponSystem(definitions); using var replica = new WeaponSystem(definitions);
            server.StateAt(1).TryFire(1, true);
            var snapshots = server.CaptureAmmunition(); replica.ApplyAmmunitionReplica(snapshots);
            Assert.That(replica.CurrentIndex, Is.Zero);
            Assert.That(replica.StateAt(1).Rounds, Is.EqualTo(server.StateAt(1).Rounds));
            snapshots[0].Rounds = definitions[0].capacity + 1;
            Assert.Throws<ArgumentException>(() => replica.ApplyAmmunitionReplica(snapshots));
            Assert.That(replica.StateAt(0).Rounds, Is.EqualTo(server.StateAt(0).Rounds));
        }
        [Test] public void GateRejectsOldLifeDuplicatesInvalidInputAndFloods()
        {
            var gate = new NetworkCommandGate(); gate.BeginLife(1000001);
            var input = new NetworkInput { Sequence = 1, Life = 1000001, Command = new PlayerCommand { Movement = Vector3.forward } };
            Assert.That(gate.Input(input, 1), Is.True); Assert.That(gate.Input(input, 1.01), Is.False);
            input.Sequence++; input.Command.Movement = Vector3.one;
            Assert.That(gate.Input(input, 1.02), Is.False);
            input.Command.Movement = Vector3.zero; input.SkillAim = Vector3.one * float.MaxValue;
            Assert.That(gate.Input(input, 1.03), Is.False); input.SkillAim = Vector3.zero;
            gate.BeginLife(2000001); input.Command.Movement = Vector3.zero;
            Assert.That(gate.Input(input, 2), Is.False);
            Assert.That(gate.Action(1, 1000001, 2), Is.False);
            for (uint i = 1; i <= 20; i++) Assert.That(gate.Action(i, 2000001, 2), Is.True);
            Assert.That(gate.Action(21, 2000001, 2), Is.False);
            Assert.That(gate.Action(22, 2000001, 3.1), Is.True);
        }
        [Test] public void MotorSurvivesWireRoundTripIncludingInternalVelocity()
        {
            var root = new GameObject("wire motor");
            try
            {
                var motor = root.AddComponent<CharacterMotor>(); motor.AutomaticSimulation = false;
                motor.SetCommand(Vector3.forward, Vector3.forward, false, true); motor.Simulate(.1f);
                var state = new NetworkActorState { HasMotor = true, Motor = motor.CaptureState() };
                var restored = NetworkWire.Decode<NetworkActorState>(NetworkWire.Encode(state));
                Assert.That(restored.Motor.IsValid, Is.True);
                Assert.That(restored.Motor.HorizontalVelocity, Is.EqualTo(state.Motor.HorizontalVelocity));
                Assert.That(restored.Motor.VerticalVelocity, Is.EqualTo(state.Motor.VerticalVelocity));
                Assert.That(restored.Motor.Duck, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void HealthReplicaPreservesVitalsAndCannotApplyTransactions()
        {
            var source = new GameObject("authority"); var view = new GameObject("replica");
            try
            {
                var server = source.AddComponent<DamageableTarget>();
                server.ApplyHit(HitZone.UpperChest, 30, 5); server.ApplyStatus(HealthStatus.Poison, 30);
                server.HealthConfiguration.Statuses.PoisonAccuracyLoss = .99f; // next-life authoring is not live state
                var replica = view.AddComponent<DamageableTarget>(); replica.HasSimulationAuthority = replica.AutomaticSimulation = false;
                int hits = 0; replica.Damaged += _ => hits++;
                replica.ApplyReplica(NetworkWire.Decode<CombatReplicaState>(NetworkWire.Encode(server.CaptureReplica())));
                Assert.That(replica.Health, Is.EqualTo(server.Health)); Assert.That(replica.Vitals.Statuses.Poison, Is.EqualTo(30));
                Assert.That(replica.AccuracyMultiplier, Is.EqualTo(server.AccuracyMultiplier));
                replica.Advance(100); replica.Heal(100); replica.ApplyHit(HitZone.Head, 100, 5); replica.ResetTarget();
                Assert.That(replica.Health, Is.EqualTo(server.Health)); Assert.That(hits, Is.Zero);
                Assert.Throws<InvalidOperationException>(() => server.ApplyReplica(replica.CaptureReplica()));
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(view); }
        }
        [Test] public void ReloadSnapshotDoesNotCommitAmmunitionAgain()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");
            var def = prefab.GetComponent<GameWeaponController>().Catalog.weapons[0];
            using var server = new WeaponSystem(new[] { def }); using var replica = new WeaponSystem(new[] { def });
            Assert.That(server.State.TryFire(0, true), Is.True);
            server.State.CompleteCycle(); Assert.That(server.RequestReload(), Is.True); server.Tick(.2f);
            var value = NetworkWire.Decode<WeaponReplicaState>(NetworkWire.Encode(server.CaptureReplica()));
            int events = 0; replica.ReloadEventCommitted += _ => events++;
            replica.ApplyReplica(value); replica.ApplyReplica(value);
            Assert.That(replica.State.Rounds, Is.EqualTo(server.State.Rounds));
            Assert.That(replica.State.Reserve, Is.EqualTo(server.State.Reserve)); Assert.That(events, Is.Zero);
            Assert.That(replica.IsReloading, Is.EqualTo(server.IsReloading));
        }
        [Test] public void InventoryReplacementRejectsOverlapWithoutPartialMutation()
        {
            var catalog = ConsumableCatalog.Load(); Assert.That(catalog, Is.Not.Null);
            var item = catalog.Items[0]; var inventory = new ConsumableInventory(); inventory.Add(item, 1);
            var state = inventory.CaptureReplica();
            Assert.Throws<ArgumentException>(() => inventory.ApplyReplica(catalog, new[] { state[0], state[0] }));
            Assert.That(inventory.Count(item), Is.EqualTo(1));
            inventory.ApplyReplica(catalog, state); Assert.That(inventory.Count(item), Is.EqualTo(1));
        }
        [Test] public void SkillReplicaDoesNotInvokePaymentOrEffectCallbacks()
        {
            var session = new SkillSession(); session.ApplyReplica(SkillPhase.Active, 43, 20, 0);
            Assert.That(session.Battery, Is.EqualTo(43)); Assert.That(session.Deposit, Is.EqualTo(20));
            Assert.Throws<ArgumentException>(() => session.ApplyReplica(SkillPhase.Active, 101, 20, 0));
            Assert.That(session.Battery, Is.EqualTo(43));
        }
        [Test] public void NewParticipantLifeCannotAcceptPreviousLifeInput()
        {
            var root = new GameObject("participant");
            try
            {
                root.AddComponent<CharacterMotor>(); root.AddComponent<DamageableTarget>();
                var old = new NetworkActor(root, 1, 7, "test", true, true, 1);
                var next = new NetworkActor(root, 2, 7, "test", true, true, 2);
                var gate = new NetworkCommandGate(); gate.BeginLife(next.Life);
                Assert.That(old.Life, Is.Not.EqualTo(next.Life));
                Assert.That(gate.Input(new NetworkInput { Sequence = 100, Life = old.Life }, 1), Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void TransformIdentitySurvivesUnrelatedEquipmentInsertion()
        {
            var root = new GameObject("actor");
            try
            {
                var part = new GameObject("hand"); part.transform.SetParent(root.transform);
                string before = NetworkActor.Path(part.transform, root.transform);
                var other = new GameObject("weapon"); other.transform.SetParent(root.transform); other.transform.SetAsFirstSibling();
                Assert.That(NetworkActor.Path(part.transform, root.transform), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void DuplicateRootNamesHaveDistinctStableIdentities()
        {
            var first = new GameObject("network duplicate root"); var second = new GameObject(first.name);
            try
            {
                Assert.That(NetworkActor.Path(first.transform), Is.Not.EqualTo(NetworkActor.Path(second.transform)));
                var unrelated = new GameObject("unrelated child"); unrelated.transform.SetParent(second.transform);
                Assert.That(NetworkActor.Path(unrelated.transform, second.transform), Is.EqualTo("unrelated child[0]/"));
            }
            finally { Object.DestroyImmediate(first); Object.DestroyImmediate(second); }
        }
    }
}
