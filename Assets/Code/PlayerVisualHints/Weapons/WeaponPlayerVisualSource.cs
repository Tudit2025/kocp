using Kocp.WeaponGameplay;
using Kocp.Combat;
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
        public bool ShowAimObstruction = true;
        public System.Func<DamageableTarget, bool> TargetVisibility;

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
                (!Weapons.Holstered || Weapons.IsSwitching) && (!Weapons.Combatant || Weapons.Combatant.Alive) &&
                ViewCamera && ViewCamera.isActiveAndEnabled &&
                (!Weapons.Animation || (!Weapons.Animation.PhysicsOwnsPose && !Weapons.Animation.ThrowActive)))
            {
                Vector3 aim = Weapons.EffectiveAimPoint;
                Vector3 point = ViewCamera.WorldToScreenPoint(aim);
                if (point.z > 0 && ViewCamera.pixelRect.Contains(new Vector2(point.x, point.y)))
                {
                    var definition = Weapons.State.Definition;
                    float angle = Weapons.SpreadHalfAngleDegrees;
                    bool dotOnly = Weapons.IsSprinting || Weapons.IsActionBusy || WeaponBallistics.IsProjectile(definition.delivery);
                    float radius = dotOnly ? 0 : ProjectSpreadRadius(ViewCamera, Weapons.MuzzlePosition, aim, point, angle, definition);
                    crosshair = new PlayerCrosshairState(point, definition.SpreadFraction(angle), IdentifyTarget(point), radius,
                        dotOnly: dotOnly, obstruction: ReadAimObstruction(aim), spreadHalfAngleDegrees: angle, busy: Weapons.IsActionBusy);
                }
            }
            state = new PlayerVisualState(basis.FeetPosition, basis.IsSelected, basis.Vitals, basis.Forward, basis.ThrowPreview, crosshair);
            return true;
        }
        static readonly Vector2[] Rim = BuildRim();
        static Vector2[] BuildRim()
        {
            var rim = new Vector2[32];
            for (int i = 0; i < rim.Length; i++)
            {
                float angle = i * (2 * Mathf.PI / rim.Length);
                rim[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return rim;
        }

        // Intersect the cone with the plane through the cursor perpendicular to the central shot.
        // For one pellet the world radius is distance * tan(halfAngle). A tilted perspective
        // camera can project the rim asymmetrically, so measure the farthest edge from the dot.
        static float ProjectSpreadRadius(Camera camera, Vector3 muzzle, Vector3 aim, Vector2 dot,
            float halfAngleDegrees, WeaponDefinition definition)
        {
            Vector3 axis = aim - muzzle;
            float distance = axis.magnitude;
            if (distance < .00001f) return 0;
            axis /= distance;
            Vector3 up = GunplayMath.ShotUp(axis);
            float slope = Mathf.Tan(halfAngleDegrees * Mathf.Deg2Rad);
            float maxSquared = 0;
            for (int i = 0; i < definition.pellets; i++)
            {
                float fan = GunplayMath.FanAngle(i, definition.pellets, definition.pelletSpacingDegrees);
                Vector3 forward = Quaternion.AngleAxis(fan, up) * axis;
                Vector3 right = Vector3.Cross(up, forward);
                foreach (var offset in Rim)
                {
                    Vector3 ray = forward + slope * (right * offset.x + up * offset.y);
                    float depth = Vector3.Dot(ray, axis);
                    if (depth <= .00001f) continue;
                    Vector3 edge = camera.WorldToScreenPoint(muzzle + ray * (distance / depth));
                    if (edge.z > 0) maxSquared = Mathf.Max(maxSquared, ((Vector2)edge - dot).sqrMagnitude);
                }
            }
            return Mathf.Sqrt(maxSquared);
        }

        PlayerAimObstructionState? ReadAimObstruction(Vector3 target)
        {
            if (!ShowAimObstruction || Weapons.IsSprinting || Weapons.IsActionBusy || !Weapons.Animation ||
                Weapons.Animation.LastInput.Aim <= .01f) return null;
            if (Weapons.TryGetAimObstruction(out var hit) &&
                PlayerAimObstructionState.TryProject(ViewCamera, hit.point, target, out var segment)) return segment;
            return null;
        }
        PlayerCrosshairTarget IdentifyTarget(Vector3 screenPoint)
        {
            if (!WeaponAimRaycast.TryHit(ViewCamera.ScreenPointToRay(screenPoint), ViewCamera.farClipPlane,
                Weapons.HitMask, out var hit, Weapons.transform)) return PlayerCrosshairTarget.Other;
            var target = Kocp.Spatial.WorldSpace.Component<DamageableTarget>(hit.collider.transform);
            if (!target || !target.Alive || target == Weapons.Combatant) return PlayerCrosshairTarget.Other;
            if (TargetVisibility != null && !TargetVisibility(target)) return PlayerCrosshairTarget.Other;
            var owner = Weapons.GetComponentInParent<ICombatAffiliation>();
            var affiliation = target.GetComponentInParent<ICombatAffiliation>();
            if (owner == null || affiliation == null || owner.Team < 0 || affiliation.Team < 0) return PlayerCrosshairTarget.Other;
            return owner.Team == affiliation.Team ? PlayerCrosshairTarget.Friendly : PlayerCrosshairTarget.Enemy;
        }
    }
}
