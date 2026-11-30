using UnityEngine;

namespace Kocp.Throwables
{
    public sealed class RigidbodyThrowableSpawner : MonoBehaviour, IThrowableSpawner
    {
        public ThrowableProjectile Prefab;
        public LayerMask ObstructionMask = ~0;

        public bool TrySpawn(ThrowLaunch launch)
        {
            if (!isActiveAndEnabled || !Prefab || !ThrowTrajectory.IsFinite(launch.Position) || !ThrowTrajectory.IsFinite(launch.Velocity)) return false;
            var shell = Prefab.GetComponent<SphereCollider>();
            if (!shell || shell.isTrigger || shell.center.sqrMagnitude > .000001f || !shell.enabled ||
                !Prefab.enabled || !float.IsFinite(Prefab.FuseSeconds) || Prefab.FuseSeconds <= 0 ||
                !ThrowTrajectory.IsFinite(Prefab.AngularVelocity)) return false;
            Vector3 scale = Prefab.transform.localScale;
            float radius = shell.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            if (!float.IsFinite(radius) || radius <= 0) return false;
            // Reject an occupied release point without consuming stock.
            foreach (var collider in Physics.OverlapSphere(launch.Position, radius, ObstructionMask, QueryTriggerInteraction.Ignore))
                if (!launch.Owner || !collider.transform.IsChildOf(launch.Owner.transform)) return false;
            // Also reject a hand/release marker that has crossed a thin wall.
            if (launch.Owner)
            {
                Vector3 start = launch.Owner.transform.position;
                start.y = launch.Position.y;
                Vector3 delta = launch.Position - start;
                if (delta.sqrMagnitude > .000001f)
                    foreach (var hit in Physics.SphereCastAll(start, radius, delta.normalized, delta.magnitude, ObstructionMask, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.transform.IsChildOf(launch.Owner.transform)) return false;
            }
            var instance = Instantiate(Prefab, launch.Position, Quaternion.identity);
            instance.gameObject.SetActive(true);
            instance.Launch(launch, projectile =>
            {
                projectile.gameObject.SetActive(false);
                Destroy(projectile.gameObject);
            });
            return true;
        }
    }
}
