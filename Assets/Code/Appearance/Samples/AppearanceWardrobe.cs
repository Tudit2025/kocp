using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.ProceduralAnimation;
using Kocp.ProceduralAnimation.Samples;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;

namespace Kocp.Appearance.Samples
{
    [DefaultExecutionOrder(-400)]
    public sealed class AppearanceWardrobe : MonoBehaviour, IAnimationStateSource
    {
        public CharacterAppearance Appearance;
        public ProceduralAnimator Animation;
        public GameWeaponController Weapons;
        public WeaponGameInput Input;
        public CharacterMotor Motor;
        public Camera Camera;
        public Font Font;
        public bool Embedded;
        public event Action ExitRequested;
        const string SaveKey = "KOCP.Appearance.Demo.v1";
        AppearanceSelection choice;
        bool playing, topDown;
        int pose;
        float azimuth = 25;
        string message = "选择款式与面料，组合会立即显示。";
        readonly Dictionary<AppearanceCategory, AppearanceItem[]> lists = new Dictionary<AppearanceCategory, AppearanceItem[]>();
        GUIStyle titleStyle, labelStyle, buttonStyle;
        bool ownsFont;
        bool initialized;

        void OnEnable()
        {
            if(!initialized)return;
            choice=Appearance.Selection;pose=0;SetPlaying(false);Animation.StateSource=this;
        }
        void OnDisable()
        {
            if(!initialized)return;
            Animation.StateSource=Input;Motor.enabled=true;Input.SetControlsEnabled(true);
        }

        void Start()
        {
            if (!Font) { Font = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 16); ownsFont = true; }
            Appearance.Apply(Appearance.Selection); choice = Appearance.Selection;
            foreach (AppearanceCategory category in Enum.GetValues(typeof(AppearanceCategory)))
            {
                var found = new List<AppearanceItem>();
                foreach (var item in Appearance.Catalog.items) if (item.category == category) found.Add(item);
                lists.Add(category, found.ToArray());
            }
            Input.ShowHUD = false; Input.SetControlsEnabled(false); Motor.enabled = false;
            Animation.StateSource = this;
            initialized=true;
        }

        void Update()
        {
            if (Mouse.current != null)
            {
                Vector2 p = Mouse.current.position.ReadValue();
                float panel = Mathf.Min(350, Screen.width * .43f);
                Input.ExternalPointerOverUI = p.x < panel + 20 || p.y < 65;
            }
            if (!playing)
            {
                Vector3 velocity = pose == 1 ? transform.forward * 1.2f : pose == 2 ? transform.forward * 2.8f : Vector3.zero;
                transform.position += velocity * Time.deltaTime;
                if (transform.position.sqrMagnitude > 64) transform.position = Vector3.zero;
                Weapons.SetCommand(false, false, pose == 2, transform.position + transform.forward * 10 + Vector3.up * 1.3f);
            }
        }

        public AnimationInput ReadAnimationState()
        {
            if (playing) return Input.ReadAnimationState();
            return new AnimationInput { Grounded = true, Weapon = Weapons.Holstered ? 0 : 1,
                Velocity = pose == 1 ? transform.forward * 1.2f : pose == 2 ? transform.forward * 2.8f : Vector3.zero,
                Crouch = pose == 3 ? 1 : 0, Sprint = pose == 2 ? 1 : 0,
                AimPoint = transform.position + transform.forward * 10 + Vector3.up * 1.3f };
        }

        void LateUpdate()
        {
            if (!Camera) return;
            Vector3 focus = transform.position + Vector3.up * .95f;
            Vector3 offset = topDown ? new Vector3(0, 5, -1.34f) : Quaternion.Euler(0, azimuth, 0) * new Vector3(0, 1, 4);
            Camera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            Camera.orthographicSize = topDown ? 1.8f : 1.22f;
            // Shift the actor away from the wardrobe panel without altering its proportions.
            Camera.transform.position -= Camera.transform.right * .42f;
        }

