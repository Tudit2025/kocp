using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.ProceduralAnimation;
using UnityEngine;

namespace Kocp.WeaponGameplay.Samples
{
    // Two immutable presets. Selection changes the inspected weapon, never its attachments.
    public sealed class WeaponAttachmentComparison : MonoBehaviour
    {
        public WeaponDefinition BareWeapon, EquippedWeapon;
        readonly WeaponState[] states = new WeaponState[2];
        readonly GameObject[] visuals = new GameObject[2];
        readonly WeaponAttachmentHudCache attachmentHud = new WeaponAttachmentHudCache();
        PlayerCombatHud hud;
        Font font;
        int selected = 1;

        void Start()
        {
            states[0] = new WeaponState(BareWeapon);
            states[1] = new WeaponState(EquippedWeapon);
            for (int i = 0; i < states.Length; i++)
            {
                var definition = states[i].Definition;
                visuals[i] = Instantiate(definition.visualPrefab, transform);
                visuals[i].name = i == 0 ? "Bare HK416" : "HK416 with holographic sight";
                visuals[i].transform.localPosition = new Vector3(i == 0 ? -.7f : .5f, 1, 0);
                visuals[i].transform.localRotation = Quaternion.Euler(0, 90, 0);
                var rig = visuals[i].GetComponent<WeaponRig>();
                if (rig) rig.enabled = false;
                WeaponAttachmentVisuals.Create(definition, visuals[i].transform);
                foreach (var collider in visuals[i].GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            }
            hud = gameObject.AddComponent<PlayerCombatHud>();
            hud.CanInteract = false;
            hud.Present(new PlayerVisualState(Vector3.zero, isSelected: true));
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Microsoft YaHei", "Arial" }, 18);
            Select(1);
        }
        void Select(int index)
        {
            selected = index;
            var state = states[index]; var d = state.Definition;
            var icon = d.hudIcon ? d.hudIcon : Resources.Load<Texture2D>("CombatHud/Weapons/" + d.id);
            var snapshot = new CombatHudWeapon(d.id, d.displayName, icon, state.Rounds, state.Reserve, true, d.capacity, attachmentHud.Read(d));
            hud.SetWeapon(snapshot); hud.SetSlot(0, snapshot);
        }
        void OnGUI()
        {
            if (states[0] == null || states[1] == null) return;
            var oldFont = GUI.skin.font; var oldMatrix = GUI.matrix;
            try
            {
                GUI.skin.font = font;
                float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 700f);
                GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
                for (int i = 0; i < 2; i++)
                {
                    var d = states[i].Definition;
                    GUILayout.BeginArea(new Rect(20 + 550 * i, 20, 510, 210), GUI.skin.box);
                    GUILayout.Label(i == 0 ? "HK416 / BARE" : "HK416 / HOLOGRAPHIC");
                    GUILayout.Label("Aimed spread: " + d.aimedHalfAngleDegrees.ToString("0.000") + " deg");
                    GUILayout.Label("Spread recovery: " + d.spreadRecoveryRate.ToString("0.000") + " /s");
                    GUILayout.Label("Damage: " + d.damage + "     Capacity: " + d.capacity);
                    if (GUILayout.Button(selected == i ? "Selected in weapon HUD" : "Show this weapon in HUD")) Select(i);
                    GUILayout.EndArea();
                }
                GUI.Label(new Rect(20, 245, 1060, 30), "Two static presets. The loadout display card is only shown in Tools > KOCP > Weapons > Attachment Loadout Preview.");
            }
            finally { GUI.skin.font = oldFont; GUI.matrix = oldMatrix; }
        }
        void OnDestroy()
        {
            foreach (var state in states) state?.Dispose();
            if (font) Destroy(font);
        }
    }
}
