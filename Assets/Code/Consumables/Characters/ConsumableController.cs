using System;
using Kocp.Audio;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.ProceduralAnimation;
using Kocp.Throwables;
using Kocp.Throwables.Animation;
using UnityEngine;

namespace Kocp.Consumables.Characters
{
    [DisallowMultipleComponent, DefaultExecutionOrder(1060)]
    public sealed class ConsumableController : MonoBehaviour, ICharacterSpeedModifier, IThrowableStock
    {
        public ConsumableCatalog Catalog;
        public DamageableTarget Target;
        public ProceduralAnimator Animation;
        public CharacterMotor Motor;
        public ThrowableLauncher Launcher;
        public RigidbodyThrowableSpawner Spawner;
        public ProceduralThrowAdapter ThrowAnimation;
        public SoundPlaybackSystem Sounds;
        [Range(1, ThrowBallistics.DefaultRange)] public float MaximumThrowRange = ThrowBallistics.DefaultRange;
        public float ThrowRange => Mathf.Clamp(MaximumThrowRange, 1, ThrowBallistics.DefaultRange);
        public ConsumableInventory Inventory { get; } = new ConsumableInventory();
        public bool ExternalDeathSettlement { get; set; }
        public ConsumableDefinition Prepared { get; private set; }
        public bool UsingMedical { get; private set; }
        public bool Busy => replicaBusy || UsingMedical || (ThrowAnimation && ThrowAnimation.Busy);
        public float Progress => !HasSimulationAuthority ? replicaProgress : UsingMedical && Animation ? Animation.Controller.InteractionProgress : 0;
        public float SpeedMultiplier => UsingMedical && Prepared ? Prepared.MovementMultiplier : 1;
        public Vector3 AimPoint { get; private set; }
        public event Action<ConsumableDefinition, bool> Finished;
        GameObject held;
        bool bound;
        HandSide hand;
        public int Remaining => Prepared && Prepared.IsThrowable ? Inventory.Count(Prepared) : 0;
        public bool TrySpend(Func<bool> spawn) => HasSimulationAuthority && Prepared && Prepared.IsThrowable && Target && Target.Alive && Inventory.TryCommit(Prepared, spawn);

