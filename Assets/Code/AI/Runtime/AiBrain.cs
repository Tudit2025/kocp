using UnityEngine;

namespace Kocp.AI
{
    public enum AiState { Patrol, Investigate, Engage, SeekCover, HoldCover, Search, Return, Dead }

    [DisallowMultipleComponent, RequireComponent(typeof(AiPerception), typeof(AiNavigation)), DefaultExecutionOrder(-250)]
    public sealed class AiBrain : MonoBehaviour
    {
        [Tooltip("Optional existing-character adapter. Auto-discovered on this object when empty.")]
        public MonoBehaviour ActorSource;
        public Transform[] PatrolPoints = new Transform[0];
        [Min(0), Tooltip("Base delay before reacting to a newly seen target. Reactions adds variation and context; tracking starts afterwards.")]
        public float ReactionSeconds = .6f;
        public float BurstSeconds = .45f, BurstPause = 1.25f, CoverRadius = 14;
        public AiReactionSettings Reactions = new AiReactionSettings();
        public AiAimSettings Aiming = new AiAimSettings();
        public AiShootingSettings Shooting = new AiShootingSettings();
        [Tooltip("Zero gives each actor its own aim noise. A fixed nonzero seed is useful for reviews.")]
        public int AimSeed;
        [Tooltip("Independent seed for choosing unaimed/aimed bursts. Zero gives each actor its own sequence.")]
        public int ShootingSeed;
        [Tooltip("Independent reaction-time seed. Zero gives each actor its own sequence.")]
        public int ReactionSeed;
        public bool ShowDebug;
        public AiState State { get; private set; } = AiState.Patrol;
        public AiPerception Perception { get; private set; }
        public AiNavigation Navigation { get; private set; }
        public IAiActor Actor { get; private set; }
        public int StateChanges { get; private set; }
        public AiAimController Aim { get; private set; }
        public AiShootingController FireControl { get; private set; }
        public AiReactionController Reaction { get; private set; }
        Vector3 home, homeFacing, aim;
        Vector3 knownPosition, knownAim, heardPosition;
        float knownAt = float.NegativeInfinity, heardAt = float.NegativeInfinity;
        float entered, nextDecision, nextCover, patrolWait;
        int patrolIndex;
        AiCoverPoint cover;
        bool bound, hadLife;
        void Start() { Initialize(); }
        public void Initialize()
        {
            if (bound) return;
            Actor = ActorSource as IAiActor;
            if (Actor == null) foreach (var component in GetComponents<MonoBehaviour>()) if (component is IAiActor value) { Actor = value; ActorSource = component; break; }
            if (Actor == null || !Actor.Available) { Debug.LogError("AI requires an adapter for an existing movable armed character.", this); enabled = false; return; }
            Perception = GetComponent<AiPerception>(); Navigation = GetComponent<AiNavigation>();
            home = Actor.Position; homeFacing = Actor.Root.forward; aim = Actor.AimPoint + homeFacing * 5;
            Aim = new AiAimController(Aiming ?? (Aiming = new AiAimSettings()), unchecked((uint)(AimSeed == 0 ? GetInstanceID() : AimSeed)));
            FireControl = new AiShootingController(Shooting ?? (Shooting = new AiShootingSettings()), ShootingSeed == 0 ? GetInstanceID() : ShootingSeed);
            Reaction = new AiReactionController(Reactions ?? (Reactions = new AiReactionSettings()),
                ReactionSeed == 0 ? unchecked(GetInstanceID() * 397 ^ 0x3176a59d) : ReactionSeed);
            Aim.Reset(aim);
            Perception.Bind(Actor); Navigation.Bind(Actor); Actor.TakeControl();
            bound = hadLife = true; entered = Time.time;
        }
        void OnEnable() { if (bound && Actor.Available) { ResetReactions(); Aim.Reset(aim); FireControl.Reset(); Actor.TakeControl(); Perception.ClearMemory(); Change(AiState.Patrol, Time.time); } }
        void Update()
        {
            if (!bound) Initialize();
            if (!bound) return;
            float now = Time.time;
            if (!Actor.Available || !Actor.Alive)
            {
                if (hadLife) { ResetReactions(); Change(AiState.Dead, now); Navigation.Suspend(); hadLife = false; }
                return;
            }
            if (!hadLife) { ResetReactions(); Actor.TakeControl(); Navigation.Bind(Actor); Perception.ClearMemory(); Change(AiState.Patrol, now); hadLife = true; }
            Perception.Tick(now);
            bool visible = Perception.CanSee(Perception.Target, out var visibleAim, out var region);
            float bearing = visible ? Vector3.Angle(Actor.Root.forward, Vector3.ProjectOnPlane(visibleAim - Actor.Eye, Vector3.up)) : 0;
            Reaction.Tick(Time.deltaTime, visible ? Perception.Target : null, ReactionSeconds, bearing, Actor.Suppression,
                Perception.HasClue(now), Perception.ClueTime, Actor.Suppression < .6f || Actor.NeedsReload || Actor.HealthFraction < .3f);
            // Tactical memory contains only recognized observations, not raw perception candidates.
            if (Reaction.VisualReady)
            { knownPosition = Perception.Target.Position; knownAim = visibleAim; knownAt = now; }
            if (Reaction.HearingReady && Reaction.AcceptedClueTime == Perception.ClueTime && heardAt != Reaction.AcceptedClueTime)
            {
                heardAt = Reaction.AcceptedClueTime; heardPosition = Perception.CluePosition;
                if (State == AiState.Investigate) { Navigation.Stop(); nextDecision = 0; }
            }
            if (now >= nextDecision) { nextDecision = now + .15f; Decide(now, visible); }
            bool run = State == AiState.SeekCover && !Actor.Reloading;
            bool crouch = State == AiState.HoldCover;
            Vector3 movement = Navigation.Steering(now, run, crouch);
            Aim.Translate(Kocp.Spatial.WorldSpace.Nearest(Actor.Root, Aim.Point) - Aim.Point);
            aim = Kocp.Spatial.WorldSpace.Nearest(Actor.Root, aim);
            float moving = Mathf.Max(movement.magnitude, Vector3.ProjectOnPlane(Actor.Velocity, Vector3.up).magnitude / Mathf.Max(.1f, Actor.Speed(false, false)));
            // Recognition is paid once here; the aim motor still owns observation/region/turn delays.
            Aim.Tick(Time.deltaTime, Reaction.VisualReady ? Perception.Target : null, region, visibleAim,
                Actor.Eye, Actor.Root.forward, 0, moving, Actor.Suppression);
            if (Reaction.VisualReady) aim = Aim.Point;
            else if (visible) { /* Keep the previous aim until this visual event has been processed. */ }
            else if (HasKnownTarget(now)) aim = KnownAim;
            else if (State == AiState.Investigate && Reaction.HearingReady) aim = HeardPosition;
            else if (movement.sqrMagnitude > .001f) aim = Actor.Eye + movement * 5;
            else aim = Actor.Eye + Quaternion.Euler(0, Mathf.Sin(now * .9f) * 35, 0) * homeFacing * 5;
            bool canShoot = State == AiState.Engage && Reaction.VisualReady && visible && Aim.Ready && !run && !Actor.Reloading && !Actor.NeedsReload;
            bool isMoving = movement.sqrMagnitude > .001f || Vector3.ProjectOnPlane(Actor.Velocity, Vector3.up).sqrMagnitude > .0025f;
            FireControl.Tick(Time.deltaTime, visible ? Perception.Target : null, region, canShoot, isMoving,
                Actor.Suppression, visible ? Vector3.Distance(Actor.Muzzle, visibleAim) : 0, BurstSeconds, BurstPause);
            bool fire = FireControl.Fire && Perception.CanFireAt(Perception.Target, aim);
            Vector3 facing = run && movement.sqrMagnitude > .001f ? movement : aim - Actor.Position;
            Actor.Command(movement, facing, run, crouch, aim, FireControl.Aiming, fire);
            if (Actor.NeedsReload && Actor.HasReserve && !Actor.Reloading && !run) Actor.Reload();
        }
        Vector3 KnownPosition => Kocp.Spatial.WorldSpace.Nearest(Actor.Root, knownPosition);
        Vector3 KnownAim => Kocp.Spatial.WorldSpace.Nearest(Actor.Root, knownAim);
        Vector3 HeardPosition => Kocp.Spatial.WorldSpace.Nearest(Actor.Root, heardPosition);
        bool HasKnownTarget(float now) => now - knownAt < Perception.MemorySeconds;
        void ResetReactions() { Reaction?.Reset(); knownAt = heardAt = float.NegativeInfinity; nextDecision = 0; }
        void Decide(float now, bool visible)
        {
            if (State == AiState.SeekCover)
            {
                if (!cover || now - entered > 9 || Failed()) { Change(AiState.Engage, now); nextCover = now + 5; }
                else if (Navigation.Status == AiNavigationStatus.Arrived) Change(AiState.HoldCover, now);
                return;
            }
            if (State == AiState.HoldCover)
            {
                if (now - entered > 1.8f && !Actor.Reloading && (Actor.Suppression > .7f || now - entered > 5))
                {
                    Vector3 peek = cover ? cover.PeekPosition : Actor.Position;
                    Change(Reaction.VisualReady ? AiState.Engage : AiState.Search, now);
                    Navigation.MoveTo(peek, now); nextCover = now + 5;
                }
                return;
            }
            if (Reaction.VisualReady)
            {
                if (State != AiState.Engage) Change(AiState.Engage, now);
                if (now >= nextCover && Reaction.ThreatReady)
                { nextCover = now + 4; if (TryCover(now)) return; }
                float preferred = Mathf.Clamp(Actor.WeaponRange * .45f, 5, 11);
                float d = Vector3.Distance(Actor.Position, KnownPosition);
                if (!AiVisibility.Clear(Actor.Muzzle, KnownAim, Actor.Root, Perception.Target.Root, Perception.OcclusionMask))
                { TryFiringPosition(now); return; }
                if (Actor.NeedsReload && !Actor.HasReserve)
                {
                    Vector3 retreat = Actor.Position + (Actor.Position - KnownPosition).normalized * 4;
                    Navigation.MoveTo(retreat, now); return;
                }
                if (d > preferred + 2)
                    Navigation.MoveTo(KnownPosition + (Actor.Position - KnownPosition).normalized * preferred, now);
                else if (Navigation.Status == AiNavigationStatus.Arrived || d < preferred - 1) Navigation.Stop();
                return;
            }
            // A raw candidate must not leak into Engage, navigation or search during recognition.
            if (visible) return;
            if (HasKnownTarget(now))
            {
                if (State != AiState.Search) Change(AiState.Search, now);
                if (Navigation.Status == AiNavigationStatus.Idle) Navigation.MoveTo(KnownPosition, now, .7f);
                return;
            }
            if (Reaction.HearingReady)
            {
                if (State != AiState.Investigate) Change(AiState.Investigate, now);
                if (Navigation.Status == AiNavigationStatus.Idle)
                    Navigation.MoveTo(new Vector3(HeardPosition.x, Actor.Position.y, HeardPosition.z), now, 1);
                return;
            }
            if (State != AiState.Patrol && State != AiState.Return) { Change(AiState.Return, now); Navigation.MoveTo(home, now); }
            if (State == AiState.Return)
            {
                if (Navigation.Status == AiNavigationStatus.Arrived || Failed() || now - entered > 12) Change(AiState.Patrol, now);
                return;
            }
            if (PatrolPoints.Length == 0) return;
            if (Navigation.Status == AiNavigationStatus.Arrived || Failed())
            { Navigation.Stop(); patrolIndex = (patrolIndex + 1) % PatrolPoints.Length; patrolWait = now + 1; }
            if (Navigation.Status == AiNavigationStatus.Idle && now >= patrolWait && PatrolPoints[patrolIndex])
                Navigation.MoveTo(PatrolPoints[patrolIndex].position, now);
        }
        bool Failed() => Navigation.Status == AiNavigationStatus.Partial || Navigation.Status == AiNavigationStatus.Unreachable || Navigation.Status == AiNavigationStatus.Stuck || Navigation.Status == AiNavigationStatus.OffNavMesh;
        void TryFiringPosition(float now)
        {
            if (Navigation.Status == AiNavigationStatus.Moving || Navigation.Status == AiNavigationStatus.Pending) return;
            Vector3 direction = Vector3.ProjectOnPlane(KnownPosition - Actor.Position, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            Vector3 offset = Actor.Muzzle - Actor.Position;
            foreach (var delta in new[] { right * 2.5f, -right * 2.5f, right * 4, -right * 4, direction * 3 })
            {
                Vector3 point = Actor.Position + delta;
                if (AiVisibility.Clear(point + offset, KnownAim, Actor.Root, Perception.Target.Root, Perception.OcclusionMask) && Navigation.CanReach(point))
                { Navigation.MoveTo(point, now); return; }
            }
        }
        bool TryCover(float now)
        {
            AiCoverPoint best = null; float score = CoverRadius * CoverRadius;
            foreach (var point in AiCoverPoint.Active)
            {
                if (!point || (point.Occupant && point.Occupant != this)) continue;
                if (!Kocp.Spatial.WorldSpace.SharesSpace(Actor.Root, point.transform)) continue;
                Vector3 position = Kocp.Spatial.WorldSpace.Nearest(Actor.Root, point.transform.position);
                float d = (position - Actor.Position).sqrMagnitude;
                if (d > score || AiVisibility.Clear(KnownAim, position + Vector3.up * Actor.Height * .6f, Perception.Target?.Root, Actor.Root)) continue;
                if (!Navigation.CanReach(point.transform.position)) continue;
                score = d; best = point;
            }
            if (!best || !best.Reserve(this)) return false;
            cover = best; Change(AiState.SeekCover, now);
            return Navigation.MoveTo(best.transform.position, now);
        }
        void Change(AiState state, float now)
        {
            if (State == state) return;
            if (cover && state != AiState.SeekCover && state != AiState.HoldCover) { cover.Release(this); cover = null; }
            Navigation.Stop(); State = state; entered = now; StateChanges++;
            Aim?.Reset(aim); FireControl?.Reset();
            if (Actor.Available) Actor.Command(Vector3.zero, Actor.Root.forward, false, false, aim, false, false);
        }
        void OnDisable()
        {
            if (cover) cover.Release(this); cover = null;
            if (Navigation) Navigation.Suspend();
            Aim?.Reset(aim); FireControl?.Reset();
            ResetReactions();
            if (bound) { Actor.ReleaseControl(); Perception.ClearMemory(); }
        }
        void OnGUI()
        {
            if (!ShowDebug || !bound || !Camera.main || !Actor.Available) return;
            Vector3 p = Camera.main.WorldToScreenPoint(Actor.Eye + Vector3.up * .35f);
            if (p.z > 0) GUI.Label(new Rect(p.x - 100, Screen.height - p.y, 280, 80), State + " / " + Navigation.Status + "\n" + FireControl.Phase +
                $"\n{Reaction.VisualKind}: {Reaction.VisualRemaining:F2}s  {(Reaction.VisualReady ? "ready" : "waiting")}" +
                $"\nHearing: {Reaction.HearingRemaining:F2}s  Cover: {Reaction.ThreatRemaining:F2}s");
        }
    }
}
