using System;
using System.Collections.Generic;
using Kocp.Combat;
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

        public GunplayShot Resolve(WeaponFireContext context)
        {
            Vector3 barrel = context.Origin - context.AimOrigin;
            bool blocked = Closest(context.AimOrigin, barrel.normalized, barrel.magnitude, out var obstruction);
            var shot = GunplayResolver.Resolve(context.Definition, context.Origin, context.Cursor,
                context.Bloom, context.Suppression, Targets,
                (target, zone) => ZoneVisible(context.Origin, target, zone), context.Seed, blocked, obstruction.point, stanceLoss: context.StanceLoss);
            foreach (var pellet in shot.Pellets)
            {
                if (!blocked && pellet.Target)
                    pellet.End = WeaponAimRaycast.Resolve(new Ray(context.Origin, (pellet.Sample - context.Origin).normalized),
                        Vector3.Distance(context.Origin, pellet.End), HitMask, ShooterRoot);
                // Environment rays stop miss traces; AA decides character hits.
                if (!blocked && !pellet.Target && Closest(context.Origin, (pellet.End - context.Origin).normalized,
                    context.Definition.range * 2, out var wall)) pellet.End = wall.point;
            }
            return shot;
        }

        bool ZoneVisible(Vector3 origin, DamageableTarget target, int zone)
        {
            if (TargetFilter != null && !TargetFilter(target)) return false;
            if (target == Shooter || (ShooterRoot && target.transform.IsChildOf(ShooterRoot))) return false;
            Vector3 centre = target.ZoneCenter(zone);
            float radius = target.Zones[zone].SphereRadius * .75f;
            Vector3 right = Vector3.Cross((centre - origin).normalized, Vector3.up).normalized;
            foreach (var offset in new[] { Vector3.zero, Vector3.up * radius, -Vector3.up * radius, right * radius, -right * radius })
            {
                if (TargetPointFilter != null && !TargetPointFilter(target, centre + offset)) continue;
                Vector3 delta = centre + offset - origin;
                if (!Closest(origin, delta.normalized, delta.magnitude, out _)) return true;
            }
            return false;
        }

        bool Closest(Vector3 origin, Vector3 direction, float distance, out RaycastHit closest)
        {
            closest = default;
            float best = float.PositiveInfinity;
            if (distance <= .0001f || direction.sqrMagnitude < .5f) return false;
            foreach (var hit in Physics.RaycastAll(origin, direction, distance, HitMask, QueryTriggerInteraction.Ignore))
            {
                if ((ShooterRoot && hit.collider.transform.IsChildOf(ShooterRoot)) ||
                    hit.collider.GetComponentInParent<DamageableTarget>() || hit.distance >= best) continue;
                closest = hit; best = hit.distance;
            }
            return best < float.PositiveInfinity;
        }
    }
}
