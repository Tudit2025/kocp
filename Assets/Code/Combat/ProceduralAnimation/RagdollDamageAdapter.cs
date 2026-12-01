using UnityEngine;
using Kocp.ProceduralAnimation;

namespace Kocp.Combat.ProceduralAnimation
{
    /// <summary>Optional damage-system adapter. The ragdoll itself can also be called directly by a game bus.</summary>
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "RagdollDamageAdapter")]
    public sealed class RagdollDamageAdapter : MonoBehaviour
    {
        public DamageableTarget Target;
        public HumanoidRagdoll Ragdoll;
        [Tooltip("Fallback impulse (N*s) for legacy directional hits without attack impact data.")]
        [Min(0)] public float ImpactImpulse = 28;
        DamageableTarget observed;
        void OnEnable() { Bind(); }
        public void Bind()
        {
            if (!Target) Target = GetComponent<DamageableTarget>();
            if (!Ragdoll) Ragdoll = GetComponent<HumanoidRagdoll>();
            if (observed == Target) return;
            Unbind(); observed = Target;
            if (!observed) return;
            observed.Incapacitated += OnIncapacitated; observed.Reset += OnReset;
        }
        void OnIncapacitated(TargetHit hit)
        {
            if (!Ragdoll) return;
            // Attack data is authoritative, including an explicit zero. Unknown direction means natural collapse.
            Vector3 impulse = hit.Impact.HasValue ? hit.Impact.Value.Impulse :
                (float.IsFinite(hit.Direction.sqrMagnitude) && hit.Direction.sqrMagnitude > .001f && float.IsFinite(ImpactImpulse) ?
                    hit.Direction.normalized * Mathf.Max(0,ImpactImpulse) : Vector3.zero);
            Vector3 point = hit.Impact.HasValue ? hit.Impact.Value.Point : Target.ZoneCenter((int)hit.Zone);
            Ragdoll.Initialize();
            Ragdoll.Activate(Ragdoll.Animation.LastInput.Velocity, impulse, point);
        }
        void OnReset() { if (Ragdoll) Ragdoll.ResetToAnimation(); }
        void Unbind()
        {
            if (observed) { observed.Incapacitated -= OnIncapacitated; observed.Reset -= OnReset; }
            observed = null;
        }
        void OnDisable() { Unbind(); }
    }
}
