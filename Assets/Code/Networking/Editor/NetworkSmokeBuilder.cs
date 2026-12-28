using System;
using System.IO;
using FishNet.Component.Spawning;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using Kocp.CharacterMotion;
using Kocp.Networking.FishNet;
using Kocp.Networking.Samples;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Networking.Editor
{
    public static class NetworkSmokeBuilder
    {
        // The smoke scene is disposable evidence, not an additional production scene.
        public static void Build()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!root.Replace('\\', '/').Contains("/Temp/")) throw new InvalidOperationException("Run this builder in the maintained isolated staging project.");
            const string folder = "Assets/NetworkingSmoke";
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pawn = new GameObject("Network movement actor");
            var motor = pawn.AddComponent<CharacterMotor>();
            var actor = pawn.AddComponent<ActorSimulation>(); actor.Motor = motor;
            var network = pawn.AddComponent<NetworkObject>();
            var serialized = new SerializedObject(network);
            serialized.FindProperty("_enablePrediction").boolValue = true;
            serialized.FindProperty("_enableStateForwarding").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            pawn.AddComponent<FishNetMotor>().Actor = actor;
            var graphic = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            graphic.name = "Visual"; graphic.transform.SetParent(pawn.transform, false); graphic.transform.localPosition = Vector3.up;
            UnityEngine.Object.DestroyImmediate(graphic.GetComponent<Collider>());
            network.SetGraphicalObject(graphic.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(pawn, folder + "/Actor.prefab");
            UnityEngine.Object.DestroyImmediate(pawn);
            var prefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>();
            prefabs.AddObject(prefab.GetComponent<NetworkObject>());
            AssetDatabase.CreateAsset(prefabs, folder + "/Prefabs.asset");
            var managerRoot = new GameObject("Network session");
            var manager = managerRoot.AddComponent<NetworkManager>(); manager.SpawnablePrefabs = prefabs;
            var session = managerRoot.AddComponent<FishNetSession>(); session.Manager = manager;
            managerRoot.AddComponent<NetworkMovementSample>().Session = session;
            var spawner = managerRoot.AddComponent<PlayerSpawner>(); spawner.SetPlayerPrefab(prefab.GetComponent<NetworkObject>());
            spawner.Spawns = new Transform[3];
            for (int i = 0; i < 3; i++)
            { var spawn = new GameObject("Spawn " + i).transform; spawn.position = new Vector3(i * 3 - 3, .1f, 0); spawner.Spawns[i] = spawn; }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor";
            floor.transform.position = new Vector3(0, -.5f, 20); floor.transform.localScale = new Vector3(100, 1, 100);
            var camera = new GameObject("Camera").AddComponent<Camera>(); camera.transform.position = new Vector3(0, 25, -12); camera.transform.LookAt(new Vector3(0, 0, 10));
            var light = new GameObject("Light").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            string scenePath = folder + "/Movement.unity"; EditorSceneManager.SaveScene(scene, scenePath); AssetDatabase.SaveAssets();
            string output = Path.Combine(root, "output/Networking/Client/Movement.exe"); Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { scenePath },
                locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Networking smoke build failed: " + report.summary.result);
            Debug.Log("KOCP_NETWORK_BUILD_PASS " + output);
        }
    }
}
