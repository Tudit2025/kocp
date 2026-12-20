using Kocp.WeaponGameplay;
using Kocp.Combat.Presentation;
using UnityEngine;

namespace Kocp.WorldMap.Gameplay
{
    /// <summary>The shared world-space particle pool is presented in the listener's nearest image.</summary>
    [DefaultExecutionOrder(15000)]
    public sealed class MapWeaponPresentation : MonoBehaviour
    {
        public MapWorld World;
        public Transform Observer;
        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[0];
        DamageFeedbackWorld damage;
        void Start()
        {
            foreach (var candidate in FindObjectsByType<DamageFeedbackWorld>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == gameObject.scene) { damage = candidate; break; }
        }
        void LateUpdate()
        {
            var particles = WeaponParticleWorld.Current;
            if (!World || World.Topology == null || !Observer) return;
            if (particles) { Present(particles.MuzzleFlash); Present(particles.Casings); Present(particles.Impacts); }
            if (damage) { Present(damage.BodyParticles); Present(damage.ArmorParticles); }
        }
        void Present(ParticleSystem system)
        {
            if (!system || system.particleCount == 0) return;
            if (buffer.Length < system.particleCount) buffer = new ParticleSystem.Particle[system.main.maxParticles];
            int count = system.GetParticles(buffer);
            for (int i = 0; i < count; i++) buffer[i].position = World.Nearest(Observer.position, buffer[i].position);
            system.SetParticles(buffer, count);
        }
    }
}
