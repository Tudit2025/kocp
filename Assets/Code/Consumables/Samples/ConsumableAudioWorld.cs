using Kocp.Audio;
using Kocp.Projectiles;
using UnityEngine;

namespace Kocp.Consumables.Samples
{
    public sealed class ConsumableAudioWorld : MonoBehaviour
    {
        public SoundPlaybackSystem Sounds;
        ConsumableCatalog catalog;
        public static ConsumableAudioWorld Ensure()
        {
            var existing = FindFirstObjectByType<ConsumableAudioWorld>();
            if (existing) return existing;
            var world = new GameObject("Consumable sounds").AddComponent<ConsumableAudioWorld>();
            world.Sounds = FindFirstObjectByType<SoundPlaybackSystem>();
            if (!world.Sounds) world.Sounds = world.gameObject.AddComponent<SoundPlaybackSystem>();
            return world;
        }
        void OnEnable() { catalog = ConsumableCatalog.Load(); ProjectileInstance.Resolved += Resolved; }
        void Resolved(ProjectileInstance projectile, ProjectileResolution result)
        {
            if (result != ProjectileResolution.Detonate || !Sounds || !catalog) return;
            foreach (var item in catalog.Items)
                if (item.Projectile == projectile.Profile && item.DetonateSound)
                { Sounds.TryPlay(new SoundRequest(item.DetonateSound, projectile.Position, item.GetInstanceID())); break; }
        }
        void OnDisable() => ProjectileInstance.Resolved -= Resolved;
    }
}
