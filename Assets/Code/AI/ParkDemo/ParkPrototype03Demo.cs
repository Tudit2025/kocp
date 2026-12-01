using Kocp.Appearance;
using Kocp.SceneReview;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.AI.ParkDemo
{
    [DefaultExecutionOrder(-1200)]
    public sealed class ParkPrototype03Demo : MonoBehaviour
    {
        public ParkVisualReview Review;
        public ParkAiEncounter Encounter;
        public GameObject[] EditorPreviews;
        Font font; GUIStyle title, button, label;
        int preset = 2;
        bool inspect;
        bool showVision = true, markersBeforeInspect;
        float nearBeforeInspect;
        Rect Panel => new Rect(Screen.width - 306, 16, 290, 312);
        void Awake()
        {
            foreach (var preview in EditorPreviews) if (preview) preview.SetActive(false);
            foreach (var appearance in FindObjectsByType<CharacterAppearance>(FindObjectsSortMode.None))
                if (appearance.Catalog && appearance.Catalog.bodyProfile && appearance.Catalog.bodyProfile.bodyId == "Prototype03") appearance.Target.enabled = true;
        }
        void Start() { font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 15); }
        void Update()
        {
            if (!Review.Player) return;
            if (Review.VisualHints)
            {
                Review.VisualHints.GetComponent<PlayerHealthHint>().AutomaticDraw = false;
                var vision = Review.VisualHints.GetComponent<ScreenSpaceVisionHint>();
                var color = vision.HatchColor; color.a = showVision && !inspect ? .16f : 0; vision.HatchColor = color;
            }
            var mouse = Mouse.current;
            Review.Player.ExternalPointerOverUI = mouse != null && Panel.Contains(new Vector2(mouse.position.ReadValue().x, Screen.height - mouse.position.ReadValue().y));
            if (Keyboard.current?.f2Key.wasPressedThisFrame == true) NextOutfit();
            if (inspect && Keyboard.current != null && (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.digit3Key.wasPressedThisFrame)) SetInspect(false);
            if (inspect && !Mathf.Approximately(Review.View.orthographicSize, 1.8f)) SetInspect(true);
        }
        public void NextOutfit()
        {
            var appearance = Review.ScenePlayer.GetComponent<CharacterAppearance>();
            preset = (preset + 1) % appearance.Catalog.presets.Length;
            appearance.Apply(appearance.Catalog.presets[preset]);
        }
        public void NextColor()
        {
            var appearance = Review.ScenePlayer.GetComponent<CharacterAppearance>(); var pick = appearance.Selection;
            pick.upper.color = (pick.upper.color + 1) % appearance.Catalog.Find(pick.upper.id).materials.Length; appearance.Apply(pick);
        }
        public void SetInspect(bool value)
        {
            if (value && !inspect) { nearBeforeInspect = Review.View.nearClipPlane; markersBeforeInspect = Review.Markers.activeSelf; }
            bool wasInspecting = inspect; inspect = value; Review.SetView(0);
            if (value)
            {
                Review.View.orthographicSize = 1.8f; Review.View.transform.rotation = Quaternion.Euler(30, Review.ViewYaw, 0);
                Review.View.nearClipPlane = 30; Review.Markers.SetActive(false);
            }
            else if (wasInspecting) { Review.View.nearClipPlane = nearBeforeInspect; Review.Markers.SetActive(markersBeforeInspect); }
        }
        public void SetVision(bool value) { showVision = value; }
        void OnDisable() { if (Review && Review.Player) Review.Player.ExternalPointerOverUI = false; }
        void OnDestroy() { if (font) Destroy(font); }
        void OnGUI()
        {
            if (!Review || !Review.Player) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 15, fixedHeight = 30 };
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, wordWrap = true };
            }
            GUI.Box(Panel, GUIContent.none); GUILayout.BeginArea(new Rect(Panel.x + 12, Panel.y + 8, Panel.width - 24, Panel.height - 16));
            GUILayout.Label("公园 · 新版人物", title);
            GUILayout.Label("在场景中查看服装、持枪与动作。", label);
            if (GUILayout.Button("F2  更换套装", button)) NextOutfit();
            if (GUILayout.Button("更换上衣配色", button)) NextColor();
            if (GUILayout.Button(inspect ? "返回公园视角" : "人物近景", button)) SetInspect(!inspect);
            if (GUILayout.Button(showVision ? "隐藏视野提示" : "显示视野提示", button)) SetVision(!showVision);
            if (GUILayout.Button("重置交战", button)) { Encounter.ResetEncounter(); if (inspect) SetInspect(true); }
            var weapon = Review.Player.Weapons;
            if (weapon.State != null) GUILayout.Label($"弹药 {weapon.State.Rounds} / {weapon.State.Reserve}    生命 {weapon.Combatant.Health:0}", label);
            GUILayout.Label($"头甲 {weapon.Combatant.HeadArmor:0}    躯干甲 {weapon.Combatant.TorsoArmor:0}", label);
            GUILayout.EndArea();
        }
    }
}
