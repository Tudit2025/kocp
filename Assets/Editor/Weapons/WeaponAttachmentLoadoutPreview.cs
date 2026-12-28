using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEngine;

namespace Kocp.Weapons.Editor
{
    public sealed class WeaponAttachmentLoadoutPreview : EditorWindow
    {
        WeaponDefinition weapon;
        WeaponState preview;
        readonly WeaponAttachmentHudCache hud = new WeaponAttachmentHudCache();
        string error;
        Vector2 scroll;
        [MenuItem("Tools/KOCP/Weapons/Attachment Loadout Preview")]
        public static void Open()
        {
            var window = GetWindow<WeaponAttachmentLoadoutPreview>("配件展示");
            window.minSize = new Vector2(520, 500);
            window.weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponAttachmentExampleBuilder.WeaponPath);
            window.Refresh();
        }
        void Refresh()
        {
            preview?.Dispose(); preview = null; hud.Clear(); error = null;
            if (!weapon) return;
            try { preview = new WeaponState(weapon); }
            catch (System.Exception exception) { error = exception.Message; }
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("配装界面 · 静态配件预览", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            weapon = (WeaponDefinition)EditorGUILayout.ObjectField("武器预设", weapon, typeof(WeaponDefinition), false);
            bool changed = EditorGUI.EndChangeCheck();
            if (GUILayout.Button("刷新预览") || changed) Refresh();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (!weapon || preview == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            var d = preview.Definition;
            var icon = d.hudIcon ? d.hudIcon : Resources.Load<Texture2D>("CombatHud/Weapons/" + d.id);
            EditorGUILayout.LabelField("枪械 HUD 预览（底图 + 槽位追加图）");
            CombatHudWeaponDrawing.Draw(GUILayoutUtility.GetRect(400, 140),
                new CombatHudWeapon(d.id, d.displayName, icon, d.capacity, d.initialReserve, true, d.capacity, hud.Read(d)), Color.white);
            EditorGUILayout.LabelField("瞄准散布", weapon.aimedHalfAngleDegrees.ToString("0.000") + " → " + d.aimedHalfAngleDegrees.ToString("0.000"));
            EditorGUILayout.LabelField("散布恢复", weapon.spreadRecoveryRate.ToString("0.000") + " → " + d.spreadRecoveryRate.ToString("0.000"));
            if (weapon.attachmentSlots != null)
                foreach (var slot in weapon.attachmentSlots)
                {
                    if (slot == null || !slot.attachment) continue;
                    EditorGUILayout.LabelField("槽位：" + slot.id);
                    var rect = GUILayoutUtility.GetRect(400, 250);
                    WeaponAttachmentLoadoutHud.Draw(rect, slot.attachment);
                }
            EditorGUILayout.EndScrollView();
        }
        void OnDisable() { preview?.Dispose(); preview = null; hud.Clear(); }
    }
}
