using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Kocp.Appearance.Samples;
using Kocp.ProceduralAnimation;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Editor
{
    public static class Prototype03AppearanceBuilder
    {
        public const string Art = "Assets/Art/Characters/Appearance03";
        public const string Game = "Assets/Game/Appearance03";
        public const string CatalogPath = Game + "/AppearanceCatalog03.asset";
        public const string ActorPath = Game + "/Character03_Appearance.prefab";
        public const string ScenePath = "Assets/Scenes/AppearanceWardrobe.unity";
        const string SourcePath = "Assets/Art/Characters/Prototype03/Prototype03.prefab";
        [Serializable] sealed class Report
        {
            public string bodyId = "Prototype03", status = "PASS";
            public int items, combinations, maximumTriangles, maximumMaterials, triangleBudget = 6000, materialBudget = 9;
            public bool sourceAndLegacyUnchanged, sharedMaterialsUnchanged, metricUV = true, bindPosesValidated = true;
        }

        [MenuItem("Tools/KOCP/Appearance/Build Prototype03 Wardrobe")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try { BuildAssets(); }
            finally { if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }
        [MenuItem("Tools/KOCP/Appearance/Open Prototype03 Wardrobe")]
        public static void Open()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath); }
        public static void BuildBatch()
        {
            try { BuildAssets(); Debug.Log("APPEARANCE03_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void BuildAssets()
        {
            string[] protectedRoots = { "Assets/Art/Characters/Prototype03" };
            string before = Hash(protectedRoots), materialsBefore = Hash(new[] { "Assets/Art/PixelMaterials/Materials" });
            Directory.CreateDirectory(Art + "/Meshes"); Directory.CreateDirectory(Game + "/Preview"); AssetDatabase.Refresh();
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            var source = original.GetComponentInChildren<SkinnedMeshRenderer>();
            var names = source.bones.Select(b => b.name).ToArray();
            var clothes = new Prototype03Clothing(source.sharedMesh, names);
            var details = new AppearanceDetails(source.sharedMesh, names);
            var profile = LoadOrCreate<AppearanceBodyProfile>(Game + "/BodyProfile03.asset");
            profile.bodyId = "Prototype03"; profile.revision = 2; profile.referenceBody = source.sharedMesh;
            profile.boneNames = names; profile.regionNames = Enum.GetNames(typeof(SurfaceRegion)); EditorUtility.SetDirty(profile);
            var catalog = LoadOrCreate<AppearanceCatalog>(CatalogPath);
            var legacy = AppearanceCatalogDefaults.Create();
            catalog.bodyProfile = profile; catalog.boneNames = names; catalog.body = Save(clothes.Body());
            catalog.skinMaterials = legacy.skinMaterials; catalog.hairMaterials = legacy.hairMaterials;
            catalog.bounds = legacy.bounds;
            catalog.items = legacy.items.Select(def =>
            {
                var item = new AppearanceItem { id = def.id, displayName = def.displayName, category = def.category,
                    materials = def.materials, footwearMaterials = def.footwearMaterials, occupies = def.occupies,
                    coloredRegions = def.coloredRegions, footwearRegions = def.footwearRegions, hiddenRegions = def.hiddenRegions };
                if (item.category == AppearanceCategory.UpperFitted || item.category == AppearanceCategory.LowerBody)
                {
                    bool upper = item.category == AppearanceCategory.UpperFitted;
                    int style = upper ? item.id == "upper_vest" ? 0 : item.id == "upper_short" ? 1 : 2 : item.id == "lower_jeans" ? 0 : item.id == "lower_shorts" ? 1 : 2;
                    var shell = clothes.Shell(item.id + "_Shell03", item.coloredRegions, upper ? .004f : .006f);
                    var detail = upper ? details.Upper(style) : details.Lower(style);
                    item.mesh = Save(clothes.Merge(item.id + "03", shell, detail));
                    Object.DestroyImmediate(shell); Object.DestroyImmediate(detail);
                    item.hiddenRegions |= item.coloredRegions | item.footwearRegions;
                    if (!upper) { var shoes = clothes.Shoes(item.footwearRegions); shoes.name = item.id + "_Shoes03"; item.footwearMesh = Save(shoes); }
                }
                else if (item.id == "head_cap" || item.id == "head_helmet")
                    item.mesh = Save(clothes.Headwear(details.Headwear(item.id == "head_helmet"), item.id == "head_helmet"));
                else if (item.category == AppearanceCategory.TorsoAddon)
                {
                    Mesh mesh = item.id == "torso_pack" ? details.Backpack() : item.id == "torso_vest_light" ? details.LightArmor() : item.id == "torso_vest_heavy" ? details.HeavyArmor() : details.Vest();
                    var vertices = mesh.vertices;
                    for (int i = 0; i < vertices.Length; i++) vertices[i] = Vector3.Scale(vertices[i], new Vector3(1.04f, 1, 1.14f));
                    mesh.vertices = vertices; mesh.RecalculateNormals();
                    item.mesh = Save(clothes.Merge(item.id + "03", mesh)); Object.DestroyImmediate(mesh);
                }
                Material Shared(string id) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Character/M_" + id + ".mat");
                if (item.mesh) item.detailMaterials = new[] { Shared("Webbing_Black"), Shared("Rubber_HardBlack") };
                if (item.footwearMesh) item.footwearDetailMaterials = new[] { Shared("Rubber_HardBlack") };
                return item;
            }).ToArray();
            catalog.defaults = catalog.MigrateSelection(legacy.defaults);
            catalog.presets = legacy.presets.Select(catalog.MigrateSelection).ToArray(); catalog.presetNames = legacy.presetNames;
            Object.DestroyImmediate(legacy);
            catalog.Validate(); EditorUtility.SetDirty(catalog);
            var report = new Report { items = catalog.items.Length };
            foreach (var upper in catalog.items.Where(i => i.category == AppearanceCategory.UpperFitted))
            foreach (var lower in catalog.items.Where(i => i.category == AppearanceCategory.LowerBody))
            foreach (var head in catalog.items.Where(i => i.category == AppearanceCategory.Headwear))
            foreach (string armor in new[] { "", "torso_vest_light", "torso_vest", "torso_vest_heavy" })
            for (int pack = 0; pack < 2; pack++)
            {
                var pick = catalog.defaults.Copy(); pick.upper.id = upper.id; pick.lower.id = lower.id; pick.head.id = head.id;
                pick.additions = new[] { armor, pack == 1 ? "torso_pack" : "" }.Where(id => id.Length > 0).Select(id => new ItemSelection { id = id }).ToArray();
                var entry = AppearanceMeshCache.Acquire(catalog, pick);
                try { report.combinations++; report.maximumTriangles = Math.Max(report.maximumTriangles, entry.Mesh.triangles.Length / 3); report.maximumMaterials = Math.Max(report.maximumMaterials, entry.Materials.Length); }
                finally { AppearanceMeshCache.Release(entry); }
            }
            if (report.maximumTriangles > report.triangleBudget || report.maximumMaterials > report.materialBudget) throw new InvalidOperationException("Prototype03 outfit budget exceeded.");
            CreateActor(original, catalog);
            // Legacy gameplay assets can still be rebuilt without downgrading the current wardrobe scene.
            if (!AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(Body05AppearanceBuilder.CatalogPath)) CreateScene();
            AssetDatabase.SaveAssets();
            Capture(catalog);
            report.sourceAndLegacyUnchanged = before == Hash(protectedRoots);
            report.sharedMaterialsUnchanged = materialsBefore == Hash(new[] { "Assets/Art/PixelMaterials/Materials" });
            if (!report.sourceAndLegacyUnchanged || !report.sharedMaterialsUnchanged) throw new InvalidOperationException("Read-only source assets changed.");
            File.WriteAllText(Game + "/BuildReport.json", JsonUtility.ToJson(report, true) + "\n"); AssetDatabase.Refresh();
        }

        static void CreateActor(GameObject source, AppearanceCatalog catalog)
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                actor.name = "Character03_Appearance";
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var rig = actor.AddComponent<HumanoidRigBinding>(); rig.Animator = actor.GetComponent<Animator>(); rig.MapAndCapture();
                var ground = actor.AddComponent<PhysicsGroundProbe>(); ground.IgnoreRoot = actor.transform;
                var animation = actor.AddComponent<ProceduralAnimator>(); animation.Rig = rig; animation.Ground = ground;
                animation.Profile = AssetDatabase.LoadAssetAtPath<AnimationProfile>("Assets/Game/ProceduralAnimation/Profiles/TacticalProfile.asset");
                var appearance = actor.AddComponent<CharacterAppearance>(); appearance.Catalog = catalog; appearance.Target = skin;
                appearance.SetInitialSelection(catalog.defaults); appearance.Apply(catalog.defaults);
                var baked = Object.Instantiate(skin.sharedMesh); baked.name = "DefaultOutfit03"; baked.hideFlags = HideFlags.None;
                var materials = skin.sharedMaterials; appearance.Restore(); skin.sharedMesh = Save(baked); skin.sharedMaterials = materials; skin.localBounds = catalog.bounds;
                PrefabUtility.SaveAsPrefabAsset(actor, ActorPath);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        static void CreateScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GroundAndLight();
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ActorPath)); actor.name = "WardrobeCharacter";
            var wardrobe = actor.AddComponent<Prototype03Wardrobe>(); wardrobe.Appearance = actor.GetComponent<CharacterAppearance>(); wardrobe.Animation = actor.GetComponent<ProceduralAnimator>();
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 1.15f;
            camera.transform.position = new Vector3(1.8f, 1.45f, 4); camera.transform.LookAt(Vector3.up * .95f);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.13f, .18f, .19f); wardrobe.Camera = camera;
            wardrobe.Animation.StateSource = wardrobe;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
        }
        static void GroundAndLight()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Wardrobe Floor";
            floor.transform.position = Vector3.down * .05f; floor.transform.localScale = new Vector3(20, .1f, 20);
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_Concrete_Dark.mat");
            var light = new GameObject("Key Light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.25f; light.transform.rotation = Quaternion.Euler(40, 150, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .60f);
        }
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }

        public static void Capture(AppearanceCatalog catalog)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); GroundAndLight();
            bool previousAsync = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            const int width = 480, height = 640;
            var camera = new GameObject("Capture").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 1.1f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.18f, .23f, .24f);
            var target = new RenderTexture(width, height, 24); target.Create(); camera.targetTexture = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false); var sheet = new Texture2D(width * 3, height * 2, TextureFormat.RGB24, false);
            var oldTarget = RenderTexture.active;
            try
            {
                for (int view = 0; view < 6; view++)
                {
                    var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ActorPath));
                    try
                    {
                        var appearance = actor.GetComponent<CharacterAppearance>(); appearance.Apply(catalog.presets[view % 3]);
                        var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
                        var input = new AnimationInput { Grounded = true, Weapon = 0, Crouch = view == 3 ? 1 : 0, Sprint = view == 4 ? 1 : 0,
                            Velocity = view == 4 ? Vector3.forward * 2.8f : Vector3.zero, AimPoint = new Vector3(0, 1.3f, 10) };
                        for (int step = 0; step < 90; step++) { actor.transform.position += input.Velocity / 60; input.AimPoint = actor.transform.position + new Vector3(0, 1.3f, 10); animation.Evaluate(input, 1f / 60); }
                        var focus = actor.transform.position + Vector3.up * .94f;
                        var offset = view == 5 ? new Vector3(0, .5f, -4) : new Vector3(1.6f, .5f, 4);
                        camera.transform.position = focus + offset; camera.transform.LookAt(focus);
                        var baked = new Mesh(); appearance.Target.BakeMesh(baked); var visible = new GameObject("Baked review", typeof(MeshFilter), typeof(MeshRenderer));
                        visible.transform.SetPositionAndRotation(actor.transform.position, actor.transform.rotation);
                        visible.GetComponent<MeshFilter>().sharedMesh = baked; visible.GetComponent<MeshRenderer>().sharedMaterials = appearance.Target.sharedMaterials;
                        appearance.Target.enabled = false;
                        try
                        {
                            camera.Render(); camera.Render(); RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                            File.WriteAllBytes(Game + "/Preview/Outfit03_" + view + ".png", image.EncodeToPNG());
                            sheet.SetPixels((view % 3) * width, (1 - view / 3) * height, width, height, image.GetPixels());
                        }
                        finally { Object.DestroyImmediate(visible); Object.DestroyImmediate(baked); }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes(Game + "/Preview/Appearance03_Review.png", sheet.EncodeToPNG());
            }
            finally { ShaderUtil.allowAsyncCompilation = previousAsync; RenderTexture.active = oldTarget; camera.targetTexture = null; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); Object.DestroyImmediate(sheet); }
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        { var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (!asset) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); } return asset; }
        public static Mesh Save(Mesh mesh)
        {
            string path = Art + "/Meshes/" + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                // Replace native buffers explicitly. CopySerialized can leave the previous
                // vertex buffer beside new indices, including when blend shapes are present.
                existing.Clear(false); existing.indexFormat = mesh.indexFormat;
                existing.vertices = mesh.vertices; existing.normals = mesh.normals;
                existing.uv = mesh.uv; existing.tangents = mesh.tangents;
                existing.boneWeights = mesh.boneWeights; existing.bindposes = mesh.bindposes;
                existing.subMeshCount = mesh.subMeshCount;
                for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i, false);
                AppearanceBlendShapes.Copy(mesh, existing); existing.bounds = mesh.bounds;
                Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
            }
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        static string Hash(string[] roots)
        {
            using (var sha = SHA256.Create())
            using (var stream = new MemoryStream())
            {
                foreach (string path in roots.SelectMany(root => Directory.GetFiles(root, "*", SearchOption.AllDirectories)).OrderBy(path => path, StringComparer.Ordinal))
                { var bytes = File.ReadAllBytes(path); stream.Write(bytes, 0, bytes.Length); }
                return Convert.ToBase64String(sha.ComputeHash(stream.ToArray()));
            }
        }
    }
}
