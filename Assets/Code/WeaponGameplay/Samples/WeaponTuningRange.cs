using System;
using System.IO;
using System.Globalization;
using System.Linq;
using Kocp.Combat;
using Kocp.PlayerControl;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.PlayerVisualHints.Vision;
using Kocp.CharacterMotion;
using Kocp.ProceduralAnimation;
using Kocp.SceneReview;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.WeaponGameplay.Samples
{
    [DefaultExecutionOrder(-500)]
    public sealed class WeaponTuningRange : MonoBehaviour
    {
        public WeaponGameCatalog SourceCatalog;
        public GameObject PlayerPrefab;
        public GameObject EnemyPrefab;
        public Camera ViewCamera;
        public DamageableTarget[] Targets;
        public Font InterfaceFont;
        public WeaponRangeReference[] References;
        public Kocp.Appearance.AppearanceSelection PlayerOutfit;
        public Vector2 CameraAngles = new Vector2(65, 30);
        public Vector3 FollowOffset = new Vector3(0, .9f, 0);
        public Color VisionFogColor, VisionHatchColor;
        public ParkVisualReview Gameplay { get; private set; }
        WeaponGameCatalog live;
        WeaponDefinition[] originals;
        WeaponGameInput player;
        Vector2 scroll;
        string status;
        int revision, shots, hits;
        float healthDamage, armorDamage;
        bool failed, showParameters, showTools;
        WeaponPlayerVisualSource weaponVisualSource;
        ScreenSpaceVisionHint visionHint;
        public PlayerVisualHintSystem VisualHints { get; private set; }
        public string ConfigurationDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "WeaponParameters"));
        public int Revision => revision;
        public GameWeaponController Weapons => player ? player.Weapons : null;
        public string Status => status;
        public WeaponGameInput Player => player;
        Vector3[] targetPositions;
        int selectedTarget, targetGrade;
        string targetHealth = "100", targetArmor = "0", targetEditStatus;

        void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            if (!InterfaceFont) InterfaceFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 16);
            originals = SourceCatalog.weapons.ToArray();
            live = Instantiate(SourceCatalog);
            live.weapons = originals.Select(w => Instantiate(w)).ToArray();
            CreateEnemyTargets();
            ReadTargetDraft();
            foreach (var target in Targets) target.Damaged += OnHit;
            try
            {
                WeaponRangeWorkbook.SeedTable(ConfigurationDirectory, originals, References);
            }
            catch (Exception error) { status = "配置目录不可写：" + error.Message; failed = true; }
            SpawnPlayer(0);
            ReloadParameters();
        }

        public bool ReloadParameters()
        {
            WeaponDefinition[] staged;
            try { staged = WeaponRangeParameters.LoadDirectory(ConfigurationDirectory, originals); }
            catch (Exception error)
            {
                failed = true;
                status = "加载失败，保留上一版参数：\n" + error.Message;
                Debug.LogWarning(status);
                return false;
            }
            int index = Weapons ? Weapons.CurrentIndex : 0;
            var previous = live.weapons;
            live.weapons = staged;
            SpawnPlayer(index);
            foreach (var old in previous) WeaponRangeParameters.Release(old);
            ResetTargets();
            revision++;
            failed = false;
            status = $"已加载 {staged.Length} 把武器 · 第 {revision} 版 · {DateTime.Now:HH:mm:ss}";
            Debug.Log("WEAPON_RANGE_RELOADED revision=" + revision + " weapons=" + staged.Length);
            return true;
        }

        void SpawnPlayer(int index)
        {
            if (player) { player.gameObject.SetActive(false); Destroy(player.gameObject); }
            var actor = Instantiate(PlayerPrefab, Vector3.zero, Quaternion.identity);
            actor.name = "Range Player";
            player = actor.GetComponent<WeaponGameInput>();
            player.Camera = ViewCamera;
            player.Motor.enabled = true;
            actor.GetComponent<CharacterController>().enabled = true;
            player.enabled = true;
            player.SetControlsEnabled(true);
            player.Weapons.Animation.StateSource = player;
            player.Weapons.Animation.AutomaticEvaluation = true;
            player.ShowHUD = false;
            player.Targets = Targets;
            player.Pickups = Array.Empty<WeaponPickup>();
            player.Weapons.Catalog = live;
            player.Weapons.StartingWeapon = index;
            player.Weapons.ShotFired += shot => { shots++; if (shot.Hit) hits++; };
            CombatAffiliation.AssignIfMissing(actor, 0);
            // Use the production scene composition itself, including HUD, audio, vision and camera.
            Gameplay = actor.AddComponent<ParkVisualReview>();
            Gameplay.ScenePlayer = player;
            Gameplay.View = ViewCamera;
            Gameplay.ViewTargets = new[] { Vector3.zero };
            Gameplay.ViewSizes = new[] { 15f };
            Gameplay.StartingWeaponId = live.weapons[index].id;
            Gameplay.PlayerOutfit = PlayerOutfit;
            Gameplay.ViewPitch = CameraAngles.x; Gameplay.ViewYaw = CameraAngles.y;
            Gameplay.FollowOffset = FollowOffset;
            Gameplay.VisionFogColor = VisionFogColor; Gameplay.VisionHatchColor = VisionHatchColor;
            Gameplay.Initialize();
            Gameplay.CombatHud.LocationName = "武器靶场";
            VisualHints = Gameplay.VisualHints;
            weaponVisualSource = VisualHints.GetComponent<WeaponPlayerVisualSource>();
            visionHint = VisualHints.GetComponent<ScreenSpaceVisionHint>();
            player.ReleasePointer();
        }
        void CreateEnemyTargets()
        {
            if (!EnemyPrefab) throw new InvalidOperationException("请重新生成靶场场景，缺少无 AI 敌人预制体。");
            targetPositions = new Vector3[Targets.Length];
            for (int i = 0; i < Targets.Length; i++)
            {
                var marker = Targets[i];
                Vector3 position = marker.transform.position + Vector3.up * .03f;
                targetPositions[i] = position;
                float health = marker.MaximumHealth, armor = marker.MaximumArmor;
                int grade = marker.ArmorGrade;
                marker.gameObject.SetActive(false);
                Destroy(marker.gameObject);
                var actor = Instantiate(EnemyPrefab, position, Quaternion.Euler(0, 180, 0));
                actor.name = $"{position.z:0}m enemy";
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled = true;
                var input = actor.GetComponent<WeaponGameInput>();
                if (input) { input.SetControlsEnabled(false); input.enabled = false; Destroy(input); }
                var motor = actor.GetComponent<CharacterMotor>();
                motor.Stop(); motor.enabled = true;
                var weapons = actor.GetComponent<GameWeaponController>();
                weapons.Catalog = SourceCatalog;
                weapons.StartingWeapon = 0;
                weapons.Animation.StateSource = null;
                weapons.Animation.AutomaticEvaluation = true;
                weapons.Animation.SetInput(new AnimationInput { Grounded = true, Weapon = 1, AimPoint = position + Vector3.back * 10 + Vector3.up });
                weapons.FireAuthorization = () => false;
                weapons.Initialize();
                weapons.ClearCommand();
                var target = weapons.Combatant;
                target.StableId = 8000 + i;
                target.MaximumHealth = health; target.MaximumArmor = armor; target.ArmorGrade = grade;
                target.HealthConfiguration.RegenerationPerSecond = 0;
                CombatAffiliation.AssignIfMissing(actor, 1);
                actor.GetComponent<CombatAffiliation>().Team = 1;
                target.ResetTarget();
                Targets[i] = target;
            }
        }
        void OnDisable() { if (VisualHints) VisualHints.enabled = false; }
        void OnEnable() { if (VisualHints) VisualHints.enabled = true; }
        void OnHit(TargetHit hit) { healthDamage += hit.HealthDamage; armorDamage += hit.ArmorDamage; }
        public void ResetTargets()
        {
            for (int i = 0; i < Targets.Length; i++)
                ResetTargetAt(i);
            shots = hits = 0; healthDamage = armorDamage = 0;
        }
        void ResetTargetAt(int index)
        {
            var target = Targets[index]; target.ResetTarget();
            var capsule = target.GetComponent<CharacterController>(); capsule.enabled = false;
            target.transform.SetPositionAndRotation(targetPositions[index], Quaternion.Euler(0, 180, 0));
            capsule.enabled = true;
            target.GetComponent<CharacterMotor>().Stop();
        }
        public bool ConfigureTargets(int index, float health, int grade, float armor, bool all, out string error)
        {
            error = null;
            if (Targets == null || index < 0 || index >= Targets.Length) { error = "请选择有效目标。"; return false; }
            // Validate the same contract used by the production health system, before changing any target.
            try { new Kocp.Health.HealthSettings { MaximumHealth = health, MaximumArmor = armor, ArmorGrade = grade }.Validate(); }
            catch (Exception) { error = "生命必须为大于 0 的有限数值，护甲量不得小于 0，护甲等级为 0–5。"; return false; }
            for (int i = 0; i < Targets.Length; i++)
            {
                if (!all && i != index) continue;
                Targets[i].MaximumHealth = health;
                Targets[i].MaximumArmor = armor;
                Targets[i].ArmorGrade = grade;
                ResetTargetAt(i);
            }
            shots = hits = 0; healthDamage = armorDamage = 0;
            return true;
        }
        void ReadTargetDraft()
        {
            if (Targets == null || Targets.Length == 0) return;
            var target = Targets[selectedTarget];
            targetHealth = target.MaximumHealth.ToString("R", CultureInfo.InvariantCulture);
            targetArmor = target.MaximumArmor.ToString("R", CultureInfo.InvariantCulture);
            targetGrade = target.ArmorGrade;
        }
        void ApplyTargetDraft(bool all)
        {
            if (!float.TryParse(targetHealth, NumberStyles.Float, CultureInfo.InvariantCulture, out var health) ||
                !float.TryParse(targetArmor, NumberStyles.Float, CultureInfo.InvariantCulture, out var armor))
            { targetEditStatus = "请输入有效数字（小数点使用 .），当前目标未修改。"; return; }
            if (!ConfigureTargets(selectedTarget, health, targetGrade, armor, all, out var error)) { targetEditStatus = error; return; }
            targetEditStatus = all ? "已应用到全部目标并复活，统计已清空。" : "已应用到所选目标并复活，统计已清空。";
            ReadTargetDraft();
        }
        void DrawTargetEditor()
        {
            GUILayout.Space(8);
            GUILayout.Label("敌对角色设置");
            int next = GUILayout.SelectionGrid(selectedTarget, Targets.Select(t => t.name).ToArray(), 2);
            if (next != selectedTarget) { selectedTarget = next; ReadTargetDraft(); targetEditStatus = ""; }
            GUILayout.BeginHorizontal(); GUILayout.Label("生命上限", GUILayout.Width(100)); targetHealth = GUILayout.TextField(targetHealth, 32); GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal(); GUILayout.Label("护甲量", GUILayout.Width(100)); targetArmor = GUILayout.TextField(targetArmor, 32); GUILayout.EndHorizontal();
            GUILayout.Label("护甲等级（护甲量为 0 时无护甲吸收）");
            targetGrade = GUILayout.SelectionGrid(targetGrade, new[] { "0", "1", "2", "3", "4", "5" }, 6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("应用到所选目标")) ApplyTargetDraft(false);
            if (GUILayout.Button("应用到全部目标")) ApplyTargetDraft(true);
            GUILayout.EndHorizontal();
            var current = Targets[selectedTarget];
            GUILayout.Label($"当前生命 {current.Health:0.##}/{current.MaximumHealth:0.##} · 护甲 {current.Armor:0.##}/{current.MaximumArmor:0.##} · {current.ArmorGrade} 级");
            GUILayout.Label("应用会复活并归位目标。F5、切枪和重置保留已应用值；重启程序恢复默认。参数输入未点击应用不会生效。");
            if (!string.IsNullOrEmpty(targetEditStatus)) GUILayout.Label(targetEditStatus);
        }
        void Update()
        {
            if (!player) return;
            if (Keyboard.current != null && Keyboard.current.f5Key.wasPressedThisFrame) ReloadParameters();
            if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
            {
                showTools = !showTools;
                if (showTools) player.ReleasePointer();
            }
            if (Mouse.current != null)
            {
                Vector2 p = Mouse.current.position.ReadValue();
                player.ExternalPointerOverUI = showTools && p.x < 370 && Screen.height - p.y < Screen.height - 20;
            }
        }
        void OnGUI()
        {
            if (!live || !player) return;
            if (InterfaceFont) GUI.skin.font = InterfaceFont;
            if (!showTools)
            {
                GUI.Label(new Rect(12, 12, 680, 50), "F2 配表工具 · F5 热读取 Weapons.xlsx\n" + status);
                return;
            }
            GUI.skin.label.fontSize = 15;
            GUI.skin.button.fontSize = 15;
            GUI.skin.label.wordWrap = true;
            GUILayout.BeginArea(new Rect(12, 12, 350, Screen.height - 24), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("武器参数靶场 / WEAPON LAB");
            GUILayout.Label("WASD 移动 · Shift 冲刺 · Ctrl/C 蹲伏\n右键瞄准 · 左键射击 · R 换弹 · Z 切枪\nEsc 释放鼠标 · 点击场地恢复控制\nF2 收起工具 · F5 热读取 Weapons.xlsx\n第一行类型 / 第二行描述 / 第三行起每行一把武器");
            if (GUILayout.Button("一键热读取全部武器参数 [F5]", GUILayout.Height(34))) ReloadParameters();
            if (GUILayout.Button("打开参数文件夹")) Application.OpenURL(new Uri(ConfigurationDirectory + Path.DirectorySeparatorChar).AbsoluteUri);
            GUILayout.Label(ConfigurationDirectory);
            GUI.color = failed ? new Color(1, .5f, .4f) : new Color(.5f, 1, .7f);
            GUILayout.Label(status); GUI.color = Color.white;
            if (GUILayout.Button("重置本轮：满弹 / 初始备弹 / 靶标 / 统计")) { SpawnPlayer(Weapons.CurrentIndex); ResetTargets(); }
            DrawTargetEditor();
            GUILayout.Label("全部武器（点击开始新一轮测试）");
            for (int i = 0; i < live.weapons.Length; i++)
            {
                var w = live.weapons[i];
                if (GUILayout.Button((Weapons.CurrentIndex == i ? "● " : "") + w.id + "  " + w.displayName))
                { SpawnPlayer(i); ResetTargets(); }
            }
            var d = Weapons.State.Definition;
            GUILayout.Label($"当前 {d.id} / {d.fireMode}\n弹药 {Weapons.State.Rounds}/{d.capacity} · 备弹 {Weapons.State.Reserve}\n伤害 {d.damage} · 穿甲 {d.penetration} · 射速 {60 / d.secondsPerShot:F0} 发/分钟\n散布半角 {Weapons.SpreadHalfAngleDegrees:F3}°\n发射 {shots} · 命中发数 {hits} · 命中率 {(shots == 0 ? 0 : 100f * hits / shots):F1}%\n生命伤害 {healthDamage:F1} · 护甲伤害 {armorDamage:F1}");
            GUILayout.Label("距离从起始线计；走近远靶后可实射。");
            foreach (var target in Targets) GUILayout.Label($"{target.name}：生命 {target.Health:F0} / 护甲 {target.Armor:F0} / 稳定度 {target.Suppression:F2}");
            showParameters = GUILayout.Toggle(showParameters, "显示当前生效的全部参数");
            if (showParameters) GUILayout.Label(WeaponRangeWorkbook.Describe(WeaponRangeParameters.From(d)));
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }
        void OnDestroy()
        {
            if (Targets != null) foreach (var target in Targets) if (target) target.Damaged -= OnHit;
            if (live) { foreach (var weapon in live.weapons) WeaponRangeParameters.Release(weapon); WeaponRangeParameters.Release(live); }
        }
    }
}
