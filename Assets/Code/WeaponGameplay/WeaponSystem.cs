using System;
using Kocp.WeaponAssets;
using Kocp.Combat;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // One loadout per owner. No character, animator, input device or scene is required.
    public sealed class WeaponSystem
    {
        readonly WeaponState[] states;
        bool triggerHeld, triggerPressed, wasTriggerHeld, sprinting;
        float clock, cycleRemaining, cycleDuration, semiPending;
        int burstRemaining;
        float burstReadyTime;
        int pendingIndex = -1;
        bool pendingHolster, processingShot;
        bool requestedAim, requestedMove;
        float nextDeniedTrace;
        public Transform DiagnosticOwner;
        public string DiagnosticRole = "actor";
        WeaponAccuracyState requestedAccuracyState = WeaponAccuracyState.Unaimed;

        public Func<bool> ActionReady;
        // Optional host projection, e.g. camera raycasting after recoil shifts the reticle.
        public Func<Vector3, Vector3> AimPointResolver;
        bool Ready => ActionReady == null || ActionReady();
        public int Count => states.Length;
        public int CurrentIndex { get; private set; }
        public WeaponState State => states[CurrentIndex];
        public WeaponReloadSession Reload { get; private set; }
        public bool Holstered { get; private set; }
        public bool IsReloading => Reload.Active;
        public bool IsSprinting => sprinting;
        public bool WantsFire => State.Definition.fireMode == WeaponFireMode.Automatic ? triggerHeld : semiPending > 0 || burstRemaining > 0;
        public Vector3 InputAimPoint { get; private set; }
        public Vector3 EffectiveAimPoint => AimPointResolver != null
            ? AimPointResolver(InputAimPoint + State.RecoilOffset) : InputAimPoint + State.RecoilOffset;
        public GunplayShot LastShot { get; private set; }
        public bool CanBeginAction => !IsReloading && Ready && cycleRemaining <= 0 && pendingIndex < 0 && !pendingHolster;
        public float CycleVisual => cycleRemaining > 0 ? Mathf.Sin((1 - cycleRemaining / cycleDuration) * Mathf.PI) : 0;
        public event Action Equipping;
        public event Action<int> EquippedChanged;
        public event Action<ReloadStageSetting> ReloadStageStarted, ReloadEventCommitted;
        public event Action<bool> ReloadFinished;
        public event Action<GunplayShot> GunplayResolved;
        public event Action<WeaponShot> ShotFired;

        public WeaponSystem(WeaponDefinition[] definitions, int startingWeapon = 0)
        {
            if (definitions == null || definitions.Length == 0)
                throw new ArgumentException("A loadout requires at least one weapon", nameof(definitions));
            states = new WeaponState[definitions.Length];
            for (int i = 0; i < states.Length; i++) states[i] = new WeaponState(definitions[i]);
            EquipNow(Mathf.Clamp(startingWeapon, 0, states.Length - 1));
        }

        public WeaponState StateAt(int index) => states[index];
        public float SpreadHalfAngleDegrees(float suppression) => WeaponBallistics.IsProjectile(State.Definition.delivery)
            ? 0 : State.EffectiveHalfAngleDegrees(suppression);
        public void SetCommand(bool held, bool pressed, bool sprint, Vector3 aim, bool aiming = false, bool moving = false)
        {
            triggerHeld = held; triggerPressed |= pressed; sprinting = sprint; InputAimPoint = aim;
            requestedAim = aiming; requestedMove = moving;
            requestedAccuracyState = aiming && !moving && !sprint ? WeaponAccuracyState.Aimed : WeaponAccuracyState.Unaimed;
            ApplyAccuracyState();
        }
        void ApplyAccuracyState() => State.SetAccuracyState(Holstered || IsReloading ? WeaponAccuracyState.Unaimed : requestedAccuracyState);
        public void SetAimPoint(Vector3 aim) => InputAimPoint = aim;
        public void SetAimAngularSpeed(float degreesPerSecond) => State.SetAimAngularSpeed(degreesPerSecond);
        public void ClearCommand()
        { triggerHeld = triggerPressed = wasTriggerHeld = false; semiPending = 0; burstRemaining = 0; }

        public void RequestEquip(int index)
        {
            if (index < 0 || index >= states.Length || index == CurrentIndex) return;
            pendingIndex = index; ClearCommand();
            if (IsReloading) Reload.Cancel();
            if (!IsReloading && Ready) EquipNow(index);
        }

        public void CycleWeapon(int delta) => RequestEquip(((CurrentIndex + delta) % Count + Count) % Count);
        public void ToggleHolster()
        {
            ClearCommand();
            if (IsReloading || !Ready)
            { pendingHolster = true; if (IsReloading) Reload.Cancel(); }
            else Holstered = !Holstered;
            ApplyAccuracyState();
        }

        public bool RequestReload()
        {
            if (Holstered || sprinting || cycleRemaining > 0 || !Ready) return false;
            semiPending = 0; burstRemaining = 0; bool started = Reload.Begin(); ApplyAccuracyState(); return started;
        }

        public bool CancelReload() => Reload.Cancel();
        public void Suspend() { Reload.Cancel(true); ClearCommand(); State.SetAimAngularSpeed(0); requestedAccuracyState = WeaponAccuracyState.Unaimed; ApplyAccuracyState(); }

        void EquipNow(int index)
        {
            State.SetAimAngularSpeed(0);
            State.SetAccuracyState(WeaponAccuracyState.Unaimed);
            Equipping?.Invoke();
            CurrentIndex = index; pendingIndex = -1; cycleRemaining = 0; wasTriggerHeld = false; Holstered = false;
            Reload = new WeaponReloadSession(State);
            Reload.StageStarted += stage => ReloadStageStarted?.Invoke(stage);
            Reload.EventCommitted += stage => ReloadEventCommitted?.Invoke(stage);
            Reload.Finished += cancelled =>
            {
                ReloadFinished?.Invoke(cancelled);
                if (cancelled && State.Definition.animationProfile.feedStyle == FeedStyle.Tube && State.Rounds > 0 && State.NeedsCycle)
                    StartCycle();
            };
            if (State.NeedsCycle && State.Definition.manualCycle && State.MagazineInstalled && !State.CoverOpen && State.Rounds > 0)
                StartCycle();
            ApplyAccuracyState();
            EquippedChanged?.Invoke(index);
        }

        public void Tick(float dt)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            clock += dt;
            ApplyAccuracyState();
            foreach (var state in states) state.RecoverGunplay(dt);
            if (cycleRemaining > 0)
            {
                cycleRemaining = Mathf.Max(0, cycleRemaining - dt);
                if (cycleRemaining == 0) State.CompleteCycle();
            }
            Reload.Tick(dt);
            if (!IsReloading && Ready)
            {
                if (pendingIndex >= 0) EquipNow(pendingIndex);
                if (pendingHolster) { pendingHolster = false; Holstered = !Holstered; }
            }
            ApplyAccuracyState();
            semiPending = Mathf.Max(0, semiPending - dt);
            if (sprinting) { burstRemaining = 0; semiPending = 0; }
            if (triggerPressed && !wasTriggerHeld && !sprinting && burstRemaining == 0) semiPending = .22f;
            wasTriggerHeld = triggerHeld; triggerPressed = false;
            if (triggerHeld && IsReloading && State.Definition.animationProfile.feedStyle == FeedStyle.Tube && State.Rounds > 0)
                Reload.Cancel();
        }

        void StartCycle()
        {
            if(State.Definition.animationProfile&&State.Definition.animationProfile.feedStyle==FeedStyle.Crossbow&&State.Rounds==0)return;
            cycleDuration = State.Definition.manualCycle ? State.Definition.cycleSeconds : Mathf.Min(.09f, State.Definition.secondsPerShot * .65f);
            cycleRemaining = cycleDuration;
        }

        public bool ProcessFire(IWeaponShotWorld world, Vector3 origin, Vector3 aimOrigin,
            float suppression = 1, int randomSeed = 1337, bool permitted = true)
        {
            var state = State;
            var definition = state.Definition;
            bool allowed = permitted && !Holstered && !sprinting && pendingIndex < 0 && !pendingHolster && Ready;
            if (processingShot || !WantsFire || !state.CanFire(clock, allowed))
            {
                TraceDenied(processingShot ? "reentrant" : Holstered ? "holstered" : sprinting ? "sprinting" :
                    !allowed ? "not_permitted_or_action_busy" : state.Reloading ? "reloading" : !state.MechanismReady ? "mechanism_not_ready" :
                    state.Rounds <= 0 ? "empty" : "cooldown_or_no_pending_trigger");
                return false;
            }
            if (definition.fireMode == WeaponFireMode.Burst && burstRemaining == 0 && clock < burstReadyTime) return false;
            if (world == null) throw new ArgumentNullException(nameof(world));
            Vector3 cursor = EffectiveAimPoint;
            uint seed = unchecked((uint)randomSeed + (uint)(state.ShotCount + 1) * 747796405u + (uint)CurrentIndex * 2891336453u);
            processingShot = true;
            using var traceScope = CombatTrace.BeginShot();
            try
            {
                if (CombatTrace.Enabled)
                {
                    var record = TraceState("shot_begin");
                    record.seed = seed; record.origin = origin; record.aimOrigin = aimOrigin; record.effectiveAim = cursor;
                    record.suppression = suppression;
                    record.weaponShot = state.ShotCount + 1; record.cameraAimProjection = AimPointResolver != null;
                    record.spreadHalfAngleDegrees = SpreadHalfAngleDegrees(suppression);
                    CombatTrace.Write(record);
                }
                LastShot = world.Resolve(new WeaponFireContext(definition, origin, aimOrigin, cursor, state.BloomDegrees, suppression, seed, state.StanceSpreadDegrees));
                state.TryFire(clock, true);
                if (CombatTrace.Enabled)
                {
                    var record = TraceState("shot_end");
                    record.seed = seed; record.blocked = LastShot.Blocked; record.hitPellets = LastShot.Hits;
                    record.origin = origin; record.aimOrigin = aimOrigin; record.effectiveAim = LastShot.Cursor;
                    record.suppression = suppression; record.cameraAimProjection = AimPointResolver != null;
                    record.spreadHalfAngleDegrees = LastShot.SpreadHalfAngleDegrees;
                    record.healthDamage = LastShot.HealthDamage; record.armorDamage = LastShot.ArmorDamage;
                    record.reason = WeaponBallistics.IsProjectile(definition.delivery) ? "projectile_launched" : "resolved";
                    foreach (var pellet in LastShot.Pellets) { record.healthLost += pellet.Damage.HealthLost; record.deferredDamage += pellet.Damage.DeferredDamage; }
                    CombatTrace.Write(record);
                }
                if (definition.fireMode == WeaponFireMode.Burst)
                {
                    if (burstRemaining == 0) burstRemaining = definition.burstCount;
                    burstRemaining--;
                    if (state.Rounds == 0) burstRemaining = 0;
                    if (burstRemaining == 0) burstReadyTime = clock + definition.burstRecovery;
                }
                Vector3 direction=(cursor-origin).normalized,up=GunplayMath.ShotUp(direction);
                state.AddGunplayImpulse(up,seed,suppression,Vector3.Cross(up,direction));
                semiPending = 0; StartCycle();
                GunplayResolved?.Invoke(LastShot);
                // One event per accepted shell, regardless of pellet count.
                ShotFired?.Invoke(new WeaponShot(definition.id, origin, LastShot.Pellets[0].End, LastShot.Hits > 0));
                return true;
            }
            catch (Exception e)
            {
                if (CombatTrace.Enabled) { var record = TraceState("shot_error"); record.reason = e.GetType().Name + ": " + e.Message; CombatTrace.Write(record); }
                throw;
            }
            finally { processingShot = false; }
        }

        public void TraceDenied(string reason)
        {
            if (!CombatTrace.Enabled || (!triggerHeld && !WantsFire) || clock < nextDeniedTrace) return;
            nextDeniedTrace = clock + .5f;
            var record = TraceState("fire_gate"); record.reason = reason; CombatTrace.Write(record);
        }
        WeaponShotTrace TraceState(string kind)
        {
            var s = State; var d = s.Definition;
            return new WeaponShotTrace { kind = kind, weapon = d.id, delivery = d.delivery.ToString(),
                spreadModel = WeaponBallistics.IsProjectile(d.delivery) ? "projectile_launch" : "angular_ray_v1",
                shooter = DiagnosticOwner ? DiagnosticOwner.gameObject.GetInstanceID() : 0,
                shooterName = DiagnosticOwner ? DiagnosticOwner.name : "standalone", role = DiagnosticRole,
                scene = DiagnosticOwner ? DiagnosticOwner.gameObject.scene.path : null,
                rounds = s.Rounds, reserve = s.Reserve, weaponShot = s.ShotCount, pellets = d.pellets,
                inputAim = InputAimPoint, recoil = s.RecoilOffset, accuracyState = s.AccuracyState.ToString(),
                aimedHalfAngleDegrees = d.aimedHalfAngleDegrees, maxHalfAngleDegrees = d.maxHalfAngleDegrees,
                bloomDegrees = s.BloomDegrees, stanceSpreadDegrees = s.StanceSpreadDegrees,
                aimAngularSpeed = s.AimAngularSpeed, turnSpreadDegrees = s.TurnSpreadDegrees, recoveryHalfAngleDegrees = s.RecoveryHalfAngleDegrees,
                damage = d.damage, penetration = d.penetration, range = d.range, secondsPerShot = d.secondsPerShot,
                unaimedHalfAngleDegrees = d.unaimedHalfAngleDegrees, bloomPerShotDegrees = d.bloomPerShotDegrees,
                spreadRecoveryRate = d.spreadRecoveryRate, recoilPerShot = d.recoilPerShot,
                aiming = requestedAim, moving = requestedMove, sprinting = sprinting };
        }
    }
}
