// Editor-only measurement utility, copied into the disposable review project.
// The FBX is never added to the runtime project or used by its animation solver.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    public static class RifleRunReferenceCapture
    {
        [Serializable] sealed class Frame
        {
            public float time;
            public Vector3[] positions;
            public Quaternion[] rotations;
        }
        [Serializable] sealed class Report
        {
            public string source, clip;
            public float duration, frameRate;
            public string[] names;
            public int[] parents;
            public Vector3[] rest;
            public Frame[] frames;
        }
        public static void Run()
        {
            try
            {
                const string path = "Assets/Editor/Weapons/Rifle Run.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
                var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var bones = actor.GetComponentsInChildren<Transform>();
                var report = new Report {
                    source = "Docs/Rifle Run.fbx", clip = clip.name, duration = clip.length, frameRate = clip.frameRate,
                    names = bones.Select(b => b.name).ToArray(),
                    parents = bones.Select(b => Array.IndexOf(bones, b.parent)).ToArray(),
                    rest = bones.Select(b => actor.transform.InverseTransformPoint(b.position)).ToArray(),
                    frames = new Frame[Mathf.RoundToInt(clip.length * 120) + 1]
                };
                for (int i = 0; i < report.frames.Length; i++)
                {
                    float t = Mathf.Min(i / 120f, clip.length);
                    clip.SampleAnimation(actor, t);
                    report.frames[i] = new Frame { time = t,
                        positions = bones.Select(b => actor.transform.InverseTransformPoint(b.position)).ToArray(),
                        rotations = bones.Select(b => Quaternion.Inverse(actor.transform.rotation) * b.rotation).ToArray() };
                }
                string output = Environment.GetEnvironmentVariable("KOCP_ARMED_RUN_OUTPUT");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "reference.json"), JsonUtility.ToJson(report, true));
                Object.DestroyImmediate(actor);
                Debug.Log("RIFLE_REFERENCE_OK length=" + clip.length + " bones=" + bones.Length);
                ArmedRunReviewCapture.Run();
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
