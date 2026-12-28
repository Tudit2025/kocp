using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using Kocp.CharacterMotion;
using Kocp.PlayerControl;
using UnityEngine;

namespace Kocp.Networking.FishNet
{
    /// <summary>Prediction adapter for the existing motor. No alternate movement implementation.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(ActorSimulation))]
    public sealed class FishNetMotor : NetworkBehaviour
    {
        public struct MoveData : IReplicateData
        {
            public PlayerCommand Command;
            uint tick;
            public uint GetTick() => tick;
            public void SetTick(uint value) => tick = value;
            public void Dispose() { }
        }
        public struct MotorReconcile : IReconcileData
        {
            public CharacterMotionState State;
            public float SpeedMultiplier;
            uint tick;
            public uint GetTick() => tick;
            public void SetTick(uint value) => tick = value;
            public void Dispose() { }
        }

        public ActorSimulation Actor;
        readonly PlayerCommandBuffer input = new PlayerCommandBuffer();
        float speedMultiplier = 1;
        bool subscribed;

        public bool SubmitMovement(PlayerCommand command)
        {
            if (!IsClientInitialized || !IsOwner) return false;
            // This stream owns locomotion only. Combat must not execute on a prediction replay.
            command.FireHeld = command.FirePressed = false;
            return input.Submit(command, Time.unscaledTimeAsDouble);
        }

        public override void OnStartNetwork()
        {
            if (!Actor) Actor = GetComponent<ActorSimulation>();
            if (!Actor.Motor) Actor.Motor = GetComponent<CharacterMotor>();
            if (!NetworkObject.EnablePrediction || !NetworkObject.EnableStateForwarding)
                throw new System.InvalidOperationException("FishNetMotor requires prediction and state forwarding on its NetworkObject.");
            // Until combat snapshots are integrated, do not silently run an unsynchronized armed actor.
            if (Actor.HasCombat)
                throw new System.InvalidOperationException("FishNetMotor currently supports locomotion actors; combat replication must be bound separately.");
            Actor.Bind(IsServerInitialized ? ActorExecution.Authority : ActorExecution.Predicted);
            TimeManager.OnTick += OnTick;
            subscribed = true;
        }
        public override void OnOwnershipClient(NetworkConnection previousOwner) { input.Clear(); }
        public override void OnOwnershipServer(NetworkConnection previousOwner)
        {
            input.Clear();
            if (Actor && Actor.Motor) Actor.Motor.Stop();
        }
        public override void OnStopNetwork()
        {
            if (subscribed) TimeManager.OnTick -= OnTick;
            subscribed = false; input.Clear();
            if (Actor && Actor.IsBound) Actor.Bind(ActorExecution.Suspended);
        }

        void OnTick()
        {
            var command = IsOwner ? input.Consume(Time.unscaledTimeAsDouble, .25) : default;
            Move(new MoveData { Command = command });
            CreateReconcile();
        }
        [Replicate]
        void Move(MoveData data, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            if (!Actor || !Actor.IsBound) return;
            if (IsServerInitialized) speedMultiplier = Actor.Motor.SpeedMultiplier;
            // Unknown input deliberately stops instead of allowing an unbounded held movement command.
            var command = state.ContainsCreated() && data.Command.IsValid ? data.Command : default;
            Actor.SimulateMovement(command, (float)TimeManager.TickDelta, speedMultiplier);
        }
        public override void CreateReconcile()
        {
            ReconcileMotor(new MotorReconcile { State = Actor.Motor.CaptureState(), SpeedMultiplier = speedMultiplier });
        }
        [Reconcile]
        void ReconcileMotor(MotorReconcile data, Channel channel = Channel.Unreliable)
        {
            if (!data.State.IsValid || !float.IsFinite(data.SpeedMultiplier) || data.SpeedMultiplier < 0) return;
            speedMultiplier = data.SpeedMultiplier;
            Actor.RestoreMovement(data.State);
        }
    }
}
