using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Throwables
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class ThrowableProjectile : MonoBehaviour
    {
        [Min(.01f)] public float FuseSeconds = 2.5f;
        public bool DetonateOnImpact;
        public Vector3 AngularVelocity = new Vector3(8, 3, 1);
        public bool Armed { get; private set; }
        public float RemainingFuse { get; private set; }
        public GameObject Owner { get; private set; }
        Rigidbody body;
        SphereCollider shell;
        Action<ThrowableProjectile> recycle;
        bool detonating;
        readonly List<Collider> ignored = new List<Collider>();

        public void Launch(ThrowLaunch launch, Action<ThrowableProjectile> release)
        {
            if (Armed || detonating) throw new InvalidOperationException("Projectile is already armed or resolving effects.");
            if (!float.IsFinite(FuseSeconds) || FuseSeconds <= 0 || !ThrowTrajectory.IsFinite(AngularVelocity) ||
                !ThrowTrajectory.IsFinite(launch.Position) || !ThrowTrajectory.IsFinite(launch.Velocity))
                throw new InvalidOperationException("Invalid projectile launch or fuse.");
            if (release == null) throw new ArgumentNullException(nameof(release));
            body = GetComponent<Rigidbody>(); shell = GetComponent<SphereCollider>();
            RestoreCollisions();
            Owner = launch.Owner; recycle = release;
            transform.position = launch.Position; body.position = launch.Position;
            body.isKinematic = false; body.useGravity = true; body.linearDamping = 0;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = launch.Velocity; body.angularVelocity = AngularVelocity;
            if (Owner)
                foreach (var collider in Owner.GetComponentsInChildren<Collider>(true))
                    if (collider && collider != shell && !Physics.GetIgnoreCollision(shell, collider))
                    { Physics.IgnoreCollision(shell, collider, true); ignored.Add(collider); }
            RemainingFuse = FuseSeconds; Armed = true;
        }

        void FixedUpdate() => Tick(Time.fixedDeltaTime);
        public void Tick(float deltaTime)
        {
            if (!float.IsFinite(deltaTime) || deltaTime < 0) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!Armed || !isActiveAndEnabled) return;
            RemainingFuse = Mathf.Max(0, RemainingFuse - deltaTime);
            if (RemainingFuse == 0) Detonate();
        }
        void OnCollisionEnter(Collision collision)
        { if (DetonateOnImpact && Armed) Detonate(); }

        public bool Detonate()
        {
            if (!Armed || !isActiveAndEnabled) return false;
            Armed = false; RemainingFuse = 0; detonating = true;
            var context = new ThrowableDetonation(Owner, transform.position);
            var release = recycle; recycle = null;
            try
            {
                // Each component is an independent effect: damage, smoke, sound, visual, etc.
                foreach (var component in GetComponents<MonoBehaviour>())
                {
                    if (!component || !component.isActiveAndEnabled || !(component is IThrowableEffect effect)) continue;
                    try { effect.Execute(context); }
                    catch (Exception exception) { Debug.LogException(exception, component); }
                }
            }
            finally
            {
                RestoreCollisions(); Owner = null; detonating = false;
                release?.Invoke(this);
            }
            return true;
        }
        void OnDisable()
        { Armed = false; RemainingFuse = 0; recycle = null; Owner = null; RestoreCollisions(); }
        void RestoreCollisions()
        {
            if (shell) foreach (var collider in ignored) if (collider) Physics.IgnoreCollision(shell, collider, false);
            ignored.Clear();
        }
    }
}
