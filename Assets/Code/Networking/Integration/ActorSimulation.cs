using System;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.PlayerControl;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Kocp.WorldMap;
using UnityEngine;

namespace Kocp.Networking
{
    public enum ActorExecution { Suspended, Authority, Predicted, Replica }

    /// <summary>Owns scheduling, not gameplay state. Networking and local tests use the same owners.</summary>
    public sealed class ActorSimulation : MonoBehaviour
    {
        public CharacterMotor Motor;
        public GameWeaponController Weapons;
        public DamageableTarget Health;
        public ProceduralAnimator Animation;
        public MapEntity Entity;
        public MapReplicaSystem Contacts;
        public ActorExecution Execution { get; private set; } = ActorExecution.Suspended;
        public bool IsBound { get; private set; }
        public bool HasCombat => Weapons || Health;
        bool motorAutomatic, weaponAutomatic, healthAutomatic, animationAutomatic, wrapAutomatic, weaponAuthority, healthAuthority;

        public void Bind(ActorExecution execution)
        {
            if (!Motor) throw new InvalidOperationException("An actor simulation requires its existing CharacterMotor.");
            if (!IsBound)
            {
                motorAutomatic = Motor.AutomaticSimulation;
                if (Weapons) { weaponAutomatic = Weapons.AutomaticSimulation; weaponAuthority = Weapons.HasSimulationAuthority; }
                if (Health) { healthAutomatic = Health.AutomaticSimulation; healthAuthority = Health.HasSimulationAuthority; }
                if (Animation) animationAutomatic = Animation.AutomaticEvaluation;
                if (Entity) wrapAutomatic = Entity.AutomaticWrapping;
                IsBound = true;
            }
            Motor.AutomaticSimulation = false;
            if (Weapons) { Weapons.ClearCommand(); Weapons.AutomaticSimulation = false; Weapons.HasSimulationAuthority = execution == ActorExecution.Authority; }
            if (Health) { Health.AutomaticSimulation = false; Health.HasSimulationAuthority = execution == ActorExecution.Authority; }
            if (Animation) Animation.AutomaticEvaluation = execution != ActorExecution.Authority && execution != ActorExecution.Suspended;
            if (Entity) Entity.AutomaticWrapping = false;
            Motor.Stop(); Execution = execution;
        }

        public void SimulateMovement(PlayerCommand command, float seconds, float speedMultiplier)
        {
            if (!IsBound || (Execution != ActorExecution.Authority && Execution != ActorExecution.Predicted)) return;
            if (!command.IsValid) command = default;
            if (Health && !Health.Alive) { Motor.Stop(); return; }
            RefreshContacts();
            Motor.SetCommand(command.Movement, command.Facing, command.Sprint, command.Crouch);
            Motor.Simulate(seconds, speedMultiplier);
            if (Entity) Entity.WrapNow();
        }

        // Never call during prediction replay. Pose-dependent muzzle geometry is evaluated before firing.
        public void SimulateAuthority(PlayerCommand command, float seconds)
        {
            if (!IsBound || Execution != ActorExecution.Authority) return;
            if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!command.IsValid) command = default;
            if (Health) Health.Advance(seconds, Motor.Velocity.sqrMagnitude > .0025f);
            bool alive = !Health || Health.Alive;
            if (Weapons)
            {
                Weapons.SetCommand(alive && command.FireHeld, alive && command.FirePressed, command.Sprint,
                    command.AimPoint, command.Aiming, command.Moving);
                Weapons.Tick(seconds);
            }
            if (Animation) Animation.Evaluate(new AnimationInput
            {
                Velocity = Motor.Velocity, Grounded = Motor.Grounded, Crouch = Motor.Crouch,
                Sprint = command.Sprint ? 1 : 0, Aim = command.Aiming || command.FireHeld ? 1 : 0,
                AimPoint = Weapons ? Weapons.EffectiveAimPoint : command.AimPoint,
                Weapon = Weapons && !Weapons.Holstered ? 1 : 0
            }, seconds);
            if (Weapons && alive) { Weapons.SampleAimMotion(seconds); Weapons.ProcessFire(); }
        }

        public void RestoreMovement(CharacterMotionState state)
        {
            if (!IsBound) return;
            Motor.RestoreState(state);
            if (Entity) Entity.NotifyPositionChanged();
            RefreshContacts();
        }

        void RefreshContacts()
        {
            if (!Contacts) return;
            Contacts.RefreshContacts();
            // Explicit ticks/replays may run before Unity's next physics step.
            // Publish translated collider transforms before CharacterController/stance queries.
            Physics.SyncTransforms();
        }

        // Explicit local-tool handover only. A network disconnect must Suspend rather than restore authority.
        public void ReleaseToLocal()
        {
            if (!IsBound) return;
            Motor.Stop(); Motor.AutomaticSimulation = motorAutomatic;
            if (Weapons) { Weapons.ClearCommand(); Weapons.AutomaticSimulation = weaponAutomatic; Weapons.HasSimulationAuthority = weaponAuthority; }
            if (Health) { Health.AutomaticSimulation = healthAutomatic; Health.HasSimulationAuthority = healthAuthority; }
            if (Animation) Animation.AutomaticEvaluation = animationAutomatic;
            if (Entity) Entity.AutomaticWrapping = wrapAutomatic;
            Execution = ActorExecution.Suspended; IsBound = false;
        }
        void OnDisable() { if (IsBound && Motor) Bind(ActorExecution.Suspended); }
    }
}
