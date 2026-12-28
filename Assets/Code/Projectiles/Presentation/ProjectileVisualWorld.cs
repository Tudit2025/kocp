using System.Collections.Generic;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.Projectiles
{
    // Presentation slots outlive their gameplay projectile so smoke can dissipate after impact.
    public sealed class ProjectileVisualWorld : MonoBehaviour
    {
        public sealed class AreaVisual
        {
            public ProjectileProfile Profile;
            public Transform Owner;
            public Vector3 Position;
            public float Remaining;
            public Vector3 Nearest(Vector3 observer) => WorldSpace.Space(Owner)?.Nearest(observer, Position) ?? Position;
        }
        public IReadOnlyList<AreaVisual> RemoteAreas { get; private set; } = System.Array.Empty<AreaVisual>();
        public void PresentRemoteAreas(AreaVisual[] areas) => RemoteAreas = areas ?? System.Array.Empty<AreaVisual>();
        public sealed class FlightVisual
        {
            public bool Active { get; internal set; }
            public Vector3 Position { get; internal set; }
            public Transform Owner { get; internal set; }
            public ProjectileProfile Profile { get; internal set; }
            public float Remaining { get; internal set; }
            public float BlastRadius { get; internal set; }
            internal GameObject Body;
            internal ParticleSystem Trail;
            internal float DrainAge;
            internal IWorldSpace Space;
            public Vector3 Nearest(Vector3 observer) => Space?.Nearest(observer, Position) ?? Position;
        }
        sealed class Burst
        {
            public ParticleSystem Effect, Prefab;
            public float Age;
            public IWorldSpace Space;
        }
        const int FlightCapacity = 96, BurstCapacity = 32;
        readonly List<FlightVisual> flights = new List<FlightVisual>();
        readonly List<Burst> bursts = new List<Burst>();
        readonly Dictionary<ProjectileInstance, FlightVisual> observed = new Dictionary<ProjectileInstance, FlightVisual>();
        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[256];
        public IReadOnlyList<FlightVisual> Flights => flights;
        public static ProjectileVisualWorld Current { get; private set; }
        public int ActiveBurstCount { get { int count = 0; foreach (var b in bursts) if (b.Effect.gameObject.activeSelf) count++; return count; } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics()
        { Current = null; UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneLoaded; }
        public static ProjectileVisualWorld Ensure()
        {
            if (!Current) Current = new GameObject("Projectile presentation").AddComponent<ProjectileVisualWorld>();
            return Current;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Bootstrap()
        { UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded; Ensure(); }
        static void SceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Ensure();
        void OnEnable()
        {
            ProjectileInstance.Spawned += Observe; ProjectileInstance.Resolved += Resolved;
            foreach (var p in ProjectileInstance.Active) Observe(p);
        }
        void Observe(ProjectileInstance p)
        {
            if (observed.ContainsKey(p)) return;
            var visual = Begin(p.Profile, p.Owner, p.Position, p.Velocity, p.Payload.Radius, p.RenderBody);
            if (visual != null) { visual.Space = p.Space; observed.Add(p, visual); }
        }
        void Resolved(ProjectileInstance p, ProjectileResolution result)
        {
            if (observed.TryGetValue(p, out var visual))
            { Move(visual, p.Position, p.Velocity, 0); End(visual, result == ProjectileResolution.Detonate, Vector3.up); observed.Remove(p); }
            else if (result == ProjectileResolution.Detonate) PlayBurst(p.Profile, p.Position, Vector3.up, p.Space);
        }
        public FlightVisual Begin(ProjectileProfile profile, Transform owner, Vector3 position, Vector3 velocity, float blastRadius, bool body = true)
        {
            if (!profile) return null;
            FlightVisual slot = null;
            foreach (var f in flights)
                if (!f.Active && (!f.Trail || !f.Trail.IsAlive(true)) && f.Profile == profile && (f.Body != null) == (body && profile.BodyPrefab))
                { slot = f; break; }
            if (slot == null)
            {
                if (flights.Count >= FlightCapacity)
                {
                    // Presentation saturation may drop a cosmetic trail, never a live gameplay round.
                    foreach (var f in flights) if (!f.Active) { DestroyVisual(f); slot = f; break; }
                    if (slot == null) return null;
                }
                else { slot = new FlightVisual(); flights.Add(slot); }
                slot.Profile = profile;
                if (body && profile.BodyPrefab) slot.Body = Instantiate(profile.BodyPrefab, transform);
                if (profile.TrailPrefab) slot.Trail = Instantiate(profile.TrailPrefab, transform);
            }
            slot.Active = true; slot.Owner = owner; slot.Space = WorldSpace.Space(owner); slot.Position = position;
            slot.Remaining = 0; slot.BlastRadius = blastRadius; slot.DrainAge = 0;
            if (slot.Body) slot.Body.SetActive(true);
            if (slot.Trail)
            {
                slot.Trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                slot.Trail.transform.position = position;
                slot.Trail.Play(true);
            }
            Move(slot, position, velocity, slot.Remaining);
            return slot;
        }
        public void Move(FlightVisual slot, Vector3 position, Vector3 velocity, float remaining)
        {
            if (slot == null || !slot.Active) return;
            slot.Position = position; slot.Remaining = remaining;
            if (slot.Space == null) slot.Space = WorldSpace.Space(slot.Owner);
            var camera = Camera.main;
            if (camera) position = slot.Nearest(camera.transform.position);
            Quaternion rotation = velocity.sqrMagnitude > .00001f ? Quaternion.LookRotation(velocity) : Quaternion.identity;
            if (slot.Body) slot.Body.transform.SetPositionAndRotation(position, rotation);
            if (slot.Trail) slot.Trail.transform.SetPositionAndRotation(position, rotation);
        }
        public void End(FlightVisual slot, bool explode, Vector3 normal)
        {
            if (slot == null || !slot.Active) return;
            slot.Active = false; slot.DrainAge = 0;
            if (slot.Body) slot.Body.SetActive(false);
            if (slot.Trail) slot.Trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (explode) PlayBurst(slot.Profile, slot.Position, normal, slot.Space);
            slot.Owner = null;
        }
        public void PlayBurst(ProjectileProfile profile, Vector3 position, Vector3 normal, IWorldSpace space = null)
        {
            if (!profile || !profile.ExplosionPrefab) return;
            Burst slot = null;
            foreach (var b in bursts) if (!b.Effect.gameObject.activeSelf && b.Prefab == profile.ExplosionPrefab) { slot = b; break; }
            if (slot == null)
            {
                if (bursts.Count >= BurstCapacity)
                {
                    foreach (var b in bursts) if (slot == null || b.Age > slot.Age) slot = b;
                    slot.Effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    slot.Effect.gameObject.SetActive(false);
                    Destroy(slot.Effect.gameObject);
                }
                else { slot = new Burst(); bursts.Add(slot); }
                slot.Prefab = profile.ExplosionPrefab; slot.Effect = Instantiate(slot.Prefab, transform);
            }
            slot.Space = space; slot.Age = 0;
            slot.Effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            slot.Effect.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up));
            slot.Effect.transform.localScale = Vector3.one * profile.EffectScale;
            slot.Effect.gameObject.SetActive(true); slot.Effect.Play(true);
        }
        void LateUpdate()
        {
            foreach (var entry in observed) Move(entry.Value, entry.Key.Position, entry.Key.Velocity, entry.Key.Remaining);
            var camera = Camera.main;
            foreach (var f in flights)
            {
                if (!f.Active)
                {
                    f.DrainAge += Time.deltaTime;
                    if (f.Trail && f.DrainAge > 12) f.Trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                if (!camera || f.Space == null) continue;
                Vector3 nearest = f.Nearest(camera.transform.position);
                if (f.Body) f.Body.transform.position = nearest;
                if (f.Trail) { f.Trail.transform.position = nearest; PresentParticles(f.Trail, f.Space, camera.transform.position); }
            }
            foreach (var b in bursts)
            {
                if (!b.Effect.gameObject.activeSelf) continue;
                b.Age += Time.deltaTime;
                if (!b.Effect.IsAlive(true) || b.Age > 30)
                { b.Effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); b.Effect.gameObject.SetActive(false); continue; }
                if (camera && b.Space != null) PresentParticles(b.Effect, b.Space, camera.transform.position);
            }
        }
        void PresentParticles(ParticleSystem root, IWorldSpace space, Vector3 observer)
        {
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
            {
                if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
                if (buffer.Length < ps.particleCount) buffer = new ParticleSystem.Particle[ps.main.maxParticles];
                int count = ps.GetParticles(buffer);
                for (int i = 0; i < count; i++) buffer[i].position = space.Nearest(observer, buffer[i].position);
                ps.SetParticles(buffer, count);
            }
        }
        void DestroyVisual(FlightVisual slot)
        {
            if (slot.Body) Destroy(slot.Body);
            if (slot.Trail) Destroy(slot.Trail.gameObject);
            slot.Body = null; slot.Trail = null;
        }
        void OnDisable()
        {
            ProjectileInstance.Spawned -= Observe; ProjectileInstance.Resolved -= Resolved; observed.Clear();
            foreach (var f in flights) { f.Active = false; if (f.Body) f.Body.SetActive(false); if (f.Trail) f.Trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            foreach (var b in bursts) if (b.Effect) { b.Effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); b.Effect.gameObject.SetActive(false); }
        }
        void OnDestroy() { if (Current == this) Current = null; }
    }
}
