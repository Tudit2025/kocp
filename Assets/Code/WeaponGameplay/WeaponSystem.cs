using System;
using Kocp.WeaponAssets;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // One loadout per owner. No character, animator, input device or scene is required.
    public sealed class WeaponSystem
    {
        readonly WeaponState[] states;
        bool triggerHeld, triggerPressed, wasTriggerHeld, sprinting;
        float clock, cycleRemaining, cycleDuration, semiPending;
        int pendingIndex = -1;
        bool pendingHolster, processingShot;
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
        public bool WantsFire => State.Definition.fireMode == WeaponFireMode.Automatic ? triggerHeld : semiPending > 0;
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
        public float CurrentAccuracy(float suppression) => State.Accuracy * suppression;
        public void SetCommand(bool held, bool pressed, bool sprint, Vector3 aim, bool aiming = false, bool moving = false)
        {
            triggerHeld = held; triggerPressed |= pressed; sprinting = sprint; InputAimPoint = aim;
            requestedAccuracyState = aiming && !moving && !sprint ? WeaponAccuracyState.Aimed : WeaponAccuracyState.Unaimed;
            ApplyAccuracyState();
        }
        void ApplyAccuracyState() => State.SetAccuracyState(Holstered || IsReloading ? WeaponAccuracyState.Unaimed : requestedAccuracyState);
        public void SetAimPoint(Vector3 aim) => InputAimPoint = aim;
        public void ClearCommand()
        { triggerHeld = triggerPressed = wasTriggerHeld = false; semiPending = 0; }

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
            semiPending = 0; bool started = Reload.Begin(); ApplyAccuracyState(); return started;
        }

        public bool CancelReload() => Reload.Cancel();
        public void Suspend() { Reload.Cancel(true); ClearCommand(); requestedAccuracyState = WeaponAccuracyState.Unaimed; ApplyAccuracyState(); }

        void EquipNow(int index)
        {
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
            if (triggerPressed && !wasTriggerHeld) semiPending = .22f;
            wasTriggerHeld = triggerHeld; triggerPressed = false;
            if (triggerHeld && IsReloading && State.Definition.animationProfile.feedStyle == FeedStyle.Tube && State.Rounds > 0)
                Reload.Cancel();
        }

        void StartCycle()
        {
            cycleDuration = State.Definition.manualCycle ? State.Definition.cycleSeconds : Mathf.Min(.09f, State.Definition.secondsPerShot * .65f);
            cycleRemaining = cycleDuration;
        }

        public bool ProcessFire(IWeaponShotWorld world, Vector3 origin, Vector3 aimOrigin,
            float suppression = 1, int randomSeed = 1337, bool permitted = true)
        {
            var state = State;
            var definition = state.Definition;
            bool allowed = permitted && !Holstered && !sprinting && pendingIndex < 0 && !pendingHolster && Ready;
            if (processingShot || !WantsFire || !state.CanFire(clock, allowed)) return false;
            if (world == null) throw new ArgumentNullException(nameof(world));
            Vector3 cursor = EffectiveAimPoint;
            uint seed = unchecked((uint)randomSeed + (uint)(state.ShotCount + 1) * 747796405u + (uint)CurrentIndex * 2891336453u);
            processingShot = true;
            try
            {
                LastShot = world.Resolve(new WeaponFireContext(definition, origin, aimOrigin, cursor, state.Bloom, suppression, seed, state.StanceLoss));
                state.TryFire(clock, true);
                state.AddGunplayImpulse(GunplayMath.ShotUp(cursor - origin));
                semiPending = 0; StartCycle();
                GunplayResolved?.Invoke(LastShot);
                // One event per accepted shell, regardless of pellet count.
                ShotFired?.Invoke(new WeaponShot(definition.id, origin, LastShot.Pellets[0].End, LastShot.Hits > 0));
                return true;
            }
            finally { processingShot = false; }
        }
    }
}
