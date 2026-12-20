using UnityEngine;

namespace Kocp.MapPaths
{
    // Source coordinates remain a polyline. Rounded corners are an explicit profile treatment.
    public sealed class PathWallAuthoring : MonoBehaviour
    {
        public PathWallProfile profile;
        public Vector3[] points = { Vector3.zero, new Vector3(5, 0, 0), new Vector3(5, 0, 5) };
        public bool closed;
        [Min(.001f)] public float horizontalScale = 1;
        [Tooltip("Zero uses the profile height. Coping thickness remains fixed.")]
        public float heightOverride;
        void OnDrawGizmosSelected()
        {
            if (points == null) return;
            Gizmos.color = Color.cyan;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = transform.TransformPoint(points[i]);
                Gizmos.DrawWireSphere(p, .07f);
                if (i > 0) Gizmos.DrawLine(transform.TransformPoint(points[i - 1]), p);
            }
            if (closed && points.Length > 2) Gizmos.DrawLine(transform.TransformPoint(points[points.Length - 1]), transform.TransformPoint(points[0]));
        }
    }
}
