using System;
using UnityEngine;

namespace Kocp.Throwables
{
    public sealed class ThrowableLauncher : MonoBehaviour
    {
        public ThrowableDefinition Definition;
        [Tooltip("A component implementing IThrowableSpawner.")]
        public MonoBehaviour SpawnProvider;
        public GameObject Owner;
        public Transform ReleasePoint;
        public bool AutomaticTick = true;
        public bool HasSimulationAuthority { get; set; } = true;
        public ThrowSession Session { get; private set; }
        public event Action<ThrowLaunch> Released;
        // Optional landing-point solver. It receives the actual post-IK release origin.
        public Func<Vector3, Vector3, Vector3, Vector3> VelocityResolver;
        IThrowableSpawner spawner;
        public IThrowableSpawner Spawner => spawner ?? (SpawnProvider ? SpawnProvider as IThrowableSpawner : null);

        // Optional injection point; input, AI and network callers use the same commands.
        public void BindSpawner(IThrowableSpawner value) => spawner = value;
        public void Initialize()
        {
            if (Session != null) return;
            if (!Definition) throw new InvalidOperationException("Assign a throwable definition.");
            Definition.Validate();
            Session = new ThrowSession(Definition.InitialCount, Definition.CooldownSeconds);
        }
        void Start() => Initialize();
        void Update() { if (AutomaticTick) Tick(Time.deltaTime); }
        public void Tick(float deltaTime) { Initialize(); Session.Tick(deltaTime); }
        public Vector3 PreviewVelocity(Vector3 direction, Vector3 inheritedVelocity)
            => PreviewVelocity(ReleasePoint ? ReleasePoint.position : transform.position, direction, inheritedVelocity);
        public Vector3 PreviewVelocity(Vector3 origin, Vector3 direction, Vector3 inheritedVelocity)
        {
            Initialize();
            return VelocityResolver != null ? VelocityResolver(origin, direction, inheritedVelocity) : Definition.LaunchVelocity(direction, inheritedVelocity);
        }

        public bool TryThrow(Vector3 direction, Vector3 inheritedVelocity = default)
            => TryThrowFrom(ReleasePoint ? ReleasePoint.position : transform.position, direction, inheritedVelocity);

        // Authoritative animated callers provide the post-IK hand position; the same stock/spawn transaction is used.
        public bool TryThrowFrom(Vector3 position, Vector3 direction, Vector3 inheritedVelocity = default)
        {
            if (!HasSimulationAuthority || !isActiveAndEnabled) return false;
            Initialize();
            if (!ThrowTrajectory.IsFinite(direction) || direction.sqrMagnitude < .000001f ||
                !ThrowTrajectory.IsFinite(inheritedVelocity) || !ThrowTrajectory.IsFinite(position))
                return false;
            IThrowableSpawner provider = Spawner;
            if (provider == null) return false;
            var velocity = PreviewVelocity(position, direction, inheritedVelocity);
            if (!ThrowTrajectory.IsFinite(velocity)) return false;
            var launch = new ThrowLaunch(Owner ? Owner : gameObject, position, velocity);
            bool accepted = Session.TryThrow(() => provider.TrySpawn(launch));
            if (accepted) Released?.Invoke(launch);
            return accepted;
        }
    }
}
