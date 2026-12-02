using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    public interface IMapChunkProvider
    {
        GameObject Create(MapTileDefinition definition, Vector2Int coordinate, Vector3 position, Transform parent);
        void Release(GameObject chunk);
    }

    /// <summary>One logical interaction (one blast, one projectile, one pickup). Reuse across all its collider hits.</summary>
    public sealed class MapInteraction
    {
        readonly HashSet<MapEntity> affected = new HashSet<MapEntity>();
        internal bool Claim(MapEntity entity) => affected.Add(entity);
        public int AffectedCount => affected.Count;
    }

    public readonly struct MapEffect
    {
        public readonly string Kind;
        public readonly float Amount;
        public readonly Vector3 Point, Origin, Impulse;
        public readonly GameObject Instigator;
        public MapEffect(string kind, float amount, Vector3 point, Vector3 origin, Vector3 impulse = default, GameObject instigator = null)
        { Kind = kind; Amount = amount; Point = point; Origin = origin; Impulse = impulse; Instigator = instigator; }
        public MapEffect Translated(Vector3 offset) => new MapEffect(Kind, Amount, Point + offset, Origin + offset, Impulse, Instigator);
    }

    public interface IMapEffectReceiver { void ReceiveMapEffect(MapEffect effect); }
    public interface IMapEndpoint
    {
        MapEntity Authority { get; }
        Vector3 Offset { get; }
        bool Apply(MapEffect effect, MapInteraction interaction);
    }

    /// <summary>Optional source-side bridge for custom VFX. Called after the default visual snapshot is copied.</summary>
    public interface IMapReplicaPresentation { void SynchronizeReplica(MapReplica replica); }
    public interface IMapReplicaFactory { MapReplica Create(MapEntity source, Transform parent, Vector3 offset); }

    public static class MapInteractions
    {
        public static IMapEndpoint Find(Collider collider)
        {
            if (!collider) return null;
            for (Transform node = collider.transform; node; node = node.parent)
            {
                if (node.TryGetComponent<MapReplica>(out var replica)) return replica;
                if (node.TryGetComponent<MapEntity>(out var entity)) return entity;
            }
            return null;
        }
    }

    internal static class MapObjects
    {
        public static void Release(GameObject value)
        {
            if (!value) return;
            value.SetActive(false);
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
