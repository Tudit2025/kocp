using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public readonly struct WeaponFireContext
    {
        public readonly WeaponDefinition Definition;
        public readonly Vector3 Origin, AimOrigin, Cursor;
        public readonly float BloomDegrees, StanceSpreadDegrees, Suppression;
        public readonly uint Seed;
        // Optional deterministic randomness for isolated collision tests. Hosts never project spread onto surfaces.
        public readonly Func<float> SpreadRandom;
        public WeaponFireContext(WeaponDefinition definition, Vector3 origin, Vector3 aimOrigin, Vector3 cursor,
            float bloomDegrees, float suppression, uint seed, float stanceSpreadDegrees = 0, Func<float> spreadRandom = null)
        {
            Definition = definition; Origin = origin; AimOrigin = aimOrigin; Cursor = cursor;
            BloomDegrees = bloomDegrees; StanceSpreadDegrees = stanceSpreadDegrees; Suppression = suppression; Seed = seed;
            SpreadRandom = spreadRandom;
        }
    }

    // Inject collision/target resolution independently from the weapon's state machine.
    public interface IWeaponShotWorld
    {
        GunplayShot Resolve(WeaponFireContext context);
    }
}
