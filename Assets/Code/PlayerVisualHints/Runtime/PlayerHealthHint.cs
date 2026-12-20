using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    /// <summary>IMGUI view; a host may supply its own rect and style to preserve an existing HUD layout.</summary>
    public sealed class PlayerHealthHint : MonoBehaviour, IPlayerVisualHint
    {
        public bool AutomaticDraw = true;
        public Rect ScreenRect = new Rect(20, 20, 430, 55);
        public Vector2 ReferenceResolution = new Vector2(1440, 900);
        public PlayerVitals? Vitals { get; private set; }
        public string DisplayText => Vitals.HasValue
            ? $"生命 {Vitals.Value.Health:F0}/{Vitals.Value.MaximumHealth:F0}   护甲 {Vitals.Value.Armor:F0}/{Vitals.Value.MaximumArmor:F0}" +
                (Vitals.Value.TemporaryArmor > 0 ? $"   临时甲 {Vitals.Value.TemporaryArmor:F0}" : "") +
                (Vitals.Value.PendingDamage > 0 ? $"\n待扣伤害 {Vitals.Value.PendingDamage:F0}" + (Vitals.Value.HasLethalDebt ? " · 需要治疗" : "") : "")
            : string.Empty;
        Font font;
        GUIStyle style;

        public void Present(PlayerVisualState state) => Vitals = state.Vitals;
        public void Hide() => Vitals = null;

        public void Draw(Rect rect, GUIStyle hostStyle)
        {
            if (isActiveAndEnabled && Vitals.HasValue) GUI.Label(rect, DisplayText, hostStyle);
        }

        void OnGUI()
        {
            if (!AutomaticDraw || !Vitals.HasValue) return;
            if (style == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 16);
                style = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, wordWrap = true };
            }
            float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / Mathf.Max(1, ReferenceResolution.x),
                Screen.height / Mathf.Max(1, ReferenceResolution.y)));
            var previous = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
                Draw(ScreenRect, style);
            }
            finally { GUI.matrix = previous; }
        }

        void OnDisable() => Hide();
        void OnDestroy()
        {
            if (!font) return;
            if (Application.isPlaying) Destroy(font); else DestroyImmediate(font);
        }
    }
}
