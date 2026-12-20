using System;
using System.Collections.Generic;
using Kocp.Audio;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.WorldMap.Gameplay
{
    [DefaultExecutionOrder(1500)]
    public sealed class MapAudioBinding : MonoBehaviour
    {
        public MapWorld World;
        public Transform Observer;
        readonly Dictionary<SoundPlaybackSystem, Func<Vector3, Vector3>> previous = new Dictionary<SoundPlaybackSystem, Func<Vector3, Vector3>>();
        WeaponAudioWorld weapons;
        Func<Vector3, Vector3> previousWeapons;
        bool started;
        void Start() { started = true; Bind(); }
        void OnEnable() { if (started) Bind(); }
        void Bind()
        {
            if (!World || !Observer) return;
            foreach (var sound in FindObjectsByType<SoundPlaybackSystem>(FindObjectsSortMode.None))
            {
                if (sound.gameObject.scene != gameObject.scene || previous.ContainsKey(sound)) continue;
                previous.Add(sound, sound.PositionResolver); sound.PositionResolver = Position;
            }
            weapons = WeaponAudioWorld.Ensure(); previousWeapons = weapons.PositionResolver; weapons.PositionResolver = Position;
        }
        Vector3 Position(Vector3 point) => World && Observer ? World.Nearest(Observer.position, point) : point;
        void OnDisable()
        {
            foreach (var item in previous) if (item.Key && item.Key.PositionResolver == (Func<Vector3, Vector3>)Position) item.Key.PositionResolver = item.Value;
            previous.Clear();
            if (weapons && weapons.PositionResolver == (Func<Vector3, Vector3>)Position) weapons.PositionResolver = previousWeapons;
            weapons = null;
        }
    }
}
