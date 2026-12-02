using System;
using System.IO;
using System.Linq;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.WorldMap.Combat;
using Kocp.WorldMap.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WorldMap.Editor
{
    public static class MapDemoBuilder
    {
        public const string ScenePath = "Assets/Scenes/WorldMapDemo.unity";
        public const string Output = "Assets/Game/WorldMap";

        [MenuItem("Tools/KOCP/World Map/Build Test Scene")]
        public static void BuildMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        public static void Build()
        {
            Directory.CreateDirectory(Output + "/Tiles"); Directory.CreateDirectory(Output + "/Materials");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var asphalt = Material("Road", new Color(.13f,.18f,.23f));
            var stripe = Material("Seam", new Color(.1f,.85f,.94f));
            var accent = Material("Target", new Color(1,.35f,.1f));
            var playerMaterial = Material("Player", new Color(.85f,.95f,1));
            var definitions = new MapTileDefinition[3];
            var colors = new[] { new Color(.22f,.34f,.28f), new Color(.36f,.32f,.25f), new Color(.25f,.31f,.39f) };
            for (int type = 0; type < 3; type++)
            {
                var tile = new GameObject("Tile " + type);
                Shape(tile.transform, "Ground 200 x 200", PrimitiveType.Cube, new Vector3(100,-1,100), new Vector3(200,2,200), Material("Ground" + type, colors[type]));
                Shape(tile.transform, "East-west road", PrimitiveType.Cube, new Vector3(100,.025f,100), new Vector3(200,.05f,30), asphalt);
                Shape(tile.transform, "North-south road", PrimitiveType.Cube, new Vector3(100,.05f,100), new Vector3(30,.05f,200), asphalt);
                Shape(tile.transform, "X seam marker", PrimitiveType.Cube, new Vector3(.2f,.1f,100), new Vector3(.4f,.1f,200), stripe, false);
                Shape(tile.transform, "Z seam marker", PrimitiveType.Cube, new Vector3(100,.1f,.2f), new Vector3(200,.1f,.4f), stripe, false);
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? 40 : 160, z = i / 2 == 0 ? 40 : 160;
                    Shape(tile.transform, "Landmark " + i, type == 0 ? PrimitiveType.Cylinder : PrimitiveType.Cube,
                        new Vector3(x,3+type,z), new Vector3(8+type*4,6+type*2,8+type*4), asphalt);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(tile, Output + $"/Tiles/Tile{type}.prefab"); Object.DestroyImmediate(tile);
                string definitionPath = Output + $"/Tiles/Tile{type}.asset";
                var definition = AssetDatabase.LoadAssetAtPath<MapTileDefinition>(definitionPath);
                if (!definition) { definition = ScriptableObject.CreateInstance<MapTileDefinition>(); AssetDatabase.CreateAsset(definition, definitionPath); }
                definition.Id = new[] { "park", "plaza", "industrial" }[type]; definition.Prefab = prefab;
                EditorUtility.SetDirty(definition); definitions[type] = definition;
            }
            var layout = AssetDatabase.LoadAssetAtPath<MapLayout>(Output + "/DemoLayout.asset");
            if (!layout) { layout = ScriptableObject.CreateInstance<MapLayout>(); AssetDatabase.CreateAsset(layout, Output + "/DemoLayout.asset"); }
            layout.Dimensions = new Vector2Int(3, 2);
            layout.Tiles = new[] { definitions[0], definitions[1], definitions[2], definitions[2], definitions[0], definitions[1] };
            EditorUtility.SetDirty(layout);
            var world = new GameObject("World (200-unit tiles, 600 x 400)").AddComponent<MapWorld>(); world.Layout = layout;

            var player = new GameObject("Player"); player.transform.position = new Vector3(588,.15f,100);
            var capsule = player.AddComponent<CharacterController>(); capsule.radius = 1; capsule.height = 3.5f; capsule.center = Vector3.up * 1.75f;
            var motor = player.AddComponent<CharacterMotor>(); motor.WalkSpeed = 20; motor.RunSpeed = 45;
            motor.Acceleration = 80; motor.Deceleration = 100; motor.TurnAcceleration = 100; motor.StandingHeight = 3.5f;
            Shape(player.transform, "Player token", PrimitiveType.Capsule, Vector3.up * 1.75f, new Vector3(2,1.75f,2), playerMaterial, false);
            var playerEntity = player.AddComponent<MapEntity>(); playerEntity.Bind(world);
            var trail = player.AddComponent<TrailRenderer>(); trail.sharedMaterial = stripe; trail.startWidth = .5f; trail.endWidth = .05f; trail.time = 2; trail.minVertexDistance = .2f;

            var targets = new MapDemoTarget[4];
            var targetPositions = new[] { new Vector3(10,0,100), new Vector3(100,0,10), new Vector3(10,0,10), new Vector3(580,0,110) };
            for (int i = 0; i < targets.Length; i++)
            {
                var target = new GameObject(new[] { "East-west target", "North-south target", "Corner target", "Moving target" }[i]);
                target.transform.position = targetPositions[i];
                var visual = Shape(target.transform, "Target body", PrimitiveType.Cube, Vector3.up * 2.5f, new Vector3(5,5,5), accent);
                Shape(target.transform, "Second hit collider", PrimitiveType.Sphere, new Vector3(0,5.5f,0), Vector3.one * 2, accent);
                var health = target.AddComponent<DamageableTarget>(); health.MaximumHealth = 100; health.HeadArmorGrade = health.TorsoArmorGrade = 0; health.ResetTarget();
                target.AddComponent<MapDamageAdapter>(); target.GetComponent<MapEntity>().Bind(world);
                targets[i] = target.AddComponent<MapDemoTarget>(); targets[i].Visual = visual.transform;
                targets[i].Moving = i == 3; targets[i].Direction = Vector3.right; targets[i].Speed = 12;
                var fx = new GameObject("Hit sparks"); fx.transform.SetParent(target.transform, false); fx.transform.localPosition = Vector3.up * 4;
                var particles = fx.AddComponent<ParticleSystem>(); particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main; main.playOnAwake = false; main.loop = false; main.startLifetime = .8f; main.startSpeed = 8; main.startSize = .7f; main.startColor = Color.yellow;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = particles.emission; emission.enabled = false;
                particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = accent; targets[i].Sparks = particles;
            }
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.orthographic = true; camera.orthographicSize = 45; camera.nearClipPlane = .1f; camera.farClipPlane = 500;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f,.12f,.18f);
            camera.gameObject.AddComponent<AudioListener>();
            var follow = camera.gameObject.AddComponent<MapDemoCamera>(); follow.Target = player.transform; follow.Follow();
            camera.gameObject.AddComponent<MapCameraAnchor>().Bind(playerEntity);
            var replicas = new GameObject("Boundary images").AddComponent<MapReplicaSystem>(); replicas.World = world; replicas.Observer = player.transform; replicas.ViewRadius = 180;
            var controls = new GameObject("Map test controls").AddComponent<MapDemoControls>();
            controls.World = world; controls.Player = playerEntity; controls.Motor = motor; controls.ViewCamera = camera; controls.Replicas = replicas; controls.Targets = targets;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(55,-25,0); RenderSettings.ambientLight = new Color(.6f,.65f,.7f);
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene, ScenePath);
            var scenePaths = new[] { "Assets/Scenes/ParkPrototype03.unity", "Assets/Scenes/CharacterDemo.unity", "Assets/Scenes/AppearanceWardrobe.unity", ScenePath };
            EditorBuildSettings.scenes = scenePaths.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            Debug.Log("WORLD_MAP_BUILD_OK");
        }

        public static void BuildBatch()
        { try { Build(); EditorApplication.Exit(0); } catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); } }

        static Material Material(string name, Color color)
        {
            string path = Output + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) throw new InvalidOperationException("URP Lit shader is required by the demo.");
                material = new Material(shader); AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .1f); EditorUtility.SetDirty(material); return material;
        }
        static GameObject Shape(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, bool collider = true)
        {
            var value = GameObject.CreatePrimitive(type); value.name = name; value.transform.SetParent(parent, false);
            value.transform.localPosition = position; value.transform.localScale = scale; value.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(value.GetComponent<Collider>());
            return value;
        }
    }
}
