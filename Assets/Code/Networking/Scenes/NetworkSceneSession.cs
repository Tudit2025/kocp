using System;
using System.Collections;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Transporting;
using Kocp.Networking.FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.Networking.Scenes
{
    public sealed class NetworkSceneSession : MonoBehaviour
    {
        public static string Status = "Local session";
        NetworkContent content;
        NetworkManager manager;
        FishNetSession session;
        string address = "127.0.0.1";
        ushort port = 7770;
        bool started;
        static bool manuallyStopped;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBootstrap() { manuallyStopped = false; SceneManager.sceneLoaded -= SceneLoaded; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= SceneLoaded; SceneManager.sceneLoaded += SceneLoaded;
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-kocpScene");
            if (index >= 0 && index + 1 < args.Length && SceneManager.GetActiveScene().path != args[index + 1])
            { SceneManager.LoadScene(args[index + 1]); return; }
            InstallScene();
        }
        static void SceneLoaded(Scene scene, LoadSceneMode mode) => InstallScene();
        static void InstallScene()
        {
            if (FindFirstObjectByType<NetworkSceneSession>()) return;
            var content = Resources.Load<NetworkContent>("Networking/Content");
            if (!content || string.IsNullOrEmpty(content.Fingerprint(SceneManager.GetActiveScene().path))) return;
            var go = new GameObject("Network scene session"); go.AddComponent<NetworkSceneSession>().content = content;
            go.AddComponent<NetworkUnarmedInput>();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kocpProductionSmoke") >= 0) go.AddComponent<NetworkProductionSmoke>();
        }
        IEnumerator Start()
        {
            // Let the maintained scene composition create its player and bind the periodic map first.
            yield return null; yield return null;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kocpPort");
            if (index >= 0 && index + 1 < args.Length) ushort.TryParse(args[index + 1], out port);
            index = Array.IndexOf(args, "-kocpAddress"); if (index >= 0 && index + 1 < args.Length) address = args[index + 1];
            index = Array.IndexOf(args, "-kocpMode");
            if (!manuallyStopped && index >= 0 && index + 1 < args.Length && Enum.TryParse(args[index + 1], true, out SessionMode mode)) Begin(mode);
        }
        public void Begin(SessionMode mode)
        {
            if (started) return;
            var root = new GameObject("FishNet production session");
            // NetworkManager validates its prefab collection in Awake. Configure before activation.
            root.SetActive(false);
            manager = root.AddComponent<NetworkManager>();
            var prefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>();
            prefabs.AddObject(content.WorldPrefab.GetComponent<NetworkObject>()); manager.SpawnablePrefabs = prefabs;
            session = root.AddComponent<FishNetSession>(); session.Manager = manager; session.Address = address; session.Port = port;
            root.SetActive(true);
            manager.ServerManager.OnServerConnectionState += ServerState;
            started = session.StartSession(mode); Status = started ? mode.ToString() : "Connection start failed";
        }
        void ServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started) return;
            var world = Instantiate(content.WorldPrefab);
            world.GetComponent<NetworkGameWorld>().Content = content;
            manager.ServerManager.Spawn(world);
        }
        void OnGUI()
        {
            if (Application.isBatchMode) return;
            GUILayout.BeginArea(new Rect(12, Screen.height - 72, 620, 66), GUI.skin.box);
            if (!started)
            {
                GUILayout.BeginHorizontal(); address = GUILayout.TextField(address, GUILayout.Width(150));
                if (GUILayout.Button("Host")) Begin(SessionMode.Host);
                if (GUILayout.Button("Connect")) Begin(SessionMode.Client);
                if (GUILayout.Button("Server")) Begin(SessionMode.Server);
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal(); GUILayout.Label(Status);
                if (NetworkGameWorld.Current && NetworkGameWorld.Current.Owned != null && !NetworkGameWorld.Current.Owned.Alive && GUILayout.Button("Respawn"))
                    NetworkGameWorld.Current.SendAction(new NetworkAction { Kind = NetworkActionKind.Respawn });
                if (GUILayout.Button("Disconnect"))
                { manuallyStopped = true; session.StopSession(); if (manager) Destroy(manager.gameObject); SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
        }
        void OnDestroy()
        { if (manager) { manager.ServerManager.OnServerConnectionState -= ServerState; if (session) session.StopSession(); Destroy(manager.gameObject); } }
    }
}
