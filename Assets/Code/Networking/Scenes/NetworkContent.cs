using System;
using Kocp.Projectiles;
using UnityEngine;

namespace Kocp.Networking.Scenes
{
    [Serializable]
    public struct NetworkSceneContent { public string Path, Fingerprint; public bool Gameplay; }
    public sealed class NetworkContent : ScriptableObject
    {
        public const int Protocol = 1;
        public GameObject WorldPrefab;
        public NetworkSceneContent[] Scenes;
        public ProjectileProfile[] Projectiles;
        public Kocp.Audio.SoundCue[] Sounds;
        public string Fingerprint(string scene) => Array.Find(Scenes, s => s.Path == scene).Fingerprint;
    }
}
