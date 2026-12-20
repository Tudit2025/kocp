using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Projectiles
{
    // No weapon, inventory, damage, particle, camera or HUD dependency.
    public sealed class ProjectileSimulation : MonoBehaviour
    {
        sealed class Flight
        {
            internal ProjectileInstance Instance;
            internal ProjectileMotionKind Motion;
            internal float Gravity, Radius, Turn, Bounce;
            internal Vector3 Target;
            internal Func<Vector3> Guidance;
            internal bool Resting;
        }
        readonly Kocp.Spatial.SphereCollisionQuery collision = new Kocp.Spatial.SphereCollisionQuery();
        readonly List<Flight> flights = new List<Flight>();
        const int Capacity = 768;
        public int ActiveCount { get { int n = 0; foreach (var f in flights) if (f.Instance.IsActive) n++; return n; } }
        public bool CanLaunch => ActiveCount < Capacity;
        public static ProjectileSimulation Current { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => Current = null;
        public static ProjectileSimulation Ensure()
        { if (!Current) Current = new GameObject("Projectile simulation").AddComponent<ProjectileSimulation>(); return Current; }
        public ProjectileInstance Launch(ProjectileProfile profile, ProjectileLaunchSettings settings, Transform owner,
            Vector3 position, Vector3 velocity, Vector3 target, int mask = ~0, uint seed = 1,
            Func<Vector3> guidance = null, Func<Transform, bool> filter = null, Kocp.Spatial.IWorldSpace space = null)
        {
            if (!CanLaunch) return null;
            var instance = new ProjectileInstance(profile, settings, owner, position, velocity, true, mask, seed, filter, space);
            flights.Add(new Flight { Instance = instance, Motion = guidance != null ? ProjectileMotionKind.Guided : profile.Motion,
                Gravity = profile.GravityScale, Radius = profile.Radius, Turn = profile.TurnDegreesPerSecond, Bounce = profile.Bounce,
                Target = target, Guidance = guidance });
            return instance;
        }
        void Update() => Tick(Time.deltaTime);
        public void Tick(float seconds)
        {
            if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            // Effects can append child rounds while resolving; children start on the following simulation tick.
            int count = flights.Count;
            for (int i = 0; i < count; i++)
            {
                var f = flights[i]; var p = f.Instance; float left = seconds;
                while (p.IsActive && left > .000001f)
                {
                    float dt = Mathf.Min(.02f, Mathf.Min(left, p.TimeUntilResolution));
                    if (dt <= .000001f) { p.Advance(.00001f); break; }
                    left -= dt;
                    if (f.Guidance != null) f.Target = f.Guidance();
                    Vector3 velocity = p.Velocity;
                    Vector3 next = f.Resting ? p.Position : ProjectileMotion.Step(ref velocity, p.Position, f.Target, f.Motion, f.Gravity, f.Turn, dt);
                    RaycastHit hit = default;
                    bool touched = !f.Resting && collision.Sweep(p.Owner, p.Position, next, f.Radius, p.CollisionMask, out hit, p.Space);
                    p.Move(touched ? hit.point + hit.normal * (f.Radius + .005f) : next, velocity);
                    if (p.Advance(dt) != ProjectileResolution.None) break;
                    if (touched)
                    {
                        if (p.Contact(hit)) break;
                        velocity = Vector3.Reflect(velocity, hit.normal) * f.Bounce;
                        // Non-bouncing canisters settle on ground, without acquiring wall adhesion.
                        if (hit.normal.y > .5f && (f.Bounce <= 0 || velocity.sqrMagnitude < .16f)) { f.Resting = true; velocity = Vector3.zero; }
                        p.Move(p.Position, velocity);
                    }
                }
            }
            flights.RemoveAll(f => !f.Instance.IsActive);
        }
        void OnDisable() { foreach (var f in flights.ToArray()) f.Instance.Cancel(); flights.Clear(); }
        void OnDestroy() { if (Current == this) Current = null; }
    }
}
