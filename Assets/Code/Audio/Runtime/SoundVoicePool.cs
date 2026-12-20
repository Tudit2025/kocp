using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Kocp.Audio
{
    // A resolved sound: cue/weapon adapters choose content; only this layer owns AudioSources.
    public readonly struct SoundVoiceRequest
    {
        public readonly AudioClip Clip;
        public readonly AudioMixerGroup Output;
        public readonly Vector3 Position;
        public readonly float Pitch, GainDb, SpatialBlend, MinDistance, MaxDistance;
        public readonly int Priority, Emitter;
        public readonly AnimationCurve Rolloff;

        public SoundVoiceRequest(AudioClip clip, Vector3 position, float pitch, float gainDb,
            float spatialBlend, float minDistance, float maxDistance, int priority, int emitter = 0,
            AudioMixerGroup output = null, AnimationCurve rolloff = null)
        {
            Clip = clip; Position = position; Pitch = pitch; GainDb = gainDb; SpatialBlend = spatialBlend;
            MinDistance = minDistance; MaxDistance = maxDistance; Priority = priority; Emitter = emitter;
            Output = output; Rolloff = rolloff;
        }
    }

    // Separate sound groups may have different budgets/mix settings, but share allocation and lifecycle rules.
    public sealed class SoundVoicePool
    {
        readonly AudioSource[] voices;
        readonly double[] ends, starts;
        readonly float[] gains;
        readonly int[] owners;
        readonly Vector3[] positions;
        public Func<Vector3, Vector3> PositionResolver { get; set; }
        readonly bool stealEarliestEnding;
        readonly float volumeResponse;
        float smoothed;
        public float Volume { get; set; }
        public bool Muted { get; set; }
        public int Played { get; private set; }
        public int Stolen { get; private set; }
        public int ActiveVoices { get { int count = 0; foreach (var voice in voices) if (voice && voice.isPlaying) count++; return count; } }

        public SoundVoicePool(Transform parent, int capacity, float volume = .85f, float volumeResponse = 0,
            bool stealEarliestEnding = false)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            Volume = smoothed = volume; this.volumeResponse = volumeResponse; this.stealEarliestEnding = stealEarliestEnding;
            voices = new AudioSource[capacity]; ends = new double[capacity]; starts = new double[capacity];
            gains = new float[capacity]; owners = new int[capacity];
            positions = new Vector3[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var child = new GameObject("Sound Voice " + i); child.transform.SetParent(parent, false);
                var voice = child.AddComponent<AudioSource>();
                voice.playOnAwake = voice.loop = false; voice.dopplerLevel = voice.reverbZoneMix = voice.spread = 0;
                voices[i] = voice;
            }
        }

        public AudioSource Play(in SoundVoiceRequest request)
        {
            if (Muted || !float.IsFinite(Volume) || Volume <= .0001f || !request.Clip || request.Clip.length <= 0 ||
                !float.IsFinite(request.Position.sqrMagnitude) || !float.IsFinite(request.GainDb) ||
                !float.IsFinite(request.Pitch) || request.Pitch <= 0 || !float.IsFinite(request.SpatialBlend) ||
                !float.IsFinite(request.MinDistance) || request.MinDistance <= 0 ||
                !float.IsFinite(request.MaxDistance) || request.MaxDistance <= request.MinDistance) return null;
            double now = AudioSettings.dspTime;
            int slot = -1;
            int priority = Mathf.Clamp(request.Priority, 0, 256);
            for (int i = 0; i < voices.Length; i++)
            {
                if (ends[i] <= now) { slot = i; break; }
                if (voices[i].priority < priority) continue;
                if (slot < 0 || voices[i].priority > voices[slot].priority ||
                    (voices[i].priority == voices[slot].priority &&
                     (stealEarliestEnding ? ends[i] < ends[slot] : starts[i] < starts[slot]))) slot = i;
            }
            if (slot < 0) return null;
            var source = voices[slot];
            if (ends[slot] > now) { source.Stop(); Stolen++; }
            positions[slot] = request.Position;
            source.transform.position = PositionResolver?.Invoke(request.Position) ?? request.Position;
            source.clip = request.Clip; source.outputAudioMixerGroup = request.Output;
            source.pitch = Mathf.Clamp(request.Pitch, .01f, 3); source.spatialBlend = Mathf.Clamp01(request.SpatialBlend);
            source.minDistance = request.MinDistance; source.maxDistance = request.MaxDistance; source.priority = priority;
            source.rolloffMode = request.Rolloff == null ? AudioRolloffMode.Linear : AudioRolloffMode.Custom;
            if (request.Rolloff != null) source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, request.Rolloff);
            gains[slot] = Mathf.Pow(10, request.GainDb / 20); source.volume = gains[slot] * Mathf.Clamp01(Volume); source.mute = false;
            starts[slot] = now; ends[slot] = now + source.clip.length / source.pitch; owners[slot] = request.Emitter;
            source.Play(); Played++; return source;
        }

        public void Tick(float deltaTime)
        {
            float target = float.IsFinite(Volume) ? Mathf.Clamp01(Volume) : 0;
            smoothed = volumeResponse > 0 ? Mathf.Lerp(smoothed, target, 1 - Mathf.Exp(-volumeResponse * deltaTime)) : target;
            for (int i = 0; i < voices.Length; i++) if (voices[i])
            {
                voices[i].mute = Muted; voices[i].volume = gains[i] * smoothed;
                if (PositionResolver != null && voices[i].isPlaying) voices[i].transform.position = PositionResolver(positions[i]);
            }
        }
        public void ReleaseEmitter(int emitter)
        { for (int i = 0; i < voices.Length; i++) if (owners[i] == emitter && voices[i]) { voices[i].Stop(); ends[i] = 0; } }
        public void StopAll()
        { foreach (var voice in voices) if (voice) voice.Stop(); Array.Clear(ends, 0, ends.Length); }
    }
}
