using System.Collections.Generic;
using System.IO;
using Kocp.PixelMaterials.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Consumables.Editor
{
    public static partial class ConsumableLibraryBuilder
    {
        static Material Surface(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Props/M_" + name + ".mat");
        static GameObject MedicalBody(ConsumableDefinition item, int kind)
        {
            string path = Root + "/Models/" + item.Id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (existing) return existing;
            var root = new GameObject(item.Id);
            var bands = new List<Renderer>();
            int part = 0;
            void Shape(string label, Vector3 position, Vector3 size, string material, bool round = false, bool tint = false)
            {
                var go = new GameObject(label); go.transform.SetParent(root.transform, false);
                Mesh source;
                if (round) source = Cylinder();
                else { var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); source = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(cube); }
                var mesh = PixelMaterialMetricUV.Create(source, Matrix4x4.TRS(position, Quaternion.identity, size), true);
                Object.DestroyImmediate(source); mesh.name = item.Id + "_" + part;
                string meshPath = Root + "/Meshes/" + mesh.name + ".asset";
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (saved) { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); mesh = saved; }
                else AssetDatabase.CreateAsset(mesh, meshPath);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = Surface(material);
                if (tint) bands.Add(renderer); part++;
            }
            if (kind == 0 || kind == 2)
            {
                Shape("Soft pack", Vector3.zero, new Vector3(.18f, .12f, .07f), kind == 0 ? "Polymer_Olive" : "Polymer_Ivory");
                Shape("Buckle band", new Vector3(0, 0, -.039f), new Vector3(.035f, .125f, .012f), "Polymer_Black");
                Shape("Identification", new Vector3(.05f, 0, -.043f), new Vector3(.055f, .075f, .008f), "Polymer_Ivory", tint: true);
                Shape("Top handle", new Vector3(0, .074f, 0), new Vector3(.09f, .018f, .025f), "Polymer_Black");
                if (kind == 2)
                {
                    Shape("Cross horizontal", new Vector3(.05f, 0, -.05f), new Vector3(.04f, .012f, .004f), "Polymer_Ivory");
                    Shape("Cross vertical", new Vector3(.05f, 0, -.051f), new Vector3(.012f, .045f, .004f), "Polymer_Ivory");
                }
            }
            else if (kind == 1)
            {
                Shape("Rear plate", new Vector3(.008f, .012f, .015f), new Vector3(.17f, .22f, .024f), "Metal_Gunmetal");
                Shape("Front plate", Vector3.zero, new Vector3(.16f, .2f, .028f), "PaintedMetal_Charcoal");
                Shape("Top identification", new Vector3(0, .06f, -.017f), new Vector3(.16f, .025f, .008f), "Polymer_Ivory", tint: true);
                Shape("Band", new Vector3(0, -.025f, -.018f), new Vector3(.025f, .11f, .009f), "Polymer_Black");
            }
            else if (kind == 4)
            {
                Shape("Canister", Vector3.zero, new Vector3(.09f, .18f, .09f), "Polymer_Ivory", true);
                Shape("Base", new Vector3(0, -.09f, 0), new Vector3(.095f, .015f, .095f), "Metal_Silver", true);
                Shape("Label band", Vector3.zero, new Vector3(.092f, .065f, .092f), "Polymer_Ivory", true, true);
                Shape("Valve", new Vector3(0, .108f, 0), new Vector3(.06f, .04f, .06f), "Polymer_Black", true);
                Shape("Nozzle", new Vector3(0, .12f, .045f), new Vector3(.035f, .028f, .09f), "Metal_Silver");
            }
            else
            {
                Shape("Injector barrel", Vector3.zero, new Vector3(.036f, .16f, .036f), "Polymer_Ivory", true);
                Shape("Type band", new Vector3(0, .025f, 0), new Vector3(.038f, .075f, .038f), "Polymer_Ivory", true, true);
                Shape("Safety cap", new Vector3(0, -.085f, 0), new Vector3(.028f, .025f, .028f), "Polymer_Black", true);
                Shape("Needle", new Vector3(0, -.115f, 0), new Vector3(.004f, .04f, .004f), "Metal_Silver", true);
                Shape("Finger flange", new Vector3(0, .08f, 0), new Vector3(.065f, .012f, .035f), "Polymer_Black");
                Shape("Plunger", new Vector3(0, .102f, 0), new Vector3(.012f, .04f, .012f), "Metal_Silver", true);
                Shape("Thumb button", new Vector3(0, .125f, 0), new Vector3(.04f, .015f, .04f), "Polymer_Ivory", true, true);
            }
            var tintComponent = root.AddComponent<ConsumableTint>(); tintComponent.Color = item.Color; tintComponent.Bands = bands.ToArray(); tintComponent.Apply();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); return prefab;
        }
        static Mesh Cylinder()
        {
            const int sides = 12; var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                var p = new Vector3(Mathf.Cos(a) * .5f, -.5f, Mathf.Sin(a) * .5f);
                var q = new Vector3(Mathf.Cos(b) * .5f, -.5f, Mathf.Sin(b) * .5f);
                int start = vertices.Count;
                vertices.AddRange(new[] { p, p + Vector3.up, q + Vector3.up, q, Vector3.up * .5f, Vector3.down * .5f });
                foreach (int n in new[] { 0, 1, 2, 0, 2, 3, 4, 2, 1, 5, 0, 3 }) triangles.Add(start + n);
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); return mesh;
        }
        static Texture2D Icon(ConsumableDefinition item, int index)
        {
            string path = Root + "/Icons/" + item.Id + ".asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (texture) return texture;
            const int size = 128;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = item.Id, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int covered = 0;
                for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                    if (Silhouette(new Vector2((x + (sx + .5f) / 4 - 64) / 58, (y + (sy + .5f) / 4 - 64) / 58), index)) covered++;
                pixels[y * size + x] = new Color(1, 1, 1, covered / 16f);
            }
            texture.SetPixels(pixels); texture.Apply(); AssetDatabase.CreateAsset(texture, path); return texture;
        }
        static bool Silhouette(Vector2 p, int index)
        {
            bool Box(float x, float y, float w, float h) => Mathf.Abs(p.x - x) < w && Mathf.Abs(p.y - y) < h;
            if (index < 8)
            {
                bool egg = index < 2 || index == 6;
                bool body = egg ? p.x * p.x / .25f + (p.y + .15f) * (p.y + .15f) / .38f < 1 : Box(0, -.15f, .36f, .54f);
                bool head = Box(0, .47f, .19f, .15f) || Box(.17f, .62f, .29f, .06f);
                bool lever = p.y > -.12f && p.y < .62f && Mathf.Abs(p.x - (.42f + (.62f - p.y) * .18f)) < .055f;
                bool ring = Mathf.Abs(Vector2.Distance(p, new Vector2(-.28f, .65f)) - .13f) < .04f;
                if (index == 2) return Box(0, -.26f, .29f, .42f) || Box(0, .27f, .13f, .19f) || Box(.15f, .54f, .22f, .045f);
                if (index == 6) head |= Box(0, .74f, .04f, .15f);
                return body || head || lever || ring;
            }
            int kind = index - 8;
            if (kind == 0 || kind == 2)
            {
                bool pack = Box(0, -.08f, .68f, .48f) || Box(0, .49f, .29f, .13f);
                bool cutout = Box(0, .49f, .18f, .055f);
                if (kind == 2) cutout |= Box(0, -.08f, .12f, .3f) || Box(0, -.08f, .3f, .12f);
                else cutout |= Box(-.23f, -.08f, .035f, .36f) || Box(.23f, -.08f, .035f, .36f);
                return pack && !cutout;
            }
            if (kind == 1) return p.y > -.77f && p.y < .72f && Mathf.Abs(p.x) < .55f - Mathf.Max(0, p.y - .4f) * .8f && !Box(0, .73f, .22f, .1f);
            if (kind == 4) return Box(0, -.25f, .38f, .49f) || Box(0, .35f, .18f, .15f) || Box(.25f, .53f, .37f, .08f);
            // Diagonal injector silhouette; transparent ticks remain readable at small HUD sizes.
            p = new Vector2((p.x + p.y) * .7071f, (p.y - p.x) * .7071f);
            return (Box(0, -.06f, .18f, .45f) && !(Mathf.Abs(p.x - .14f) < .09f && (Mathf.Abs(p.y) < .025f || Mathf.Abs(p.y + .17f) < .025f))) ||
                Box(0, .4f, .31f, .045f) || Box(0, .55f, .055f, .14f) || Box(0, .71f, .21f, .045f) || Box(0, -.68f, .026f, .19f);
        }
        static ParticleSystem MedicalEffect(ConsumableDefinition item)
        {
            string path = Root + "/Effects/FX_" + item.Id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(path); if (existing) return existing;
            var root = new GameObject("FX_" + item.Id); var particles = root.AddComponent<ParticleSystem>();
            var main = particles.main; main.loop = false; main.duration = .6f; main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, .9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .4f); main.startSize = new ParticleSystem.MinMaxCurve(.025f, .06f);
            main.startColor = item.Color; main.maxParticles = 48; main.simulationSpace = ParticleSystemSimulationSpace.World; main.stopAction = ParticleSystemStopAction.Destroy;
            var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .26f;
            var emission = particles.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 22) });
            var velocity = particles.velocityOverLifetime; velocity.enabled = true; velocity.y = .16f;
            var color = particles.colorOverLifetime; color.enabled = true; var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(item.Color, 0), new GradientColorKey(item.Color, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.8f, .1f), new GradientAlphaKey(0, 1) }); color.color = gradient;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Projectiles/Materials/Flash.mat");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<ParticleSystem>(); Object.DestroyImmediate(root); return prefab;
        }
        static ParticleSystem HealingAreaEffect()
        {
            string path = Root + "/Effects/FX_HealingArea.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(path); if (existing) return existing;
            var source = AssetDatabase.LoadAssetAtPath<ParticleSystem>("Assets/Game/Projectiles/Prefabs/FX_Healing.prefab");
            var root = Object.Instantiate(source); root.name = "FX_HealingArea";
            root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main; main.loop = false; main.duration = 8; main.stopAction = ParticleSystemStopAction.None;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, .9f); main.maxParticles = 192;
                var emission = ps.emission; if (emission.enabled) emission.rateOverTime = ps.name.Contains("cross") ? 4 : 8;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path).GetComponent<ParticleSystem>(); Object.DestroyImmediate(root.gameObject); return prefab;
        }
        static void Capture(ConsumableCatalog catalog)
        {
            string destination = "output/consumables"; Directory.CreateDirectory(destination);
            var scene = EditorSceneManager.NewPreviewScene(); var root = new GameObject("Consumable gallery"); SceneManager.MoveGameObjectToScene(root, scene);
            var target = RenderTexture.GetTemporary(1500, 900, 24); var previous = RenderTexture.active;
            var output = new Texture2D(1500, 900, TextureFormat.RGB24, false);
            try
            {
                var camera = new GameObject("Camera").AddComponent<Camera>(); camera.transform.SetParent(root.transform); camera.scene = scene;
                camera.orthographic = true; camera.orthographicSize = 1.22f; camera.nearClipPlane = .01f; camera.farClipPlane = 20;
                camera.backgroundColor = new Color(.025f, .04f, .06f); camera.clearFlags = CameraClearFlags.SolidColor; camera.targetTexture = target;
                camera.transform.position = new Vector3(0, 3.3f, -4); camera.transform.LookAt(Vector3.zero);
                var light = new GameObject("Key").AddComponent<Light>(); light.transform.SetParent(root.transform); light.type = LightType.Directional;
                light.intensity = 2.4f; light.transform.rotation = Quaternion.Euler(45, -25, 0);
                for (int i = 0; i < catalog.Items.Length; i++)
                {
                    var body = Object.Instantiate(catalog.Items[i].HeldPrefab, root.transform);
                    body.transform.position = new Vector3((i % 5 - 2) * .65f, 0, (1 - i / 5) * .85f);
                    body.transform.localScale *= 1.5f; body.transform.rotation = Quaternion.Euler(0, -20, -20);
                }
                camera.Render(); RenderTexture.active = target; output.ReadPixels(new Rect(0, 0, 1500, 900), 0, 0); output.Apply();
                File.WriteAllBytes(destination + "/models.png", output.EncodeToPNG()); camera.targetTexture = null;
                var pixels = new Color[1500 * 900]; for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(.025f, .04f, .06f);
                for (int i = 0; i < catalog.Items.Length; i++)
                {
                    var item = catalog.Items[i]; var icon = item.Icon.GetPixels(); int ox = (i % 5) * 300 + 86, oy = (2 - i / 5) * 300 + 86;
                    for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                    { int at = (oy + y) * 1500 + ox + x; pixels[at] = Color.Lerp(pixels[at], item.Color, icon[y * 128 + x].a); }
                }
                output.SetPixels(pixels); output.Apply(); File.WriteAllBytes(destination + "/icons.png", output.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(output); Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
