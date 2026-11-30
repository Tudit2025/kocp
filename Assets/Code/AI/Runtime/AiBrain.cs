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
        public float ReactionSeconds = .6f, BurstSeconds = .65f, BurstPause = 1.1f, CoverRadius = 14;
        public bool ShowDebug;
        public AiState State { get; private set; } = AiState.Patrol;
        public AiPerception Perception { get; private set; }
        public AiNavigation Navigation { get; private set; }
        public IAiActor Actor { get; private set; }
        public int StateChanges { get; private set; }
        Vector3 home, homeFacing, aim;
        float entered, nextDecision, nextCover, patrolWait, nextTrigger;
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
            Perception.Bind(Actor); Navigation.Bind(Actor); Actor.TakeControl();
            bound = hadLife = true; entered = Time.time;
        }
        void OnEnable() { if (bound && Actor.Available) { Actor.TakeControl(); Perception.ClearMemory(); Change(AiState.Patrol, Time.time); } }
        void Update()
        {
            if (!bound) Initialize();
            if (!bound) return;
            float now = Time.time;
            if (!Actor.Available || !Actor.Alive)
            {
                if (hadLife) { Change(AiState.Dead, now); Navigation.Suspend(); hadLife = false; }
                return;
            }
            if (!hadLife) { Actor.TakeControl(); Navigation.Bind(Actor); Perception.ClearMemory(); Change(AiState.Patrol, now); hadLife = true; }
            Perception.Tick(now);
            if (now >= nextDecision) { nextDecision = now + .15f; Decide(now); }
            bool run = State == AiState.SeekCover && !Actor.Reloading;
            bool crouch = State == AiState.HoldCover;
            Vector3 movement = Navigation.Steering(now, run, crouch);
            bool visible = Perception.CanSee(Perception.Target, out var visibleAim);
            if (visible) aim = visibleAim;
            else if (Perception.HasMemory(now)) aim = Perception.LastSeenAim;
            else if (State == AiState.Investigate) aim = Perception.CluePosition;
            else if (movement.sqrMagnitude > .001f) aim = Actor.Eye + movement * 5;
            else aim = Actor.Eye + Quaternion.Euler(0, Mathf.Sin(now * .9f) * 35, 0) * homeFacing * 5;
            float phase = Mathf.Repeat(now - entered - ReactionSeconds, BurstSeconds + BurstPause);
            bool fire = State == AiState.Engage && visible && now - entered >= ReactionSeconds && phase < BurstSeconds && !Actor.Reloading && !Actor.NeedsReload &&
                AiVisibility.Clear(Actor.Muzzle, visibleAim, Actor.Root, Perception.Target.Root, Perception.OcclusionMask);
            // Pulses work for semi-auto and automatic weapons; actual rate remains weapon-owned.
            bool pulse = fire && now >= nextTrigger;
            if (pulse) nextTrigger = now + .19f;
            Vector3 facing = run && movement.sqrMagnitude > .001f ? movement : aim - Actor.Position;
            Actor.Command(movement, facing, run, crouch, aim, State == AiState.Engage && visible, pulse);
            if (Actor.NeedsReload && Actor.HasReserve && !Actor.Reloading && !run) Actor.Reload();
        }
        void Decide(float now)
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
                    Change(Perception.HasMemory(now) ? AiState.Engage : AiState.Search, now);
                    Navigation.MoveTo(peek, now); nextCover = now + 5;
                }
                return;
            }
            if (Perception.Visible)
            {
                if (State != AiState.Engage) Change(AiState.Engage, now);
                if (now >= nextCover && (Actor.Suppression < .6f || Actor.NeedsReload || Actor.HealthFraction < .3f))
                { nextCover = now + 4; if (TryCover(now)) return; }
                float preferred = Mathf.Clamp(Actor.WeaponRange * .45f, 5, 11);
                float d = Vector3.Distance(Actor.Position, Perception.LastSeenPosition);
                if (!AiVisibility.Clear(Actor.Muzzle, Perception.LastSeenAim, Actor.Root, Perception.Target.Root, Perception.OcclusionMask))
                { TryFiringPosition(now); return; }
                if (Actor.NeedsReload && !Actor.HasReserve)
                {
                    Vector3 retreat = Actor.Position + (Actor.Position - Perception.LastSeenPosition).normalized * 4;
                    Navigation.MoveTo(retreat, now); return;
                }
                if (d > preferred + 2)
                    Navigation.MoveTo(Perception.LastSeenPosition + (Actor.Position - Perception.LastSeenPosition).normalized * preferred, now);
                else if (Navigation.Status == AiNavigationStatus.Arrived || d < preferred - 1) Navigation.Stop();
                return;
            }
            if (Perception.HasMemory(now))
            {
                if (State != AiState.Search) Change(AiState.Search, now);
                if (Navigation.Status == AiNavigationStatus.Idle) Navigation.MoveTo(Perception.LastSeenPosition, now, .7f);
                return;
            }
            if (Perception.HasClue(now))
            {
                if (State != AiState.Investigate) Change(AiState.Investigate, now);
                if (Navigation.Status == AiNavigationStatus.Idle)
                    Navigation.MoveTo(new Vector3(Perception.CluePosition.x, Actor.Position.y, Perception.CluePosition.z), now, 1);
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
            Vector3 direction = Vector3.ProjectOnPlane(Perception.LastSeenPosition - Actor.Position, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            Vector3 offset = Actor.Muzzle - Actor.Position;
            foreach (var delta in new[] { right * 2.5f, -right * 2.5f, right * 4, -right * 4, direction * 3 })
            {
                Vector3 point = Actor.Position + delta;
                if (AiVisibility.Clear(point + offset, Perception.LastSeenAim, Actor.Root, Perception.Target.Root, Perception.OcclusionMask) && Navigation.CanReach(point))
                { Navigation.MoveTo(point, now); return; }
            }
        }
        bool TryCover(float now)
        {
            AiCoverPoint best = null; float score = CoverRadius * CoverRadius;
            foreach (var point in AiCoverPoint.Active)
            {
                if (!point || (point.Occupant && point.Occupant != this)) continue;
                float d = (point.transform.position - Actor.Position).sqrMagnitude;
                if (d > score || AiVisibility.Clear(Perception.LastSeenAim, point.transform.position + Vector3.up * Actor.Height * .6f, Perception.Target?.Root, Actor.Root)) continue;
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
            if (Actor.Available) Actor.Command(Vector3.zero, Actor.Root.forward, false, false, aim, false, false);
        }
        void OnDisable()
        {
            if (cover) cover.Release(this); cover = null;
            if (Navigation) Navigation.Suspend();
            if (bound) { Actor.ReleaseControl(); Perception.ClearMemory(); }
        }
        void OnGUI()
        {
            if (!ShowDebug || !bound || !Camera.main || !Actor.Available) return;
            Vector3 p = Camera.main.WorldToScreenPoint(Actor.Eye + Vector3.up * .35f);
            if (p.z > 0) GUI.Label(new Rect(p.x - 70, Screen.height - p.y, 160, 25), State + " / " + Navigation.Status);
        }
    }
}
