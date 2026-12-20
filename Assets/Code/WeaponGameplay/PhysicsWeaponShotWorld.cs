using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public sealed class PhysicsWeaponShotWorld : IWeaponShotWorld
    {
        public Transform ShooterRoot;
        public DamageableTarget Shooter;
        public IReadOnlyList<DamageableTarget> Targets = DamageableTarget.Active;
        public LayerMask HitMask = ~0;
        public Func<DamageableTarget, bool> TargetFilter;
        public Func<DamageableTarget, Vector3, bool> TargetPointFilter;
        public Kocp.Projectiles.ProjectileProfile ImpactProfile;

        // Read-only preview of the nominal aim path, using the same environment rules as firing.
        public bool TryGetAimObstruction(Vector3 aimOrigin, Vector3 muzzle, Vector3 aimPoint, out RaycastHit obstruction)
        {
            const float endpointTolerance = .02f;
            Vector3 barrel = muzzle - aimOrigin;
            if (Closest(aimOrigin, barrel.normalized, barrel.magnitude, out obstruction))
                return Vector3.Distance(obstruction.point, aimPoint) > endpointTolerance;
            Vector3 path = aimPoint - muzzle;
            // The intended surface itself is not an obstruction in front of the aim point.
            return Closest(muzzle, path.normalized, path.magnitude - endpointTolerance, out obstruction);
        }

        public GunplayShot Resolve(WeaponFireContext context)
        {
            Vector3 barrel = context.Origin - context.AimOrigin;
            bool blocked = Closest(context.AimOrigin, barrel.normalized, barrel.magnitude, out var obstruction);
            if (CombatTrace.Enabled) CombatTrace.Write(new WeaponObstructionTrace { kind = "muzzle_check", blocked = blocked,
                collider = obstruction.collider ? obstruction.collider.name : null, colliderId = obstruction.collider ? obstruction.collider.GetInstanceID() : 0,
                layer = obstruction.collider ? obstruction.collider.gameObject.layer : -1, hitMask = HitMask.value,
                point = obstruction.point, normal = obstruction.normal, distance = obstruction.distance });
            var shot = GunplayResolver.Resolve(context.Definition, context.Origin, context.Cursor,
                context.BloomDegrees, context.Suppression, Targets,
                (target, zone) => ZoneAllowed(context.Origin, target, zone), context.Seed, blocked, obstruction.point, stanceSpreadDegrees: context.StanceSpreadDegrees,
                spreadRandom: context.SpreadRandom,
                unobstructedDistance: direction => Closest(context.Origin, direction, context.Definition.range * 2, out var wall)
                    ? wall.distance : context.Definition.range * 2,
                surfaceHitResolver: pellet => SurfaceContact(context, pellet, blocked, obstruction),
                targetOffset: target => WorldSpace.Nearest(ShooterRoot, context.Origin, target.transform.position) - target.transform.position);
            foreach (var pellet in shot.Pellets)
            {
                if (pellet.HasSurfaceHit) pellet.End = pellet.SurfaceHit.point;
                var profile = ImpactProfile ? ImpactProfile : context.Definition.projectileProfile;
                if (context.Definition.delivery == WeaponDelivery.Bolt && profile && (pellet.Target || pellet.HasSurfaceHit))
                {
                    // The hit is already authoritative. This instance only dispatches the impact payload.
                    var impact = new Kocp.Projectiles.ProjectileInstance(profile, Kocp.Projectiles.ProjectileLaunchSettings.Contact(),
                        ShooterRoot, pellet.End, (pellet.End - context.Origin).normalized, false, HitMask, context.Seed);
                    impact.Detonate(pellet.HasSurfaceHit ? pellet.SurfaceHit : default);
                }
                // Misses were clipped before AA: a dispersed ray hitting cover cannot damage behind it.
            }
            return shot;
        }

        RaycastHit SurfaceContact(WeaponFireContext context, PelletResolution pellet, bool blocked, RaycastHit obstruction)
        {
            if (blocked) return obstruction;
            Vector3 direction = pellet.Direction;
            // Include the endpoint (a miss was already clipped to the wall before AA).
            float distance = Vector3.Distance(context.Origin, pellet.End) + .002f;
            RaycastHit contact;
            bool touched = pellet.Target
                ? WeaponAimRaycast.TryHit(new Ray(context.Origin, direction), distance, HitMask, out contact, ShooterRoot)
                : Closest(context.Origin, direction, distance, out contact);
            return touched ? contact : default;
        }

        bool ZoneAllowed(Vector3 origin, DamageableTarget target, int zone)
        {
            bool Result(bool visible, string reason)
            {
                if (CombatTrace.Enabled) CombatTrace.Write(new WeaponVisibilityTrace { kind = "visibility", target = new TraceActor(target),
                    zone = ((HitZone)zone).ToString(), visible = visible, reason = reason });
                return visible;
            }
            if (TargetFilter != null && !TargetFilter(target)) return Result(false, "target_filter");
            if (ShooterRoot && !WorldSpace.SharesSpace(ShooterRoot, target.transform)) return Result(false, "different_world_space");
            if (target == Shooter || (ShooterRoot && target.transform.IsChildOf(ShooterRoot))) return Result(false, "self");
            Vector3 centre = target.ZoneCenter(zone) + WorldSpace.Nearest(ShooterRoot, origin, target.transform.position) - target.transform.position;
            float radius = target.Zones[zone].SphereRadius * .75f;
            Vector3 right = Vector3.Cross((centre - origin).normalized, Vector3.up).normalized;
            bool pointRejected = false, smoke = false;
            foreach (var offset in new[] { Vector3.zero, Vector3.up * radius, -Vector3.up * radius, right * radius, -right * radius })
            {
                if (TargetPointFilter != null && !TargetPointFilter(target, centre + offset)) { pointRejected = true; continue; }
                Vector3 delta = centre + offset - origin;
                if (SightVolumes.Trace(ShooterRoot, origin, delta.normalized, delta.magnitude) < delta.magnitude) { smoke = true; continue; }
                // Solid cover is tested only against the actual pellet ray in Resolve.
                return Result(true, "allowed_sample");
            }
            return Result(false, (pointRejected ? "point_filter;" : "") + (smoke ? "sight_volume;" : ""));
        }

        bool Closest(Vector3 origin, Vector3 direction, float distance, out RaycastHit closest)
        {
            closest = default;
            float best = float.PositiveInfinity;
            if (distance <= .0001f || direction.sqrMagnitude < .5f) return false;
            foreach (var hit in WorldSpace.RaycastAll(ShooterRoot, origin, direction, distance, HitMask))
            {
                if (WorldSpace.BelongsTo(hit.collider.transform, ShooterRoot) ||
                    WorldSpace.Component<DamageableTarget>(hit.collider.transform) || hit.distance >= best) continue;
                closest = hit; best = hit.distance;
            }
            return best < float.PositiveInfinity;
        }
    }
}
