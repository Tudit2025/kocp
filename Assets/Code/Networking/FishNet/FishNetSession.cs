using FishNet.Managing;
using UnityEngine;

namespace Kocp.Networking.FishNet
{
    public enum SessionMode { Client, Server, Host }

    [RequireComponent(typeof(NetworkManager))]
    public sealed class FishNetSession : MonoBehaviour
    {
        public NetworkManager Manager;
        public string Address = "127.0.0.1";
        public ushort Port = 7770;
        public bool StartSession(SessionMode mode)
        {
            if (!Manager) Manager = GetComponent<NetworkManager>();
            if (Manager.IsClientStarted || Manager.IsServerStarted) return false;
            switch (mode)
            {
                case SessionMode.Server: return Manager.ServerManager.StartConnection(Port);
                case SessionMode.Client: return Manager.ClientManager.StartConnection(Address, Port);
                case SessionMode.Host:
                    if (!Manager.ServerManager.StartConnection(Port)) return false;
                    if (Manager.ClientManager.StartConnection("127.0.0.1", Port)) return true;
                    Manager.ServerManager.StopConnection(true); return false;
                default: return false;
            }
        }
        public void StopSession()
        {
            if (!Manager) return;
            Manager.ClientManager.StopConnection();
            Manager.ServerManager.StopConnection(true);
        }
    }
}
