using UnityEngine;

namespace Kocp.PlayerVisualHints.Vision
{
    public static class PlayerVisionProjection
    {
        // A near-plane point and an UNNORMALIZED ray direction interpolate correctly for both camera types.
        public static void ViewportRay(Camera camera, Vector2 viewport, out Vector3 origin, out Vector3 direction)
        {
            var inverse = camera.projectionMatrix.inverse;
            var near = inverse.MultiplyPoint(new Vector3(viewport.x * 2 - 1, viewport.y * 2 - 1, -1));
            var far = inverse.MultiplyPoint(new Vector3(viewport.x * 2 - 1, viewport.y * 2 - 1, 1));
            var toWorld = camera.cameraToWorldMatrix;
            origin = toWorld.MultiplyPoint(near);
            // Construct in camera space to avoid near-plane subtraction at large world coordinates.
            direction = toWorld.MultiplyVector(far - near);
            direction /= Vector3.Dot(direction, camera.transform.forward);
        }

        public static bool PointOnFeetPlane(Camera camera, Vector2 viewport, float height, out Vector3 point)
        {
            ViewportRay(camera, viewport, out var origin, out var direction);
            point = default;
            if (Mathf.Abs(direction.y) < .00001f) return false;
            float distance = (height - origin.y) / direction.y;
            if (distance < 0) return false;
            point = origin + direction * distance;
            return true;
        }

        public static float ScreenDistance(Camera camera, Vector3 feet)
        {
            float distance = 1;
            for (int corner = 0; corner < 4; corner++)
            {
                if (!PointOnFeetPlane(camera, new Vector2(corner & 1, corner >> 1), feet.y, out var point))
                    return camera.farClipPlane + Vector3.Distance(camera.transform.position, feet);
                distance = Mathf.Max(distance, Vector3.Distance(point, feet));
            }
            return distance + 1;
        }
    }
}