        void OnGUI()
        {
            if (choice == null) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, font = Font };
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, font = Font, wordWrap = true };
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, font = Font };
            }
            float width = Mathf.Min(350, Screen.width * .43f);
            GUI.Box(new Rect(12, 12, width, Mathf.Min(670, Screen.height - 24)), GUIContent.none);
            GUILayout.BeginArea(new Rect(24, 22, width - 24, Screen.height - 40));
            GUILayout.Label("KOCP / 人物衣柜", titleStyle);
            GUILayout.Label("上半身贴身 · 下半身 · 头饰 · 躯干追加", labelStyle);
            GUILayout.Space(10);
            Row("上半身", AppearanceCategory.UpperFitted, choice.upper);
            Row("下半身", AppearanceCategory.LowerBody, choice.lower);
            if (GUILayout.Button("鞋袜配色  →", buttonStyle))
            { var item = Appearance.Catalog.Find(choice.lower.id); choice.lower.footwearColor = (choice.lower.footwearColor + 1) % item.footwearMaterials.Length; Commit(); }
            Row("头饰", AppearanceCategory.Headwear, choice.head);
            GUILayout.Space(5);
            foreach (var item in lists[AppearanceCategory.TorsoAddon])
            {
                int index = Array.FindIndex(choice.additions, p => p.id == item.id);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button((index >= 0 ? "移除 " : "添加 ") + item.displayName, buttonStyle))
                {
                    var additions = new List<ItemSelection>(choice.additions);
                    if (index >= 0) additions.RemoveAt(index);
                    else
                    {
                        additions.RemoveAll(p => (Appearance.Catalog.Find(p.id).occupies & item.occupies) != 0);
                        additions.Add(new ItemSelection { id = item.id });
                    }
                    choice.additions = additions.ToArray(); Commit();
                }
                if (index >= 0 && GUILayout.Button("配色", buttonStyle, GUILayout.Width(58)))
                { choice.additions[index].color = (choice.additions[index].color + 1) % item.materials.Length; Commit(); }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("肤色", buttonStyle)) { choice.skin = (choice.skin + 1) % Appearance.Catalog.skinMaterials.Length; Commit(); }
            if (GUILayout.Button("发色", buttonStyle)) { choice.hair = (choice.hair + 1) % Appearance.Catalog.hairMaterials.Length; Commit(); }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Appearance.Catalog.presets.Length; i++)
                if (GUILayout.Button(Appearance.Catalog.presetNames[i], buttonStyle)) { choice = Appearance.Catalog.presets[i].Copy(); Commit(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("保存搭配", buttonStyle)) { PlayerPrefs.SetString(SaveKey, Appearance.SaveJson()); PlayerPrefs.Save(); message = "搭配已保存。"; }
            if (GUILayout.Button("读取搭配", buttonStyle))
            {
                if (PlayerPrefs.HasKey(SaveKey) && Appearance.TryLoadJson(PlayerPrefs.GetString(SaveKey), out _))
                { choice = Appearance.Selection; message = "已恢复保存的搭配。"; }
                else message = "没有可用的搭配存档。";
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            string[] poses = { "站立", "行走", "奔跑", "半跪" };
            for (int i = 0; i < poses.Length; i++) if (GUILayout.Button(poses[i], buttonStyle)) { pose = i; SetPlaying(false); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("转左", buttonStyle)) azimuth -= 45;
            if (GUILayout.Button("转右", buttonStyle)) azimuth += 45;
            if (GUILayout.Button(topDown ? "近景" : "75°俯视", buttonStyle)) topDown = !topDown;
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Embedded ? "返回演示场景" : playing ? "返回动作预览" : "进入持枪试玩", buttonStyle))
            {if(Embedded)ExitRequested?.Invoke();else SetPlaying(!playing);}
            GUILayout.Label(message, labelStyle);
            if (playing) GUILayout.Label("WASD 移动 / Shift 跑 / Ctrl 半跪\n鼠标瞄准射击 / R 换弹 / Tab 收枪", labelStyle);
            GUILayout.EndArea();
        }

        void SetPlaying(bool enabled)
        { playing = enabled; Motor.enabled = enabled; Input.SetControlsEnabled(enabled); }

        void OnDestroy()
        {
            if (Input) Input.ExternalPointerOverUI = false;
            if (ownsFont && Font) Destroy(Font);
        }

        void Row(string label, AppearanceCategory category, ItemSelection pick)
        {
            var item = Appearance.Catalog.Find(pick.id);
            GUILayout.Label(label + " / " + item.displayName, labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("换款式 →", buttonStyle))
            {
                var options = lists[category]; int index = Array.FindIndex(options, x => x.id == pick.id);
                pick.id = options[(index+1)%options.Length].id; pick.color = pick.footwearColor = 0; Commit();
            }
            if (GUILayout.Button("换配色 →", buttonStyle)) { pick.color = (pick.color + 1) % item.materials.Length; Commit(); }
            GUILayout.EndHorizontal();
        }
        void Commit()
        {
            try { Appearance.Apply(choice); message = "搭配已更新。"; }
            catch (ArgumentException e) { choice = Appearance.Selection; message = e.Message; }
        }
    }
}