        public void Initialize()
        {
            if (bound) return;
            if (!Catalog) Catalog = ConsumableCatalog.Load();
            Inventory.Register(Catalog);
            if (!Target) Target = GetComponent<DamageableTarget>();
            if (!Animation) Animation = GetComponent<ProceduralAnimator>();
            if (!Motor) Motor = GetComponent<CharacterMotor>();
            if (!Launcher) Launcher = GetComponent<ThrowableLauncher>();
            if (!Spawner) Spawner = GetComponent<RigidbodyThrowableSpawner>();
            if (!ThrowAnimation) ThrowAnimation = GetComponent<ProceduralThrowAdapter>();
            if (!Catalog || !Target || !Animation || !Launcher || !Spawner || !ThrowAnimation) return;
            Animation.Initialize(); hand = WeaponHandRoles.PrimaryFor(Animation.Rig.CreateMetrics());
            ThrowAnimation.Animation = Animation; ThrowAnimation.Launcher = Launcher; ThrowAnimation.Hand = hand;
            Launcher.Definition = Catalog.ThrowSettings; Launcher.SpawnProvider = Spawner; Launcher.Owner = gameObject;
            Launcher.Initialize(); Launcher.Session.Stock = this; Launcher.VelocityResolver = SolveVelocity;
            Animation.InteractionCompleted += CompleteMedical;
            ThrowAnimation.ReleaseAttempted += ThrowReleased;
            Target.Damaged += Damaged; Target.Incapacitated += Died; Target.Reset += ResetAction;
            if (Motor) Motor.RegisterSpeedModifier(this);
            AimPoint = transform.position + transform.forward * 7; bound = true;
        }
        void Start() => Initialize();
        void OnEnable() { if (Application.isPlaying) Initialize(); }
        public bool Prepare(ConsumableDefinition item)
        {
            if (!HasSimulationAuthority) return RequestRemote?.Invoke(ConsumableCommand.Prepare, item ? item.Id : null) ?? false;
            Initialize();
            if (!bound || !isActiveAndEnabled || Busy || !Target.Alive || !item || Inventory.Count(item) == 0 ||
                Animation.PhysicsOwnsPose || Animation.ThrowActive || Animation.Controller.InteractionPhase != InteractionPhase.None) return false;
            if (Animation.PoseModifier is IUpperBodyActionGate gate && !gate.CanBeginUpperBodyAction) return false;
            if (!ConsumableSelection.CanUse(item, Target.Vitals) || (item.IsThrowable && !item.ThrowablePrefab)) return false;
            ClearHeld(); Prepared = item;
            if (item.IsThrowable) { Spawner.Prefab = item.ThrowablePrefab; Spawner.NextTriggerSettings = null; }
            if (item.HeldPrefab)
            {
                held = Instantiate(item.HeldPrefab, transform); held.name = "Held " + item.Id;
                foreach (var part in held.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 2;
                foreach (var collider in held.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            }
            ThrowAnimation.HeldVisual = item.IsThrowable ? held : null;
            Play(item.PrepareSound); SyncHeld(); return true;
        }
        public bool Confirm()
        {
            if (!HasSimulationAuthority) return RequestRemote?.Invoke(ConsumableCommand.Confirm, null) ?? false;
            if (!bound || !isActiveAndEnabled || !Prepared || Busy || !Target.Alive || Inventory.Count(Prepared) == 0) return false;
            if (Prepared.IsThrowable)
            {
                Vector3 direction = ClampAimPoint(AimPoint) - transform.position;
                bool started = ThrowAnimation.TryThrow(direction.sqrMagnitude > .0001f ? direction : transform.forward);
                if (started) Play(Prepared.UseSound);
                return started;
            }
            if (!ConsumableSelection.CanUse(Prepared, Target.Vitals)) return false;
            float seconds = Prepared.UseSeconds;
            var request = new InteractionRequest(hand, ContactPose(), .25f, seconds - .65f, .25f, .15f)
            { Curl = .8f, ApproachOffset = new Vector3(.02f, .08f, -.1f),
                ContactOffset = Prepared.Motion == MedicalMotion.Injection ? new Vector3(0, 0, .025f) : Vector3.zero };
            if (!Animation.BeginInteraction(request)) return false;
            UsingMedical = true; Play(Prepared.UseSound); return true;
        }
        public void SetAimPoint(Vector3 point)
        {
            if (!AnimationMath.Finite(point)) return;
            AimPoint = ClampAimPoint(point);
        }
        Vector3 ClampAimPoint(Vector3 point)
        {
            point = Kocp.Spatial.WorldSpace.Nearest(transform, point);
            var horizontal = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            var clamped = transform.position + Vector3.ClampMagnitude(horizontal, ThrowRange);
            return new Vector3(clamped.x, point.y, clamped.z);
        }
        public Vector3 SolveVelocity(Vector3 origin, Vector3 direction, Vector3 inherited)
        {
            Vector3 gravity = Spawner && Spawner.TryGetLaunchParameters(out var parameters) ? parameters.Gravity : Physics.gravity;
            // Re-clamp at release because the actor may have moved during the throw animation.
            // Do not inherit movement: the world-space release speed must stay constant.
            return ThrowBallistics.TrySolve(origin, ClampAimPoint(AimPoint), gravity, ThrowRange, out var velocity)
                ? velocity : new Vector3(float.NaN, float.NaN, float.NaN);
        }
        Pose ContactPose()
        {
            var local = Prepared.ContactLocal;
            var metrics = Animation.Rig.CreateMetrics();
            local *= metrics.Size;
            return new Pose(transform.TransformPoint(local), transform.rotation * Quaternion.Euler(Prepared.ContactEuler));
        }
        // Validate interruption and update the target before the animator's LateUpdate can complete the action.
        void Update()
        {
            if (!HasSimulationAuthority || !bound) return;
            if (Prepared && (!Target.Alive || !Animation.isActiveAndEnabled || Animation.PhysicsOwnsPose)) { Cancel(); return; }
            if (UsingMedical && Prepared)
            {
                if (Prepared.InterruptOnMovement && Motor && Motor.Velocity.sqrMagnitude > .04f) { Cancel(); return; }
                var pose = ContactPose();
                if (Prepared.Motion == MedicalMotion.Bandage)
                    pose.position += transform.right * (Mathf.Sin(Progress * Mathf.PI * 8) * .025f);
                Animation.UpdateInteractionTarget(pose);
            }
        }
        void LateUpdate() => SyncHeld();
        public void SyncHeld()
        {
            if (!held || !Animation || (ThrowAnimation && ThrowAnimation.Busy)) return;
            if (Prepared && !held.activeSelf) held.SetActive(true);
            var pose = Animation.ReadThrowPose(hand);
            if (Prepared && !Prepared.IsThrowable)
            {
                pose.position += pose.rotation * new Vector3(0, 0, .025f);
                if (Prepared.Motion == MedicalMotion.Injection) pose.rotation *= Quaternion.Euler(-90, 0, 0);
            }
            held.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
        void CompleteMedical()
        {
            if (!HasSimulationAuthority || !UsingMedical || !Prepared) return;
            var item = Prepared; UsingMedical = false;
            bool success = isActiveAndEnabled && Target && Target.Alive && !Animation.Controller.InteractionWasCancelled &&
                Inventory.TryCommit(item, () => MedicalEffects.Apply(item, Target));
            Prepared = null; ClearHeld();
            if (success)
            {
                Play(item.CompleteSound);
                if (item.CompletionEffect) { var fx = Instantiate(item.CompletionEffect, transform.position + Vector3.up, Quaternion.identity); fx.Play(true); }
            }
            else Play(item.CancelSound);
            Finished?.Invoke(item, success);
        }
        void ThrowReleased(bool success)
        {
            var item = Prepared;
            if (success) { Prepared = null; ClearHeld(); }
            Finished?.Invoke(item, success);
        }
        void Damaged(TargetHit hit)
        { if (UsingMedical && Prepared && Prepared.InterruptOnDamage) Cancel(); }
        void Died(TargetHit hit)
        {
            if (!HasSimulationAuthority) return;
            Cancel(); int i = 0;
            if (ExternalDeathSettlement) return;
            foreach (var stack in Inventory.Drain())
            {
                float angle = i++ * 2.399963f;
                ConsumablePickup.Create(stack.Item, stack.Count, transform.position + new Vector3(Mathf.Cos(angle), .12f, Mathf.Sin(angle)) * .45f, transform);
            }
        }
        void ResetAction() => Cancel();
        public void Cancel()
        {
            if (!HasSimulationAuthority) { RequestRemote?.Invoke(ConsumableCommand.Cancel, null); return; }
            var item = Prepared; bool medical = UsingMedical; UsingMedical = false; Prepared = null;
            if (medical && Animation) Animation.CancelInteraction();
            if (ThrowAnimation && ThrowAnimation.Busy && Animation) Animation.CancelThrow();
            ClearHeld(); if (item) Play(item.CancelSound);
        }
        void Play(SoundCue cue) { if (Sounds && cue) Sounds.TryPlay(new SoundRequest(cue, transform.position + Vector3.up, GetInstanceID())); }
        void ClearHeld()
        {
            if (ThrowAnimation) ThrowAnimation.HeldVisual = null;
            if (held) { held.SetActive(false); if (Application.isPlaying) Destroy(held); else DestroyImmediate(held); }
            held = null;
        }
        void OnDisable()
        {
            if (HasSimulationAuthority) Cancel();
            else { Prepared = null; UsingMedical = replicaBusy = false; ClearHeld(); }
            if (!bound) return;
            Animation.InteractionCompleted -= CompleteMedical; ThrowAnimation.ReleaseAttempted -= ThrowReleased;
            Target.Damaged -= Damaged; Target.Incapacitated -= Died; Target.Reset -= ResetAction;
            if (Motor) Motor.UnregisterSpeedModifier(this);
            Launcher.Session.Stock = null; Launcher.VelocityResolver = null;
            if (Sounds) Sounds.ReleaseEmitter(GetInstanceID()); bound = false;
        }
    
        public bool HasSimulationAuthority { get; set; } = true;
        public Func<ConsumableCommand, string, bool> RequestRemote;
        bool replicaBusy;
        float replicaProgress;
        public ConsumableReplicaState CaptureReplica(bool includeInventory) => new ConsumableReplicaState {
            Prepared = Prepared ? Prepared.Id : null, Medical = UsingMedical, Busy = Busy, Progress = Progress,
            Inventory = includeInventory ? Inventory.CaptureReplica() : null };
        public void ApplyReplica(ConsumableReplicaState s, bool includeInventory = true)
        {
            if (HasSimulationAuthority) throw new InvalidOperationException("Cannot overwrite authoritative consumables.");
            if (s == null || !float.IsFinite(s.Progress) || s.Progress < 0 || s.Progress > 1) throw new ArgumentException("Invalid consumable replica.");
            Initialize();
            if (includeInventory && s.Inventory != null) Inventory.ApplyReplica(Catalog, s.Inventory);
            var item = Array.Find(Catalog.Items, x => x && x.Id == s.Prepared);
            if (Prepared != item)
            {
                ClearHeld(); Prepared = item;
                if (item && item.HeldPrefab)
                {
                    held = Instantiate(item.HeldPrefab, transform); held.name = "Held " + item.Id;
                    foreach (var c in held.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
                if (item && item.IsThrowable) Spawner.Prefab = item.ThrowablePrefab;
            }
            UsingMedical = s.Medical; replicaBusy = s.Busy; replicaProgress = s.Progress;
            SyncHeld();
        }
    
    }
}
