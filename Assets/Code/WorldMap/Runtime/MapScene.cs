using System;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>Explicit composition for existing authored scenes. Does not clone or replace original content.</summary>
    [DefaultExecutionOrder(-2000), DisallowMultipleComponent]
    public sealed class MapScene : MonoBehaviour
    {
        public MapWorld World;
        public MapEntity[] StaticContent = Array.Empty<MapEntity>();
        public MapEntity[] Actors = Array.Empty<MapEntity>();
        public MapReplicaSystem Replicas;
        public MapEntity CameraTarget;
        public Camera View;

        void Awake() { Initialize(); }
        public void Initialize()
        {
            if (!World) throw new InvalidOperationException("MapScene requires an explicit MapWorld.");
            if (World.Topology == null) World.Build();
            foreach (var entity in StaticContent) if (entity) { entity.WrapPosition = false; entity.Bind(World); }
            foreach (var entity in Actors) if (entity) { entity.RequiresContactReplicas = true; entity.Bind(World); }
            if (Replicas) { Replicas.World = World; Replicas.View = View; }
            if (View && CameraTarget)
            {
                var anchor = View.GetComponent<MapCameraAnchor>();
                if (!anchor) anchor = View.gameObject.AddComponent<MapCameraAnchor>();
                anchor.Bind(CameraTarget);
            }
            if (Application.isPlaying && Replicas) Replicas.PreloadStatic(StaticContent);
        }
    }
}
