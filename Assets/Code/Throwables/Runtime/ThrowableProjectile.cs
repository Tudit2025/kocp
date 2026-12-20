using System;
using System.Collections.Generic;
using UnityEngine;
using Kocp.Projectiles;
using Kocp.Spatial;

namespace Kocp.Throwables
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class ThrowableProjectile : MonoBehaviour
    {
        [Min(.01f)] public float FuseSeconds = 2.5f;
        public bool DetonateOnImpact;
        public bool UseInstanceSettings;
        public ProjectileLaunchSettings TriggerSettings = ProjectileLaunchSettings.Timed();
        public ProjectileInstance Instance { get; private set; }
        public Vector3 AngularVelocity = new Vector3(8, 3, 1);
        public ProjectileProfile Profile;
        public bool Armed { get; private set; }
        public float RemainingFuse { get; private set; }
        public GameObject Owner { get; private set; }
        public ProjectileLaunchSettings LaunchSettings => UseInstanceSettings ? TriggerSettings : new ProjectileLaunchSettings
        { Trigger = DetonateOnImpact ? ProjectileTrigger.Timer | ProjectileTrigger.Contact : ProjectileTrigger.Timer, FuseSeconds = FuseSeconds, MaximumLifetime = Mathf.Max(8, FuseSeconds) };
        public float PreviewLifetime => (LaunchSettings.Trigger & ProjectileTrigger.Timer) != 0 ? LaunchSettings.FuseSeconds : LaunchSettings.MaximumLifetime;
        public Vector3 Acceleration => !Profile || Profile.Motion == ProjectileMotionKind.Ballistic ? Physics.gravity * (Profile ? Profile.GravityScale : 1) : Vector3.zero;
        Rigidbody body;
        SphereCollider shell;
        Action<ThrowableProjectile> recycle;
        bool detonating;
        readonly List<Collider> ignored = new List<Collider>();

        public void Launch(ThrowLaunch launch, Action<ThrowableProjectile> release, IWorldSpace space = null)
        {
            if (Armed || detonating) throw new InvalidOperationException("Projectile is already armed or resolving effects.");
            if (!ThrowTrajectory.IsFinite(launch.Position) || !ThrowTrajectory.IsFinite(launch.Velocity) ||
                !ThrowableLaunchParameters.TryRead(this, LaunchSettings, ~0, out var parameters))
                throw new InvalidOperationException("Invalid projectile launch or fuse.");
            if (release == null) throw new ArgumentNullException(nameof(release));
            body = GetComponent<Rigidbody>(); shell = GetComponent<SphereCollider>();
            RestoreCollisions();
            Owner = launch.Owner; recycle = release;
            transform.position = launch.Position; body.position = launch.Position;
            body.isKinematic = false; body.useGravity = false; body.linearDamping = 0;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = launch.Velocity; body.angularVelocity = AngularVelocity;
            if (Owner)
                foreach (var collider in Owner.GetComponentsInChildren<Collider>(true))
                    if (collider && collider != shell && !Physics.GetIgnoreCollision(shell, collider))
                    { Physics.IgnoreCollision(shell, collider, true); ignored.Add(collider); }
            Instance = new ProjectileInstance(Profile, LaunchSettings, Owner ? Owner.transform : transform,
                transform.position, launch.Velocity, false, parameters.CollisionMask, space: space);
            RemainingFuse = Instance.Remaining; Armed = true;
        }

        void FixedUpdate()
        {
            if (Armed && body) body.AddForce(Acceleration, ForceMode.Acceleration);
            Tick(Time.fixedDeltaTime);
        }
        public void Tick(float deltaTime)
        {
            if (!float.IsFinite(deltaTime) || deltaTime < 0) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!Armed || !isActiveAndEnabled) return;
            Instance.Move(transform.position, body ? body.linearVelocity : Vector3.zero);
            var result = Instance.Advance(deltaTime); RemainingFuse = Instance.Remaining;
            if (result == ProjectileResolution.Detonate) Detonate();
            else if (result == ProjectileResolution.Expire) Recycle();
        }
        void OnCollisionEnter(Collision collision)
        {
            if (!Armed) return;
            Instance.Move(transform.position, body.linearVelocity);
            if (Instance.Contact()) Detonate();
            else if (Profile && Profile.Bounce <= 0 && collision.contactCount > 0 && collision.GetContact(0).normal.y > .5f)
            { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.Sleep(); }
        }
        void LateUpdate()
        {
            if (Armed) Instance.Move(transform.position, body.linearVelocity);
        }

        public bool Detonate()
        {
            if (!Armed || !isActiveAndEnabled) return false;
            Armed = false; RemainingFuse = 0; detonating = true;
            Instance.Move(transform.position, body ? body.linearVelocity : Vector3.zero);
            Instance.Detonate();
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
        { Armed = false; RemainingFuse = 0; Instance?.Cancel(); recycle = null; Owner = null; RestoreCollisions(); }
        void Recycle()
        {
            Armed = false; RemainingFuse = 0; Instance?.Cancel();
            var release = recycle; recycle = null; RestoreCollisions(); Owner = null; release?.Invoke(this);
        }
        void RestoreCollisions()
        {
            if (shell) foreach (var collider in ignored) if (collider) Physics.IgnoreCollision(shell, collider, false);
            ignored.Clear();
        }
    }
}
