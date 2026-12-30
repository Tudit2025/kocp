using System;
using Kocp.Combat;
using Kocp.MatchFlow.Unity;
using Kocp.PlayerControl;
using UnityEngine;

namespace Kocp.MatchFlow.Integration
{
    /// <summary>Life notification and input capability adapter. Does not settle resources, infer killers or spawn actors.</summary>
    public sealed class CombatFlowParticipant : MonoBehaviour, IMatchParticipantBinding, IPlayerCommandPolicy
    {
        [Min(1)] public int ParticipantId = 1, SquadId = 1;
        public DamageableTarget Target;
        public WeaponGameInput Input;
        MatchFlowHost host;
        MatchSession session;
        DamageableTarget subscribedTarget;
        WeaponGameInput gatedInput;
        LifeKey boundLife;
        public ParticipantRegistration Registration => new ParticipantRegistration(ParticipantId, SquadId);
        public bool IsReady => isActiveAndEnabled && Target && Target.HasSimulationAuthority && Target.Alive && Input;
        public bool GroundCommandsAllowed => session != null && session.TryGetParticipant(ParticipantId, out var player) &&
            player.Life.Equals(boundLife) && (player.Capabilities & ParticipantCapabilities.GroundActions) != 0;
        public bool TrainingCommandsAllowed => session == null;

        public void Bind(MatchFlowHost owner, MatchSession match)
        {
            if (session != null) throw new InvalidOperationException("Participant is already bound to a session.");
            if (!Target || !Input || !Target.HasSimulationAuthority) throw new InvalidOperationException("Bind an authoritative actor and its input explicitly.");
            if (!match.TryGetParticipant(ParticipantId, out var player) || player.SquadId != SquadId) throw new InvalidOperationException("Participant registration differs from roster.");
            host = owner; session = match; Attach(Target, Input, player.Life);
        }
        /// <summary>Called by the spawn owner after equipment/health/map setup, before ConfirmLanded.</summary>
        public void BindInsertionActor(LifeKey life, DamageableTarget target, WeaponGameInput input)
        {
            if (session == null || !session.TryGetParticipant(ParticipantId, out var player) ||
                !player.Life.Equals(life) || player.Phase != LifePhase.Insertion || !target || !target.Alive || !target.HasSimulationAuthority || !input)
                throw new InvalidOperationException("A live authoritative actor and current reserved insertion life are required.");
            Detach(); Target = target; Input = input; Attach(target, input, life);
        }
        void Attach(DamageableTarget target, WeaponGameInput input, LifeKey life)
        {
            subscribedTarget = target; gatedInput = input; boundLife = life;
            target.Incapacitated += Died; input.AddCommandPolicy(this);
        }
        void Died(TargetHit hit)
        {
            var current = session;
            var life = boundLife;
            if (current == null) return;
            if (host) host.SynchronizeTime();
            if (session != current) return;
            // Existing TargetHit has no durable attacker provenance. Never invent a kill award.
            current.ReportDeath(life); gatedInput?.RefreshCommandPolicy();
        }
        void LateUpdate() { if (gatedInput) gatedInput.RefreshCommandPolicy(); }
        void Detach()
        {
            if (subscribedTarget) subscribedTarget.Incapacitated -= Died;
            if (gatedInput) gatedInput.RemoveCommandPolicy(this);
            subscribedTarget = null; gatedInput = null;
        }
        public void Dispose() { Detach(); session = null; host = null; }
        void OnDisable()
        {
            var current = session;
            var life = boundLife;
            if (current != null && current.Running)
            { if (host) host.SynchronizeTime(); if (session == current) current.Disconnect(life); }
            // Scope disposal releases the gate. Disabling a binding must never reopen a disconnected actor's input.
            if (gatedInput) gatedInput.RefreshCommandPolicy();
        }
    }
}
