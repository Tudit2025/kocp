using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.Projectiles;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Launch adapter only. Simulation, trigger, payload, particles and HUD have independent owners.
    public sealed class WeaponProjectileWorld : MonoBehaviour
    {
        readonly SphereCollisionQuery collision = new SphereCollisionQuery();
        readonly HashSet<ProjectileInstance> launched = new HashSet<ProjectileInstance>();
        static WeaponProjectileWorld instance;
        public int ActiveCount { get { launched.RemoveWhere(p => !p.IsActive); return launched.Count; } }
        public int ImpactCount { get; private set; }
        public bool CanLaunch => ActiveCount < 32 && ProjectileSimulation.Ensure().CanLaunch;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => instance = null;
        public static WeaponProjectileWorld Ensure()
        { if (!instance) instance = new GameObject("Weapon projectile adapter").AddComponent<WeaponProjectileWorld>(); return instance; }
        void OnEnable() => ProjectileInstance.Resolved += Resolved;
        void OnDisable() => ProjectileInstance.Resolved -= Resolved;
        void Resolved(ProjectileInstance p, ProjectileResolution result)
        { if (launched.Remove(p) && result == ProjectileResolution.Detonate) ImpactCount++; }
        public GunplayShot Launch(GameWeaponController owner, WeaponFireContext context)
        {
            if (!owner || !context.Definition) throw new ArgumentException("Missing projectile source.");
            if (!WeaponBallistics.IsProjectile(context.Definition.delivery))
                return new PhysicsWeaponShotWorld { ShooterRoot = owner.transform, Shooter = owner.Combatant, HitMask = owner.HitMask, TargetFilter = owner.TargetFilter }.Resolve(context);
            if (!CanLaunch) throw new InvalidOperationException("Weapon projectile pool is full.");
            var definition = context.Definition;
            var recipe = owner.SelectedProjectile;
            var profile = recipe != null && recipe.Profile ? recipe.Profile : definition.projectileProfile;
            if (!profile) throw new InvalidOperationException("Assign a projectile profile before firing.");
            var settings = recipe != null ? recipe.Launch : definition.projectileLaunch;
            var root = owner.transform;
            Vector3 target = context.Origin + Vector3.ClampMagnitude(WorldSpace.Nearest(root, context.Origin, context.Cursor) - context.Origin, definition.range);
            float time = WeaponBallistics.FlightTime(context.Origin, target, definition.projectileSpeed);
            bool guided = definition.delivery == WeaponDelivery.GuidedRocket;
            var velocity = profile.Motion == ProjectileMotionKind.Ballistic && !guided
                ? ProjectileMotion.BallisticVelocity(context.Origin, target, time, profile.GravityScale)
                : (target - context.Origin).normalized * definition.projectileSpeed;
            var targetFilter = owner.TargetFilter;
            Func<Transform, bool> filter = targetFilter == null ? null : t => { var combatant = WorldSpace.Component<DamageableTarget>(t); return !combatant || targetFilter(combatant); };
            Vector3 lastTarget = target;
            Func<Vector3> guidance = guided ? () => {
                if (owner && owner.isActiveAndEnabled && (!owner.Combatant || owner.Combatant.Alive)) lastTarget = WorldSpace.Nearest(root, lastTarget, owner.EffectiveAimPoint);
                return lastTarget;
            } : null;
            var p = ProjectileSimulation.Ensure().Launch(profile, settings, root, context.Origin, velocity, target, owner.HitMask, context.Seed, guidance, filter);
            launched.Add(p);
            bool blocked = collision.Sweep(root, context.AimOrigin, context.Origin, profile.Radius, owner.HitMask, out var hit);
            if (!blocked)
                foreach (var contact in WorldSpace.OverlapSphere(root, context.Origin, profile.Radius, owner.HitMask, QueryTriggerInteraction.Ignore))
                    if (!WorldSpace.BelongsTo(contact.Collider.transform, root)) { blocked = true; break; }
            if (blocked) { p.Move(hit.collider ? hit.point + hit.normal * (profile.Radius + .005f) : context.AimOrigin, Vector3.zero); p.Contact(hit); }
            return new GunplayShot { Origin = context.Origin, Cursor = target, Seed = context.Seed,
                Blocked = blocked, Pellets = new[] { new PelletResolution { NominalSample = target, Sample = target, End = blocked ? p.Position : target } } };
        }
        // Deterministic hook for integration tests; normal Update belongs to the shared simulation.
        public void Tick(float seconds) => ProjectileSimulation.Ensure().Tick(seconds);
        void OnDestroy() { if (instance == this) instance = null; }
    }
    internal sealed class HeavyWeaponShotWorld : IWeaponShotWorld
    {
        readonly GameWeaponController owner;
        public HeavyWeaponShotWorld(GameWeaponController owner) { this.owner = owner; }
        public GunplayShot Resolve(WeaponFireContext context) => WeaponProjectileWorld.Ensure().Launch(owner, context);
    }
}
