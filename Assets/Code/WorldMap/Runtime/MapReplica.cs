using System;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>An interaction endpoint with no independent gameplay state.</summary>
    public sealed class MapReplica : MonoBehaviour, IMapEndpoint
    {
        public MapEntity Authority { get; private set; }
        public Vector3 Offset { get; private set; }
        public int SourceVersion { get; private set; }
        MapVisualSnapshot snapshot;
        public static MapReplica Create(MapEntity source, Transform parent, Vector3 offset)
        {
            var snapshot = MapVisualSnapshot.Create(source, parent);
            var value = snapshot.Root.AddComponent<MapReplica>();
            value.snapshot = snapshot; value.Bind(source, offset);
            value.Synchronize();
            return value;
        }
        /// <summary>Custom factories can build their own view, attach this endpoint, then bind its authority.</summary>
        public void Bind(MapEntity authority, Vector3 offset)
        {
            if (!authority) throw new ArgumentNullException(nameof(authority));
            if (!MapTopology.Finite(offset)) throw new ArgumentOutOfRangeException(nameof(offset));
            Authority = authority; Offset = offset; SourceVersion = authority.PresentationVersion;
        }
        public void Synchronize()
        {
            if (!Authority || !Authority.isActiveAndEnabled) { gameObject.SetActive(false); return; }
            snapshot?.Synchronize(Offset);
            if (snapshot == null)
            {
                transform.SetPositionAndRotation(Authority.transform.position + Offset, Authority.transform.rotation);
                gameObject.SetActive(true);
            }
            foreach (var component in Authority.GetComponents<MonoBehaviour>())
                if (component && component.isActiveAndEnabled && component is IMapReplicaPresentation presentation)
                    presentation.SynchronizeReplica(this);
        }
        public bool Apply(MapEffect effect, MapInteraction interaction) =>
            isActiveAndEnabled && Authority && Authority.Apply(effect.Translated(-Offset), interaction);
        void OnDestroy() { snapshot?.Dispose(); }
    }
}
