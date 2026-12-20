using System;
using System.Collections.Generic;
using System.IO;
using Kocp.Audio;
using Kocp.Consumables.Characters;
using Kocp.Consumables.Samples;
using Kocp.PixelMaterials.Editor;
using Kocp.PlayerControl;
using Kocp.PlayerVisualHints.Trajectory;
using Kocp.Projectiles;
using Kocp.Throwables;
using Kocp.Throwables.Animation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Consumables.Editor
{
    public static partial class ConsumableLibraryBuilder
    {
        public const string Root = "Assets/Game/Consumables";
        const string AudioRoot = "Assets/Audio/Consumables";
        static readonly string[] Grenades = { "he", "frag", "incendiary", "concussion", "gas", "emp", "pulse", "smoke" };
        static readonly string[] GrenadeLabels = { "高爆手雷", "破片手雷", "燃烧手雷", "震撼手雷", "毒气手雷", "EMP 手雷", "扫描脉冲手雷", "烟雾手雷" };
        static readonly string[] GrenadeSounds = { "blast", "frag", "burn", "concussion", "gas", "emp", "pulse", "smoke" };
        static readonly string[] MedicalIds = { "armor_repair", "armor_plating", "first_aid", "recovery", "healing_spray", "cleanse", "adrenaline" };
        static readonly string[] MedicalLabels = { "护甲维修包", "护甲镀层包", "急救包", "回复针剂", "治疗喷雾", "净化针剂", "肾上腺素针剂" };
        static readonly string[] MedicalSounds = { "repair", "plating", "firstaid", "recovery", "spray", "cleanse", "adrenaline" };
        static readonly string[] MedicalColors = { "#64A9FF", "#4DE7F2", "#39D991", "#A4EDB2", "#35C4AE", "#F4F0DA", "#F678AC" };

        [MenuItem("Tools/KOCP/Consumables/Build and Integrate v0.6")]
        public static void Build()
        {
            foreach (string path in new[] { "Definitions", "Models", "Meshes", "Icons", "Effects", "Sounds", "Resources/Consumables" }) Directory.CreateDirectory(Root + "/" + path);
            AssetDatabase.Refresh();
            foreach (string file in Directory.GetFiles(AudioRoot, "*.wav"))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                importer.forceToMono = true; importer.loadInBackground = false;
                var settings = importer.defaultSampleSettings; settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM; settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings; importer.SaveAndReimport();
            }
            var projectiles = ProjectileCatalog.Load(); if (!projectiles) throw new InvalidOperationException("Build the projectile roster first.");
            var catalog = Asset<ConsumableCatalog>(Root + "/Resources/Consumables/Catalog.asset");
            var entries = new List<ConsumableDefinition>();
            for (int i = 0; i < 8; i++)
            {
                string id = "grenade_" + Grenades[i]; var recipe = projectiles.Find(id);
                var item = Definition(id, GrenadeLabels[i], ConsumableKind.Throwable, recipe.Profile.WarningColor, out bool fresh);
                if (fresh) { item.BudgetCost = new[] { 6, 6, 8, 8, 8, 8, 8, 5 }[i]; item.ProvisionalPrice = i == 4 || i == 6; }
                item.Projectile = recipe.Profile;
                item.ThrowablePrefab = Resources.Load<ThrowableProjectile>("Projectiles/Throwables/" + id);
                item.HeldPrefab = recipe.Profile.BodyPrefab; item.Icon = Icon(item, i);
                item.PrepareSound = Cue("pin"); item.UseSound = Cue("throw"); item.CancelSound = CancelCue();
                item.DetonateSound = Cue(GrenadeSounds[i], 45); item.CompletionEffect = recipe.Profile.ExplosionPrefab;
                EditorUtility.SetDirty(item); entries.Add(item);
            }
            for (int i = 0; i < 7; i++)
            {
                ColorUtility.TryParseHtmlString(MedicalColors[i], out Color color);
                var item = Definition(MedicalIds[i], MedicalLabels[i], (ConsumableKind)(i + 1), color, out bool fresh);
                if (fresh)
                {
                    item.BudgetCost = new[] { 4, 10, 6, 5, 12, 5, 8 }[i];
                    item.UseSeconds = new[] { 3f, 2.4f, 1.6f, 1.2f, 1.4f, 1.1f, 1.1f }[i];
                    item.Amount = new[] { 50f, 60, 60, 0, 0, 10, 10 }[i];
                    item.Motion = i < 2 ? MedicalMotion.Chest : i == 2 ? MedicalMotion.Bandage : i == 4 ? MedicalMotion.Spray : MedicalMotion.Injection;
                    item.InterruptOnDamage = i < 3;
                    item.Height = i == 1 || i == 4 ? 2 : 1; item.StackLimit = item.Height == 2 ? 1 : 2;
                    item.ContactLocal = i == 4 ? new Vector3(.18f, 1.04f, .32f) : i < 2 ? new Vector3(.03f, 1.27f, .2f) : new Vector3(-.12f, 1.21f, .22f);
                    item.ContactEuler = i == 4 ? new Vector3(50, 0, 0) : new Vector3(0, -35, 0);
                }
                item.Icon = Icon(item, 8 + i); item.HeldPrefab = MedicalBody(item, i);
                item.PrepareSound = FoleyCue("prepare", "equip_armor");
                item.UseSound = i < 3 ? FoleyCue("use_bandage", "use_medkit") : Cue(i == 4 ? "spray" : "inject");
                item.CompleteSound = Cue(MedicalSounds[i]); item.CancelSound = CancelCue();
                item.CompletionEffect = MedicalEffect(item);
                if (i == 4) item.Projectile = Spray(item);
                EditorUtility.SetDirty(item); entries.Add(item);
            }
            catalog.Items = entries.ToArray();
            if (!catalog.ThrowSettings)
            {
                catalog.ThrowSettings = Asset<ThrowableDefinition>(Root + "/Definitions/ThrowSettings.asset");
                catalog.ThrowSettings.InitialCount = 0;
            }
            EditorUtility.SetDirty(catalog.ThrowSettings); EditorUtility.SetDirty(catalog);
            foreach (var item in entries) item.Validate();
            AssetDatabase.SaveAssets();
            Integrate("Assets/Scenes/CharacterDemo.unity", true);
            Integrate("Assets/Scenes/ParkPrototype03.unity", false);
            AssetDatabase.SaveAssets(); Capture(catalog);
            Debug.Log("CONSUMABLES_OK: 15 items, medical models, silhouette icons, particle effects, sound cues and scene inputs.");
        }
        public static void BuildBatch()
        { try { Build(); EditorApplication.Exit(0); } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }
        static T Asset<T>(string path) where T : ScriptableObject
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!value) { value = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(value, path); }
            return value;
        }
        static ConsumableDefinition Definition(string id, string label, ConsumableKind kind, Color color, out bool fresh)
        {
            string path = Root + "/Definitions/" + id + ".asset";
            fresh = !AssetDatabase.LoadAssetAtPath<ConsumableDefinition>(path);
            var item = Asset<ConsumableDefinition>(path);
            if (fresh) { item.Id = id; item.Label = label; item.Kind = kind; item.Color = color; item.StackLimit = 2; }
            return item;
        }
        static SoundCue Cue(string id, float distance = 15)
        {
            var cue = Asset<SoundCue>(Root + "/Sounds/" + id + ".asset");
            if (cue.Clips == null || cue.Clips.Length == 0)
            {
                cue.Clips = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/" + id + "_01.wav"), AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/" + id + "_02.wav") };
                cue.MaxDistance = distance; cue.MinDistance = 1.5f; EditorUtility.SetDirty(cue);
            }
            if (!cue.IsValid) throw new InvalidOperationException("Missing consumable audio: " + id); return cue;
        }
        static SoundCue FoleyCue(string id, string source)
        {
            var cue = Asset<SoundCue>(Root + "/Sounds/" + id + ".asset");
            if (cue.Clips == null || cue.Clips.Length == 0)
            {
                cue.Clips = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Gameplay/Foley/" + source + "_01.wav"), AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Gameplay/Foley/" + source + "_02.wav") };
                cue.MaxDistance = 12; EditorUtility.SetDirty(cue);
            }
            if (!cue.IsValid) throw new InvalidOperationException("Missing licensed foley: " + source); return cue;
        }
        static SoundCue CancelCue()
        {
            var cue = Asset<SoundCue>(Root + "/Sounds/cancel.asset");
            if (cue.Clips == null || cue.Clips.Length == 0)
            { cue.Clips = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Gameplay/UI/ui_back_01.wav") }; cue.SpatialBlend = 0; EditorUtility.SetDirty(cue); }
            return cue;
        }
        static ProjectileProfile Spray(ConsumableDefinition item)
        {
            var profile = Asset<ProjectileProfile>(Root + "/Definitions/HealingArea.asset");
            if (!profile.Payload)
            {
                var payload = Asset<ProjectilePayload>(Root + "/Definitions/HealingAreaPayload.asset");
                payload.Kind = ProjectileEffectKind.Healing; payload.Radius = 3; payload.Damage = 8; payload.Intensity = 0; payload.Duration = 8;
                profile.Payload = payload; profile.Id = "consumable_healing_area"; profile.Label = "HEALING SPRAY";
                profile.Family = ProjectileFamily.Skill; profile.ShowWarning = true; profile.EffectLabel = "HEAL ALLIES";
                profile.WarningColor = item.Color; profile.HudIcon = item.Icon;
                profile.ExplosionPrefab = HealingAreaEffect();
                EditorUtility.SetDirty(payload); EditorUtility.SetDirty(profile);
            }
            return profile;
        }
        static void Integrate(string path, bool training)
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (var root in scene.GetRootGameObjects()) foreach (var input in root.GetComponentsInChildren<WeaponGameInput>(true))
            {
                if (input.GetComponent<Kocp.Throwables.Samples.ThrowableSampleInput>()) continue;
                var go = input.gameObject;
                T Get<T>() where T : Component => go.GetComponent<T>() ?? go.AddComponent<T>();
                var spawner = Get<RigidbodyThrowableSpawner>(); var launcher = Get<ThrowableLauncher>(); var animated = Get<ProceduralThrowAdapter>();
                var actor = Get<ConsumableController>(); actor.Catalog = ConsumableCatalog.Load(); actor.Target = go.GetComponent<Kocp.Combat.DamageableTarget>();
                actor.Animation = go.GetComponent<Kocp.ProceduralAnimation.ProceduralAnimator>(); actor.Motor = input.Motor;
                actor.Spawner = spawner; actor.Launcher = launcher; actor.ThrowAnimation = animated;
                launcher.Definition = actor.Catalog.ThrowSettings; launcher.SpawnProvider = spawner; launcher.Owner = go;
                spawner.Prefab = actor.Catalog.Items[0].ThrowablePrefab; animated.Animation = actor.Animation; animated.Launcher = launcher;
                var entity = go.GetComponent<Kocp.WorldMap.MapEntity>();
                if (entity && entity.World)
                {
                    Get<Kocp.WorldMap.Gameplay.MapThrowableBinding>().World = entity.World;
                    Get<ConsumableMapBinding>();
                }
                var controls = Get<ConsumablePlayerInput>(); controls.Actor = actor; controls.Player = input; controls.AllowTrainingSupply = training;
                var previewObject = new GameObject("Consumable trajectory"); previewObject.transform.SetParent(go.transform, false);
                if (controls.Preview) { Object.DestroyImmediate(previewObject); }
                else
                {
                    controls.Preview = previewObject.AddComponent<PlayerThrowPreviewHint>(); controls.Preview.IgnoreRoot = go.transform;
                    controls.Preview.SharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Projectiles/Materials/Signal_Healing.mat");
                }
                string supplyName = "Consumable field supply - " + go.name;
                bool exists = false; foreach (var candidate in scene.GetRootGameObjects()) if (candidate.name == supplyName) exists = true;
                if (!exists)
                {
                    var supply = new GameObject(supplyName);
                    for (int i = 0; i < actor.Catalog.Items.Length; i++)
                    {
                        var item = actor.Catalog.Items[i]; var pickupObject = new GameObject(item.Label); pickupObject.transform.SetParent(supply.transform);
                        pickupObject.transform.position = go.transform.position + new Vector3((i % 5 - 2) * .32f, .12f, 1.1f + i / 5 * .3f);
                        var pickup = pickupObject.AddComponent<ConsumablePickup>(); pickup.Item = item; pickup.Count = 2; pickup.SpaceSource = go.transform;
                        if (item.HeldPrefab) { var model = (GameObject)PrefabUtility.InstantiatePrefab(item.HeldPrefab); model.transform.SetParent(pickupObject.transform, false); }
                        if (entity && entity.World) pickupObject.AddComponent<Kocp.WorldMap.MapEntity>().Bind(entity.World);
                    }
                }
                EditorUtility.SetDirty(controls); EditorUtility.SetDirty(actor);
            }
            EditorSceneManager.SaveScene(scene);
        }
    }
}
