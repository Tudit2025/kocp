using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public readonly struct WeaponFireContext
    {
        public readonly WeaponDefinition Definition;
        public readonly Vector3 Origin, AimOrigin, Cursor;
        public readonly float Bloom, StanceLoss, Suppression;
        public float AccuracyLoss => Bloom + StanceLoss;
        public readonly uint Seed;
        public WeaponFireContext(WeaponDefinition definition, Vector3 origin, Vector3 aimOrigin, Vector3 cursor,
            float bloom, float suppression, uint seed, float stanceLoss = 0)
        {
            Definition = definition; Origin = origin; AimOrigin = aimOrigin; Cursor = cursor;
            Bloom = bloom; StanceLoss = stanceLoss; Suppression = suppression; Seed = seed;
        }
    }

    // Inject collision/target resolution independently from the weapon's state machine.
    public interface IWeaponShotWorld
    {
        GunplayShot Resolve(WeaponFireContext context);
    }
}
