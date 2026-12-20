using UnityEngine;
using System.Collections.Generic;
using Kocp.Spatial;
using Kocp.Projectiles;

namespace Kocp.Throwables
{
    public sealed class RigidbodyThrowableSpawner : MonoBehaviour, IThrowableSpawner, IThrowableLaunchSource
    {
        public ThrowableProjectile Prefab;
        // Optional command for the next throw, copied into the pooled instance before launch.
        public ProjectileLaunchSettings? NextTriggerSettings;
        public LayerMask ObstructionMask = ~0;
        [Min(1)] public int Capacity = 24;
        readonly Dictionary<ThrowableProjectile, ThrowableProjectile> pool = new Dictionary<ThrowableProjectile, ThrowableProjectile>();
        readonly SphereCollisionQuery collision = new SphereCollisionQuery();
        // Scene adapters resolve geometry before validation and instance creation, including ownerless launches.
        public System.Func<IWorldSpace> SpaceProvider;
        bool disposing;
        public int PooledCount => pool.Count;
        public event System.Action<ThrowableProjectile> Spawned;

        public bool TryGetLaunchParameters(out ThrowableLaunchParameters parameters)
        {
            parameters = default;
            return isActiveAndEnabled && Prefab && ThrowableLaunchParameters.TryRead(Prefab,
                NextTriggerSettings ?? Prefab.LaunchSettings, ObstructionMask, out parameters);
        }

        public bool TrySpawn(ThrowLaunch launch)
        {
            if (!ThrowTrajectory.IsFinite(launch.Position) || !ThrowTrajectory.IsFinite(launch.Velocity) ||
                !TryGetLaunchParameters(out var parameters)) return false;
            var owner = launch.Owner ? launch.Owner.transform : null;
            var space = SpaceProvider?.Invoke() ?? WorldSpace.Space(owner ? owner : transform);
            Vector3 anchor = owner ? owner.position : launch.Position; anchor.y = launch.Position.y;
            Physics.SyncTransforms();
            if (!collision.CanRelease(owner, anchor, launch.Position, parameters.Radius, parameters.ReleaseMask, space)) return false;
            ThrowableProjectile instance = null;
            foreach (var entry in pool)
                if (entry.Key && !entry.Key.gameObject.activeSelf && entry.Value == Prefab) { instance = entry.Key; break; }
            if (!instance)
            {
                // Pool capacity is checked before inventory commits in ThrowSession.
                if (pool.Count >= Mathf.Max(1, Capacity))
                {
                    ThrowableProjectile retired = null; bool found = false;
                    foreach (var entry in pool)
                        if (!entry.Key || !entry.Key.gameObject.activeSelf) { retired = entry.Key; found = true; break; }
                    if (!found) return false;
                    pool.Remove(retired);
                    if (retired) { if (Application.isPlaying) Destroy(retired.gameObject); else DestroyImmediate(retired.gameObject); }
                }
                instance = Instantiate(Prefab, launch.Position, Quaternion.identity);
                pool.Add(instance, Prefab);
            }
            instance.transform.SetPositionAndRotation(launch.Position, Quaternion.identity);
            instance.UseInstanceSettings = true;
            instance.TriggerSettings = parameters.Settings;
            instance.gameObject.SetActive(true);
            instance.Launch(launch, Release, space);
            // The live spawn has been accepted. A presentation subscriber must not prevent inventory commit.
            if (Spawned != null)
                foreach (System.Action<ThrowableProjectile> observer in Spawned.GetInvocationList())
                    try { observer(instance); } catch (System.Exception error) { Debug.LogException(error, this); }
            return true;
        }
        void Release(ThrowableProjectile projectile)
        {
            projectile.gameObject.SetActive(false);
            if (disposing || !this)
            { if (Application.isPlaying) Destroy(projectile.gameObject); else DestroyImmediate(projectile.gameObject); }
        }
        void OnDestroy()
        {
            disposing = true;
            // Released grenades keep their fuse when the thrower is destroyed. Their callback
            // destroys them after resolution since this pool no longer exists.
            foreach (var entry in pool) if (entry.Key && !entry.Key.Armed)
            { if (Application.isPlaying) Destroy(entry.Key.gameObject); else DestroyImmediate(entry.Key.gameObject); }
            pool.Clear();
        }
    }
}
