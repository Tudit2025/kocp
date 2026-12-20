using Kocp.Combat;
using Kocp.Throwables.Combat;
using UnityEngine;
using UnityEngine.Serialization;

namespace Kocp.Throwables.Samples
{
    // Legacy scene component and label. Combat owns all health; only the combat adapter receives blasts.
    public sealed class ThrowableSampleTarget : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("MaximumHealth")] float initialHealth = 100;
        DamageableTarget combatant;
        public DamageableTarget Combatant { get { Initialize(); return combatant; } }
        public float MaximumHealth { get => Combatant.MaximumHealth; set => Combatant.MaximumHealth = value; }
        public float Health => Combatant.Health;
        public int HitCount => Combatant.HitCount;
        void Awake() => Initialize();
        public void Initialize()
        {
            if (combatant) return;
            combatant = GetComponent<DamageableTarget>();
            // Old saved training targets only have this script. Migrate once without resetting an existing combatant.
            if (!combatant)
            {
                combatant = gameObject.AddComponent<DamageableTarget>();
                combatant.MaximumHealth = initialHealth;
                combatant.ArmorGrade = 0;
                combatant.ResetTarget();
            }
            if (!GetComponent<ThrowableDamageAdapter>()) gameObject.AddComponent<ThrowableDamageAdapter>();
        }
        public void ResetHealth() => Combatant.ResetTarget();
        void OnGUI()
        {
            var camera = Camera.main;
            if (!camera) return;
            Vector3 point = camera.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
            if (point.z > 0) GUI.Label(new Rect(point.x - 90, Screen.height - point.y, 210, 42), $"{name}\nHP {Health:F0} | Hits {HitCount}");
        }
    }
}
