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
        public bool IsWaiting => IsShowing && Crosshair.Value.Busy;
        public bool IsSpreadVisible => IsShowing && !Crosshair.Value.DotOnly && !IsWaiting;
        public float WaitingRadius = 11, WaitingDegreesPerSecond = 240;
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
                if (IsWaiting) DrawWaiting(centre, scale, width);
                float dot = Mathf.Max(2, DotSize * scale);
                Stroke(new Rect(centre.x - dot * .5f, centre.y - dot * .5f, dot, dot), DotColor);
            }
            finally { GUI.matrix = previousMatrix; GUI.color = previousColor; }
        }
        void DrawWaiting(Vector2 centre, float scale, float width)
        {
            // A rotating open arc, independent of dispersion and target allegiance. No label.
            const int segments = 24;
            float radius = Mathf.Max(5, WaitingRadius) * scale;
            float phase = Mathf.Repeat(Time.unscaledTime * WaitingDegreesPerSecond, 360) * Mathf.Deg2Rad;
            for (int i = 0; i < segments; i++)
            {
                float a = phase + i * Mathf.PI * 1.5f / segments;
                float b = phase + (i + 1) * Mathf.PI * 1.5f / segments;
                Vector2 start = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Vector2 end = centre + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
                Vector2 delta = end - start;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
                Stroke(new Rect(start.x, start.y - width * .5f, delta.magnitude + 1, width),
                    new Color(Color.r, Color.g, Color.b, Color.a * Mathf.Lerp(.2f, 1, (float)i / (segments - 1))));
                GUI.matrix = Matrix4x4.identity;
            }
        }
        void Stroke(Rect rect, Color color)
        {
            GUI.color = new Color(0, 0, 0, color.a * .8f);
            GUI.DrawTexture(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), Texture2D.whiteTexture);
            GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
