using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Kocp.Appearance.Samples;
using Kocp.ProceduralAnimation;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Editor
{
    public static class Body05AppearanceBuilder
    {
        public const string Art = "Assets/Art/Characters/Appearance05";
        public const string Game = "Assets/Game/Appearance05";
        public const string CatalogPath = Game + "/AppearanceCatalog05.asset";
        public const string ActorPath = Game + "/Character05_Appearance.prefab";
        public const string ScenePath = "Assets/Scenes/AppearanceWardrobe.unity";
        const string Output = "output/appearance05";
        [Serializable] public sealed class Weight { public int[] indices; public float[] weights; }
        [Serializable] public sealed class Group { public int[] triangles; }
        [Serializable] public sealed class Geometry
        {
            public string name;
            public Vector3[] positions, normals;
            public Vector2[] uv;
            public Weight[] skin, mapping;
            public Group[] groups;
        }
        [Serializable] public sealed class Item { public string id, mesh, footwear; public int[] regions; }
        [Serializable] public sealed class Source { public string bodyId, body; public Item[] items; public Geometry[] meshes; }
        [Serializable] public sealed class Report
        {
            public string bodyId = "Body05";
            public int sourceTriangles, partitionedBodyTriangles, items, combinations, maximumTriangles, maximumMaterials;
            public int triangleBudget = 6000, materialBudget = 9, bones = 22, maxInfluences = 3, packFitVariants = 4;
            public bool metricUV = true, gripFramesPreserved = true, bindingsValidated = true;
            public AppearanceSelection maximumTriangleOutfit, maximumMaterialOutfit;
        }

        [MenuItem("Tools/KOCP/Appearance/Build Body05 Wardrobe")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try { BuildAssets(); }
            finally { if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }

        public static void BuildBatch()
        {
            try { BuildAssets(); Debug.Log("APPEARANCE05_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void BuildAssets()
        {
            var surfaceLibrary = CharacterSurfaceBuilder.Build();
            var data = JsonUtility.FromJson<Source>(File.ReadAllText("Tools/Appearance05/clothes.json"));
            if (data.bodyId != "Body05") throw new InvalidDataException("Unexpected wardrobe body.");
            Directory.CreateDirectory(Art + "/Meshes"); Directory.CreateDirectory(Game); Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Body05/Body05.prefab");
            var source = original.GetComponentInChildren<SkinnedMeshRenderer>();
            var meshes = data.meshes.ToDictionary(m => m.name, m => Import(m, source.sharedMesh));
            var profile = LoadOrCreate<AppearanceBodyProfile>(Game + "/BodyProfile05.asset");
            profile.bodyId = "Body05"; profile.revision = 1; profile.referenceBody = source.sharedMesh;
            profile.boneNames = source.bones.Select(b => b.name).ToArray(); profile.regionNames = Enum.GetNames(typeof(SurfaceRegion));
            profile.migrateFromBodyIds = new[] { "Prototype03" }; EditorUtility.SetDirty(profile);
            var catalog = LoadOrCreate<AppearanceCatalog>(CatalogPath);
            var definitions = AppearanceCatalogDefaults.Create();
            catalog.bodyProfile = profile; catalog.boneNames = profile.boneNames; catalog.body = meshes[data.body];
            catalog.surfaceLibrary = surfaceLibrary;
            catalog.skinMaterials = definitions.skinMaterials; catalog.hairMaterials = definitions.hairMaterials;
            catalog.bounds = new Bounds(new Vector3(0, .95f, 0), new Vector3(2.6f, 2.6f, 2.2f));
            Material Shared(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Character/M_" + name + ".mat");
            catalog.items = definitions.items.Select(def =>
            {
                var fitted = data.items.Single(i => i.id == def.id);
                var item = new AppearanceItem { id = def.id, displayName = def.displayName, category = def.category,
                    materials = def.materials, footwearMaterials = def.footwearMaterials, occupies = def.occupies,
                    coloredRegions = def.coloredRegions, footwearRegions = def.footwearRegions, hiddenRegions = def.hiddenRegions };
                if (!string.IsNullOrEmpty(fitted.mesh))
                {
                    item.mesh = meshes[fitted.mesh];
                    item.detailMaterials = new[] { Shared("Webbing_Black"), surfaceLibrary.Find("Metal", "Tactical_Charcoal") };
                }
                if (!string.IsNullOrEmpty(fitted.footwear))
                {
                    item.footwearMesh = meshes[fitted.footwear]; item.footwearDetailMaterials = new[] { Shared("Rubber_HardBlack") };
                }
                if (fitted.regions != null && fitted.regions.Length > 0)
                {
                    item.coloredRegions = fitted.regions.Aggregate(0, (mask, r) => mask | 1 << r);
                    item.hiddenRegions |= item.coloredRegions | item.footwearRegions;
                }
                if (item.id == "torso_pack") item.fitVariants = new[] { "torso_vest_light", "torso_vest", "torso_vest_heavy" }
                    .Select((id, i) => new AppearanceFitVariant { withItem = id, mesh = meshes["Pack05_" + (i + 1)] }).ToArray();
                CharacterSurfaceBuilder.ConfigureItem(item, surfaceLibrary);
                return item;
            }).ToArray();
            catalog.defaults = catalog.MigrateSelection(definitions.defaults);
            catalog.presets = definitions.presets.Select(catalog.MigrateSelection).ToArray(); catalog.presetNames = definitions.presetNames;
            Object.DestroyImmediate(definitions); catalog.Validate(); EditorUtility.SetDirty(catalog);
            var report = new Report { sourceTriangles = source.sharedMesh.triangles.Length / 3,
                partitionedBodyTriangles = catalog.body.triangles.Length / 3, items = catalog.items.Length };
            foreach (var pick in Combinations(catalog))
            {
                MaximizeMaterials(catalog, pick);
                var entry = AppearanceMeshCache.Acquire(catalog, pick);
                try
                {
                    report.combinations++;
                    int triangles = entry.Mesh.triangles.Length / 3;
                    if (triangles > report.maximumTriangles) { report.maximumTriangles = triangles; report.maximumTriangleOutfit = pick.Copy(); }
                    if (entry.Materials.Length > report.maximumMaterials) { report.maximumMaterials = entry.Materials.Length; report.maximumMaterialOutfit = pick.Copy(); }
                }
                finally { AppearanceMeshCache.Release(entry); }
            }
            if (report.maximumTriangles > report.triangleBudget || report.maximumMaterials > report.materialBudget)
                throw new InvalidOperationException("Body05 outfit budget exceeded: " + JsonUtility.ToJson(report));
            CreateActor(original, catalog); CreateScene(); AssetDatabase.SaveAssets();
            Capture(catalog); ExportPreview(catalog);
            CharacterSurfaceReview.Capture(catalog);
            File.WriteAllText(Output + "/build-report.json", JsonUtility.ToJson(report, true) + "\n");
        }

        public static IEnumerable<AppearanceSelection> Combinations(AppearanceCatalog catalog)
        {
            foreach (var upper in catalog.items.Where(i => i.category == AppearanceCategory.UpperFitted))
            foreach (var lower in catalog.items.Where(i => i.category == AppearanceCategory.LowerBody))
            foreach (var head in catalog.items.Where(i => i.category == AppearanceCategory.Headwear))
            foreach (string armor in new[] { "", "torso_vest_light", "torso_vest", "torso_vest_heavy" })
            for (int pack = 0; pack < 2; pack++)
            {
                var pick = catalog.defaults.Copy(); pick.upper.id = upper.id; pick.lower.id = lower.id; pick.head.id = head.id;
                pick.upper.color = pick.lower.color = pick.head.color = pick.lower.footwearColor = 0;
                pick.additions = new[] { armor, pack == 1 ? "torso_pack" : "" }.Where(id => id.Length > 0)
                    .Select(id => new ItemSelection { id = id }).ToArray();
                yield return pick;
            }
        }

        // Maximum bipartite matching gives an actual palette witness with the most
        // distinct shared materials; testing only default colors undercounts draws.
        public static void MaximizeMaterials(AppearanceCatalog catalog, AppearanceSelection selection)
        {
            var palettes = new List<Material[]>(); var assign = new List<Action<int>>();
            void Add(Material[] palette, Action<int> setter) { palettes.Add(palette); assign.Add(setter); }
            var choices = new[] { selection.upper, selection.lower, selection.head }.Concat(selection.additions).ToArray();
            int hidden = choices.Aggregate(0, (mask, pick) => mask | catalog.Find(pick.id).hiddenRegions);
            if ((hidden & 1) == 0) Add(catalog.skinMaterials, i => selection.skin = i);
            if ((hidden & (1 << (int)SurfaceRegion.Hair)) == 0) Add(catalog.hairMaterials, i => selection.hair = i);
            foreach (var pick in choices)
            {
                var item = catalog.Find(pick.id); var mesh = item.ResolveMesh(selection);
                if (mesh) { Add(item.materials, i => pick.color = i); Details(mesh, item.detailMaterials); }
                if (item.footwearMesh) { Add(item.footwearMaterials, i => pick.footwearColor = i); Details(item.footwearMesh, item.footwearDetailMaterials); }
            }
            void Details(Mesh mesh, Material[] materials)
            { for (int i = 1; i < mesh.subMeshCount; i++) if (mesh.GetIndexCount(i) > 0) Add(new[] { materials[i - 1] }, _ => { }); }
            var owner = new Dictionary<Material, int>();
            bool Match(int index, HashSet<Material> visited)
            {
                foreach (var material in palettes[index]) if (visited.Add(material))
                    if (!owner.TryGetValue(material, out int previous) || Match(previous, visited)) { owner[material] = index; return true; }
                return false;
            }
            for (int i = 0; i < palettes.Count; i++) { assign[i](0); Match(i, new HashSet<Material>()); }
            foreach (var pair in owner) assign[pair.Value](Array.IndexOf(palettes[pair.Value], pair.Key));
        }

        static Mesh Import(Geometry data, Mesh reference)
        {
            var mesh = new Mesh { name = data.name, vertices = data.positions, normals = data.normals, uv = data.uv,
                bindposes = reference.bindposes, subMeshCount = data.groups.Length };
            mesh.boneWeights = data.skin.Select(w =>
            {
                if (w.weights.Length != 4 || w.weights[3] != 0 || Mathf.Abs(w.weights.Sum() - 1) > .00001f)
                    throw new InvalidDataException("Invalid garment skin weights: " + data.name);
                return new BoneWeight { boneIndex0 = w.indices[0], boneIndex1 = w.indices[1], boneIndex2 = w.indices[2],
                    weight0 = w.weights[0], weight1 = w.weights[1], weight2 = w.weights[2] };
            }).ToArray();
            for (int i = 0; i < data.groups.Length; i++) mesh.SetTriangles(data.groups[i].triangles, i, false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents(); AppearanceGeometry.ValidateMetricUV(mesh);
            mesh.SetUVs(1, new List<Vector3>(data.positions)); mesh.SetUVs(2, new List<Vector3>(data.normals));
            if (data.mapping != null && data.mapping.Length > 0)
            {
                if (data.mapping.Length != mesh.vertexCount) throw new InvalidDataException("Body morph mapping mismatch.");
                var referencePositions = reference.vertices;
                for (int i = 0; i < data.mapping.Length; i++)
                {
                    var map = data.mapping[i]; Vector3 expected = Vector3.zero;
                    for (int k = 0; k < 3; k++) expected += referencePositions[map.indices[k]] * map.weights[k];
                    if (Vector3.Distance(expected, data.positions[i]) > .000002f)
                        throw new InvalidDataException("Wardrobe geometry is stale relative to the native Body05 mesh.");
                }
                for (int shape = 0; shape < reference.blendShapeCount; shape++)
                for (int frame = 0; frame < reference.GetBlendShapeFrameCount(shape); frame++)
                {
                    var dp = new Vector3[reference.vertexCount]; var dn = new Vector3[reference.vertexCount]; var dt = new Vector3[reference.vertexCount];
                    reference.GetBlendShapeFrameVertices(shape, frame, dp, dn, dt);
                    Vector3[] Transfer(Vector3[] values) => data.mapping.Select(m => values[m.indices[0]] * m.weights[0] +
                        values[m.indices[1]] * m.weights[1] + values[m.indices[2]] * m.weights[2]).ToArray();
                    mesh.AddBlendShapeFrame(reference.GetBlendShapeName(shape), reference.GetBlendShapeFrameWeight(shape, frame), Transfer(dp), Transfer(dn), Transfer(dt));
                }
            }
            return Save(mesh);
        }

        static void CreateActor(GameObject original, AppearanceCatalog catalog)
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(original);
            try
            {
                actor.name = "Character05_Appearance";
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var rig = actor.AddComponent<HumanoidRigBinding>(); rig.Animator = actor.GetComponent<Animator>(); rig.MapAndCapture();
                var ground = actor.AddComponent<PhysicsGroundProbe>(); ground.IgnoreRoot = actor.transform;
                var animation = actor.AddComponent<ProceduralAnimator>(); animation.Rig = rig; animation.Ground = ground;
                animation.Profile = AssetDatabase.LoadAssetAtPath<AnimationProfile>("Assets/Game/ProceduralAnimation/Profiles/TacticalProfile.asset");
                var appearance = actor.AddComponent<CharacterAppearance>(); appearance.Catalog = catalog; appearance.Target = skin;
                appearance.SetInitialSelection(catalog.defaults); appearance.Apply(catalog.defaults);
                var baked = Object.Instantiate(skin.sharedMesh); baked.name = "DefaultOutfit05"; baked.hideFlags = HideFlags.None;
                var materials = skin.sharedMaterials; appearance.Restore(); skin.sharedMesh = Save(baked); skin.sharedMaterials = materials; skin.localBounds = catalog.bounds;
                PrefabUtility.SaveAsPrefabAsset(actor, ActorPath);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        static void SceneLighting()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Wardrobe Floor";
            floor.transform.position = Vector3.down * .05f; floor.transform.localScale = new Vector3(20, .1f, 20);
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_Concrete_Dark.mat");
            var light = new GameObject("Key Light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.25f;
            light.transform.rotation = Quaternion.Euler(40, 150, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .60f);
        }

        static void CreateScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); SceneLighting();
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ActorPath)); actor.name = "WardrobeCharacter";
            var wardrobe = actor.AddComponent<Prototype03Wardrobe>(); wardrobe.Appearance = actor.GetComponent<CharacterAppearance>(); wardrobe.Animation = actor.GetComponent<ProceduralAnimator>();
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 1.15f;
            camera.transform.position = new Vector3(1.8f, 1.45f, 4); camera.transform.LookAt(Vector3.up * .95f);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.13f, .18f, .19f); wardrobe.Camera = camera;
            camera.gameObject.AddComponent<AudioListener>(); wardrobe.Animation.StateSource = wardrobe;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
        }

        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }

        static void Capture(AppearanceCatalog catalog)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); SceneLighting();
            ShaderUtil.allowAsyncCompilation = false;
            var camera = new GameObject("Capture").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 1.12f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.21f, .25f, .25f);
            const int width = 480, height = 640; var target = new RenderTexture(width, height, 24); target.Create(); camera.targetTexture = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false); var sheet = new Texture2D(width * 4, height * 2, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            try
            {
                for (int view = 0; view < 8; view++)
                {
                    var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ActorPath));
                    try
                    {
                        var appearance = actor.GetComponent<CharacterAppearance>(); var choice = catalog.presets[view < 2 ? view : 2].Copy();
                        if (view >= 2) choice.additions[0].id = new[] { "torso_vest_light", "torso_vest", "torso_vest_heavy" }[(view - 2) % 3];
                        appearance.Apply(choice); var animation = actor.GetComponent<ProceduralAnimator>();
                        animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
                        for (int step = 0; step < 90; step++) animation.Evaluate(new AnimationInput { Grounded = true, Weapon = 0,
                            Crouch = view == 5 ? 1 : 0, Velocity = view == 6 ? Vector3.forward * 2.8f : Vector3.zero, Sprint = view == 6 ? 1 : 0,
                            AimPoint = new Vector3(0, 1.3f, 10) }, 1f / 60);
                        if (view == 7)
                        {
                            var rig = actor.GetComponent<HumanoidRigBinding>();
                            rig[BoneId.LeftUpperArm].Transform.localRotation = Quaternion.Euler(0, 0, 35);
                            rig[BoneId.RightUpperArm].Transform.localRotation = Quaternion.Euler(0, 0, -35);
                        }
                        var focus = actor.transform.position + Vector3.up * .94f;
                        camera.orthographicSize = view == 7 ? 1.40f : 1.12f;
                        var offset = view == 4 ? new Vector3(1.6f, .5f, -4) : new Vector3(1.6f, .5f, 4);
                        camera.transform.position = focus + offset; camera.transform.LookAt(focus);
                        var baked = new Mesh(); appearance.Target.BakeMesh(baked);
                        var visible = new GameObject("Baked review", typeof(MeshFilter), typeof(MeshRenderer));
                        visible.GetComponent<MeshFilter>().sharedMesh = baked; visible.GetComponent<MeshRenderer>().sharedMaterials = appearance.Target.sharedMaterials;
                        appearance.Target.enabled = false;
                        try
                        {
                            camera.Render(); camera.Render(); RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                            File.WriteAllBytes(Output + "/Outfit05_" + view + ".png", image.EncodeToPNG());
                            sheet.SetPixels(view % 4 * width, (1 - view / 4) * height, width, height, image.GetPixels());
                        }
                        finally { Object.DestroyImmediate(visible); Object.DestroyImmediate(baked); }
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                sheet.Apply(); File.WriteAllBytes(Output + "/Appearance05_Review.png", sheet.EncodeToPNG());
            }
            finally { RenderTexture.active = old; camera.targetTexture = null; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); Object.DestroyImmediate(sheet); }
        }

        // A small palette manifest keeps the offline review tied to the actual shared assets.
        [Serializable] sealed class PaletteItem { public string id; public Color[] colors, footwear; }
        [Serializable] sealed class Palette { public PaletteItem[] items; public Color[] skin, hair; }
        static void ExportPreview(AppearanceCatalog catalog)
        {
            Color ColorOf(Material material)
            {
                Color tint = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                if (material.shader.name == "KOCP/Character Pixel Surface") return tint;
                var texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                if (!texture) return tint;
                var previous = RenderTexture.active; var target = RenderTexture.GetTemporary(32, 32, 0);
                var sample = new Texture2D(32, 32, TextureFormat.RGB24, false);
                try
                {
                    Graphics.Blit(texture, target); RenderTexture.active = target;
                    sample.ReadPixels(new Rect(0, 0, 32, 32), 0, 0); sample.Apply();
                    var pixels = sample.GetPixels(); Color sum = Color.clear;
                    foreach (var pixel in pixels) sum += pixel;
                    return sum / pixels.Length * tint;
                }
                finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(sample); }
            }
            var palette = new Palette { skin = catalog.skinMaterials.Select(ColorOf).ToArray(), hair = catalog.hairMaterials.Select(ColorOf).ToArray(),
                items = catalog.items.Select(i => new PaletteItem { id = i.id, colors = i.materials.Select(ColorOf).ToArray(), footwear = i.footwearMaterials.Select(ColorOf).ToArray() }).ToArray() };
            File.WriteAllText(Output + "/palette.json", JsonUtility.ToJson(palette));
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        { var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (!asset) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); } return asset; }
        static Mesh Save(Mesh mesh)
        {
            string path = Art + "/Meshes/" + mesh.name + ".asset"; var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            existing.Clear(false); existing.vertices = mesh.vertices; existing.normals = mesh.normals; existing.uv = mesh.uv; existing.tangents = mesh.tangents;
            for (int channel = 1; channel <= 3; channel++) { var values = new List<Vector3>(); mesh.GetUVs(channel, values); if (values.Count > 0) existing.SetUVs(channel, values); }
            existing.boneWeights = mesh.boneWeights; existing.bindposes = mesh.bindposes; existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i, false);
            AppearanceBlendShapes.Copy(mesh, existing); existing.bounds = mesh.bounds;
            Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }
    }
}
