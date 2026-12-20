using System;
using System.IO;
using Kocp.Projectiles;
using Kocp.Throwables;
using Kocp.Throwables.Samples;
using Kocp.WeaponGameplay;
using Kocp.PlayerVisualHints.Projectiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Editor
{
    public static class ProjectileLibraryBuilder
    {
        public const string Root = "Assets/Game/Projectiles";
        const string Textures = "Assets/Art/ThirdParty/KenneyParticlePack/";
        static bool refreshEffects;
        const string Source = "Kenney Particle Pack 1.1 (CC0): https://kenney.nl/assets/particle-pack ; " +
            "layering reference: CFXR Explosion / Explosion Smoke / Fireball + Fire Trail, https://www.jeanmoreno.com/unity/cartoonfxremaster_gallery/ . " +
            "Project-authored Shuriken emitters; no CFX textures, shaders or prefabs redistributed.";

        [MenuItem("Tools/KOCP/Projectiles/Build and Integrate Library")]
        public static void Build()
        {
            foreach (string folder in new[] { "Materials", "Prefabs", "Profiles", "Resources/Projectiles", "Preview" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            foreach (string texturePath in Directory.GetFiles(Textures, "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath.Replace('\\', '/'));
                importer.textureType = TextureImporterType.Default; importer.textureShape = TextureImporterShape.Texture2D;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
            var smoke = Material("Smoke", "smoke_04", false);
            var dust = Material("Dust", "smoke_07", false);
            var fire = Material("Fire", "fire_01", true);
            var exhaust = Material("Exhaust", "flame_01", true);
            var spark = Material("Spark", "spark_05", true);
            var flash = Material("Flash", "circle_05", true);
            var blast = Explosion(smoke, dust, fire, spark, flash);
            var rocketTrail = Trail("FX_RocketTrail", smoke, exhaust, true);
            var grenadeTrail = Trail("FX_GrenadeTrail", smoke, spark, false);
            var boltTrail = BoltTrail(spark);
            var catalog = ProjectileRosterBuilder.Build(smoke, dust, fire, exhaust, spark, flash, blast, rocketTrail, grenadeTrail, boltTrail);
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponDefinition", new[] { "Assets/Game/Weapons" }))
            {
                var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                string id = definition.delivery == WeaponDelivery.Bolt ? "bolt_ap" :
                    definition.delivery == WeaponDelivery.Grenade ? "round_he" : "rocket_he";
                if (definition.delivery == WeaponDelivery.Bullet) continue;
                var recipe = catalog.Find(id);
                definition.projectileProfile = recipe.Profile; definition.projectileLaunch = recipe.Launch;
                EditorUtility.SetDirty(definition);
            }
            var timedPrefab = Throwable("Assets/Game/Throwables/Prefabs/Grenade.prefab", catalog.TimedGrenade, ProjectileLaunchSettings.Timed());
            var contactPrefab = Throwable(Root + "/Prefabs/Throwable_Contact.prefab", catalog.TimedGrenade, ProjectileLaunchSettings.Contact());
            foreach (string path in new[] { "Assets/Scenes/CharacterDemo.unity", "Assets/Scenes/ParkPrototype03.unity", "Assets/Scenes/WorldMapDemo.unity" })
            {
                var scene = EditorSceneManager.OpenScene(path);
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                    {
                        var overlay = camera.GetComponent<ProjectileWarningOverlay>();
                        if (!overlay) overlay = camera.gameObject.AddComponent<ProjectileWarningOverlay>();
                        overlay.ViewCamera = camera;
                    }
                    foreach (var input in root.GetComponentsInChildren<ThrowableSampleInput>(true))
                    { input.ContactPrefab = contactPrefab; if (!input.GetComponent<Kocp.Projectiles.Samples.ProjectileRangeSelector>()) input.gameObject.AddComponent<Kocp.Projectiles.Samples.ProjectileRangeSelector>(); }
                    foreach (var input in root.GetComponentsInChildren<Kocp.PlayerControl.WeaponGameInput>(true))
                        if (!input.GetComponent<Kocp.Projectiles.Samples.ProjectileRangeSelector>()) input.gameObject.AddComponent<Kocp.Projectiles.Samples.ProjectileRangeSelector>();
                    foreach (var spawner in root.GetComponentsInChildren<RigidbodyThrowableSpawner>(true))
                        if (!spawner.Prefab || spawner.Prefab.name == "Grenade") spawner.Prefab = timedPrefab;
                }
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            ProjectileReviewCapture.Capture();
            ProjectileRosterCapture.Capture(catalog);
            AssetDatabase.Refresh();
            Debug.Log("PROJECTILES_OK: v0.6 roster, per-instance triggers, layered sourced VFX and distinct HUD.");
        }
        public static void BuildBatch()
        { try { Build(); EditorApplication.Exit(0); } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }
        // Explicit opt-in; normal builds preserve all user-authored material and emitter tuning.
        public static void RefreshEffectsBatch() { refreshEffects = true; BuildBatch(); }

        internal static Material Material(string name, string texture, bool additive)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path); if (material && !refreshEffects) return material;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + texture + ".png");
            if (!tex) throw new InvalidOperationException("Missing licensed source texture: " + texture);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            bool create = !material;
            if (create) material = new Material(shader) { name = name, renderQueue = (int)RenderQueue.Transparent };
            material.SetTexture("_BaseMap", tex); material.SetColor("_BaseColor", additive && name != "Spark" && name != "WaveRing" ? new Color(4, 4, 4, 1) : Color.white);
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", additive ? 2 : 0);
            material.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha); material.SetFloat("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (int)BlendMode.One); material.SetFloat("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0); material.SetFloat("_Cull", 0); material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent"); material.SetShaderPassEnabled("ShadowCaster", false);
            if (create) AssetDatabase.CreateAsset(material, path); else EditorUtility.SetDirty(material);
            return material;
        }
        internal static ParticleSystem System(GameObject root, string name, Material material, bool loop, float lifetime, float size, float speed, int count, Color color)
        {
            var obj = new GameObject(name); obj.transform.SetParent(root.transform, false);
            var ps = obj.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = loop; main.playOnAwake = false; main.duration = loop ? 2 : .5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .75f, lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .65f, size); main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .65f, speed);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); main.startColor = color; main.maxParticles = loop ? 160 : 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission; emission.rateOverTime = loop ? count : 0;
            if (!loop) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .08f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .06f), new GradientAlphaKey(.6f, .55f), new GradientAlphaKey(0, 1) }); fade.color = gradient;
            var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .4f, 1, 1.2f));
            var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material; renderer.maxParticleSize = 1;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.lightProbeUsage = LightProbeUsage.Off;
            return ps;
        }
        internal static ParticleSystem RootSystem(GameObject root, bool loop)
        {
            var ps = root.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = loop; main.duration = .6f; main.playOnAwake = false; main.maxParticles = 1;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission; emission.enabled = false; ps.GetComponent<ParticleSystemRenderer>().enabled = false; return ps;
        }
        internal static ParticleSystem Save(GameObject root, string name)
        { try { return PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + name + ".prefab").GetComponent<ParticleSystem>(); } finally { Object.DestroyImmediate(root); } }
        static ParticleSystem Explosion(Material smoke, Material dust, Material fire, Material spark, Material flash)
        {
            const string name = "FX_HEExplosion"; var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(Root + "/Prefabs/" + name + ".prefab"); if (existing && !refreshEffects) return existing;
            var root = new GameObject(name); RootSystem(root, false);
            System(root, "01_Flash", flash, false, .10f, 2.1f, 0, 1, new Color(1, .67f, .27f));
            var flame = System(root, "02_Fireball", fire, false, .38f, 1.35f, 2.8f, 13, new Color(1, .30f, .035f));
            var drag = flame.limitVelocityOverLifetime; drag.enabled = true; drag.limit = .8f; drag.dampen = .35f;
            var plume = System(root, "03_RollingSmoke", smoke, false, 1.65f, 1.6f, 1.8f, 14, new Color(.28f, .30f, .32f, .48f));
            var plumeMain = plume.main; plumeMain.startDelay = .06f;
            var velocity = plume.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World; velocity.y = .55f;
            var dustPs = System(root, "04_Dust", dust, false, .9f, .9f, 3.1f, 14, new Color(.52f, .42f, .29f, .35f));
            var shape = dustPs.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.rotation = new Vector3(90, 0, 0);
            var sparks = System(root, "05_Sparks", spark, false, .55f, .14f, 8, 22, new Color(1, .67f, .17f));
            var main = sparks.main; main.gravityModifier = .6f;
            var sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>(); sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch; sparkRenderer.lengthScale = 2; sparkRenderer.velocityScale = .025f;
            return Save(root, name);
        }
        static ParticleSystem Trail(string name, Material smoke, Material hot, bool rocket)
        {
            var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(Root + "/Prefabs/" + name + ".prefab"); if (existing && !refreshEffects) return existing;
            var root = new GameObject(name); RootSystem(root, true);
            var plume = System(root, "World smoke", smoke, true, rocket ? .85f : .35f, rocket ? .42f : .15f, .08f, rocket ? 35 : 18,
                new Color(.55f, .58f, .57f, rocket ? .38f : .17f));
            // Time emission avoids a huge distance burst when the observer crosses a wrapping map seam.
            var emission = plume.emission; emission.rateOverTime = rocket ? 75 : 28;
            if (rocket)
            {
                var flame = System(root, "Exhaust", hot, true, .08f, .24f, .2f, 40, new Color(1, .42f, .06f));
                flame.transform.localPosition = Vector3.back * .18f;
            }
            return Save(root, name);
        }
        static ParticleSystem BoltTrail(Material spark)
        {
            const string name = "FX_BoltTrail"; var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(Root + "/Prefabs/" + name + ".prefab"); if (existing) return existing;
            var root = new GameObject(name); RootSystem(root, true);
            System(root, "Short trace", spark, true, .09f, .055f, 0, 35, new Color(.7f, .85f, 1, .45f));
            return Save(root, name);
        }
        static GameObject Body(string name, bool grenade, bool bolt)
        {
            string path = Root + "/Prefabs/" + name + ".prefab"; var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (existing) return existing;
            string matPath = Root + "/Materials/Shell.mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); material.SetColor("_BaseColor", new Color(.19f, .24f, .16f)); material.SetFloat("_Metallic", .45f); AssetDatabase.CreateAsset(material, matPath); }
            var root = new GameObject(name);
            void Part(string partName, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation)
            {
                var part = GameObject.CreatePrimitive(type); part.name = partName; part.transform.SetParent(root.transform, false);
                part.transform.localPosition = position; part.transform.localScale = scale; part.transform.localRotation = rotation;
                Object.DestroyImmediate(part.GetComponent<Collider>()); part.GetComponent<Renderer>().sharedMaterial = material;
            }
            Part("Shell", PrimitiveType.Capsule, Vector3.zero, grenade ? new Vector3(.16f, .11f, .16f) : new Vector3(bolt ? .018f : .085f, bolt ? .20f : .23f, bolt ? .018f : .085f), Quaternion.Euler(90, 0, 0));
            if (grenade) Part("Lever", PrimitiveType.Cube, new Vector3(.025f, .08f, 0), new Vector3(.04f, .035f, .14f), Quaternion.identity);
            else for (int i = 0; i < 4; i++) Part("Fin", PrimitiveType.Cube, new Vector3(0, 0, -.16f), new Vector3(bolt ? .075f : .20f, .009f, .09f), Quaternion.Euler(0, 0, i * 90));
            try { return PrefabUtility.SaveAsPrefabAsset(root, path); } finally { Object.DestroyImmediate(root); }
        }
        static ProjectileProfile Profile(string name, string label, ProjectileMotionKind motion, ProjectileTrigger trigger, GameObject body, ParticleSystem trail, ParticleSystem blast, float scale)
        {
            string path = Root + "/Profiles/" + name + ".asset"; var profile = AssetDatabase.LoadAssetAtPath<ProjectileProfile>(path);
            if (profile) { if (refreshEffects) { profile.EffectScale = scale; EditorUtility.SetDirty(profile); } return profile; }
            profile = ScriptableObject.CreateInstance<ProjectileProfile>(); profile.Label = label; profile.Motion = motion;
            profile.BodyPrefab = body; profile.TrailPrefab = trail; profile.ExplosionPrefab = blast; profile.EffectScale = scale; profile.VisualSource = Source;
            profile.Radius = name == "Bolt" ? .018f : .07f; profile.ShowWarning = name != "Bolt";
            profile.Validate(); AssetDatabase.CreateAsset(profile, path); return profile;
        }
        internal static ThrowableProjectile Throwable(string path, ProjectileProfile profile, ProjectileLaunchSettings settings)
        {
            bool exists = File.Exists(path); var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                var projectile = root.GetComponent<ThrowableProjectile>(); if (!projectile) projectile = root.AddComponent<ThrowableProjectile>();
                projectile.Profile = profile; projectile.UseInstanceSettings = true; projectile.TriggerSettings = settings; projectile.FuseSeconds = settings.FuseSeconds;
                var oldDamage = root.GetComponent<RadialDamageEffect>(); if (oldDamage) Object.DestroyImmediate(oldDamage);
                var legacy = root.GetComponent<ThrowableBurstEffect>(); if (legacy) Object.DestroyImmediate(legacy);
                if (root.GetComponent<MeshRenderer>()) Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
                if (root.GetComponent<MeshFilter>()) Object.DestroyImmediate(root.GetComponent<MeshFilter>());
                root.transform.localScale = Vector3.one; root.GetComponent<SphereCollider>().radius = .10f;
                var body = root.GetComponent<Rigidbody>(); body.mass = .4f; body.angularDamping = .15f;
                string physicsPath = Root + "/Materials/" + (profile.Bounce > 0 ? "GrenadeBounce" : "CanisterStop") + ".physicMaterial";
                var physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physicsPath);
                if (!physics) { physics = new PhysicsMaterial("GrenadeBounce") { bounciness = profile.Bounce, dynamicFriction = .55f, staticFriction = .55f, bounceCombine = profile.Bounce > 0 ? PhysicsMaterialCombine.Maximum : PhysicsMaterialCombine.Minimum }; AssetDatabase.CreateAsset(physics, physicsPath); }
                root.GetComponent<SphereCollider>().sharedMaterial = physics;
                if (root.transform.Find("Projectile body")) Object.DestroyImmediate(root.transform.Find("Projectile body").gameObject);
                { var visual = (GameObject)PrefabUtility.InstantiatePrefab(profile.BodyPrefab); visual.name = "Projectile body"; visual.transform.SetParent(root.transform, false); }
                return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<ThrowableProjectile>();
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
        }
    }
}
