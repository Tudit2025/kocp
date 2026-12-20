using Kocp.Audio;
using UnityEngine;

namespace Kocp.Combat.Presentation
{
    // Scene-owned, bounded world-space emitters; one pair for all combatants.
    [DisallowMultipleComponent]
    public sealed class DamageFeedbackWorld : MonoBehaviour
    {
        public const string ResourcePath = "Combat/DamageFeedback";
        public DamageFeedbackLibrary Library;
        public ParticleSystem BodyParticles { get; private set; }
        public ParticleSystem ArmorParticles { get; private set; }
        public int ImpactsPlayed { get; private set; }

        public static DamageFeedbackWorld AttachScene(GameObject owner, ISoundPlayer sounds, DamageableTarget player, GameObject actorsRoot = null)
        {
            var world = owner.GetComponent<DamageFeedbackWorld>();
            if (!world) world = owner.AddComponent<DamageFeedbackWorld>();
            world.Initialize();
            foreach (var root in actorsRoot ? new[] { actorsRoot } : owner.scene.GetRootGameObjects())
            foreach (var target in root.GetComponentsInChildren<DamageableTarget>(true))
                world.Attach(target, sounds, target == player);
            return world;
        }
        public DamageFeedbackEmitter Attach(DamageableTarget target, ISoundPlayer sounds, bool localPlayer = false)
        {
            var emitter = target.GetComponent<DamageFeedbackEmitter>();
            if (!emitter) emitter = target.gameObject.AddComponent<DamageFeedbackEmitter>();
            emitter.Target = target; emitter.Configure(this, sounds, localPlayer);
            return emitter;
        }
        void Awake() => Initialize();
        public void Initialize()
        {
            if (!Library) Library = Resources.Load<DamageFeedbackLibrary>(ResourcePath);
            if (!Library) return;
            if (!BodyParticles && Library.BodyParticles) BodyParticles = Create(Library.BodyParticles);
            if (!ArmorParticles && Library.ArmorParticles) ArmorParticles = Create(Library.ArmorParticles);
        }
        ParticleSystem Create(ParticleSystem prefab)
        {
            var particles = Instantiate(prefab, transform);
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var emission = particles.emission; emission.enabled = false;
            var main = particles.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            particles.Play(); return particles;
        }
        public void PlayImpact(TargetHit hit, Vector3 point)
        {
            if (!isActiveAndEnabled || !Library || hit.Periodic || !float.IsFinite(point.sqrMagnitude)) return;
            if (hit.HealthDamage <= 0 && hit.ArmorDamage <= 0) return;
            Vector3 direction = float.IsFinite(hit.Direction.sqrMagnitude) && hit.Direction.sqrMagnitude > .0001f
                ? -hit.Direction.normalized : Vector3.up;
            if (hit.HealthDamage > 0) Emit(BodyParticles, point, direction, Library.BodyCount, 1.6f);
            if (hit.ArmorDamage > 0) Emit(ArmorParticles, point, direction, Library.ArmorCount, 2.8f);
            ImpactsPlayed++;
        }
        static void Emit(ParticleSystem system, Vector3 point, Vector3 normal, int count, float speed)
        {
            if (!system) return;
            // Local PRNG avoids changing gameplay's UnityEngine.Random stream.
            uint seed = (uint)(Time.frameCount + system.particleCount * 31 + 1);
            for (int i = 0; i < Mathf.Clamp(count, 1, 24); i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float angle = (seed & 65535) / 65535f * Mathf.PI * 2;
                float spread = .25f + ((seed >> 16) & 255) / 255f * .65f;
                var velocity = Quaternion.FromToRotation(Vector3.forward, normal) *
                    new Vector3(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread, .6f);
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * .025f, velocity = velocity * speed,
                    rotation3D = new Vector3(angle * Mathf.Rad2Deg, 0, angle * 90), randomSeed = seed == 0 ? 1u : seed
                }, 1);
            }
        }
        void OnEnable() { if (BodyParticles) BodyParticles.Play(); if (ArmorParticles) ArmorParticles.Play(); }
        void OnDisable()
        {
            if (BodyParticles) BodyParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (ArmorParticles) ArmorParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
