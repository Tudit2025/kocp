using System.Collections.Generic;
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
    public sealed class CharacterAiAdapter : MonoBehaviour, IAiActor, IAnimationStateSource, ICombatAffiliation
    {
        public GameWeaponController Weapons;
        public CharacterMotor Motor;
        public int Faction = 1;
        public float GunshotRadius = 32;
        [Min(.05f), Tooltip("Trigger interval for semi-auto and burst weapons. Automatic weapons hold the trigger during an AI burst.")]
        public float TriggerInterval = .24f;
        float nextTrigger;
        CharacterController capsule;
        ProceduralAnimator animationSource;
        readonly Dictionary<MonoBehaviour, bool> suspendedSources = new Dictionary<MonoBehaviour, bool>();
        MonoBehaviour previousSource;
        bool sourceEnabled, controlled, aiming, running, fireAllowed;
        Vector3 aim;
        Func<DamageableTarget, bool> previousFilter;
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
        public float Speed(bool run, bool crouch) => Motor.Speed(run, crouch);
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
        }
        void OnEnable()
        {
            BindExistingCharacter();
            if (!Available) return;
            AiWorld.Register(this);
            subscribed = Weapons; previousFilter = Weapons.TargetFilter;
            Weapons.TargetFilter = FilterTarget; Weapons.ShotFired += OnShot;
        }
        bool FilterTarget(DamageableTarget target)
        {
            if (previousFilter != null && !previousFilter(target)) return false;
            foreach (var actor in AiWorld.Actors)
                if (actor is CharacterAiAdapter other && other.Weapons && other.Weapons.Combatant == target)
                    // Perception authorizes firing; the fired pellet resolves cover on its actual ray.
                    return AiWorld.Hostile(this, other);
            return !controlled;
        }
        void OnShot(WeaponShot shot) { AiWorld.Emit(new AiNoise(this, shot.Origin, GunshotRadius, Time.time)); }
        public void TakeControl()
        {
            BindExistingCharacter();
            if (!Available) return;
            Weapons.Initialize();
            sight = GetComponent<AiPerception>();
            if (sight) sight.Bind(this);
            if (!controlled)
            {
                previousSource = animationSource.StateSource;
                sourceEnabled = previousSource && previousSource.enabled;
                previousAuthorization = Weapons.FireAuthorization; controlled = true;
                suspendedSources.Clear();
                foreach (var source in Root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (source != this && source is ICharacterCommandSource commands && commands.ControlledMotor == Motor)
                        suspendedSources.Add(source, source.enabled);
            }
            foreach (var source in suspendedSources.Keys) if (source) source.enabled = false;
            if (previousSource && previousSource != this) previousSource.enabled = false;
            animationSource.StateSource = this;
            Weapons.FireAuthorization = AuthorizeFire;
            Weapons.ClearCommand(); fireAllowed = false; nextTrigger = 0;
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
            foreach (var source in suspendedSources) if (source.Key) source.Key.enabled = source.Value;
            suspendedSources.Clear();
            controlled = false;
        }
        public void Command(Vector3 move, Vector3 facing, bool run, bool crouch, Vector3 targetAim, bool aimWeapon, bool fire)
        {
            if (!Available || !controlled) return;
            if (!Alive) { fireAllowed = false; Weapons.ClearCommand(); return; }
            aim = targetAim; aiming = aimWeapon; running = run && !Weapons.IsReloading;
            Motor.SetCommand(move, facing, running, crouch);
            fireAllowed = fire && !running;
            if (!fireAllowed) { Weapons.ClearCommand(); nextTrigger = 0; }
            bool moving = move.sqrMagnitude > .001f || Vector3.ProjectOnPlane(Motor.Velocity, Vector3.up).sqrMagnitude > .0025f;
            bool trigger = fireAllowed;
            if (fireAllowed && Weapons.State.Definition.fireMode != WeaponFireMode.Automatic)
            {
                trigger = Time.time >= nextTrigger;
                if (trigger) nextTrigger = Time.time + Mathf.Max(.05f, TriggerInterval);
            }
            // False pulses do not clear a weapon-owned burst already in progress.
            Weapons.SetCommand(trigger, trigger, running, aim, aiming && !Reloading, moving);
        }
        public bool Reload() => Alive && Weapons.RequestReload();
        public AnimationInput ReadAnimationState() => new AnimationInput {
            Velocity = Motor.Velocity, Grounded = Motor.Grounded, Crouch = Motor.Crouch,
            // Like player LMB fire, unaimed shots raise the gun without granting aimed accuracy.
            Sprint = running ? 1 : 0, Aim = (aiming || fireAllowed) && !Reloading ? 1 : 0,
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
            }
            subscribed = null;
            // Ragdoll temporarily suspends the state source and restores it on respawn.
            if (!animationSource || !animationSource.PhysicsOwnsPose) ReleaseControl();
        }
    }
}
