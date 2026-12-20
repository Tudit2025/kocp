using Kocp.WeaponAssets;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Three bounded emitters shared by all actors; emitted particles remain in world space.
    public sealed class WeaponParticleWorld : MonoBehaviour
    {
        public const string ResourcePath = "WeaponParticles/Library";
        static WeaponParticleWorld instance;
        public static WeaponParticleWorld Current => instance;
        public WeaponParticleLibrary Library;
        public ParticleSystem MuzzleFlash { get; private set; }
        public ParticleSystem Casings { get; private set; }
        public ParticleSystem Impacts { get; private set; }
        public int ShotsPlayed { get; private set; }
        public int ImpactsPlayed { get; private set; }
        WeaponSurfaceColors colors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        public static WeaponParticleWorld Ensure()
        {
            if (!instance) instance = new GameObject("Weapon Particles").AddComponent<WeaponParticleWorld>();
            instance.Initialize();
            return instance;
        }

        void Awake()
        {
            if (instance && instance != this) { Destroy(gameObject); return; }
            instance = this;
            Initialize();
        }

        void Initialize()
        {
            if (MuzzleFlash) return;
            if (!Library) Library = Resources.Load<WeaponParticleLibrary>(ResourcePath);
            if (!Library || !Library.MuzzleFlash || !Library.Casing || !Library.SurfaceImpact)
            {
                Debug.LogError("Missing weapon particles. Build Tools/KOCP/Weapons/Build Particle Effects.", this);
                enabled = false; return;
            }
            colors = new WeaponSurfaceColors();
            MuzzleFlash = Create(Library.MuzzleFlash);
            Casings = Create(Library.Casing);
            Impacts = Create(Library.SurfaceImpact);
        }

        ParticleSystem Create(ParticleSystem prefab)
        {
            var system = Instantiate(prefab, transform);
            system.name = prefab.name;
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Prefabs can be previewed with their single burst; runtime is entirely event driven.
            var emission = system.emission; emission.enabled = false;
            var main = system.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            system.useAutoRandomSeed = false; system.randomSeed = 1;
            system.Play();
            return system;
        }

        public void PlayShot(WeaponShot shot, GunplayShot result, WeaponAssetBinding binding, uint seed)
        {
            if (!isActiveAndEnabled || !MuzzleFlash) return;
            var rng = new ShotRandom(seed ^ 0x9e3779b9u);
            Quaternion rotation = binding && binding.Muzzle ? binding.Muzzle.rotation :
                (shot.End - shot.Origin).sqrMagnitude > .00001f ? Quaternion.LookRotation(shot.End - shot.Origin) : Quaternion.identity;
            MuzzleFlash.Emit(new ParticleSystem.EmitParams
            {
                position = shot.Origin,
                rotation3D = (rotation * Quaternion.Euler(0, 0, rng.Next() * 360)).eulerAngles,
                velocity = Vector3.zero, randomSeed = NextSeed(rng)
            }, 1);

            GetEjectionPose(binding, shot.Origin, rotation, out var position, out var outward, out var up);
            if(!binding||binding.EjectsCasings)Casings.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = outward * Library.EjectionSpeed * Mathf.Lerp(.8f, 1.2f, rng.Next()) + up * Library.EjectionLift,
                rotation3D = new Vector3(rng.Next(), rng.Next(), rng.Next()) * 360,
                randomSeed = NextSeed(rng)
            }, 1);
            ShotsPlayed++;
            if (result?.Pellets == null) return;
            foreach (var pellet in result.Pellets) if (pellet.HasSurfaceHit) PlayImpact(pellet.SurfaceHit, rng);
        }

        public void PlayImpact(RaycastHit contact, uint seed) => PlayImpact(contact, new ShotRandom(seed ^ 0xa511e9b3u));

        void PlayImpact(RaycastHit contact, ShotRandom rng)
        {
            if (!isActiveAndEnabled || !Impacts || !contact.collider) return;
            Vector3 normal = contact.normal.normalized;
            if (normal.sqrMagnitude < .5f) return;
            Quaternion basis = Quaternion.FromToRotation(Vector3.forward, normal);
            Color color = colors.Resolve(contact);
            for (int i = 0; i < Mathf.Clamp(Library.ImpactParticles, 1, 24); i++)
            {
                float angle = rng.Next() * Mathf.PI * 2;
                float z = Mathf.Lerp(.35f, 1, rng.Next()), radius = Mathf.Sqrt(1 - z * z);
                Vector3 direction = basis * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);
                Color varied = color * Mathf.Lerp(.8f, 1.15f, rng.Next()); varied.a = 1;
                Impacts.Emit(new ParticleSystem.EmitParams
                {
                    position = contact.point + normal * .012f,
                    velocity = direction * Library.ImpactSpeed * Mathf.Lerp(.4f, 1, rng.Next()),
                    rotation3D = new Vector3(rng.Next(), rng.Next(), rng.Next()) * 360,
                    startColor = varied, randomSeed = NextSeed(rng)
                }, 1);
            }
            ImpactsPlayed++;
        }

        public static void GetEjectionPose(WeaponAssetBinding binding, Vector3 muzzle, Quaternion rotation,
            out Vector3 position, out Vector3 outward, out Vector3 up)
        {
            if (binding && binding.EjectionPort)
            {
                position = binding.EjectionPort.position; outward = binding.EjectionPort.forward; up = binding.EjectionPort.up;
                return;
            }
            // Existing prefabs work immediately; a dedicated marker can be authored independently.
            Transform frame = binding ? binding.transform : null;
            outward = frame ? frame.right : rotation * Vector3.right;
            up = frame ? frame.up : rotation * Vector3.up;
            position = binding && binding.AimFrame ? binding.AimFrame.position + outward * .055f : muzzle - rotation * Vector3.forward * .25f;
        }

        static uint NextSeed(ShotRandom rng) => 1u + (uint)(rng.Next() * 16777214);
        public void Clear()
        {
            if (MuzzleFlash) MuzzleFlash.Clear();
            if (Casings) Casings.Clear();
            if (Impacts) Impacts.Clear();
            colors?.Dispose();
        }
        void OnEnable()
        {
            if (MuzzleFlash) MuzzleFlash.Play();
            if (Casings) Casings.Play();
            if (Impacts) Impacts.Play();
        }
        void OnDisable() { Clear(); }
        void OnDestroy() { Clear(); if (instance == this) instance = null; }
    }
}
