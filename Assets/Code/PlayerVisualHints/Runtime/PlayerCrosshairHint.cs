using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    // Sole crosshair renderer. Receives presentation data, never reads weapon or input components.
    public sealed class PlayerCrosshairHint : MonoBehaviour, IPlayerVisualHint
    {
        public float MinimumRadius = 6, MaximumRadius = 42, ArmLength = 8, LineWidth = 2;
        public Color Color = UnityEngine.Color.white;
        public Color InaccurateColor = UnityEngine.Color.red;
        public float DotSize = 3;
        public bool ShowRangeRing = true;
        public PlayerCrosshairState? Crosshair { get; private set; }
        public bool IsShowing => Crosshair.HasValue;
        public bool IsSpreadVisible => IsShowing && !Crosshair.Value.DotOnly;
        public float Radius => Crosshair.HasValue ? Mathf.Lerp(MinimumRadius, MaximumRadius, Crosshair.Value.Spread) : 0;
        public float ScreenRadius => Crosshair.HasValue && Crosshair.Value.RadiusPixels.HasValue ? Crosshair.Value.RadiusPixels.Value :
            Radius * Mathf.Max(.5f, Mathf.Min(Screen.width / 1440f, Screen.height / 900f));
        public Color LineColor => UnityEngine.Color.Lerp(Color, InaccurateColor, Crosshair.HasValue ? Crosshair.Value.Spread : 0);
        public Color DotColor => !Crosshair.HasValue || Crosshair.Value.Target == PlayerCrosshairTarget.Other ? UnityEngine.Color.white :
            Crosshair.Value.Target == PlayerCrosshairTarget.Enemy ? UnityEngine.Color.red : UnityEngine.Color.green;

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
            float radius = Mathf.Max(0, ScreenRadius), length = Mathf.Max(1, ArmLength) * scale;
            float width = Mathf.Max(1, LineWidth * scale);
            try
            {
                if (IsSpreadVisible && ShowRangeRing)
                {
                    const int segments = 40;
                    Color line = LineColor;
                    GUI.color = new Color(line.r, line.g, line.b, line.a * .25f);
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
                if (IsSpreadVisible)
                {
                    Stroke(new Rect(centre.x - radius - length, centre.y - width * .5f, length, width), LineColor);
                    Stroke(new Rect(centre.x + radius, centre.y - width * .5f, length, width), LineColor);
                    Stroke(new Rect(centre.x - width * .5f, centre.y - radius - length, width, length), LineColor);
                    Stroke(new Rect(centre.x - width * .5f, centre.y + radius, width, length), LineColor);
                }
                float dot = Mathf.Max(2, DotSize * scale);
                Stroke(new Rect(centre.x - dot * .5f, centre.y - dot * .5f, dot, dot), DotColor);
            }
            finally { GUI.matrix = previousMatrix; GUI.color = previousColor; }
        }
        void Stroke(Rect rect, Color color)
        {
            GUI.color = new Color(0, 0, 0, color.a * .8f);
            GUI.DrawTexture(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), Texture2D.whiteTexture);
            GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
