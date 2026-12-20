using UnityEngine;

namespace Kocp.WeaponGameplay
{
    [CreateAssetMenu(menuName = "KOCP/Weapon Particle Library")]
    public sealed class WeaponParticleLibrary : ScriptableObject
    {
        public ParticleSystem MuzzleFlash, Casing, SurfaceImpact;
        [Range(1, 24)] public int ImpactParticles = 9;
        [Min(0)] public float ImpactSpeed = 2.5f;
        [Min(0)] public float EjectionSpeed = 1.8f;
        [Min(0)] public float EjectionLift = 1.2f;
    }
}
