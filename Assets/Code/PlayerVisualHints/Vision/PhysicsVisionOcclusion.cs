using Kocp.Vision;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Vision
{
    public sealed class PhysicsVisionOcclusion : IPlayerVisionOcclusion
    {
        public LayerMask Layers = Physics.DefaultRaycastLayers;
        public Transform IgnoreRoot;
        readonly PhysicsVisionQuery query = new PhysicsVisionQuery();

        public bool ContainsEye(Vector3 eye)
        {
            query.Layers = Layers; query.IgnoreRoot = IgnoreRoot;
            return query.ContainsEye(eye);
        }

        public float Trace(Vector3 eye, Vector3 direction, float distance)
        {
            query.Layers = Layers; query.IgnoreRoot = IgnoreRoot;
            return query.Trace(eye, direction, distance);
        }
    }
}
