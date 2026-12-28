using System;
using Kocp.WeaponAssets;
using Kocp.Combat;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public enum WeaponSwitchPhase { None, Lowering, Raising }

    // One loadout per owner. No character, animator, input device or scene is required.
    public sealed class WeaponSystem : IDisposable
    {
        readonly WeaponState[] states;
        bool triggerHeld, triggerPressed, wasTriggerHeld, sprinting;
        float clock, cycleRemaining, cycleDuration, semiPending;
        int burstRemaining;
        float burstReadyTime;
        int pendingIndex = -1;
        bool pendingHolster, processingShot;
        float switchElapsed, switchDuration;
        public WeaponSwitchPhase SwitchPhase { get; private set; }
        public bool IsSwitching => pendingIndex >= 0 || SwitchPhase != WeaponSwitchPhase.None;
        public bool IsActionBusy => IsReloading || IsSwitching || !Ready;
        public float SwitchPoseWeight => SwitchPhase == WeaponSwitchPhase.None ? 0 :
            Mathf.SmoothStep(0, 1, SwitchPhase == WeaponSwitchPhase.Lowering
                ? switchElapsed / switchDuration : 1 - switchElapsed / switchDuration);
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
        public bool CanBeginAction => !IsReloading && !IsSwitching && Ready && cycleRemaining <= 0 && pendingIndex < 0 && !pendingHolster;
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
            try { for (int i = 0; i < states.Length; i++) states[i] = new WeaponState(definitions[i]); }
            catch { Dispose(); throw; }
            EquipNow(Mathf.Clamp(startingWeapon, 0, states.Length - 1));
        }

        public WeaponState StateAt(int index) => states[index];
        public void Dispose() { foreach (var state in states) state?.Dispose(); }
        public float SpreadHalfAngleDegrees(float suppression) => WeaponBallistics.IsProjectile(State.Definition.delivery)
            ? 0 : State.EffectiveHalfAngleDegrees(suppression);
        public void SetCommand(bool held, bool pressed, bool sprint, Vector3 aim, bool aiming = false, bool moving = false)
        {
            triggerHeld = held; triggerPressed |= pressed; sprinting = sprint; InputAimPoint = aim;
            requestedAim = aiming; requestedMove = moving;
            requestedAccuracyState = aiming && !moving && !sprint ? WeaponAccuracyState.Aimed : WeaponAccuracyState.Unaimed;
            ApplyAccuracyState();
        }
        void ApplyAccuracyState() => State.SetAccuracyState(Holstered || IsActionBusy ? WeaponAccuracyState.Unaimed : requestedAccuracyState);
        public void SetAimPoint(Vector3 aim) => InputAimPoint = aim;
        public void SetAimAngularSpeed(float degreesPerSecond) => State.SetAimAngularSpeed(degreesPerSecond);
        public void ClearCommand()
        { triggerHeld = triggerPressed = wasTriggerHeld = false; semiPending = 0; burstRemaining = 0; }

        public void RequestEquip(int index)
        {
            if (index < 0 || index >= states.Length || SwitchPhase != WeaponSwitchPhase.None) return;
            if (index == CurrentIndex) { pendingIndex = -1; return; }
            pendingIndex = index; pendingHolster = false; ClearCommand(); State.SetAimAngularSpeed(0);
            if (IsReloading) Reload.Cancel();
            if (!IsReloading && Ready) BeginSwitch();
            ApplyAccuracyState();
        }

        public void CycleWeapon(int delta) => RequestEquip(((CurrentIndex + delta) % Count + Count) % Count);
        public void ToggleHolster()
        {
            if (IsSwitching) return;
            ClearCommand();
            if (IsReloading || !Ready)
            { pendingHolster = true; if (IsReloading) Reload.Cancel(); }
            else Holstered = !Holstered;
            ApplyAccuracyState();
        }

        public bool RequestReload()
        {
            if (Holstered || IsSwitching || sprinting || cycleRemaining > 0 || !Ready) return false;
            semiPending = 0; burstRemaining = 0; bool started = Reload.Begin(); ApplyAccuracyState(); return started;
        }

        public bool CancelReload() => Reload.Cancel();
        public void Suspend() { pendingIndex = -1; pendingHolster = false; SwitchPhase = WeaponSwitchPhase.None; switchElapsed = 0; Reload.Cancel(true); ClearCommand(); State.SetAimAngularSpeed(0); requestedAccuracyState = WeaponAccuracyState.Unaimed; ApplyAccuracyState(); }

        static float SwitchSeconds(float seconds) => float.IsFinite(seconds) ? Mathf.Clamp(seconds, .05f, 2) : .2f;
        void BeginSwitch()
        {
            SwitchPhase = WeaponSwitchPhase.Lowering; switchElapsed = 0;
            switchDuration = SwitchSeconds(State.Definition.animationProfile.lowerWeaponSeconds);
        }
        void AdvanceSwitch(float dt)
        {
            // Consume each phase once, including a frame that crosses both boundaries.
            while (SwitchPhase != WeaponSwitchPhase.None)
            {
                float step = Mathf.Min(dt, switchDuration - switchElapsed);
                switchElapsed += step; dt -= step;
                if (switchElapsed < switchDuration) break;
                if (SwitchPhase == WeaponSwitchPhase.Lowering)
                {
                    SwitchPhase = WeaponSwitchPhase.Raising; switchElapsed = 0;
                    switchDuration = SwitchSeconds(states[pendingIndex].Definition.animationProfile.raiseWeaponSeconds);
                    EquipNow(pendingIndex);
                }
                else { SwitchPhase = WeaponSwitchPhase.None; switchElapsed = 0; }
            }
        }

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
            AdvanceSwitch(dt);
            Reload.Tick(dt);
            if (!IsReloading && Ready && SwitchPhase == WeaponSwitchPhase.None)
            {
                if (pendingIndex >= 0) BeginSwitch();
                if (pendingHolster) { pendingHolster = false; Holstered = !Holstered; }
            }
            ApplyAccuracyState();
            semiPending = Mathf.Max(0, semiPending - dt);
            if (sprinting || IsSwitching) { burstRemaining = 0; semiPending = 0; }
            if (triggerPressed && !wasTriggerHeld && !sprinting && !IsSwitching && burstRemaining == 0) semiPending = .22f;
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
            bool allowed = permitted && !Holstered && !IsSwitching && !sprinting && pendingIndex < 0 && !pendingHolster && Ready;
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
    
        public void RecordReplicaShot(int index, GunplayShot shot)
        { if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index)); if (index != CurrentIndex) EquipNow(index); LastShot = shot; }
        public WeaponReplicaState[] CaptureAmmunition()
        {
            var result = new WeaponReplicaState[Count];
            for (int i = 0; i < Count; i++)
            {
                var state = states[i];
                result[i] = new WeaponReplicaState { Index = i, Rounds = state.Rounds, Reserve = state.Reserve, Shots = state.ShotCount,
                    Magazine = state.MagazineInstalled, Cover = state.CoverOpen, Cycle = state.NeedsCycle, Reloading = state.Reloading,
                    Bloom = state.BloomDegrees, Stance = state.StanceSpreadDegrees, AimSpeed = state.AimAngularSpeed,
                    Recoil = state.RecoilOffset, Accuracy = state.AccuracyState };
            }
            return result;
        }
        public void ApplyAmmunitionReplica(WeaponReplicaState[] values)
        {
            if (values == null || values.Length != Count) throw new ArgumentException("Incomplete ammunition replica.");
            for (int i = 0; i < Count; i++)
                if (values[i] == null || values[i].Index != i || !values[i].IsValid || values[i].Rounds > states[i].Definition.capacity)
                    throw new ArgumentException("Invalid ammunition replica.");
            for (int i = 0; i < Count; i++) states[i].ApplyReplica(values[i]);
        }
        public WeaponReplicaState CaptureReplica() => new WeaponReplicaState {
            Index = CurrentIndex, Rounds = State.Rounds, Reserve = State.Reserve, Shots = State.ShotCount,
            Holstered = Holstered, Reloading = IsReloading, Switching = IsSwitching, Sprinting = IsSprinting,
            Magazine = State.MagazineInstalled, Cover = State.CoverOpen, Cycle = State.NeedsCycle,
            ReloadStage = Reload.AuthoredStageIndex, ReloadProgress = Reload.Progress, SwitchWeight = SwitchPoseWeight,
            CycleVisual = CycleVisual, Bloom = State.BloomDegrees, Stance = State.StanceSpreadDegrees,
            AimSpeed = State.AimAngularSpeed, Aim = EffectiveAimPoint, Recoil = State.RecoilOffset, Accuracy = State.AccuracyState };
        public void ApplyReplica(WeaponReplicaState s)
        {
            if (s == null || !s.IsValid || s.Index >= Count || s.Rounds > states[s.Index].Definition.capacity)
                throw new ArgumentException("Invalid weapon replica.");
            if (CurrentIndex != s.Index) EquipNow(s.Index);
            ClearCommand(); Holstered = s.Holstered; sprinting = s.Sprinting; InputAimPoint = s.Aim;
            AimPointResolver = null; State.ApplyReplica(s); Reload.ApplyReplica(s);
            // No Tick, reload Commit or ProcessFire is invoked by replacement.
            SwitchPhase = s.Switching ? WeaponSwitchPhase.Lowering : WeaponSwitchPhase.None;
            switchDuration = 1; switchElapsed = s.SwitchWeight; pendingIndex = -1;
        }
    
    }
}
