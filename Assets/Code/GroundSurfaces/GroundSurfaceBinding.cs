using UnityEngine;

namespace Kocp.GroundSurfaces
{
    /// <summary>
    /// Binds a horizontal surface to an authored metre coordinate system. The object-to-surface
    /// matrix survives native renderer replication, so translated map images sample identical texels.
    /// No map singleton, runtime texture generation, material clones or per-frame uploads.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
    public sealed class GroundSurfaceBinding : MonoBehaviour
    {
        [Tooltip("Shared XZ authoring frame. Null uses this object's local coordinates.")]
        public Transform CoordinateRoot;
        [Tooltip("Linear RGB: bare soil, dry grass, root/crevice occlusion. Repeat wrapping.")]
        public Texture2D ControlMap;
        [Tooltip("Lower-left XZ and size in metres. Texture periods round to whole repeats inside this rectangle.")]
        public Vector4 Bounds = new Vector4(0, 0, 200, 200);
        MaterialPropertyBlock block;
        MeshRenderer target;

        public Matrix4x4 ObjectToSurface => CoordinateRoot
            ? CoordinateRoot.worldToLocalMatrix * transform.localToWorldMatrix : Matrix4x4.identity;

        public static Vector2 PeriodicFrequency(Vector2 size, float metres)
        {
            size = new Vector2(Mathf.Max(.01f, size.x), Mathf.Max(.01f, size.y));
            metres = Mathf.Max(.01f, metres);
            return new Vector2(Mathf.Max(1, Mathf.Round(size.x / metres)) / size.x,
                Mathf.Max(1, Mathf.Round(size.y / metres)) / size.y);
        }

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        [ContextMenu("Apply Surface Coordinates")]
        public void Apply()
        {
            if (!target) target = GetComponent<MeshRenderer>();
            if (!target) return;
            block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            var matrix = ObjectToSurface;
            block.SetFloat("_GroundBound", 1);
            block.SetMatrix("_GroundObjectToSurface", matrix);
            block.SetMatrix("_GroundSurfaceToObject", matrix.inverse);
            block.SetVector("_GroundBounds", new Vector4(Bounds.x, Bounds.y,
                Mathf.Max(.01f, Bounds.z), Mathf.Max(.01f, Bounds.w)));
            block.SetTexture("_GroundControl", ControlMap ? ControlMap : Texture2D.blackTexture);
            target.SetPropertyBlock(block);
        }

        void OnDisable()
        {
            if (!target || block == null) return;
            target.GetPropertyBlock(block);
            block.SetFloat("_GroundBound", 0);
            block.SetTexture("_GroundControl", Texture2D.blackTexture);
            target.SetPropertyBlock(block);
        }
    }
}
