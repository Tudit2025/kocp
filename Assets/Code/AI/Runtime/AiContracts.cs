using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.AI
{
    // Capabilities consumed by AI, not a character/rig definition. Existing systems own all data.
    public interface IAiActor
    {
        Transform Root { get; }
        bool Available { get; }
        bool Alive { get; }
        int Team { get; }
        Vector3 Position { get; }
        Vector3 Eye { get; }
        Vector3 AimPoint { get; }
        Vector3 Muzzle { get; }
        Vector3 Velocity { get; }
        float Radius { get; }
        float Height { get; }
        float HealthFraction { get; }
        float Suppression { get; }
        float WeaponRange { get; }
        bool NeedsReload { get; }
        bool HasReserve { get; }
        bool Reloading { get; }
        float Speed(bool run, bool crouch);
        void TakeControl();
        void ReleaseControl();
        void Command(Vector3 move, Vector3 facing, bool run, bool crouch, Vector3 aim, bool aiming, bool fire);
        bool Reload();
    }

    public readonly struct AiNoise
    {
        public readonly IAiActor Source;
        public readonly Vector3 Position;
        public readonly float Radius, Time;
        public AiNoise(IAiActor source, Vector3 position, float radius, float time)
        { Source = source; Position = position; Radius = radius; Time = time; }
    }

    public static class AiWorld
    {
        static readonly List<IAiActor> actors = new List<IAiActor>();
        public static IReadOnlyList<IAiActor> Actors => actors;
        public static event Action<AiNoise> Noise;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { actors.Clear(); Noise = null; }
        public static void Register(IAiActor actor) { if (!actors.Contains(actor)) actors.Add(actor); }
        public static void Unregister(IAiActor actor) { actors.Remove(actor); }
        public static void Emit(AiNoise noise) { Noise?.Invoke(noise); }
        public static bool Hostile(IAiActor a, IAiActor b) => a != b && a.Team != b.Team && a.Team >= 0 && b.Team >= 0;
    }

    public static class AiVisibility
    {
        // Main-thread queries only. A full buffer fails closed instead of missing an occluder.
        static readonly RaycastHit[] hits = new RaycastHit[64];
        public static bool Clear(Vector3 from, Vector3 to, Transform ignore, Transform target, int mask = -1)
        {
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < .0001f) return true;
            int count = Physics.RaycastNonAlloc(from, delta.normalized, hits, delta.magnitude, mask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Transform t = hits[i].collider.transform;
                if ((ignore && t.IsChildOf(ignore)) || (target && t.IsChildOf(target))) continue;
                return false;
            }
            return true;
        }
    }
}
