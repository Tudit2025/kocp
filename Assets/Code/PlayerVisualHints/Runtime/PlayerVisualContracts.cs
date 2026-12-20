using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    /// <summary>Presentation data only. Never writes back to gameplay health or armor.</summary>
    public readonly struct PlayerVitals
    {
        public readonly float Health, MaximumHealth, Armor, MaximumArmor, TemporaryArmor, PendingDamage;
        public readonly float MaximumTemporaryArmor;
        public float HealthFraction => MaximumHealth > 0 ? Health / MaximumHealth : 0;
        public bool HasLethalDebt => Health > 0 && PendingDamage >= Health;

        public PlayerVitals(float health, float maximumHealth, float armor = 0, float maximumArmor = 0,
            float temporaryArmor = 0, float pendingDamage = 0, float maximumTemporaryArmor = 30)
        {
            MaximumHealth = NonNegative(maximumHealth);
            Health = Mathf.Min(NonNegative(health), MaximumHealth);
            MaximumArmor = NonNegative(maximumArmor);
            Armor = Mathf.Min(NonNegative(armor), MaximumArmor);
            TemporaryArmor = NonNegative(temporaryArmor);
            MaximumTemporaryArmor = NonNegative(maximumTemporaryArmor);
            PendingDamage = NonNegative(pendingDamage);
        }

        static float NonNegative(float value) => float.IsFinite(value) ? Mathf.Max(0, value) : 0;
    }

    /// <summary>Feet position is world space; vitals are optional (a marker needs no combat system).</summary>
    public readonly struct PlayerVisualState
    {
        public readonly Vector3 FeetPosition;
        public readonly Vector3 Forward;
        public readonly bool IsSelected;
        public readonly PlayerVitals? Vitals;
        public readonly PlayerThrowPreviewState? ThrowPreview;
        public readonly PlayerCrosshairState? Crosshair;

        public PlayerVisualState(Vector3 feetPosition, bool isSelected = true, PlayerVitals? vitals = null,
            Vector3? forward = null, PlayerThrowPreviewState? throwPreview = null, PlayerCrosshairState? crosshair = null)
        { FeetPosition = feetPosition; Forward = forward ?? Vector3.forward; IsSelected = isSelected; Vitals = vitals; ThrowPreview = throwPreview; Crosshair = crosshair; }

        public bool IsValid => Finite(FeetPosition) && Finite(Forward);
        static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }

    public interface IPlayerVisualStateSource
    {
        // False means no current actor. Death is still valid data (health = 0).
        bool TryGetVisualState(out PlayerVisualState state);
    }

    public interface IPlayerVisualHint
    {
        void Present(PlayerVisualState state);
        void Hide();
    }
}
