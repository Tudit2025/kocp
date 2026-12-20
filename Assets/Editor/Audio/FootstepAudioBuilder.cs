using System;
using System.IO;
using System.Linq;
using Kocp.Audio;
using Kocp.Audio.Footsteps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Audio.Editor
{
    public static class FootstepAudioBuilder
    {
        public const string Output = "Assets/Audio/Footsteps";
        public const string ResourcesPath = Output + "/Resources/Audio/Footsteps";
        [MenuItem("Tools/KOCP/Audio/Build Footstep Assets")]
        static void BuildMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }
        public static void BuildBatch()
        {
            try { Build(); Debug.Log("FOOTSTEP_AUDIO_BUILD_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void Build()
        {
            Directory.CreateDirectory(ResourcesPath); Directory.CreateDirectory(Output + "/Cues"); AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<FootstepSoundSet>(ResourcesPath + "/DefaultFootsteps.asset");
            bool first = !set;
            if (first) { set = ScriptableObject.CreateInstance<FootstepSoundSet>(); AssetDatabase.CreateAsset(set, ResourcesPath + "/DefaultFootsteps.asset"); }
            var entries = new FootstepSoundSet.SurfaceSounds[3];
            string[] surfaces = { "concrete", "grass", "wood" };
            for (int i = 0; i < surfaces.Length; i++)
            {
                entries[i].Surface = (FootstepSurfaceKind)i;
                foreach (string gait in new[] { "walk", "run" })
                {
                    string path = Output + "/Cues/" + gait + "_" + surfaces[i] + ".asset";
                    var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
                    bool newCue = !cue;
                    if (newCue) { cue = ScriptableObject.CreateInstance<SoundCue>(); AssetDatabase.CreateAsset(cue, path); }
                    cue.Clips = Enumerable.Range(1, 5).Select(n => ImportClip($"{Output}/Clips/{gait}_{surfaces[i]}_{n:00}.wav")).ToArray();
                    if (newCue) { cue.GainDb = -2; cue.MinDistance = 2; cue.MaxDistance = gait == "run" ? 22 : 15; cue.Priority = 110; cue.Cooldown = .075f; }
                    if (!cue.IsValid) throw new InvalidOperationException("Missing or invalid footstep samples: " + path);
                    EditorUtility.SetDirty(cue);
                    if (gait == "walk") entries[i].Walk = cue; else entries[i].Run = cue;
                }
            }
            // Preserve authored mappings and tuning on rebuild; refresh generated cue sample references only.
            if (first || set.Surfaces == null || set.Surfaces.Length == 0) set.Surfaces = entries;
            EditorUtility.SetDirty(set); BakeParkSurfaceMap(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }
        static void BakeParkSurfaceMap()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var paving = GameObject.Find("PathPaving");
            if (!paving) throw new InvalidOperationException("Park paving is missing.");
            string path = ResourcesPath + "/ParkSurfaceMap.asset";
            var map = AssetDatabase.LoadAssetAtPath<FootstepSurfaceMap>(path);
            if (!map) { map = ScriptableObject.CreateInstance<FootstepSurfaceMap>(); AssetDatabase.CreateAsset(map, path); }
            map.Origin = new Vector2(-38, -32); map.CellSize = .2f; map.Width = 380; map.Height = 320;
            map.Cells = Enumerable.Repeat((byte)FootstepSurfaceKind.Grass, map.Width * map.Height).ToArray();
            int triangles = 0;
            foreach (var filter in paving.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh; if (!mesh) continue;
                var v = mesh.vertices.Select(p => filter.transform.TransformPoint(p)).Select(p => new Vector2(p.x, p.z)).ToArray();
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector2 a = v[indices[i]], b = v[indices[i + 1]], c = v[indices[i + 2]];
                    Vector2 lo = Vector2.Min(a, Vector2.Min(b, c)), hi = Vector2.Max(a, Vector2.Max(b, c));
                    int x0 = Mathf.Clamp(Mathf.FloorToInt((lo.x - map.Origin.x) / map.CellSize), 0, map.Width - 1);
                    int z0 = Mathf.Clamp(Mathf.FloorToInt((lo.y - map.Origin.y) / map.CellSize), 0, map.Height - 1);
                    int x1 = Mathf.Clamp(Mathf.FloorToInt((hi.x - map.Origin.x) / map.CellSize), 0, map.Width - 1);
                    int z1 = Mathf.Clamp(Mathf.FloorToInt((hi.y - map.Origin.y) / map.CellSize), 0, map.Height - 1);
                    if (Mathf.Abs(Cross(b - a, c - a)) < .000001f) continue;
                    for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                    {
                        var p = map.Origin + new Vector2(x + .5f, z + .5f) * map.CellSize;
                        float u = Cross(b - a, p - a), w = Cross(c - b, p - b), t = Cross(a - c, p - c);
                        if ((u >= -.00001f && w >= -.00001f && t >= -.00001f) || (u <= .00001f && w <= .00001f && t <= .00001f))
                            map.Cells[z * map.Width + x] = (byte)FootstepSurfaceKind.Concrete;
                    }
                    triangles++;
                }
            }
            if (triangles == 0 || !map.Cells.Contains((byte)FootstepSurfaceKind.Concrete)) throw new InvalidOperationException("Empty park surface bake.");
            EditorUtility.SetDirty(map);
        }
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static AudioClip ImportClip(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (!importer) throw new InvalidOperationException("Missing footstep file: " + path);
            importer.forceToMono = true; importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad; settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate; settings.sampleRateOverride = 48000; settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            var serialized = new SerializedObject(importer); serialized.FindProperty("m_Normalize").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo(); importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
