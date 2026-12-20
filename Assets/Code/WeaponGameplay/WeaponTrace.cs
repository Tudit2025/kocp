using System;
using Kocp.Combat;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    [Serializable]
    public sealed class WeaponShotTrace : CombatTraceEvent
    {
        public string weapon, delivery, shooterName, role, accuracyState, reason, scene;
        public string spreadModel = "angular_ray_v1";
        public int shooter, rounds, reserve, weaponShot, pellets, penetration, hitPellets;
        public uint seed;
        public Vector3 origin, aimOrigin, inputAim, effectiveAim, recoil;
        public float aimedHalfAngleDegrees, maxHalfAngleDegrees, bloomDegrees, stanceSpreadDegrees, suppression, spreadHalfAngleDegrees;
        public float aimAngularSpeed, turnSpreadDegrees, recoveryHalfAngleDegrees, damage, range, secondsPerShot;
        public float unaimedHalfAngleDegrees, bloomPerShotDegrees, spreadRecoveryRate, recoilPerShot;
        public float healthDamage, healthLost, armorDamage, deferredDamage;
        public bool aiming, moving, sprinting, blocked, cameraAimProjection;
    }
    [Serializable]
    public sealed class WeaponCandidateTrace : CombatTraceEvent
    {
        public TraceActor target;
        public string reason;
        public string hitProbabilityModel = "distance_range_v1";
        // hitMultiplier records target status for diagnostics only; it does not scale hit probability.
        public float distance, rangeFactor, hitMultiplier, weight, threat;
        public Vector3[] centers;
        public float[] rayDistances, depths, innerRadii, outerRadii, weights, probabilities;
        public bool[] visible;
        public string[] zoneReasons;
    }
    [Serializable]
    public sealed class WeaponRollTrace : CombatTraceEvent
    {
        public TraceActor target;
        public string zone;
        public float probability, roll;
        public bool passed;
    }
    [Serializable]
    public sealed class WeaponPelletTrace : CombatTraceEvent
    {
        public TraceActor target;
        public string outcome, zone, surface;
        public string spreadModel = "angular_ray_v1";
        public int surfaceId, surfaceLayer;
        public Vector3 nominal, sample, end, nominalDirection, direction, surfacePoint, surfaceNormal;
        public Vector2 spreadAnglesDegrees;
        public float deviationDegrees, sampleOffsetMetres, preArmorDamage, healthDamage, healthLost, armorDamage, deferredDamage;
        public int candidateCount;
        public bool killed, armorBroken, physicalContact, hasTarget;
    }
    [Serializable]
    public sealed class WeaponObstructionTrace : CombatTraceEvent
    {
        public bool blocked;
        public string collider;
        public int colliderId, layer, hitMask;
        public Vector3 point, normal;
        public float distance;
    }
    [Serializable]
    public sealed class WeaponVisibilityTrace : CombatTraceEvent
    { public TraceActor target; public string zone, reason; public bool visible; }
    [Serializable]
    public sealed class WeaponSuppressionTrace : CombatTraceEvent
    { public TraceActor target; public float threat, before, after; }
    public static class WeaponTrace
    {
        public static void Candidate(WeaponDefinition weapon, AimCandidate candidate, AimCandidate snapshot,
            Vector3 origin, Vector3 direction, float clearDistance)
        {
            if (!CombatTrace.Enabled) return;
            var record = new WeaponCandidateTrace { kind = "candidate", target = new TraceActor(candidate.Target),
                distance = candidate.Distance, rangeFactor = GunplayMath.RangeFactor(candidate.Distance, weapon.range),
                hitMultiplier = candidate.Target.EffectiveHitMultiplier, weight = candidate.Weight, threat = candidate.Threat,
                centers = candidate.Centers, weights = candidate.Weights, probabilities = candidate.Probabilities,
                visible = snapshot.Visible, rayDistances = new float[4], depths = new float[4], innerRadii = new float[4],
                outerRadii = new float[4], zoneReasons = new string[4] };
            for (int z = 0; z < 4; z++)
            {
                var zone = candidate.Target.Zones[z];
                float distance = GunplayMath.RayDistance(origin, direction, candidate.Centers[z]);
                float depth = Vector3.Dot(candidate.Centers[z] - origin, direction);
                // JSON has no Infinity. -1 means the point is behind the ray or the ray is degenerate.
                record.rayDistances[z] = float.IsFinite(distance) ? distance : -1;
                record.depths[z] = depth; record.innerRadii[z] = zone.InnerRadius; record.outerRadii[z] = zone.OuterRadius;
                record.zoneReasons[z] = depth < 0 ? "behind_origin" : !snapshot.Visible[z] ? "filtered_or_occluded" :
                    depth > clearDistance ? "beyond_surface" : distance >= zone.OuterRadius ? "outside_zone" :
                    snapshot.Weights[z] <= 0 ? "zero_range_factor" : "eligible";
            }
            CombatTrace.Write(record);
        }

        public static void Pellet(GunplayShot shot, PelletResolution pellet)
        {
            if (!CombatTrace.Enabled) return;
            var contact = pellet.SurfaceHit;
            CombatTrace.Write(new WeaponPelletTrace { kind = "pellet", hasTarget = pellet.Target, target = pellet.Target ? new TraceActor(pellet.Target) : null,
                outcome = shot.Blocked ? "muzzle_blocked" : pellet.Target ?
                    (pellet.Damage.HealthDamage + pellet.Damage.ArmorDamage > 0 ? "hit" : "selected_but_no_damage") :
                    pellet.Candidates.Count > 0 ? "probability_miss" : pellet.HasSurfaceHit ? "surface_no_candidate" : "no_candidate",
                zone = pellet.Target ? pellet.Zone.ToString() : null, nominal = pellet.NominalSample, sample = pellet.Sample,
                end = pellet.End, nominalDirection = pellet.NominalDirection, direction = pellet.Direction, spreadAnglesDegrees = pellet.AngularOffsetDegrees,
                deviationDegrees = Vector3.Angle(pellet.NominalDirection, pellet.Direction),
                sampleOffsetMetres = Vector3.Distance(pellet.NominalSample, pellet.Sample), candidateCount = pellet.Candidates.Count,
                preArmorDamage = pellet.PreArmorDamage, healthDamage = pellet.Damage.HealthDamage, healthLost = pellet.Damage.HealthLost,
                armorDamage = pellet.Damage.ArmorDamage, deferredDamage = pellet.Damage.DeferredDamage,
                killed = pellet.Damage.Killed, armorBroken = pellet.Damage.ArmorBroken, physicalContact = pellet.HasSurfaceHit,
                surface = contact.collider ? contact.collider.name : null, surfaceId = contact.collider ? contact.collider.GetInstanceID() : 0,
                surfaceLayer = contact.collider ? contact.collider.gameObject.layer : -1, surfacePoint = contact.point, surfaceNormal = contact.normal });
        }
    }
}
