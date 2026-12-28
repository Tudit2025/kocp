using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>An interaction endpoint with no independent gameplay state.</summary>
    public sealed class MapReplica : MonoBehaviour, IMapEndpoint, Kocp.Spatial.ISpatialProxy
    {
        public MapEntity Authority { get; private set; }
        public Vector3 Offset { get; private set; }
        public int SourceVersion { get; private set; }
        public bool HasPresentation { get; private set; } = true;
        MapVisualSnapshot snapshot;
        bool synchronized, physicsSynchronized;
        readonly List<MonoBehaviour> bridges = new List<MonoBehaviour>();
        public Transform SourceTransform(Transform copy) => snapshot?.SourceTransform(copy) ?? (Authority ? Authority.transform : null);
        public static MapReplica Create(MapEntity source, Transform parent, Vector3 offset, bool presentation = true)
        {
            var snapshot = presentation ? MapVisualSnapshot.Create(source, parent) : MapVisualSnapshot.CreateContacts(source, parent);
            var value = snapshot.Root.AddComponent<MapReplica>();
            value.HasPresentation = presentation;
            value.snapshot = snapshot; value.Bind(source, offset);
            value.Synchronize();
            return value;
        }
        /// <summary>Custom factories can build their own view, attach this endpoint, then bind its authority.</summary>
        public void Bind(MapEntity authority, Vector3 offset)
        {
            if (!authority) throw new ArgumentNullException(nameof(authority));
            if (!MapTopology.Finite(offset)) throw new ArgumentOutOfRangeException(nameof(offset));
            if (Authority) Authority.RemoveImage(transform);
            Authority = authority;
            if (HasPresentation) Authority.AddImage(transform);
            Offset = offset; SourceVersion = authority.PresentationVersion;
            synchronized = physicsSynchronized = false;
            bridges.Clear();
            if (HasPresentation) Authority.GetComponents(bridges);
        }
        internal void Suspend()
        {
            if (Authority && HasPresentation) Authority.RemoveImage(transform);
            gameObject.SetActive(false);
        }
        internal void Resume(Vector3 offset)
        {
            if (Offset != offset)
            {
                if (!Authority || Authority.DynamicPresentation || !physicsSynchronized || snapshot == null || !snapshot.TryTranslateRoot(offset))
                    synchronized = physicsSynchronized = false;
                Offset = offset;
            }
            if (Authority && HasPresentation) Authority.AddImage(transform);
            gameObject.SetActive(true);
        }
        public void Synchronize()
        {
            if (!HasPresentation) { SynchronizePhysics(); return; }
            if (!Authority || !Authority.isActiveAndEnabled) { gameObject.SetActive(false); return; }
            if (synchronized && !Authority.DynamicPresentation) return;
            synchronized = physicsSynchronized = true;
            snapshot?.Synchronize(Offset);
            if (snapshot == null)
            {
                transform.SetPositionAndRotation(Authority.transform.position + Offset, Authority.transform.rotation);
                gameObject.SetActive(true);
            }
            foreach (var component in bridges)
                if (component && component.isActiveAndEnabled && component is IMapReplicaPresentation presentation)
                    presentation.SynchronizeReplica(this);
        }
        /// <summary>Native contact pose/shape only; never replays material, particle or custom presentation work.</summary>
        public void SynchronizePhysics()
        {
            if (!Authority || !Authority.isActiveAndEnabled) { gameObject.SetActive(false); return; }
            if (physicsSynchronized && !Authority.DynamicPresentation) return;
            physicsSynchronized = true;
            snapshot?.SynchronizePhysics(Offset);
            if (snapshot == null)
            {
                transform.SetPositionAndRotation(Authority.transform.position + Offset, Authority.transform.rotation);
                gameObject.SetActive(true);
            }
        }
        public bool Apply(MapEffect effect, MapInteraction interaction) =>
            isActiveAndEnabled && Authority && Authority.Apply(effect.Translated(-Offset), interaction);
        /// <summary>Detach immediately, including in edit mode and before deferred runtime destruction.</summary>
        public void Release()
        {
            Detach(); MapObjects.Release(gameObject);
        }
        void Detach()
        {
            if (Authority) Authority.RemoveImage(transform);
            Authority = null; bridges.Clear(); snapshot?.Dispose(); snapshot = null;
        }
        void OnDestroy() { Detach(); }
    }
}
