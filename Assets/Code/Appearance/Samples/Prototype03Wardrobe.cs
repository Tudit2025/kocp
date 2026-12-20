using System;
using System.Linq;
using UnityEngine;
using Kocp.ProceduralAnimation;

namespace Kocp.Appearance.Samples
{
    public sealed class Prototype03Wardrobe : MonoBehaviour, IAnimationStateSource
    {
        public CharacterAppearance Appearance;
        public ProceduralAnimator Animation;
        public Camera Camera;
        public int PoseIndex { get; private set; }
        string SaveKey => "KOCP.Appearance." + (Appearance.Catalog.bodyProfile ? Appearance.Catalog.bodyProfile.bodyId : "Prototype03") + ".v2";
        AppearanceSelection choice;
        Font font;
        GUIStyle title, label, button;
        Vector2 scroll;
        float azimuth = 25;
        bool topDown;
        string message = "款式、面料、配色可独立选择，搭配会立即显示。";

        void Start()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 16);
            Appearance.Apply(Appearance.Selection); choice = Appearance.Selection;
            Animation.StateSource = this;
        }

        public void SetPose(int pose)
        {
            if (pose < 0 || pose > 3) throw new ArgumentOutOfRangeException(nameof(pose));
            PoseIndex = pose;
            Animation.ResetSimulation();
        }

        public AnimationInput ReadAnimationState() => new AnimationInput
        {
            Grounded = true, Weapon = 0,
            Velocity = transform.forward * (PoseIndex == 1 ? 1.2f : PoseIndex == 2 ? 2.8f : 0),
            Sprint = PoseIndex == 2 ? 1 : 0, Crouch = PoseIndex == 3 ? 1 : 0,
            AimPoint = transform.position + transform.forward * 10 + Vector3.up * 1.3f
        };

        void Update()
        {
            transform.position += ReadAnimationState().Velocity * Time.deltaTime;
            if (transform.position.sqrMagnitude > 16) { transform.position = Vector3.zero; Animation.ResetSimulation(); }
        }

        void LateUpdate()
        {
            if (!Camera) return;
            var focus = transform.position + Vector3.up * .95f;
            var offset = topDown ? new Vector3(0, 5, 1.34f) : Quaternion.Euler(0, azimuth, 0) * new Vector3(0, .55f, 4);
            Camera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            Camera.orthographicSize = topDown ? 1.55f : 1.12f;
            Camera.transform.position -= Camera.transform.right * .42f;
        }

        void OnGUI()
        {
            if (choice == null) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 21, fontStyle = FontStyle.Bold };
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, wordWrap = true };
                button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 14, fixedHeight = 29 };
            }
            float width = Mathf.Min(330, Screen.width * .42f);
            GUI.Box(new Rect(12, 12, width, Screen.height - 24), GUIContent.none);
            GUILayout.BeginArea(new Rect(24, 20, width - 24, Screen.height - 40));
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("人物衣柜 · " + (Appearance.Catalog.bodyProfile ? Appearance.Catalog.bodyProfile.bodyId : "03"), title);
            GUILayout.Label("服装搭配与动作预览", label); GUILayout.Space(8);
            Row("上衣", AppearanceCategory.UpperFitted, choice.upper);
            Row("下装", AppearanceCategory.LowerBody, choice.lower);
            if (GUILayout.Button("鞋子配色 →", button))
            { choice.lower.footwearColor = (choice.lower.footwearColor + 1) % Appearance.Catalog.Find(choice.lower.id).footwearMaterials.Length; Commit(); }
            Row("头饰", AppearanceCategory.Headwear, choice.head);
            foreach (var item in Appearance.Catalog.items.Where(i => i.category == AppearanceCategory.TorsoAddon))
            {
                int index = Array.FindIndex(choice.additions, p => p.id == item.id);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button((index >= 0 ? "移除 " : "穿戴 ") + item.displayName, button))
                {
                    var next = choice.additions.ToList();
                    if (index >= 0) next.RemoveAt(index);
                    else { next.RemoveAll(p => (Appearance.Catalog.Find(p.id).occupies & item.occupies) != 0); next.Add(new ItemSelection { id = item.id }); }
                    choice.additions = next.ToArray(); Commit();
                }
                // Recompute after a click: removing an item changes the array immediately.
                index = Array.FindIndex(choice.additions, p => p.id == item.id);
                if (index >= 0 && GUILayout.Button("配色", button, GUILayout.Width(54)))
                { choice.additions[index].color = (choice.additions[index].color + 1) % item.materials.Length; Commit(); }
                GUILayout.EndHorizontal();
                if (index >= 0) SurfaceRow(item, choice.additions[index]);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("肤色", button)) { choice.skin = (choice.skin + 1) % Appearance.Catalog.skinMaterials.Length; Commit(); }
            if (GUILayout.Button("发色", button)) { choice.hair = (choice.hair + 1) % Appearance.Catalog.hairMaterials.Length; Commit(); }
            GUILayout.EndHorizontal(); GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Appearance.Catalog.presets.Length; i++)
                if (GUILayout.Button(Appearance.Catalog.presetNames[i], button)) { choice = Appearance.Catalog.presets[i].Copy(); Commit(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("保存搭配", button)) { PlayerPrefs.SetString(SaveKey, Appearance.SaveJson()); PlayerPrefs.Save(); message = "搭配已保存。"; }
            if (GUILayout.Button("读取搭配", button))
            {
                if (TryLoadSavedOutfit()) { choice = Appearance.Selection; message = "搭配已恢复。"; }
                else message = "没有可用的搭配存档。";
            }
            GUILayout.EndHorizontal(); GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            var poses = new[] { "站立", "行走", "奔跑", "半跪" };
            for (int i = 0; i < poses.Length; i++) if (GUILayout.Button(poses[i], button)) SetPose(i);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("转左", button)) azimuth -= 45;
            if (GUILayout.Button("转右", button)) azimuth += 45;
            if (GUILayout.Button(topDown ? "近景" : "俯视", button)) topDown = !topDown;
            GUILayout.EndHorizontal();
            GUILayout.Label(message, label);
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }

        void Row(string text, AppearanceCategory category, ItemSelection pick)
        {
            var item = Appearance.Catalog.Find(pick.id);
            GUILayout.Label(text + " / " + item.displayName, label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("款式 →", button))
            {
                var options = Appearance.Catalog.items.Where(i => i.category == category).ToArray();
                pick.id = options[(Array.FindIndex(options, i => i.id == pick.id) + 1) % options.Length].id;
                pick.color = pick.footwearColor = 0; pick.surface = null; Commit();
            }
            if (GUILayout.Button("配色 →", button)) { pick.color = (pick.color + 1) % Appearance.Catalog.Find(pick.id).materials.Length; Commit(); }
            GUILayout.EndHorizontal();
            SurfaceRow(Appearance.Catalog.Find(pick.id), pick);
        }
        void SurfaceRow(AppearanceItem item, ItemSelection pick)
        {
            if (item.surfaces == null || item.surfaces.Length == 0) return;
            string current = pick.surface;
            if (string.IsNullOrEmpty(current) && Appearance.Catalog.surfaceLibrary)
                current = Appearance.Catalog.surfaceLibrary.variants.First(v => v.material == item.materials[pick.color]).surfaceId;
            int index = Array.FindIndex(item.surfaces, s => s.id == current);
            string name = index >= 0 ? item.surfaces[index].displayName : "默认";
            if (GUILayout.Button("面料 / " + name + " →", button))
            { pick.surface = item.surfaces[(index + 1) % item.surfaces.Length].id; Commit(); }
        }
        public bool TryLoadSavedOutfit()
        {
            if (PlayerPrefs.HasKey(SaveKey)) return Appearance.TryLoadJson(PlayerPrefs.GetString(SaveKey), out _);
            var profile = Appearance.Catalog.bodyProfile;
            if (profile && profile.migrateFromBodyIds != null) foreach (string body in profile.migrateFromBodyIds)
            {
                string key = "KOCP.Appearance." + body + ".v2";
                if (PlayerPrefs.HasKey(key) && Appearance.TryLoadJson(PlayerPrefs.GetString(key), out _)) return true;
            }
            return false;
        }

        void Commit()
        {
            try { Appearance.Apply(choice); message = "搭配已更新。"; }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            { choice = Appearance.Selection; message = "无法应用该搭配。"; Debug.LogWarning(e.Message); }
        }
        void OnDestroy() { if (font) Destroy(font); }
    }
}
