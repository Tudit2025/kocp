using System.Collections.Generic;
using UnityEngine;
using Kocp.Spatial;

namespace Kocp.Throwables
{
    public sealed class RadialDamageEffect : MonoBehaviour, IThrowableEffect
    {
        [Min(.01f)] public float Radius = 4;
        [Min(0)] public float MaximumDamage = 100;
        [Tooltip("Impulse at the blast origin (N*s), with the same distance falloff as damage.")]
        [Min(0)] public float MaximumImpulse = 90;
        public bool DamageOwner;
        public bool RequireLineOfSight = true;
        public LayerMask TargetMask = ~0;
        public LayerMask ObstructionMask = ~0;

        public void Execute(ThrowableDetonation detonation)
        {
            if (!float.IsFinite(Radius) || Radius <= 0 || !float.IsFinite(MaximumDamage) || MaximumDamage < 0 ||
                !float.IsFinite(MaximumImpulse) || MaximumImpulse < 0 || !ThrowTrajectory.IsFinite(detonation.Position)) return;
            // Query per blast: no global registry and no fixed-size buffer that can silently drop targets.
            var hits = new Dictionary<IThrowableHitReceiver, ThrowableHit>();
            var queryRoot = WorldSpace.Space(transform) != null ? transform : detonation.Owner ? detonation.Owner.transform : null;
            foreach (var contact in WorldSpace.OverlapSphere(queryRoot, detonation.Position, Radius, TargetMask, QueryTriggerInteraction.Collide))
            {
                var collider = contact.Collider;
                if (!DamageOwner && detonation.Owner && WorldSpace.BelongsTo(collider.transform, detonation.Owner.transform)) continue;
                var receiver = Receiver(collider);
                if (receiver == null) continue;
                Vector3 point = contact.ClosestPoint(detonation.Position);
                float distance = Vector3.Distance(detonation.Position, point);
                if (distance >= Radius || (RequireLineOfSight && !Visible(queryRoot, detonation.Position, point, receiver))) continue;
                float damage = MaximumDamage * (1 - distance / Radius);
                if (damage <= 0 || (hits.TryGetValue(receiver, out var previous) && previous.Damage >= damage)) continue;
                hits[receiver] = new ThrowableHit(detonation.Owner, contact.ToSource(detonation.Position),
                    contact.ToSource(point), damage, MaximumImpulse * (1 - distance / Radius));
            }
            // Resolve after collecting, since applying damage may disable colliders or destroy entities.
            foreach (var entry in hits)
                if (entry.Key is MonoBehaviour component && component && component.isActiveAndEnabled)
                    entry.Key.ReceiveHit(entry.Value);
        }

        bool Visible(Transform queryRoot, Vector3 origin, Vector3 point, IThrowableHitReceiver receiver)
        {
            Vector3 delta = point - origin;
            if (delta.sqrMagnitude < .000001f) return true;
            foreach (var hit in WorldSpace.RaycastAll(queryRoot, origin, delta.normalized, delta.magnitude, ObstructionMask))
            {
                if (WorldSpace.BelongsTo(hit.collider.transform, transform) || ReferenceEquals(Receiver(hit.collider), receiver)) continue;
                return false;
            }
            return true;
        }
        static IThrowableHitReceiver Receiver(Collider collider)
        {
            for (var node = WorldSpace.Source(collider.transform); node; node = node.parent)
                foreach (var component in node.GetComponents<MonoBehaviour>())
                    if (component && component.isActiveAndEnabled && component is IThrowableHitReceiver receiver) return receiver;
            return null;
        }
        void OnDrawGizmosSelected() { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, Radius); }
    }
}
