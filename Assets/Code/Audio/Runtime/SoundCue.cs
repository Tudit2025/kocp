using UnityEngine;
using UnityEngine.Audio;

namespace Kocp.Audio
{
    [CreateAssetMenu(menuName = "KOCP/Audio/Sound Cue")]
    public sealed class SoundCue : ScriptableObject
    {
        public AudioClip[] Clips;
        public AudioMixerGroup Output;
        [Range(-60, 0)] public float GainDb;
        [Range(0, .1f)] public float PitchVariation = .025f;
        [Range(0, 1)] public float SpatialBlend = 1;
        [Min(.01f)] public float MinDistance = 2, MaxDistance = 20;
        [Range(0, 256)] public int Priority = 128;
        [Min(0)] public float Cooldown = .06f;
        public bool IsValid => Clips != null && Clips.Length > 0 && System.Array.TrueForAll(Clips, c => c && c.length > 0) &&
            float.IsFinite(GainDb) && float.IsFinite(PitchVariation) && float.IsFinite(SpatialBlend) &&
            float.IsFinite(MinDistance) && MinDistance > 0 && float.IsFinite(MaxDistance) && MaxDistance > MinDistance &&
            float.IsFinite(Cooldown) && Cooldown >= 0;
    }
    public readonly struct SoundRequest
    {
        public readonly SoundCue Cue;
        public readonly Vector3 Position;
        public readonly int Emitter;
        public readonly float GainDb;
        public SoundRequest(SoundCue cue, Vector3 position, int emitter, float gainDb = 0)
        { Cue = cue; Position = position; Emitter = emitter; GainDb = gainDb; }
    }
    public interface ISoundPlayer
    {
        bool TryPlay(in SoundRequest request);
        void ReleaseEmitter(int emitter);
    }
}
