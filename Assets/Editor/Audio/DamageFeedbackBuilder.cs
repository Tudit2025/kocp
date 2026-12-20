using System;
using System.IO;
using System.Linq;
using Kocp.Audio;
using Kocp.Combat.Presentation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Audio.Editor
{
    public static class DamageFeedbackBuilder
    {
        public const string Root = "Assets/Game/DamageFeedback";
        [MenuItem("Tools/KOCP/Combat/Build Damage Feedback")]
        public static void Build()
        {
            Directory.CreateDirectory(Root + "/Resources/Combat");
            Directory.CreateDirectory(Root + "/Cues");
            Directory.CreateDirectory(Root + "/Prefabs");
            AssetDatabase.Refresh();
            string path = Root + "/Resources/Combat/DamageFeedback.asset";
            var library = AssetDatabase.LoadAssetAtPath<DamageFeedbackLibrary>(path);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<DamageFeedbackLibrary>();
                library.BodyParticles = Particles("PS_BodyHit", false);
                library.ArmorParticles = Particles("PS_ArmorHit", true);
                library.BodyHit = Cue("BodyHit", "body", false);
                library.ArmorHit = Cue("ArmorHit", "metal", false);
                library.PlayerHurt = Cue("PlayerHurt", "body", true);
                library.PlayerArmorHit = Cue("PlayerArmorHit", "metal", true);
                library.PlayerPeriodicHurt = Cue("PlayerPeriodicHurt", "body", true, .65f);
                AssetDatabase.CreateAsset(library, path);
            }
            if (!library.BodyParticles || !library.ArmorParticles ||
                new[] { library.BodyHit, library.ArmorHit, library.PlayerHurt, library.PlayerArmorHit, library.PlayerPeriodicHurt }
                    .Any(cue => !cue || !cue.IsValid))
                throw new InvalidOperationException("Damage feedback has missing particles or sound clips.");
            AssetDatabase.SaveAssets();
            Debug.Log("DAMAGE_FEEDBACK_BUILD_OK");
        }
        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static SoundCue Cue(string name, string material, bool localPlayer, float cooldown = .09f)
        {
            string path = Root + "/Cues/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
            if (existing) return existing;
            var cue = ScriptableObject.CreateInstance<SoundCue>();
            cue.Clips = Enumerable.Range(1, 3).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>(
                $"Assets/Audio/Gameplay/Impacts/hit_{material}_{i:00}.wav")).ToArray();
            cue.SpatialBlend = localPlayer ? 0 : 1;
            cue.Priority = localPlayer ? 32 : 100;
            cue.MinDistance = 2; cue.MaxDistance = 22;
            cue.GainDb = localPlayer ? 0 : -3; cue.PitchVariation = .035f; cue.Cooldown = cooldown;
            if (!cue.IsValid) throw new InvalidOperationException("Missing impact samples: " + material);
            AssetDatabase.CreateAsset(cue, path); return cue;
        }
        static ParticleSystem Particles(string name, bool armor)
        {
            string path = Root + "/Prefabs/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing.GetComponent<ParticleSystem>();
            // Reuse the project's low-poly debris mesh/material, with independent authored hit tuning.
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/WeaponParticles/Prefabs/PS_SurfaceImpact.prefab");
            if (!source) throw new InvalidOperationException("Missing source impact particle prefab.");
            var obj = Object.Instantiate(source); obj.name = name;
            try
            {
                var ps = obj.GetComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false; main.loop = false; main.duration = .5f; main.maxParticles = 384;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                main.startLifetime = armor ? new ParticleSystem.MinMaxCurve(.12f, .26f) : new ParticleSystem.MinMaxCurve(.22f, .42f);
                main.startSize = armor ? new ParticleSystem.MinMaxCurve(.018f, .04f) : new ParticleSystem.MinMaxCurve(.045f, .085f);
                main.startSpeed = armor ? 2.8f : 1.6f; main.gravityModifier = armor ? .35f : .65f;
                main.startColor = armor ? new ParticleSystem.MinMaxGradient(new Color(1, .55f, .16f), new Color(1, .94f, .65f)) :
                    new ParticleSystem.MinMaxGradient(new Color(.42f, .025f, .02f), new Color(.8f, .12f, .06f));
                var collision = ps.collision; collision.enabled = false;
                var emission = ps.emission; emission.enabled = true; emission.rateOverTime = 0;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)(armor ? 7 : 9)) });
                var size = ps.sizeOverLifetime; size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .1f));
                return PrefabUtility.SaveAsPrefabAsset(obj, path).GetComponent<ParticleSystem>();
            }
            finally { Object.DestroyImmediate(obj); }
        }
    }
}
