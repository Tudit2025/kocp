using UnityEngine;
using UnityEngine.AI;

namespace Kocp.AI
{
    public enum AiNavigationStatus { Idle, Pending, Moving, Arrived, Partial, Unreachable, Stuck, OffNavMesh }

    [DisallowMultipleComponent]
    public sealed class AiNavigation : MonoBehaviour
    {
        public int AgentTypeId;
        public float RepathInterval = .4f, StuckSeconds = 1.5f;
        public AiNavigationStatus Status { get; private set; }
        public Vector3 Destination { get; private set; }
        public NavMeshAgent Agent { get; private set; }
        IAiActor actor;
        Vector3 progressPosition;
        float nextRequest, lastProgress;
        int retries;
        int requestedFrame;
        bool requested;
        public void Bind(IAiActor value)
        {
            actor = value;
            Agent = actor.Root.GetComponent<NavMeshAgent>();
            if (!Agent) Agent = actor.Root.gameObject.AddComponent<NavMeshAgent>();
            Agent.updatePosition = Agent.updateRotation = Agent.updateUpAxis = false;
            Agent.autoTraverseOffMeshLink = false;
            Agent.agentTypeID = AgentTypeId;
            Agent.radius = actor.Radius + .04f; Agent.height = actor.Height;
            Agent.acceleration = Mathf.Max(.01f, actor.BrakingAcceleration); Agent.autoBraking = true; Agent.stoppingDistance = .35f;
            Agent.avoidancePriority = 35 + Mathf.Abs(GetInstanceID() % 30);
            Status = AiNavigationStatus.Idle; requested = false;
        }
        public bool MoveTo(Vector3 destination, float now, float stopDistance = .35f)
        {
            destination = Kocp.Spatial.WorldSpace.Nearest(actor?.Root, destination);
            if (!Ready()) { Status = AiNavigationStatus.OffNavMesh; return false; }
            if (requested && (destination - Destination).sqrMagnitude < .25f &&
                (Status == AiNavigationStatus.Moving || Status == AiNavigationStatus.Pending || Status == AiNavigationStatus.Arrived)) return true;
            if (requested && now < nextRequest) return true;
            var filter = new NavMeshQueryFilter { agentTypeID = AgentTypeId, areaMask = Agent.areaMask };
            if (!NavMesh.SamplePosition(destination, out var hit, Mathf.Max(1, actor.Height), filter) ||
                Mathf.Abs(hit.position.y - destination.y) > actor.Height)
            { Stop(); Status = AiNavigationStatus.Unreachable; return false; }
            Destination = hit.position; Agent.stoppingDistance = stopDistance; Agent.isStopped = false;
            if (!Agent.SetDestination(Destination)) { Stop(); Status = AiNavigationStatus.Unreachable; return false; }
            requestedFrame = Time.frameCount;
            requested = true; nextRequest = now + RepathInterval; lastProgress = now;
            progressPosition = actor.Position; retries = 0; Status = AiNavigationStatus.Pending; return true;
        }
        bool Ready()
        {
            if (actor == null || !actor.Available || !actor.Alive || !Agent) return false;
            if (!Agent.enabled) Agent.enabled = true;
            return Agent.isOnNavMesh;
        }
        public Vector3 Steering(float now, bool run, bool crouch)
        {
            if (!requested) return Vector3.zero;
            if (!Ready()) { Status = AiNavigationStatus.OffNavMesh; return Vector3.zero; }
            Agent.radius = actor.Radius + .04f; Agent.height = actor.Height;
            Agent.speed = Mathf.Max(.05f, actor.Speed(run, crouch));
            float braking = Mathf.Max(.01f, actor.BrakingAcceleration);
            Agent.acceleration = braking;
            // Warp clears the old path before the native navigation update publishes its replacement.
            // pathPending can briefly be false too; do not classify that transient as unreachable.
            if (Agent.pathPending || (Status == AiNavigationStatus.Pending && Time.frameCount <= requestedFrame + 1))
            { Status = AiNavigationStatus.Pending; return Vector3.zero; }
            float distance = Vector3.ProjectOnPlane(Destination - actor.Position, Vector3.up).magnitude;
            if ((!Agent.hasPath || Agent.remainingDistance <= Agent.stoppingDistance + .08f) &&
                distance <= Agent.stoppingDistance + .15f && Mathf.Abs(Destination.y - actor.Position.y) < .5f)
            {
                Agent.isStopped = true;
                // Reaching the radius starts braking; arrival means the actual motor has settled.
                Status = Vector3.ProjectOnPlane(actor.Velocity, Vector3.up).sqrMagnitude < .01f ?
                    AiNavigationStatus.Arrived : AiNavigationStatus.Moving;
                return Vector3.zero;
            }
            if (!Agent.hasPath || Agent.pathStatus != NavMeshPathStatus.PathComplete)
            { var status = Agent.hasPath ? AiNavigationStatus.Partial : AiNavigationStatus.Unreachable; Stop(); Status = status; return Vector3.zero; }
            // The prototype has continuous walkable surfaces; unsupported links fail explicitly.
            if (Agent.isOnOffMeshLink) { Stop(); Status = AiNavigationStatus.Unreachable; return Vector3.zero; }
            Agent.isStopped = false;
            if (Vector3.ProjectOnPlane(actor.Position - progressPosition, Vector3.up).sqrMagnitude > .0225f)
            { progressPosition = actor.Position; lastProgress = now; retries = 0; }
            else if (now - lastProgress > StuckSeconds)
            {
                lastProgress = now;
                if (++retries > 2) { Stop(); Status = AiNavigationStatus.Stuck; return Vector3.zero; }
                Agent.SetDestination(Destination); requestedFrame = Time.frameCount; Status = AiNavigationStatus.Pending; return Vector3.zero;
            }
            Status = AiNavigationStatus.Moving;
            // Limit requested speed to what the motor can brake before the end of the path.
            float stoppingSpeed = Mathf.Sqrt(2 * braking * Mathf.Max(0, Agent.remainingDistance - Agent.stoppingDistance));
            Vector3 velocity = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Agent.desiredVelocity, Vector3.up), Mathf.Min(Agent.speed, stoppingSpeed));
            return velocity / Agent.speed;
        }
        public void Stop()
        {
            requested = false; Status = AiNavigationStatus.Idle;
            if (Agent && Agent.enabled && Agent.isOnNavMesh) { Agent.isStopped = true; Agent.ResetPath(); }
        }
        public void Suspend() { Stop(); if (Agent) Agent.enabled = false; }
        // A world-origin shift is not a new AI decision. Keep the requested route and motor velocity.
        public void Relocate(Vector3 delta)
        {
            progressPosition += delta;
            Destination += delta;
            if (!Agent || !Agent.enabled || actor == null) return;
            if (!Agent.Warp(actor.Position)) { Stop(); Status = AiNavigationStatus.OffNavMesh; return; }
            if (requested) { Agent.isStopped = false; Agent.SetDestination(Destination); requestedFrame = Time.frameCount; Status = AiNavigationStatus.Pending; }
        }
        void LateUpdate()
        {
            if (actor != null && actor.Available && Agent && Agent.enabled && Agent.isOnNavMesh) Agent.nextPosition = actor.Position;
        }
        void OnDisable() { Suspend(); }
        public bool CanReach(Vector3 position)
        {
            if (!Ready()) return false;
            position = Kocp.Spatial.WorldSpace.Nearest(actor.Root, position);
            var path = new NavMeshPath();
            return Agent.CalculatePath(position, path) && path.status == NavMeshPathStatus.PathComplete;
        }
    }
}
