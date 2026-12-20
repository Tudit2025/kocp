using Kocp.Throwables;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.WorldMap.Gameplay
{
    [DisallowMultipleComponent, RequireComponent(typeof(RigidbodyThrowableSpawner))]
    public sealed class MapThrowableBinding : MonoBehaviour
    {
        public MapWorld World;
        RigidbodyThrowableSpawner spawner;
        System.Func<IWorldSpace> previousSpaceProvider;
        IWorldSpace ResolveSpace() => World && World.isActiveAndEnabled ? World : previousSpaceProvider?.Invoke();
        void OnEnable()
        {
            spawner = GetComponent<RigidbodyThrowableSpawner>();
            previousSpaceProvider = spawner.SpaceProvider;
            spawner.SpaceProvider = ResolveSpace;
            spawner.Spawned += Bind;
        }
        void OnDisable()
        {
            if (!spawner) return;
            spawner.Spawned -= Bind;
            if (spawner.SpaceProvider == (System.Func<IWorldSpace>)ResolveSpace) spawner.SpaceProvider = previousSpaceProvider;
        }
        void Bind(ThrowableProjectile projectile)
        {
            if (!World) return;
            var entity = projectile.GetComponent<MapEntity>();
            if (!entity) entity = projectile.gameObject.AddComponent<MapEntity>();
            // This adapter serves the native Rigidbody projectile, not query-driven ProjectileSimulation.
            entity.RequiresContactReplicas = true;
            entity.Bind(World); entity.WrapNow();
        }
    }
}
