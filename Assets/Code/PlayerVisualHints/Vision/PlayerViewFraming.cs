using UnityEngine;

namespace Kocp.PlayerVisualHints.Vision
{
    public static class PlayerViewFraming
    {
        public const float DefaultWidth = 20;
        public const float CameraHeightScale = 2;
        public static float OrthographicSize(float aspect, float width = DefaultWidth) =>
            Mathf.Max(1, width) * .5f / Mathf.Max(.01f, aspect);
        public static float PerspectiveDistance(float aspect, float verticalFieldOfView, float width = DefaultWidth) =>
            OrthographicSize(aspect, width) / Mathf.Tan(Mathf.Clamp(verticalFieldOfView, 1, 179) * Mathf.Deg2Rad * .5f);
    }
}
