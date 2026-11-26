using System;
using UnityEngine;

namespace Kocp.Vegetation
{
    /// <summary>World-space feet position and velocity. Publish on Unity's main thread.</summary>
    public readonly struct GrassInteractorState
    {
        public readonly int Id;
        public readonly Vector3 Position, Velocity;
        public readonly float Radius, Strength, HeightTolerance;
        public GrassInteractorState(int id, Vector3 position, Vector3 velocity, float radius = .55f,
            float strength = 1, float heightTolerance = .6f)
        { Id = id; Position = position; Velocity = velocity; Radius = radius; Strength = strength; HeightTolerance = heightTolerance; }
        public bool IsValid => GrassMath.Finite(Position) && GrassMath.Finite(Velocity) &&
            float.IsFinite(Radius) && Radius > .001f && float.IsFinite(Strength) && Strength >= 0 && Strength <= 1 &&
            float.IsFinite(HeightTolerance) && HeightTolerance > .001f;
    }

    [Serializable]
    public struct GrassWindState
    {
        public Vector2 Direction;
        [Range(0, .08f)] public float Amplitude;
        [Range(0, 8)] public float Frequency;
        [Range(0, 1)] public float Gust;
        public static GrassWindState Default => new GrassWindState
            { Direction = new Vector2(1, .4f), Amplitude = .025f, Frequency = 1.6f, Gust = .35f };
        public bool IsValid => float.IsFinite(Direction.x) && float.IsFinite(Direction.y) &&
            float.IsFinite(Amplitude) && Amplitude >= 0 && Amplitude <= .08f &&
            float.IsFinite(Frequency) && Frequency >= 0 && Frequency <= 8 && float.IsFinite(Gust) && Gust >= 0 && Gust <= 1;
    }

    public interface IGrassInteractionSink
    {
        bool UpsertInteractor(GrassInteractorState state);
        void RemoveInteractor(int id);
        bool SetWind(GrassWindState wind);
    }

    /// <summary>Implement this adapter over the game's event bus; no bus package dependency.</summary>
    public interface IGrassEventSource
    {
        event Action<GrassInteractorState> InteractorUpdated;
        event Action<int> InteractorRemoved;
        event Action<GrassWindState> WindChanged;
    }

    public sealed class GrassBusConnection : IDisposable
    {
        IGrassEventSource source;
        readonly IGrassInteractionSink sink;
        public GrassBusConnection(IGrassEventSource source, IGrassInteractionSink sink)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
            source.InteractorUpdated += Update;
            source.InteractorRemoved += Remove;
            source.WindChanged += Wind;
        }
        void Update(GrassInteractorState value) => sink.UpsertInteractor(value);
        void Remove(int id) => sink.RemoveInteractor(id);
        void Wind(GrassWindState value) => sink.SetWind(value);
        public void Dispose()
        {
            if (source == null) return;
            source.InteractorUpdated -= Update; source.InteractorRemoved -= Remove; source.WindChanged -= Wind;
            source = null;
        }
    }

    internal static class GrassMath
    {
        public static bool Finite(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
    }
}
