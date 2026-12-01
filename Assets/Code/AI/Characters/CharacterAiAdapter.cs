using Kocp.PlayerControl;
using Kocp.CharacterMotion;
using Kocp.Combat;
using System;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.AI.Characters
{
    // Attach to the existing character: no bone names, model paths or second vitals store.
    [DisallowMultipleComponent, DefaultExecutionOrder(-400)]
    public sealed class CharacterAiAdapter : MonoBehaviour, IAiActor, IAnimationStateSource
    {
        public GameWeaponController Weapons;
        public CharacterMotor Motor;
        public int Faction = 1;
        public float GunshotRadius = 32;
        CharacterController capsule;
        ProceduralAnimator animationSource;
        WeaponGameInput input;
        MonoBehaviour previousSource;
        bool inputEnabled, sourceEnabled, controlled, aiming, running, fireAllowed;
        Vector3 aim;
        Func<DamageableTarget, bool> previousFilter;
        Func<DamageableTarget, Vector3, bool> previousPointFilter;
        Func<bool> previousAuthorization;
        GameWeaponController subscribed;
        AiPerception sight;
        public Transform Root => Motor ? Motor.transform : transform;
        public bool Available => isActiveAndEnabled && Weapons && Weapons.Combatant && Motor && capsule && animationSource;
        public bool Alive => Available && Weapons.Combatant.Alive && !animationSource.PhysicsOwnsPose;
        public int Team => Faction;
        public Vector3 Position => Root.position;
        public Vector3 Eye => Weapons.Combatant.ZoneCenter((int)HitZone.Head);
        public Vector3 AimPoint => Weapons.Combatant.ZoneCenter((int)HitZone.UpperChest);
        public Vector3 Muzzle => Weapons.Equipped ? Weapons.Equipped.Muzzle.position : AimPoint;
        public Vector3 Velocity => Motor.Velocity;
        public float BrakingAcceleration => Motor.Deceleration;
        public float Radius => capsule.radius * Mathf.Max(Mathf.Abs(Root.lossyScale.x), Mathf.Abs(Root.lossyScale.z));
        public float Height => Motor.StandingHeight * Mathf.Abs(Root.lossyScale.y);
        public float HealthFraction => Weapons.Combatant.Health / Weapons.Combatant.MaximumHealth;
        public float Suppression => Weapons.Combatant.Suppression;
        public float WeaponRange => Weapons.State != null ? Weapons.State.Definition.range : 12;
        public bool NeedsReload => Weapons.State != null && (Weapons.State.Rounds == 0 || !Weapons.State.MagazineInstalled || Weapons.State.CoverOpen);
        public bool HasReserve => Weapons.State != null && Weapons.State.Reserve > 0;
        public bool Reloading => Weapons.IsReloading;
        public float Speed(bool run, bool crouch) => crouch ? Motor.CrouchSpeed : run ? Motor.RunSpeed : Motor.WalkSpeed;
        public void BindExistingCharacter()
        {
            if (!Weapons) Weapons = GetComponent<GameWeaponController>();
            if (!Weapons) Weapons = GetComponentInParent<GameWeaponController>();
            if (!Weapons) Weapons = GetComponentInChildren<GameWeaponController>();
            if (!Weapons) return;
            animationSource = Weapons.Animation;
            if (!Motor) Motor = Weapons.GetComponent<CharacterMotor>();
            if (!Motor) Motor = Weapons.GetComponentInParent<CharacterMotor>();
            if (!Motor) Motor = Weapons.GetComponentInChildren<CharacterMotor>();
            if (Motor) capsule = Motor.GetComponent<CharacterController>();
            input = Weapons.GetComponent<WeaponGameInput>();
        }
        void OnEnable()
        {
            BindExistingCharacter();
            if (!Available) return;
            AiWorld.Register(this);
            subscribed = Weapons; previousFilter = Weapons.TargetFilter;
            previousPointFilter = Weapons.TargetPointFilter; Weapons.TargetPointFilter = FilterPoint;
            Weapons.TargetFilter = FilterTarget; Weapons.ShotFired += OnShot;
        }
        bool FilterTarget(DamageableTarget target)
        {
            if (previousFilter != null && !previousFilter(target)) return false;
            foreach (var actor in AiWorld.Actors)
                if (actor is CharacterAiAdapter other && other.Weapons && other.Weapons.Combatant == target)
                    return AiWorld.Hostile(this, other) && (!controlled || (sight && sight.CanSee(other, out _)));
            return !controlled;
        }
        void OnShot(WeaponShot shot) { AiWorld.Emit(new AiNoise(this, shot.Origin, GunshotRadius, Time.time)); }
        bool FilterPoint(DamageableTarget target, Vector3 point) => (previousPointFilter == null || previousPointFilter(target, point)) &&
            (!controlled || (sight && sight.CanSeePoint(point, TargetRoot(target))));
        Transform TargetRoot(DamageableTarget target)
        {
            foreach (var actor in AiWorld.Actors)
                if (actor is CharacterAiAdapter other && other.Weapons && other.Weapons.Combatant == target) return other.Root;
            return target.transform;
        }
        public void TakeControl()
        {
            BindExistingCharacter();
            if (!Available) return;
            Weapons.Initialize();
            sight = GetComponent<AiPerception>();
            if (sight) sight.Bind(this);
            if (!controlled)
            {
                previousSource = animationSource.StateSource; inputEnabled = input && input.enabled;
                sourceEnabled = previousSource && previousSource.enabled;
                previousAuthorization = Weapons.FireAuthorization; controlled = true;
            }
            if (input) input.enabled = false;
            if (previousSource && previousSource != this) previousSource.enabled = false;
            animationSource.StateSource = this;
            Weapons.FireAuthorization = AuthorizeFire;
            Weapons.ClearCommand(); fireAllowed = false;
        }
        bool AuthorizeFire() => controlled && fireAllowed && Alive && (previousAuthorization == null || previousAuthorization()) &&
            sight && sight.CanFireAt(sight.Target, Weapons.EffectiveAimPoint);
        public void ReleaseControl()
        {
            if (!controlled) return;
            fireAllowed = false; aiming = running = false;
            if (Weapons) { Weapons.ClearCommand(); if (Weapons.FireAuthorization == (Func<bool>)AuthorizeFire) Weapons.FireAuthorization = previousAuthorization; }
            if (Motor) Motor.Stop();
            if (animationSource && animationSource.StateSource == this) animationSource.StateSource = previousSource;
            if (previousSource && previousSource != this) previousSource.enabled = sourceEnabled;
            if (input) input.enabled = inputEnabled;
            controlled = false;
        }
        public void Command(Vector3 move, Vector3 facing, bool run, bool crouch, Vector3 targetAim, bool aimWeapon, bool fire)
        {
            if (!Available || !controlled) return;
            if (!Alive) { fireAllowed = false; Weapons.ClearCommand(); return; }
            aim = targetAim; aiming = aimWeapon; running = run && !Weapons.IsReloading;
            Motor.SetCommand(move, facing, running, crouch);
            fireAllowed = fire && !running;
            if (!fireAllowed) Weapons.ClearCommand();
            bool moving = move.sqrMagnitude > .001f || Vector3.ProjectOnPlane(Motor.Velocity, Vector3.up).sqrMagnitude > .0025f;
            Weapons.SetCommand(fireAllowed, fireAllowed, running, aim, aiming && !Reloading, moving);
        }
        public bool Reload() => Alive && Weapons.RequestReload();
        public AnimationInput ReadAnimationState() => new AnimationInput {
            Velocity = Motor.Velocity, Grounded = Motor.Grounded, Crouch = Motor.Crouch,
            Sprint = running ? 1 : 0, Aim = aiming && !Reloading ? 1 : 0,
            Weapon = Weapons.Holstered ? 0 : 1, AimPoint = Weapons.EffectiveAimPoint,
            LookPoint = aim, LookWeight = .6f
        };
        void OnDisable()
        {
            AiWorld.Unregister(this);
            if (subscribed)
            {
                subscribed.ShotFired -= OnShot;
                if (subscribed.TargetFilter == (Func<DamageableTarget, bool>)FilterTarget) subscribed.TargetFilter = previousFilter;
                if (subscribed.TargetPointFilter == (Func<DamageableTarget, Vector3, bool>)FilterPoint) subscribed.TargetPointFilter = previousPointFilter;
            }
            subscribed = null;
            // Ragdoll temporarily suspends the state source and restores it on respawn.
            if (!animationSource || !animationSource.PhysicsOwnsPose) ReleaseControl();
        }
    }
}
