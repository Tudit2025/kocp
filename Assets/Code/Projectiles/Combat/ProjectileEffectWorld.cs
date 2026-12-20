using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.Health;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.Projectiles.Combat
{
    // The composition adapter alone knows character health/factions. No launcher type checks.
    public sealed class ProjectileEffectWorld : MonoBehaviour
    {
        sealed class Context { internal int Team, SourceId; internal long Shot; internal string TraceSession; }
        [Serializable] sealed class ProjectileTrace : CombatTraceEvent
        {
            public int projectile, owner;
            public uint seed;
            public string profile, effect, resolution, surface;
            public Vector3 position, velocity;
            public float age, damage, radius;
        }
        sealed class Zone
        {
            internal ProjectileArea Area;
            internal Context Context;
            internal float UntilPulse = .25f;
            internal SightVolumes.Volume Smoke;
        }
        readonly Dictionary<int, Context> sources = new Dictionary<int, Context>();
        readonly List<Zone> zones = new List<Zone>();
        public static ProjectileEffectWorld Current { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics()
        { Current = null; UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneLoaded; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Bootstrap()
        { UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded; Ensure(); }
        static void SceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Ensure();
        public static ProjectileEffectWorld Ensure()
        { if (!Current) Current = new GameObject("Projectile effect adapter").AddComponent<ProjectileEffectWorld>(); return Current; }
        void OnEnable()
        {
            ProjectileInstance.Spawned += Spawned; ProjectileInstance.Resolved += Resolved;
            foreach (var p in ProjectileInstance.Active) Spawned(p);
        }
        static int Team(Transform root) => WorldSpace.Component<ICombatAffiliation>(root)?.Team ?? -1;
        void Spawned(ProjectileInstance p)
        {
            sources[p.Id] = new Context { Team = Team(p.Owner), SourceId = p.Owner ? p.Owner.GetInstanceID() : 0,
                Shot = CombatTrace.CurrentShot, TraceSession = CombatTrace.Session };
            Trace(p, "projectile_spawn", "launched");
        }
        static void Trace(ProjectileInstance p, string kind, string resolution)
        {
            if (!CombatTrace.Enabled) return;
            CombatTrace.Write(new ProjectileTrace { kind = kind, projectile = p.Id, owner = p.Owner ? p.Owner.gameObject.GetInstanceID() : 0,
                seed = p.Seed, profile = p.Profile ? p.Profile.name : null, effect = p.HasPayload ? p.Payload.Kind.ToString() : "none",
                resolution = resolution, position = p.Position, velocity = p.Velocity, age = p.Age,
                damage = p.HasPayload ? p.Payload.Damage : 0, radius = p.HasPayload ? p.Payload.Radius : 0,
                surface = p.ContactHit.collider ? p.ContactHit.collider.name : null });
        }
        void Resolved(ProjectileInstance p, ProjectileResolution result)
        {
            if (!sources.TryGetValue(p.Id, out var source)) source = new Context { Team = Team(p.Owner) };
            sources.Remove(p.Id);
            using var traceScope = CombatTrace.UseShot(source.TraceSession == CombatTrace.Session ? source.Shot : 0);
            Trace(p, "projectile_resolved", result.ToString());
            if (result != ProjectileResolution.Detonate || !p.HasPayload) return;
            var payload = p.Payload;
            if (payload.Kind == ProjectileEffectKind.Cluster || payload.Kind == ProjectileEffectKind.Fragmentation)
            { EmitChildren(p, source); return; }
            Apply(p, source, 1);
            if (payload.Duration <= 0) return;
            var zone = new Zone { Area = new ProjectileArea(p), Context = source };
            if (payload.Kind == ProjectileEffectKind.Smoke)
            {
                zone.Smoke = new SightVolumes.Volume { Center = p.Position + Vector3.up, Radius = payload.Radius, Space = p.Space };
                SightVolumes.Add(zone.Smoke);
            }
            zones.Add(zone);
        }
        void EmitChildren(ProjectileInstance p, Context source)
        {
            var effect = p.Payload;
            bool cluster = effect.Kind == ProjectileEffectKind.Cluster;
            uint random = p.Seed == 0 ? 1u : p.Seed;
            float Next() { random ^= random << 13; random ^= random >> 17; random ^= random << 5; return (random & 0xffffff) / 16777216f; }
            for (int i = 0; i < effect.ChildCount; i++)
            {
                float angle = (i + Next() * .5f) * 2.399963f;
                float y = cluster ? .15f + Next() * .5f : -.15f + Next() * .9f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), y, Mathf.Sin(angle)).normalized;
                var settings = cluster ? ProjectileLaunchSettings.Timed(effect.ChildFuse + Next() * .25f) : ProjectileLaunchSettings.Contact(.45f);
                Vector3 velocity = direction * effect.ChildSpeed + (cluster ? p.Velocity * .12f : Vector3.zero);
                var child = ProjectileSimulation.Ensure().Launch(effect.Child, settings, p.Owner, p.Position + Vector3.up * .04f,
                    velocity, p.Position + direction * 10, p.CollisionMask, random, null, p.TargetFilter, p.Space);
                if (child != null) sources[child.Id] = source;
            }
        }
        bool Eligible(ProjectileInstance p, Context source, Transform root, bool healing)
        {
            if (WorldSpace.Space(root) != p.Space) return false;
            bool self = WorldSpace.BelongsTo(root, p.Owner);
            int team = Team(root);
            bool ally = self || (source.Team >= 0 && team >= 0 && source.Team == team);
            if (healing) return ally;
            if (self || (ally && !p.Payload.FriendlyFire)) return false;
            return p.TargetFilter == null || p.TargetFilter(root);
        }
        bool Visible(ProjectileInstance p, Vector3 point, Transform target)
        {
            if (!p.Payload.RequireLineOfSight) return true;
            Vector3 delta = point - p.Position;
            if (delta.sqrMagnitude < .0001f) return true;
            var hits = p.Space?.RaycastAll(p.Position, delta.normalized, Mathf.Max(0, delta.magnitude - .03f), p.CollisionMask, QueryTriggerInteraction.Ignore)
                ?? Physics.RaycastAll(p.Position, delta.normalized, Mathf.Max(0, delta.magnitude - .03f), p.CollisionMask, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (!WorldSpace.BelongsTo(hit.collider.transform, p.Owner) && !WorldSpace.BelongsTo(hit.collider.transform, target) &&
                    WorldSpace.Component<DamageableTarget>(hit.collider.transform) == null) return false;
            return true;
        }
        void Apply(ProjectileInstance p, Context source, float scale)
        {
            using var traceScope = CombatTrace.UseShot(source.TraceSession == CombatTrace.Session ? source.Shot : 0);
            var e = p.Payload;
            if (e.Kind == ProjectileEffectKind.Smoke) return;
            if (e.Kind != ProjectileEffectKind.Emp)
            foreach (var target in new List<DamageableTarget>(DamageableTarget.Active))
            {
                bool healing = e.Kind == ProjectileEffectKind.Healing;
                if (!target || !target.Alive || !Eligible(p, source, target.transform, healing)) continue;
                Vector3 point = p.Space?.Nearest(p.Position, target.ZoneCenter(1)) ?? target.ZoneCenter(1);
                float distance = Vector3.Distance(p.Position, point);
                if (e.Kind == ProjectileEffectKind.Direct)
                {
                    if (!p.ContactHit.collider || WorldSpace.Component<DamageableTarget>(p.ContactHit.collider.transform) != target) continue;
                }
                else if (distance > e.Radius || !Visible(p, point, target.transform)) continue;
                float weight = e.Kind == ProjectileEffectKind.Blast ? Mathf.Lerp(1, .2f, distance / Mathf.Max(.01f, e.Radius)) : 1;
                Vector3 direction = (point - p.Position).sqrMagnitude > .0001f ? (point - p.Position).normalized : p.Velocity.normalized;
                if (e.Damage > 0 && !healing) target.ApplyHit(HitZone.UpperChest, e.Damage * weight * scale, e.Penetration, direction,
                    new HitImpact(direction * e.Damage * weight * scale * e.ImpulsePerDamage, target.ZoneCenter(1)));
                switch (e.Kind)
                {
                    case ProjectileEffectKind.Burning: target.ApplyStatus(HealthStatus.Burning, e.Intensity * scale, source.SourceId); break;
                    case ProjectileEffectKind.Poison: target.ApplyStatus(HealthStatus.Poison, e.Intensity * scale, source.SourceId); break;
                    case ProjectileEffectKind.Concussion: target.ApplyStatus(HealthStatus.Concussion, e.Intensity * scale, source.SourceId); break;
                    case ProjectileEffectKind.Revealed: target.ApplyStatus(HealthStatus.Revealed, e.Intensity * scale, source.SourceId); break;
                    case ProjectileEffectKind.Direct: if (e.Intensity > 0) target.ApplyStatus(HealthStatus.Bleeding, e.Intensity * scale, source.SourceId); break;
                    case ProjectileEffectKind.Healing: target.Heal(e.Damage * scale, source.SourceId); break;
                }
            }
            foreach (var device in new List<IProjectileDevice>(ProjectileDevices.Active))
            {
                if (device == null || !device.Root || !device.Alive || !Eligible(p, source, device.Root, false)) continue;
                Vector3 point = p.Space?.Nearest(p.Position, device.Root.position) ?? device.Root.position;
                if (Vector3.Distance(point, p.Position) > e.Radius || !Visible(p, point, device.Root)) continue;
                if (e.Kind == ProjectileEffectKind.Emp) device.AddEmp(e.Intensity * scale);
                else if (e.Kind == ProjectileEffectKind.Burning) device.AddBurning(e.Intensity * scale);
                else if (e.Kind == ProjectileEffectKind.Blast) device.Damage(e.Damage * scale);
            }
        }
        void Update() => Tick(Time.deltaTime);
        public void Tick(float seconds)
        {
            if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                var zone = zones[i]; float elapsed = Mathf.Min(seconds, zone.Area.Remaining);
                zone.UntilPulse -= elapsed;
                while (zone.UntilPulse <= 0) { Apply(zone.Area.Source, zone.Context, .25f); zone.UntilPulse += .25f; }
                zone.Area.Advance(elapsed);
                if (zone.Area.Remaining <= 0)
                { if (zone.Smoke != null) SightVolumes.Remove(zone.Smoke); zone.Area.Dispose(); zones.RemoveAt(i); }
            }
        }
        void OnDisable()
        {
            ProjectileInstance.Spawned -= Spawned; ProjectileInstance.Resolved -= Resolved; sources.Clear();
            foreach (var zone in zones) { if (zone.Smoke != null) SightVolumes.Remove(zone.Smoke); zone.Area.Dispose(); } zones.Clear();
        }
        void OnDestroy() { if (Current == this) Current = null; }
    }
}
