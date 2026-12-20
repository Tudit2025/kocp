using System;
using UnityEngine;

namespace Kocp.Projectiles
{
    public enum ProjectileEffectKind { Blast, Fragmentation, Cluster, Burning, Smoke, Concussion, Poison, Emp, Revealed, Healing, Direct }
    public enum ProjectileFamily { HandGrenade, LauncherRound, Rocket, Bolt, Submunition, Fragment, Skill }

    [CreateAssetMenu(menuName = "KOCP/Projectiles/Payload")]
    public sealed class ProjectilePayload : ScriptableObject
    {
        public ProjectileEffectKind Kind;
        [Min(0)] public float Radius = 4, Damage = 70, Intensity = 65, Duration;
        [Range(0, 5)] public int Penetration = 2;
        [Min(0)] public float ImpulsePerDamage = 1;
        public bool RequireLineOfSight = true, FriendlyFire;
        public ProjectileProfile Child;
        [Range(0, 64)] public int ChildCount;
        [Min(.01f)] public float ChildSpeed = 12, ChildFuse = .65f;
        public ProjectilePayloadSnapshot Snapshot() => new ProjectilePayloadSnapshot(this);
        public void Validate()
        {
            foreach (float value in new[] { Radius, Damage, Intensity, Duration, ImpulsePerDamage })
                if (!float.IsFinite(value) || value < 0) throw new InvalidOperationException("Invalid payload: " + name);
            if (Penetration < 0 || Penetration > 5 || Intensity > 100 || ChildCount < 0 || ChildCount > 64 ||
                !float.IsFinite(ChildSpeed) || ChildSpeed <= 0 || !float.IsFinite(ChildFuse) || ChildFuse <= 0 ||
                ((Kind == ProjectileEffectKind.Cluster || Kind == ProjectileEffectKind.Fragmentation) && (!Child || ChildCount == 0)))
                throw new InvalidOperationException("Invalid payload chain: " + name);
        }
    }
    public readonly struct ProjectilePayloadSnapshot
    {
        public readonly ProjectileEffectKind Kind;
        public readonly float Radius, Damage, Intensity, Duration, ImpulsePerDamage, ChildSpeed, ChildFuse;
        public readonly int Penetration, ChildCount;
        public readonly bool RequireLineOfSight, FriendlyFire;
        public readonly ProjectileProfile Child;
        public ProjectilePayloadSnapshot(ProjectilePayload value)
        {
            Kind = value.Kind; Radius = value.Radius; Damage = value.Damage; Intensity = value.Intensity; Duration = value.Duration;
            Penetration = value.Penetration; ImpulsePerDamage = value.ImpulsePerDamage; RequireLineOfSight = value.RequireLineOfSight;
            FriendlyFire = value.FriendlyFire; Child = value.Child; ChildCount = value.ChildCount; ChildSpeed = value.ChildSpeed; ChildFuse = value.ChildFuse;
        }
    }
}
