using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Audio
{
    // Explicitly owned by a scene composition root. No player lookup, input, movement or animation dependency.
    [DisallowMultipleComponent]
    public sealed class SoundPlaybackSystem : MonoBehaviour, ISoundPlayer
    {
        public const int VoiceLimit = 32;
        [Range(0, 1)] public float Volume = .85f;
        public bool Muted;
        public System.Func<Vector3, Vector3> PositionResolver;
        public int Played => pool?.Played ?? 0;
        public int Stolen => pool?.Stolen ?? 0;
        public AudioSource LastVoice { get; private set; }
        // Presentation observers can forward an accepted cue without introducing another voice allocator.
        public static event System.Action<SoundRequest> Accepted;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetObservers() => Accepted = null;
        public int HistoryCount => history.Count;
        SoundVoicePool pool;
        readonly Dictionary<(int, int), History> history = new Dictionary<(int, int), History>();
        readonly List<(int, int)> removal = new List<(int, int)>();
        struct History { public int Variant; public double Time; }
        uint random = 0x71A9B35Du;

        void Awake()
        {
            random ^= (uint)GetInstanceID();
            pool = new SoundVoicePool(transform, VoiceLimit, Volume);
        }
        uint RandomValue() { random ^= random << 13; random ^= random >> 17; random ^= random << 5; return random; }
        public static int PickVariant(int count, int previous, uint value)
        {
            if (count < 1) throw new System.ArgumentOutOfRangeException(nameof(count));
            if (count == 1) return 0;
            if (previous < 0 || previous >= count) return (int)(value % count);
            int result = (int)(value % (count - 1)); return result >= previous ? result + 1 : result;
        }
        public bool TryPlay(in SoundRequest request)
        {
            var cue = request.Cue;
            if (!isActiveAndEnabled || Muted || Volume <= 0 || !cue || !cue.IsValid ||
                !float.IsFinite(request.Position.sqrMagnitude) || !float.IsFinite(request.GainDb)) return false;
            double now = AudioSettings.dspTime;
            var key = (request.Emitter, cue.GetInstanceID());
            bool existed = history.TryGetValue(key, out var prior);
            if (existed && now - prior.Time < cue.Cooldown) return false;
            int variant = PickVariant(cue.Clips.Length, existed ? prior.Variant : -1, RandomValue());
            float pitch = 1 + ((RandomValue() % 10001) / 5000f - 1) * Mathf.Clamp(cue.PitchVariation, 0, .1f);
            pool.Volume = Volume; pool.Muted = Muted; pool.PositionResolver = PositionResolver;
            var source = pool.Play(new SoundVoiceRequest(cue.Clips[variant], request.Position, pitch,
                Mathf.Clamp(cue.GainDb + request.GainDb, -80, 0), cue.SpatialBlend, cue.MinDistance,
                cue.MaxDistance, cue.Priority, request.Emitter, cue.Output));
            if (!source) return false;
            history[key] = new History { Variant = variant, Time = now };
            LastVoice = source;
            if (Accepted != null) foreach (System.Action<SoundRequest> observer in Accepted.GetInvocationList())
                try { observer(request); } catch (System.Exception error) { Debug.LogException(error); }
            return true;
        }
        void Update()
        {
            pool.Volume = Volume; pool.Muted = Muted; pool.PositionResolver = PositionResolver; pool.Tick(Time.unscaledDeltaTime);
        }
        public void ReleaseEmitter(int emitter)
        {
            pool?.ReleaseEmitter(emitter);
            removal.Clear(); foreach (var key in history.Keys) if (key.Item1 == emitter) removal.Add(key);
            foreach (var key in removal) history.Remove(key);
        }
        public void StopAll()
        { pool?.StopAll(); history.Clear(); }
        void OnDisable() { StopAll(); }
    }
}
