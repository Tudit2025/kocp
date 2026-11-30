using UnityEngine;

namespace Kocp.Combat.Presentation
{
    /// <summary>Optional practice-target presentation. Combat state never owns a transform.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DamageableTarget))]
    public sealed class TargetFallPresentation : MonoBehaviour
    {
        public DamageableTarget Target;
        public Vector3 FallEuler = new Vector3(65, 0, 0);
        DamageableTarget observed;
        Quaternion standingRotation;
        bool fallen;

        void OnEnable() => Bind();
        public void Bind()
        {
            if (!Target) Target = GetComponent<DamageableTarget>();
            if (observed == Target) return;
            Unbind(); observed = Target;
            if (!observed) return;
            observed.Incapacitated += Fall;
            observed.Reset += Restore;
        }
        void Fall(TargetHit hit)
        {
            if (!isActiveAndEnabled || fallen) return;
            standingRotation = transform.localRotation;
            fallen = true;
            transform.localRotation = standingRotation * Quaternion.Euler(FallEuler);
        }
        void Restore()
        {
            if (!fallen) return;
            transform.localRotation = standingRotation;
            fallen = false;
        }
        void Unbind()
        {
            if (observed) { observed.Incapacitated -= Fall; observed.Reset -= Restore; }
            observed = null;
        }
        void OnDisable() { Unbind(); Restore(); }
    }
}
