using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Projectiles.Combat
{
    // Explicit device receiver: it cannot accidentally attach EMP to a character health pool.
    // Skill equipment may instead implement IProjectileDevice on its own durability component.
    public interface IProjectileDevice
    {
        Transform Root { get; }
        bool Alive { get; }
        void Damage(float amount);
        void AddBurning(float intensity);
        void AddEmp(float intensity);
    }
    public static class ProjectileDevices
    {
        static readonly List<IProjectileDevice> active = new List<IProjectileDevice>();
        public static IReadOnlyList<IProjectileDevice> Active => active;
        public static void Register(IProjectileDevice device) { if (!active.Contains(device)) active.Add(device); }
        public static void Unregister(IProjectileDevice device) => active.Remove(device);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => active.Clear();
    }
    public sealed class ProjectileDeviceTarget : MonoBehaviour, IProjectileDevice
    {
        [Min(1)] public float MaximumDurability = 250;
        public float Durability { get; private set; }
        public float Burning { get; private set; }
        public float Emp { get; private set; }
        public Transform Root => transform;
        public bool Alive => this && isActiveAndEnabled && Durability > 0;
        public event Action Destroyed;
        void OnEnable() { Durability = MaximumDurability; Burning = Emp = 0; ProjectileDevices.Register(this); }
        void OnDisable() => ProjectileDevices.Unregister(this);
        public void Damage(float amount)
        { if (!Alive || !float.IsFinite(amount) || amount <= 0) return; Durability = Mathf.Max(0, Durability - amount); if (Durability == 0) Destroyed?.Invoke(); }
        public void AddBurning(float intensity) { if (Alive) Burning = Mathf.Clamp(Burning + intensity, 0, 100); }
        public void AddEmp(float intensity) { if (Alive) Emp = Mathf.Clamp(Emp + intensity, 0, 100); }
        void Update() => Tick(Time.deltaTime);
        public void Tick(float dt)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            float burnTime = Mathf.Min(dt, Burning / 25), empTime = Mathf.Min(dt, Emp / 20);
            float burnEnd = Mathf.Max(0, Burning - 25 * dt), empEnd = Mathf.Max(0, Emp - 20 * dt);
            Damage((Burning + burnEnd) * .5f / 100 * 12 * burnTime + (Emp + empEnd) * .5f / 100 * 20 * empTime);
            Burning = burnEnd; Emp = empEnd;
        }
    }
}
