using Kocp.Audio;
using UnityEngine;

namespace Kocp.Combat.Presentation
{
    // Subscribes to confirmed damage only. Never changes health, armor or the death lifecycle.
    [DisallowMultipleComponent, RequireComponent(typeof(DamageableTarget))]
    public sealed class DamageFeedbackEmitter : MonoBehaviour
    {
        public DamageableTarget Target;
        public DamageFeedbackWorld World;
        public bool LocalPlayer;
        [Min(0)] public float ParticleInterval = .035f, SoundInterval = .09f, PeriodicSoundInterval = .65f;
        ISoundPlayer sounds;
        DamageableTarget observed;
        double nextParticles, nextSound, nextPeriodicSound;
        int EmitterId => GetInstanceID();

        public void Configure(DamageFeedbackWorld world, ISoundPlayer player, bool localPlayer)
        {
            Unbind(); World = world; sounds = player; LocalPlayer = localPlayer;
            if (isActiveAndEnabled) Bind();
        }
        void OnEnable() => Bind();
        void Bind()
        {
            if (!Target) Target = GetComponent<DamageableTarget>();
            if (observed == Target) return;
            Unbind(); observed = Target;
            if (!observed) return;
            observed.Damaged += OnDamaged; observed.Reset += ResetFeedback;
        }
        void OnDamaged(TargetHit hit)
        {
            if (!isActiveAndEnabled || !World || !World.isActiveAndEnabled || !World.Library ||
                (hit.HealthDamage <= 0 && hit.ArmorDamage <= 0)) return;
            // DOT/deferred ticks have no new point of impact; only the local player needs their warning.
            if (hit.Periodic && !LocalPlayer) return;
            Vector3 point = hit.Impact.HasValue ? hit.Impact.Value.Point : Target.ZoneCenter((int)hit.Zone);
            double now = Time.unscaledTimeAsDouble;
            if (!hit.Periodic && now >= nextParticles)
            {
                World.PlayImpact(hit, point);
                nextParticles = now + Mathf.Max(0, ParticleInterval);
            }
            if (sounds == null || now < nextSound || (hit.Periodic && now < nextPeriodicSound)) return;
            var library = World.Library;
            var cue = hit.Periodic ? library.PlayerPeriodicHurt :
                hit.HealthDamage > 0 ? (LocalPlayer ? library.PlayerHurt : library.BodyHit) :
                (LocalPlayer ? library.PlayerArmorHit : library.ArmorHit);
            if (sounds.TryPlay(new SoundRequest(cue, point, EmitterId)))
            {
                nextSound = now + Mathf.Max(0, SoundInterval);
                nextPeriodicSound = now + Mathf.Max(0, PeriodicSoundInterval);
            }
        }
        void ResetFeedback()
        {
            nextParticles = nextSound = nextPeriodicSound = double.NegativeInfinity;
            sounds?.ReleaseEmitter(EmitterId);
        }
        void Unbind()
        {
            if (observed) { observed.Damaged -= OnDamaged; observed.Reset -= ResetFeedback; }
            observed = null; ResetFeedback();
        }
        void OnDisable() => Unbind();
    }
}
