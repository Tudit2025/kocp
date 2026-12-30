using System;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.PlayerControl;
using Kocp.WeaponGameplay;
using Kocp.WorldMap;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Networking.Tests
{
    public sealed class NetworkingBoundaryTests
    {
        sealed class FlowPolicy : IPlayerCommandPolicy
        {
            public bool GroundCommandsAllowed { get; set; }
            public bool TrainingCommandsAllowed => false;
        }
        [Test] public void ServerDriverClearsBufferedInputWhenFlowRevokesGroundActions()
        {
            var root = new GameObject("Server flow capabilities");
            try
            {
                var motor = root.AddComponent<CharacterMotor>();
                var input = root.AddComponent<WeaponGameInput>(); input.Motor = motor;
                var actor = new NetworkActor(root, 1, 1, "flow", true, true);
                var policy = new FlowPolicy { GroundCommandsAllowed = true }; input.AddCommandPolicy(policy);
                actor.Submit(new NetworkInput { Command = new PlayerCommand { Movement = Vector3.forward, Facing = Vector3.forward } }, 1);
                actor.Drive(1.01); Assert.That(motor.CaptureState().Movement, Is.EqualTo(Vector3.forward));
                policy.GroundCommandsAllowed = false; actor.Drive(1.02);
                Assert.That(motor.CaptureState().Movement, Is.EqualTo(Vector3.zero));
                actor.Submit(new NetworkInput { Command = new PlayerCommand { Movement = Vector3.forward, Facing = Vector3.forward } }, 1.025);
                policy.GroundCommandsAllowed = true; actor.Drive(1.03);
                Assert.That(motor.CaptureState().Movement, Is.EqualTo(Vector3.zero), "Resuming cannot replay buffered old-life input.");
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test]
        public void FrameEdgesSurviveUntilOneTickAndInputExpires()
        {
            var buffer = new PlayerCommandBuffer();
            buffer.Submit(new PlayerCommand { Movement = Vector3.forward, FirePressed = true }, 10);
            buffer.Submit(new PlayerCommand { Movement = Vector3.right }, 10.01);
            var tick = buffer.Consume(10.02, .25);
            Assert.That(tick.FirePressed, Is.True);
            Assert.That(tick.Movement, Is.EqualTo(Vector3.right));
            Assert.That(buffer.Consume(10.03, .25).FirePressed, Is.False);
            Assert.That(buffer.Consume(10.3, .25).Movement, Is.EqualTo(Vector3.zero));
            Assert.That(buffer.Submit(new PlayerCommand { AimPoint = Vector3.one * float.NaN }, 11), Is.False);
            Assert.That(buffer.Submit(new PlayerCommand { Movement = Vector3.one * 2 }, 11), Is.False);
        }

        [Test]
        public void RemoteCommandSinkReceivesStopInsteadOfMutatingMotor()
        {
            var root = new GameObject("Input routing");
            try
            {
                var motor = root.AddComponent<CharacterMotor>();
                var input = root.AddComponent<WeaponGameInput>(); input.Motor = motor;
                var sink = new RecordingSink(); input.BindCommandSink(sink);
                motor.SetCommand(Vector3.forward, Vector3.forward, true, false);
                input.SetControlsEnabled(false);
                Assert.That(sink.Stops, Is.EqualTo(1));
                Assert.That(motor.CaptureState().Movement, Is.EqualTo(Vector3.forward), "A network input source cannot write its motor directly.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ReplicaAndSuspendedActorsCannotRunAuthoritativeWeaponCommands()
        {
            var root = new GameObject("Authority routing");
            try
            {
                var motor = root.AddComponent<CharacterMotor>();
                var weapons = root.AddComponent<GameWeaponController>();
                var health = root.AddComponent<DamageableTarget>();
                var actor = root.AddComponent<ActorSimulation>(); actor.Motor = motor; actor.Weapons = weapons; actor.Health = health;
                actor.Bind(ActorExecution.Replica);
                Assert.That(motor.AutomaticSimulation, Is.False);
                Assert.That(health.AutomaticSimulation, Is.False);
                float previousHealth = health.Health;
                health.ApplyDamage(100); health.AddTemporaryArmor(100); health.ResetTarget();
                Assert.That(health.Health, Is.EqualTo(previousHealth));
                Assert.That(health.TemporaryArmor, Is.Zero);
                Assert.That(health.DiagnosticLife, Is.EqualTo(1));
                Assert.That(weapons.ProcessFire(), Is.False);
                Assert.That(weapons.RequestReload(), Is.False);
                weapons.SetCommand(true, true, false, Vector3.forward);
                Assert.That(weapons.Runtime, Is.Null, "Replica commands must not initialize an authoritative weapon runtime.");
                actor.Bind(ActorExecution.Suspended);
                Assert.That(weapons.HasSimulationAuthority, Is.False);
                actor.ReleaseToLocal();
                Assert.That(weapons.HasSimulationAuthority, Is.True);
                Assert.That(motor.AutomaticSimulation, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void StateRestoreRejectsInvalidDataBeforeChangingTransform()
        {
            var root = new GameObject("Restore validation");
            try
            {
                var motor = root.AddComponent<CharacterMotor>();
                var state = motor.CaptureState(); state.Position.x = float.NaN;
                Assert.Throws<ArgumentOutOfRangeException>(() => motor.RestoreState(state));
                Assert.That(root.transform.position, Is.EqualTo(Vector3.zero));
                state = motor.CaptureState(); state.Rotation = default;
                Assert.Throws<ArgumentOutOfRangeException>(() => motor.RestoreState(state));
                Assert.Throws<ArgumentOutOfRangeException>(() => motor.Simulate(float.NaN));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ExplicitAuthorityTickUsesExistingWeaponOwnerAndDisablesFrameDriver()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");
            var root = Object.Instantiate(prefab);
            try
            {
                var weapons = root.GetComponent<GameWeaponController>(); weapons.Initialize();
                var actor = root.AddComponent<ActorSimulation>();
                actor.Motor = root.GetComponent<CharacterMotor>(); actor.Weapons = weapons;
                actor.Animation = weapons.Animation; actor.Health = weapons.Combatant;
                actor.Bind(ActorExecution.Authority);
                var command = new PlayerCommand { AimPoint = root.transform.position + Vector3.forward * 20 + Vector3.up,
                    Facing = Vector3.forward, FireHeld = true, FirePressed = true };
                int rounds = weapons.State.Rounds;
                actor.SimulateAuthority(command, 1f / 30);
                Assert.That(weapons.State.Rounds, Is.LessThan(rounds));
                int after = weapons.State.Rounds;
                var callbacks = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(GameWeaponController).GetMethod("Update", callbacks).Invoke(weapons, null);
                typeof(GameWeaponController).GetMethod("LateUpdate", callbacks).Invoke(weapons, null);
                Assert.That(weapons.State.Rounds, Is.EqualTo(after), "The frame driver must not fire a second time.");
                actor.Bind(ActorExecution.Predicted);
                actor.SimulateAuthority(command, 1);
                Assert.That(weapons.State.Rounds, Is.EqualTo(after), "Prediction replay cannot commit weapon gameplay.");
                actor.ReleaseToLocal();
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ExternalTickPublishesSeamContactCollidersBeforeMoving()
        {
            var root = new GameObject("Network seam contacts");
            try
            {
                var world = root.AddComponent<MapWorld>(); world.BuildOnStart = false;
                world.UseSceneBounds = true; world.SceneSize = new Vector2(20, 20); world.Build();
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.SetParent(root.transform);
                floor.transform.position = new Vector3(10, -.5f, 10); floor.transform.localScale = new Vector3(40, 1, 40);
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.SetParent(root.transform);
                wall.transform.position = new Vector3(.2f, 1, 10); wall.transform.localScale = new Vector3(.5f, 4, 4);
                var obstacle = wall.AddComponent<MapEntity>(); obstacle.WrapPosition = false; obstacle.Bind(world);
                var pawn = new GameObject("Pawn"); pawn.transform.SetParent(root.transform);
                pawn.transform.position = new Vector3(19.35f, .03f, 10);
                var motor = pawn.AddComponent<CharacterMotor>();
                var entity = pawn.AddComponent<MapEntity>(); entity.RequiresContactReplicas = true; entity.Bind(world);
                var contacts = root.AddComponent<MapReplicaSystem>(); contacts.World = world;
                contacts.IncludeContactObservers = true; contacts.PresentationEnabled = false;
                var actor = pawn.AddComponent<ActorSimulation>(); actor.Motor = motor; actor.Entity = entity; actor.Contacts = contacts;
                actor.Bind(ActorExecution.Authority);
                var command = new PlayerCommand { Movement = Vector3.right, Facing = Vector3.right, Sprint = true };
                for (int i = 0; i < 30; i++) actor.SimulateMovement(command, 1f / 30, 1);
                Assert.That(contacts.ReplicaCount, Is.GreaterThan(0));
                Assert.That(pawn.transform.position.x, Is.InRange(19.2f, 19.6f), "The translated wall must block movement before the next physics step.");
                Assert.That(entity.WrapCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        sealed class RecordingSink : IPlayerCommandSink
        {
            public int Stops;
            public bool UsesLocalAimResolver => false;
            public void Submit(PlayerCommand command) { }
            public bool Request(PlayerAction action, int argument = 0) => false;
            public void Stop() { Stops++; }
        }
    }
}
