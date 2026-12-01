using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Weapons
{
    // Composes weapon presentation with existing health, vision and throwable sources.
    public sealed class WeaponPlayerVisualSource : MonoBehaviour, IPlayerVisualStateSource
    {
        public MonoBehaviour PlayerSource;
        public GameWeaponController Weapons;
        public Camera ViewCamera;
        public bool ShowCrosshair = true;

        public bool TryGetVisualState(out PlayerVisualState state)
        {
            state = default;
            if (!isActiveAndEnabled) return false;
            PlayerVisualState basis;
            if (PlayerSource)
            {
                if (!PlayerSource.isActiveAndEnabled || !(PlayerSource is IPlayerVisualStateSource source) ||
                    ReferenceEquals(source, this) || !source.TryGetVisualState(out basis)) return false;
            }
            else
            {
                if (!Weapons || !Weapons.gameObject.activeInHierarchy) return false;
                basis = new PlayerVisualState(Weapons.transform.position, forward: Weapons.transform.forward);
            }
            PlayerCrosshairState? crosshair = null;
            if (ShowCrosshair && basis.IsSelected && Weapons && Weapons.isActiveAndEnabled && Weapons.State != null &&
                !Weapons.Holstered && !Weapons.IsReloading && (!Weapons.Combatant || Weapons.Combatant.Alive) &&
                ViewCamera && ViewCamera.isActiveAndEnabled &&
                (!Weapons.Animation || (!Weapons.Animation.PhysicsOwnsPose && !Weapons.Animation.ThrowActive)))
            {
                Vector3 point = ViewCamera.WorldToScreenPoint(Weapons.EffectiveAimPoint);
                if (point.z > 0 && ViewCamera.pixelRect.Contains(new Vector2(point.x, point.y)))
                {
                    float accuracy = Weapons.State.Definition.baseAccuracy;
                    crosshair = new PlayerCrosshairState(point, accuracy > 0 ? Mathf.Clamp01(Weapons.State.AccuracyLoss / accuracy) : 1);
                }
            }
            state = new PlayerVisualState(basis.FeetPosition, basis.IsSelected, basis.Vitals, basis.Forward, basis.ThrowPreview, crosshair);
            return true;
        }
    }
}
