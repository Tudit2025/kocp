using System;
using System.Collections.Generic;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.Projectiles
{
    // Authoritative lifecycle shared by rigidbody, swept, and external/network motion adapters.
    // Observers may disappear or exhaust their pools without affecting this instance.
    public sealed class ProjectileInstance
    {
        static readonly List<ProjectileInstance> active = new List<ProjectileInstance>();
        static int nextId;
        public static IReadOnlyList<ProjectileInstance> Active => active;
        public static event Action<ProjectileInstance> Spawned;
        public static event Action<ProjectileInstance, ProjectileResolution> Resolved;
        public readonly int Id;
        public readonly ProjectileProfile Profile;
        public readonly ProjectileLaunchSettings Settings;
        public ProjectileTrigger Trigger => Settings.Trigger;
        public readonly ProjectilePayloadSnapshot Payload;
        public readonly bool HasPayload, RenderBody;
        public readonly Transform Owner;
        public readonly IWorldSpace Space;
        public readonly Func<Transform, bool> TargetFilter;
        public readonly int CollisionMask;
        public readonly uint Seed;
        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public RaycastHit ContactHit { get; private set; }
        public bool IsActive { get; private set; }
        public float Remaining => fuse.Remaining;
        public float Age => fuse.Age;
        public float TimeUntilResolution => fuse.TimeUntilResolution;
        readonly ProjectileFuse fuse = new ProjectileFuse();
        public Vector3 Nearest(Vector3 observer) => Space?.Nearest(observer, Position) ?? Position;

        public ProjectileInstance(ProjectileProfile profile, ProjectileLaunchSettings settings, Transform owner,
            Vector3 position, Vector3 velocity, bool renderBody = true, int collisionMask = ~0, uint seed = 1,
            Func<Transform, bool> targetFilter = null, IWorldSpace space = null)
        {
            if (profile) profile.Validate(); settings.Validate();
            if (!Finite(position) || !Finite(velocity)) throw new ArgumentException("Invalid projectile coordinates.");
            Id = ++nextId; Profile = profile; Settings = settings; Owner = owner; Space = space ?? WorldSpace.Space(owner);
            Position = position; Velocity = velocity; RenderBody = renderBody; CollisionMask = collisionMask; Seed = seed;
            TargetFilter = targetFilter; HasPayload = profile && profile.Payload; Payload = HasPayload ? profile.Payload.Snapshot() : default;
            fuse.Arm(settings.Trigger, settings.FuseSeconds, settings.MaximumLifetime, settings.ArmingSeconds);
            IsActive = true; active.Add(this); Notify(Spawned, this);
        }
        public void Move(Vector3 position, Vector3 velocity)
        { if (IsActive) { Position = position; Velocity = velocity; } }
        public ProjectileResolution Advance(float seconds)
        {
            var result = fuse.Advance(seconds);
            if (result != ProjectileResolution.None) Finish(result);
            return result;
        }
        public bool Contact(RaycastHit hit = default)
        { if (!IsActive || !fuse.Contact()) return false; ContactHit = hit; Finish(ProjectileResolution.Detonate); return true; }
        public bool Detonate(RaycastHit hit = default)
        { if (!IsActive || !fuse.Resolve()) return false; ContactHit = hit; Finish(ProjectileResolution.Detonate); return true; }
        public void Cancel() { if (IsActive) { fuse.Clear(); Finish(ProjectileResolution.Expire); } }
        void Finish(ProjectileResolution result)
        {
            if (!IsActive) return;
            IsActive = false; active.Remove(this);
            if (Resolved != null) foreach (Action<ProjectileInstance, ProjectileResolution> observer in Resolved.GetInvocationList())
                try { observer(this, result); } catch (Exception e) { Debug.LogException(e); }
        }
        static void Notify(Action<ProjectileInstance> observers, ProjectileInstance instance)
        { if (observers != null) foreach (Action<ProjectileInstance> observer in observers.GetInvocationList()) try { observer(instance); } catch (Exception e) { Debug.LogException(e); } }
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { active.Clear(); nextId = 0; Spawned = null; Resolved = null; }
    }
}
