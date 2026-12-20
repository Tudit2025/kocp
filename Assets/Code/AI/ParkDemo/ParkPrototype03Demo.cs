using Kocp.Appearance;
using Kocp.SceneReview;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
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
        Font font; GUIStyle title, button, label, legend;
        public bool ShowHitZones = true;
        public HitZoneDebugOverlay HitZones { get; private set; }
        int preset = 2;
        bool inspect;
        bool showVision = true, markersBeforeInspect;
        Rect Panel => new Rect(Screen.width - 306, 16, 290, 402);
        void Awake()
        {
            foreach (var preview in EditorPreviews) if (preview) preview.SetActive(false);
            foreach (var appearance in FindObjectsByType<CharacterAppearance>(FindObjectsSortMode.None))
                if (appearance.Catalog && appearance.Catalog.bodyProfile && appearance.Target) appearance.Target.enabled = true;
        }
        void Start()
        {
            ShowHitZones = false;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 15);
            var root = new GameObject("Enemy Hit Zone Debug"); root.transform.SetParent(transform, false);
            HitZones = root.AddComponent<HitZoneDebugOverlay>();
        }
        void Update()
        {
            if (!Review.Player) return;
            if (Review.VisualHints)
            {
                var vision = Review.VisualHints.GetComponent<ScreenSpaceVisionHint>();
                var color = vision.HatchColor; color.a = showVision && !inspect ? Review.VisionHatchColor.a : 0; vision.HatchColor = color;
            }
            var mouse = Mouse.current;
            Review.Player.ExternalPointerOverUI = Review.ShowHelp && !Review.Player.PointerCaptured && mouse != null && Panel.Contains(new Vector2(mouse.position.ReadValue().x, Screen.height - mouse.position.ReadValue().y));
            if (Keyboard.current?.f2Key.wasPressedThisFrame == true) NextOutfit();
            if (Keyboard.current?.f8Key.wasPressedThisFrame == true) SetHitZones(!ShowHitZones);
            if (inspect && Keyboard.current != null && (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.digit3Key.wasPressedThisFrame)) SetInspect(false);
            if (inspect && !Review.InspectPlayer) SetInspect(true);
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
            if (value && !inspect) markersBeforeInspect = Review.Markers.activeSelf;
            bool wasInspecting = inspect; inspect = value; Review.SetInspectionView(value);
            if (value)
            {
                Review.Markers.SetActive(false);
            }
            else if (wasInspecting) Review.Markers.SetActive(markersBeforeInspect);
        }
        public void SetVision(bool value) { showVision = value; }
        public void SetHitZones(bool value) { ShowHitZones = value; if (HitZones) HitZones.Visible = value; }
        void LateUpdate()
        {
            if (!HitZones || !Review || !Review.Player) return;
            var weapons = Review.Player.Weapons;
            HitZones.Observer = weapons.Combatant; HitZones.ViewCamera = Review.View;
            HitZones.AimOrigin = weapons.Equipped ? weapons.Equipped.Muzzle : null;
            HitZones.Visible = ShowHitZones;
        }
        void OnEnable() { if (HitZones) HitZones.enabled = true; }
        void OnDisable() { if (Review && Review.Player) Review.Player.ExternalPointerOverUI = false; if (HitZones) HitZones.enabled = false; }
        void OnDestroy() { if (font) Destroy(font); }
        void OnGUI()
        {
            if (!Review || !Review.Player || !Review.ShowHelp) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 15, fixedHeight = 30 };
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, wordWrap = true };
                legend = new GUIStyle(label) { fontSize = 12, richText = true };
            }
            GUI.Box(Panel, GUIContent.none); GUILayout.BeginArea(new Rect(Panel.x + 12, Panel.y + 8, Panel.width - 24, Panel.height - 16));
            GUILayout.Label("公园 · 新版人物", title);
            GUILayout.Label("Esc 释放鼠标操作界面；点击场景继续游玩。", label);
            bool guiEnabled=GUI.enabled;GUI.enabled=guiEnabled&&!Review.Player.PointerCaptured;
            if (GUILayout.Button("F2  更换套装", button)) NextOutfit();
            if (GUILayout.Button("更换上衣配色", button)) NextColor();
            if (GUILayout.Button(inspect ? "返回公园视角" : "人物近景", button)) SetInspect(!inspect);
            if (GUILayout.Button(showVision ? "隐藏视野提示" : "显示视野提示", button)) SetVision(!showVision);
            if (GUILayout.Button(ShowHitZones ? "F8  隐藏敌方受击区域" : "F8  显示敌方受击区域", button)) SetHitZones(!ShowHitZones);
            if (ShowHitZones) GUILayout.Label(HitZoneDebugOverlay.Legend, legend);
            if (GUILayout.Button("重置交战", button)) { Encounter.ResetEncounter(); if (inspect) SetInspect(true); }
            GUI.enabled=guiEnabled;
            var weapon = Review.Player.Weapons;
            if (weapon.State != null) GUILayout.Label($"弹药 {weapon.State.Rounds} / {weapon.State.Reserve}    生命 {weapon.Combatant.Health:0}", label);
            GUILayout.Label($"护甲 {weapon.Combatant.Armor:0}/{weapon.Combatant.MaximumArmor:0}    临时甲 {weapon.Combatant.TemporaryArmor:0}    待扣 {weapon.Combatant.PendingDamage:0}", label);
            GUILayout.EndArea();
        }
    }
}
