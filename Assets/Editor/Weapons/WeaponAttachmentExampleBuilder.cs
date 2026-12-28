using System;
using System.IO;
using System.Linq;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Weapons.Editor
{
    public static class WeaponAttachmentExampleBuilder
    {
        public const string Root = "Assets/Game/WeaponAttachments/Holographic";
        public const string AttachmentPath = Root + "/HolographicSight.asset";
        public const string WeaponPath = Root + "/HK416_Holographic.asset";
        public const string ScenePath = Root + "/HolographicComparison.unity";

        [MenuItem("Tools/KOCP/Weapons/Create Holographic Attachment Example")]
        public static void Build()
        {
            Directory.CreateDirectory(Root); AssetDatabase.Refresh();
            var source = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_hka.asset");
            if (!source) throw new InvalidOperationException("Missing HK416 base definition.");
            var body = Material("SightBody", new Color(.085f, .095f, .11f));
            var detail = Material("SightDetail", new Color(.25f, .28f, .3f));
            var lens = Material("SightLens", new Color(.12f, .48f, .5f));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/HolographicSight.prefab");
            if (!prefab)
            {
                var model = new GameObject("HolographicSight");
                try
                {
                    Box(model, "Rail clamp", new Vector3(0, .005f, 0), new Vector3(.034f, .01f, .085f), detail);
                    Box(model, "Battery housing", new Vector3(0, .018f, .015f), new Vector3(.042f, .019f, .05f), body);
                    Box(model, "Hood left", new Vector3(-.023f, .037f, -.022f), new Vector3(.007f, .052f, .028f), body);
                    Box(model, "Hood right", new Vector3(.023f, .037f, -.022f), new Vector3(.007f, .052f, .028f), body);
                    Box(model, "Hood top", new Vector3(0, .061f, -.022f), new Vector3(.052f, .007f, .028f), body);
                    Box(model, "Window", new Vector3(0, .037f, -.022f), new Vector3(.039f, .04f, .002f), lens);
                    prefab = PrefabUtility.SaveAsPrefabAsset(model, Root + "/HolographicSight.prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(model); }
            }
            var attachment = AssetDatabase.LoadAssetAtPath<WeaponAttachmentDefinition>(AttachmentPath);
            if (!attachment)
            {
                attachment = ScriptableObject.CreateInstance<WeaponAttachmentDefinition>();
                attachment.id = "holographic_01"; attachment.displayName = "全息瞄准镜";
                attachment.type = WeaponAttachmentType.Optic;
                attachment.tags = new[] { "全息", "1x", "稳定瞄准" };
                attachment.visualPrefab = prefab;
                attachment.displayHud.icon = Icon("Holographic_Display", false);
                attachment.displayHud.description = "近距离快速瞄准。改善瞄准散布与散布恢复。";
                attachment.weaponHud.icon = Icon("Holographic_WeaponOverlay", true);
                attachment.modifiers = new[] {
                    new WeaponStatModifier(WeaponAttachmentStat.AimedHalfAngle, WeaponModifierOperation.Multiply, .8f),
                    new WeaponStatModifier(WeaponAttachmentStat.SpreadRecovery, WeaponModifierOperation.Multiply, 1.15f)
                };
                AssetDatabase.CreateAsset(attachment, AttachmentPath);
            }
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponPath);
            if (!weapon)
            {
                weapon = UnityEngine.Object.Instantiate(source);
                weapon.name = "HK416_Holographic"; weapon.displayName = "HK416 D10 · 全息";
                // Identity remains hka: the existing animation profile and resource icon use that key.
                weapon.attachmentSlots = new[] { new WeaponAttachmentSlot {
                    id = "optic", type = WeaponAttachmentType.Optic, attachment = attachment,
                    modelPosition = new Vector3(0, .029f, .137f),
                    hudRect = new Rect(.45f, .12f, .13f, .21f)
                } };
                AssetDatabase.CreateAsset(weapon, WeaponPath);
            }
            weapon.Validate();
            using (var state = new WeaponState(weapon)) { }
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(Root + "/HolographicCatalog.asset");
            if (!catalog)
            {
                catalog = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset"));
                catalog.weapons = catalog.weapons.Select(w => w.id == "hka" ? weapon : w).ToArray();
                AssetDatabase.CreateAsset(catalog, Root + "/HolographicCatalog.asset");
            }
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/HolographicPlayer.prefab"))
            {
                var actor = PrefabUtility.LoadPrefabContents("Assets/Game/Weapons/Player_Weapons.prefab");
                try
                {
                    var controller = actor.GetComponent<GameWeaponController>();
                    controller.Catalog = catalog; controller.StartingWeapon = Array.FindIndex(catalog.weapons, w => w.id == "hka");
                    PrefabUtility.SaveAsPrefabAsset(actor, Root + "/HolographicPlayer.prefab");
                }
                finally { PrefabUtility.UnloadPrefabContents(actor); }
            }
            if (!File.Exists(ScenePath))
            {
                var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                try
                {
                    var sample = new GameObject("Static attachment comparison").AddComponent<WeaponAttachmentComparison>();
                    sample.BareWeapon = source; sample.EquippedWeapon = weapon;
                    var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                    camera.tag = "MainCamera"; camera.transform.position = new Vector3(.1f, 1.2f, -2.8f);
                    camera.transform.LookAt(new Vector3(.1f, 1, 0)); camera.orthographic = true; camera.orthographicSize = .95f;
                    camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.055f, .07f, .095f);
                    var light = new GameObject("Key light", typeof(Light)).GetComponent<Light>();
                    light.type = LightType.Directional; light.intensity = 2; light.transform.rotation = Quaternion.Euler(40, -30, 0);
                    RenderSettings.ambientLight = new Color(.65f, .65f, .65f);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
                finally { EditorSceneManager.CloseScene(scene, true); UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous); }
            }
            AssetDatabase.SaveAssets(); Debug.Log("HOLOGRAPHIC_ATTACHMENT_EXAMPLE_OK");
        }
        static Material Material(string name, Color color)
        {
            string path = Root + "/" + name + ".mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result) return result;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            result = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(result, path); return result;
        }
        static void Box(GameObject root, string name, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube); part.name = name;
            part.transform.SetParent(root.transform, false); part.transform.localPosition = position; part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        }
        static Texture2D Icon(string name, bool overlay)
        {
            string path = Root + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (existing) return existing;
            int width = overlay ? 128 : 256, height = overlay ? 80 : 192;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                float u = (x + .5f) / width, v = (y + .5f) / height;
                Color color = Color.clear;
                if (overlay)
                {
                    bool foot = u > .08f && u < .92f && v > .08f && v < .23f;
                    bool battery = u > .48f && u < .85f && v >= .23f && v < .44f;
                    bool hood = u > .15f && u < .55f && v >= .23f && v < .91f && (u < .24f || u > .46f || v > .79f);
                    if (foot || battery || hood) color = Color.white;
                }
                else
                {
                    bool foot = u > .12f && u < .88f && v > .08f && v < .24f;
                    bool frame = u > .22f && u < .78f && v >= .24f && v < .91f;
                    bool window = u > .30f && u < .70f && v > .35f && v < .80f;
                    if (foot || frame) color = new Color(.65f, .71f, .76f);
                    if (window) color = new Color(.12f, .32f, .36f, .7f);
                    float distance = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .565f));
                    if (window && (Mathf.Abs(distance - .105f) < .009f || distance < .015f)) color = new Color(1, .22f, .18f);
                }
                texture.SetPixel(x, y, color);
            }
            texture.Apply(); AssetDatabase.CreateAsset(texture, path); return texture;
        }
        public static void BuildBatch()
        {
            try { EditorSceneManager.OpenScene("Assets/Scenes/WeaponTuningRange.unity"); Build(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}
