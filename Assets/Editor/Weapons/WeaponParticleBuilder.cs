using System;
using System.IO;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    public static class WeaponParticleBuilder
    {
        public const string Root = "Assets/Game/WeaponParticles";

        [MenuItem("Tools/KOCP/Weapons/Build Particle Effects")]
        public static void Build()
        {
            foreach (string folder in new[] { "Meshes", "Materials", "Prefabs", "Resources/WeaponParticles" })
                Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            var flashMaterial = Material("M_MuzzleFlash", true);
            var solidMaterial = Material("M_ParticleDebris", false);
            var muzzle = Prefab("PS_MuzzleFlash", Mesh("Flame", Flame), flashMaterial, 0);
            var casing = Prefab("PS_Casing", Mesh("Casing", Casing), solidMaterial, 1);
            var impact = Prefab("PS_SurfaceImpact", Mesh("Chip", Chip), solidMaterial, 2);
            string path = Root + "/Resources/WeaponParticles/Library.asset";
            var library = AssetDatabase.LoadAssetAtPath<WeaponParticleLibrary>(path);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<WeaponParticleLibrary>();
                library.MuzzleFlash = muzzle; library.Casing = casing; library.SurfaceImpact = impact;
                AssetDatabase.CreateAsset(library, path);
            }
            AddEjectionPorts();
            AssetDatabase.SaveAssets();
            WeaponParticlePreview.Capture();
            AssetDatabase.Refresh();
            if (ShaderUtil.ShaderHasError(flashMaterial.shader)) throw new InvalidOperationException("Particle shader failed to compile.");
            Debug.Log("WEAPON_PARTICLES_OK: three reusable particle prefabs and ejection markers; existing particle tuning preserved.");
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Material Material(string name, bool additive)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) throw new InvalidOperationException("URP particle shader is missing.");
            var material = new Material(shader) { name = name, renderQueue = (int)RenderQueue.Transparent };
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", additive ? 2 : 0);
            material.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (int)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_Cull", (int)CullMode.Off); material.SetFloat("_ZWrite", 0);
            material.SetColor("_BaseColor", Color.white);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("ShadowCaster", false);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Mesh Mesh(string name, Func<Mesh> create)
        {
            string path = Root + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var mesh = create(); mesh.name = name; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static ParticleSystem Prefab(string name, Mesh mesh, Material material, int kind)
        {
            string path = Root + "/Prefabs/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing.GetComponent<ParticleSystem>();
            var obj = new GameObject(name);
            try
            {
                var ps = obj.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 3; main.loop = false; main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Shape;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                main.startRotation3D = true; main.startSpeed = 0; main.startColor = Color.white;
                main.maxParticles = kind == 0 ? 96 : kind == 1 ? 256 : 1536;
                main.startLifetime = kind == 0 ? new ParticleSystem.MinMaxCurve(.035f, .065f) :
                    kind == 1 ? new ParticleSystem.MinMaxCurve(1.8f, 2.6f) : new ParticleSystem.MinMaxCurve(.25f, .55f);
                main.startSize = kind == 0 ? new ParticleSystem.MinMaxCurve(.24f, .36f) :
                    kind == 1 ? new ParticleSystem.MinMaxCurve(.045f, .055f) : new ParticleSystem.MinMaxCurve(.025f, .065f);
                main.gravityModifier = kind == 0 ? 0 : 1;
                var emission = ps.emission; emission.rateOverTime = 0;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)(kind == 2 ? 9 : 1)) });
                var shape = ps.shape; shape.enabled = kind == 2;
                if (kind == 2) { shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 55; shape.radius = .01f; main.startSpeed = 2; }
                if (kind == 1) main.startSpeed = 1.8f;
                var color = ps.colorOverLifetime; color.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, kind == 0 ? .15f : .65f), new GradientAlphaKey(0, 1) });
                color.color = fade;
                if (kind == 0)
                {
                    var size = ps.sizeOverLifetime; size.enabled = true;
                    size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .75f), new Keyframe(.15f, 1), new Keyframe(1, .3f)));
                }
                else
                {
                    var rotation = ps.rotationOverLifetime; rotation.enabled = true; rotation.separateAxes = true;
                    rotation.x = new ParticleSystem.MinMaxCurve(-12, 12);
                    rotation.y = new ParticleSystem.MinMaxCurve(-8, 8);
                    rotation.z = new ParticleSystem.MinMaxCurve(-16, 16);
                    var collision = ps.collision; collision.enabled = true;
                    collision.type = ParticleSystemCollisionType.World; collision.mode = ParticleSystemCollisionMode.Collision3D;
                    collision.quality = ParticleSystemCollisionQuality.Medium; collision.collidesWith = Physics.DefaultRaycastLayers;
                    collision.enableDynamicColliders = false; collision.maxCollisionShapes = 64;
                    collision.bounce = kind == 1 ? .28f : .12f; collision.dampen = .55f;
                    collision.lifetimeLoss = kind == 1 ? 0 : .25f; collision.radiusScale = .25f;
                    collision.sendCollisionMessages = false;
                }
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = mesh;
                renderer.alignment = ParticleSystemRenderSpace.World; renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.maxParticleSize = 1;
                return PrefabUtility.SaveAsPrefabAsset(obj, path).GetComponent<ParticleSystem>();
            }
            finally { Object.DestroyImmediate(obj); }
        }

        static Mesh Flame()
        {
            const int sides = 8;
            var vertices = new Vector3[sides + 2]; var colors = new Color[vertices.Length];
            vertices[0] = Vector3.zero; colors[0] = new Color(1, 1, .85f);
            vertices[1] = Vector3.forward; colors[1] = new Color(1, .22f, .015f, .15f);
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides, radius = i % 2 == 0 ? .3f : .16f;
                vertices[i + 2] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, .23f);
                colors[i + 2] = new Color(1, .63f, .13f, .85f);
                int n = (i + 1) % sides + 2, t = i * 6;
                triangles[t] = 0; triangles[t + 1] = n; triangles[t + 2] = i + 2;
                triangles[t + 3] = i + 2; triangles[t + 4] = n; triangles[t + 5] = 1;
            }
            return new Mesh { vertices = vertices, triangles = triangles, colors = colors, uv = new Vector2[vertices.Length] };
        }

        static Mesh Casing()
        {
            const int sides = 6;
            var vertices = new Vector3[sides * 2 + 2]; var colors = new Color[vertices.Length];
            var triangles = new int[sides * 12];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                vertices[i] = new Vector3(Mathf.Cos(a) * .17f, Mathf.Sin(a) * .17f, -.5f);
                vertices[i + sides] = vertices[i] + Vector3.forward;
                colors[i] = colors[i + sides] = Color.Lerp(new Color(.4f, .22f, .06f), new Color(.95f, .73f, .3f), (Mathf.Cos(a) + 1) * .5f);
                int n = (i + 1) % sides, t = i * 12;
                int[] face = { i, n, i + sides, n, n + sides, i + sides, 12, n, i, 13, i + sides, n + sides };
                Array.Copy(face, 0, triangles, t, face.Length);
            }
            vertices[12] = Vector3.back * .5f; vertices[13] = Vector3.forward * .5f;
            colors[12] = new Color(.8f, .56f, .18f); colors[13] = new Color(.16f, .1f, .03f);
            return new Mesh { vertices = vertices, triangles = triangles, colors = colors, uv = new Vector2[vertices.Length] };
        }

        static Mesh Chip()
        {
            Vector3[] points = { new Vector3(-.5f, -.2f, -.3f), new Vector3(.45f, -.25f, -.2f), new Vector3(0, -.1f, .5f), new Vector3(.1f, .5f, 0) };
            int[] faces = { 0, 2, 1, 0, 1, 3, 1, 2, 3, 2, 0, 3 };
            var vertices = new Vector3[12]; var triangles = new int[12]; var colors = new Color[12];
            for (int i = 0; i < 12; i++) { vertices[i] = points[faces[i]]; triangles[i] = i; colors[i] = Color.white * (.65f + .1f * (i / 3)); colors[i].a = 1; }
            return new Mesh { vertices = vertices, triangles = triangles, colors = colors, uv = new Vector2[12] };
        }

        static void AddEjectionPorts()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Art/Weapons/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var original = prefab.GetComponent<WeaponAssetBinding>();
                if (!original || original.EjectionPort) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var binding = root.GetComponent<WeaponAssetBinding>();
                    Vector3 position = binding.AimFrame ? root.transform.InverseTransformPoint(binding.AimFrame.position) : Vector3.zero;
                    var receiver = root.transform.Find("Visual/Receiver");
                    if (receiver)
                    {
                        var parts = receiver.GetComponentsInChildren<Renderer>();
                        if (parts.Length > 0)
                        {
                            Bounds bounds = parts[0].bounds;
                            foreach (var part in parts) bounds.Encapsulate(part.bounds);
                            position = root.transform.InverseTransformPoint(bounds.center);
                            position.x = root.transform.InverseTransformPoint(new Vector3(bounds.max.x, bounds.center.y, bounds.center.z)).x + .005f;
                        }
                    }
                    else position.x += .055f;
                    var marker = new GameObject("EjectionPort").transform;
                    marker.SetParent(root.transform.Find("Markers") ?? root.transform, false);
                    marker.position = root.transform.TransformPoint(position); marker.rotation = root.transform.rotation * Quaternion.Euler(0, 90, 0);
                    binding.EjectionPort = marker;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
    }
}
