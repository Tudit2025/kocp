using Kocp.Projectiles;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Projectiles
{
    [DisallowMultipleComponent]
    public sealed class ProjectileWarningOverlay : MonoBehaviour
    {
        public Camera ViewCamera;
        [Min(1)] public float MaximumDistance = 45;
        public bool ShowThroughWalls;
        public LayerMask ObstructionMask = ~0;

        public static bool TryProject(Camera camera, Vector3 position, out Vector2 screen)
        {
            screen = default;
            if (!camera) return false;
            Vector3 point = camera.WorldToScreenPoint(position);
            if (point.z <= camera.nearClipPlane || !camera.pixelRect.Contains(new Vector2(point.x, point.y))) return false;
            screen = new Vector2(point.x, Screen.height - point.y); return true;
        }
        void OnGUI()
        {
            var camera = ViewCamera ? ViewCamera : Camera.main;
            if (!camera || !camera.isActiveAndEnabled || Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color; int depth = GUI.depth; var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity; GUI.depth = 2;
            try
            {
                foreach (var flight in ProjectileInstance.Active)
                {
                    if (flight.IsActive && flight.Profile && flight.Profile.ShowWarning) DrawWarning(camera, flight);
                }
                foreach (var area in ProjectileArea.Active)
                {
                    DrawWarning(camera, area.Source);
                }
                var visuals = ProjectileVisualWorld.Current;
                if (visuals && ProjectileInstance.Active.Count == 0)
                    foreach (var flight in visuals.Flights)
                        if (flight.Active && flight.Profile && flight.Profile.ShowWarning)
                            DrawReplicaWarning(camera, flight.Profile, flight.Owner, flight.Nearest(camera.transform.position));
                if (visuals) foreach (var area in visuals.RemoteAreas)
                    DrawReplicaWarning(camera, area.Profile, area.Owner, area.Nearest(camera.transform.position));
            }
            finally { GUI.color = previous; GUI.depth = depth; GUI.matrix = matrix; }
        }
        void DrawReplicaWarning(Camera camera, ProjectileProfile profile, Transform owner, Vector3 position)
        {
            if (!profile || Vector3.Distance(position, camera.transform.position) > MaximumDistance || !TryProject(camera, position, out var point)) return;
            if (!ShowThroughWalls)
            {
                var delta = position - camera.transform.position;
                foreach (var hit in WorldSpace.RaycastAll(owner, camera.transform.position, delta.normalized, Mathf.Max(0, delta.magnitude - .25f), ObstructionMask))
                    if (!WorldSpace.BelongsTo(hit.collider.transform, owner)) return;
            }
            DrawFrame(point, profile.WarningColor);
        }
        void DrawWarning(Camera camera, ProjectileInstance flight)
        {
            if (!flight.Profile) return;
            Vector3 position = flight.Nearest(camera.transform.position);
            if (Vector3.Distance(position, camera.transform.position) > MaximumDistance || !TryProject(camera, position, out var point)) return;
            if (!ShowThroughWalls && Occluded(camera, flight, position)) return;
            DrawFrame(point, flight.Profile.WarningColor);
        }
        bool Occluded(Camera camera, ProjectileInstance flight, Vector3 position)
        {
            Vector3 origin = camera.transform.position, delta = position - origin;
            foreach (var hit in WorldSpace.RaycastAll(flight.Owner, origin, delta.normalized, Mathf.Max(0, delta.magnitude - .25f), ObstructionMask))
                if (!WorldSpace.BelongsTo(hit.collider.transform, flight.Owner)) return true;
            return false;
        }
        static void DrawFrame(Vector2 point, Color color)
        {
            var rect = new Rect(point.x - 15, point.y - 15, 30, 30);
            Outline(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), 4, Color.black);
            Outline(rect, 2, color);
        }
        static void Outline(Rect rect, float width, Color color)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, width), color);
            Fill(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
            Fill(new Rect(rect.x, rect.y, width, rect.height), color);
            Fill(new Rect(rect.xMax - width, rect.y, width, rect.height), color);
        }
        static void Fill(Rect rect, Color color) { GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); }
    }
}
