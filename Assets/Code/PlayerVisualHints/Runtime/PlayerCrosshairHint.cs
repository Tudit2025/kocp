using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    // Sole crosshair renderer. Receives presentation data, never reads weapon or input components.
    public sealed class PlayerCrosshairHint : MonoBehaviour, IPlayerVisualHint
    {
        public float MinimumRadius = 6, MaximumRadius = 42, ArmLength = 8, LineWidth = 2;
        public Color Color = UnityEngine.Color.white;
        public bool ShowRangeRing = true;
        public PlayerCrosshairState? Crosshair { get; private set; }
        public bool IsShowing => Crosshair.HasValue;
        public float Radius => Crosshair.HasValue ? Mathf.Lerp(MinimumRadius, MaximumRadius, Crosshair.Value.Spread) : 0;

        public void Present(PlayerVisualState state)
        {
            Crosshair = state.IsSelected && state.Crosshair.HasValue && state.Crosshair.Value.IsValid
                ? state.Crosshair : null;
        }
        public void Hide() => Crosshair = null;
        void OnDisable() => Hide();

        void OnGUI()
        {
            if (!Crosshair.HasValue || Event.current.type != EventType.Repaint) return;
            var previousMatrix = GUI.matrix; var previousColor = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            Vector2 point = Crosshair.Value.ScreenPoint;
            var centre = new Vector2(point.x, Screen.height - point.y);
            float scale = Mathf.Max(.5f, Mathf.Min(Screen.width / 1440f, Screen.height / 900f));
            float radius = Mathf.Max(0, Radius) * scale, length = Mathf.Max(1, ArmLength) * scale;
            float width = Mathf.Max(1, LineWidth * scale);
            try
            {
                if (ShowRangeRing)
                {
                    const int segments = 40;
                    GUI.color = new Color(Color.r, Color.g, Color.b, Color.a * .25f);
                    Vector2 previous = centre + Vector2.right * radius;
                    for (int i = 1; i <= segments; i++)
                    {
                        float angle = i * Mathf.PI * 2 / segments;
                        Vector2 next = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                        var delta = next - previous;
                        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, previous);
                        GUI.DrawTexture(new Rect(previous.x, previous.y - .5f, delta.magnitude, 1), Texture2D.whiteTexture);
                        GUI.matrix = Matrix4x4.identity;
                        previous = next;
                    }
                }
                Stroke(new Rect(centre.x - radius - length, centre.y - width * .5f, length, width));
                Stroke(new Rect(centre.x + radius, centre.y - width * .5f, length, width));
                Stroke(new Rect(centre.x - width * .5f, centre.y - radius - length, width, length));
                Stroke(new Rect(centre.x - width * .5f, centre.y + radius, width, length));
            }
            finally { GUI.matrix = previousMatrix; GUI.color = previousColor; }
        }
        void Stroke(Rect rect)
        {
            GUI.color = new Color(0, 0, 0, Color.a * .8f);
            GUI.DrawTexture(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), Texture2D.whiteTexture);
            GUI.color = Color; GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
