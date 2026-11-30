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
            Vector3 direction = hit.Direction.sqrMagnitude > .001f ? hit.Direction.normalized : -transform.forward;
            Ragdoll.Activate(Ragdoll.Animation.LastInput.Velocity, direction * ImpactImpulse, Target.ZoneCenter((int)hit.Zone));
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
