using Kocp.Audio;
using UnityEngine;

namespace Kocp.Combat.Presentation
{
    [CreateAssetMenu(menuName = "KOCP/Combat/Damage Feedback")]
    public sealed class DamageFeedbackLibrary : ScriptableObject
    {
        public ParticleSystem BodyParticles, ArmorParticles;
        public SoundCue BodyHit, ArmorHit, PlayerHurt, PlayerArmorHit, PlayerPeriodicHurt;
        [Range(1, 24)] public int BodyCount = 9, ArmorCount = 7;
    }
}
