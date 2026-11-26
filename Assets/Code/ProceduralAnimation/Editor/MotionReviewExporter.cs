using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Kocp.ProceduralAnimation.Editor
{
    /// <summary>Samples the actual pose writer and BakeMesh, not a separate preview animation implementation.</summary>
    public static class MotionReviewExporter
    {
        sealed class FlatGround : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        [Serializable] sealed class Frame
        {
            public int[] vertices;
            public Vector3 weaponPosition;
            public Quaternion weaponRotation;
            public bool weaponVisible;
        }
        [Serializable] sealed class Clip { public string name; public Frame[] frames; }
        [Serializable] sealed class Review { public int fps = 12; public int[] triangles; public Clip[] clips; }
        [MenuItem("Tools/KOCP/Animation/Export Dynamic Pose Review")]
        public static void Export()
        {
            string[] names = { "Walk / free arms", "Run / free arms", "Start and stop", "Look / head leads",
                "Carry - aim - fire", "Crouch and rise", "Crouch movement", "Prepare - reach - return" };
            var review = new Review { clips = new Clip[names.Length] };
            for (int action = 0; action < names.Length; action++)
            {
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TacticalAnimationBuilder.CharacterPath));
                var baked = new Mesh();
                try
                {
                    var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false;
                    animation.VariationSeed = action * 31; animation.Initialize(new FlatGround());
                    var renderer = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                    var clip = new Clip { name = names[action], frames = new Frame[48] }; review.clips[action] = clip;
                    for (int step = -60; step < 240; step++)
                    {
                        float t = Mathf.Max(0, step / 60f);
                        float speed = action == 0 ? 1.25f : action == 1 ? 2.8f : action == 6 ? .65f : 0;
                        if (action == 4 && t < 1.1f) speed = t < .8f ? 1.8f : Mathf.SmoothStep(1.8f, 0, (t - .8f) / .3f);
                        if (action == 2) speed = t < .5f ? 0 : t < .9f ? Mathf.SmoothStep(0, 1.8f, (t - .5f) / .4f) :
                            t < 1.8f ? 1.8f : t < 2.2f ? Mathf.SmoothStep(1.8f, 0, (t - 1.8f) / .4f) : 0;
                        if (step < 0) speed = 0;
                        actor.transform.position += Vector3.forward * speed / 60;
                        var input = new AnimationInput { Grounded = true, Velocity = Vector3.forward * speed,
                            Sprint = action == 1 || (action == 4 && t < 1) ? 1 : 0,
                            Crouch = action == 6 || (action == 5 && t > .6f && t < 2.7f) ? 1 : 0,
                            Weapon = action == 4 || action == 5 || action == 6 ? 1 : 0,
                            Aim = action == 4 && t > 1 ? 1 : 0,
                            AimPoint = actor.transform.position + new Vector3(Mathf.Sin(t) * 2, 1.35f, 10),
                            LookWeight = action == 3 ? 1 : 0,
                            LookPoint = actor.transform.position + Quaternion.Euler(0, Mathf.Sin(t * 1.6f) * 65, 0) * Vector3.forward * 6 + Vector3.up * 1.5f };
                        if (action == 4 && step > 90 && step < 200 && step % 12 == 0) animation.Fire();
                        if (action == 7 && (step == 35 || step == 155))
                            animation.BeginInteraction(new InteractionRequest(HandSide.Left,
                                new Pose(actor.transform.position + new Vector3(.25f, 1.18f, .37f), Quaternion.Euler(0, -90, 0)), .35f, .45f, .35f, .12f)
                            { ContactOffset = new Vector3(0, 0, -.04f) });
                        animation.Evaluate(input, 1f / 60);
                        if (step < 0 || step % 5 != 0) continue;
                        renderer.BakeMesh(baked);
                        Vector3[] vertices = baked.vertices; int[] packed = new int[vertices.Length * 3];
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            Vector3 p = actor.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertices[i]));
                            packed[i * 3] = Mathf.RoundToInt(p.x * 10000); packed[i * 3 + 1] = Mathf.RoundToInt(p.y * 10000); packed[i * 3 + 2] = Mathf.RoundToInt(p.z * 10000);
                        }
                        if (review.triangles == null) review.triangles = baked.triangles;
                        clip.frames[step / 5] = new Frame { vertices = packed, weaponVisible = animation.CurrentPose.WeaponVisible,
                            weaponPosition = actor.transform.InverseTransformPoint(animation.CurrentPose.WeaponPose.position),
                            weaponRotation = Quaternion.Inverse(actor.transform.rotation) * animation.CurrentPose.WeaponPose.rotation };
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(baked); UnityEngine.Object.DestroyImmediate(actor); }
            }
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string workspace = project.EndsWith("UnityProject", StringComparison.OrdinalIgnoreCase) ? Path.GetFullPath(Path.Combine(project, "../../../..")) : project;
            string output = Path.Combine(workspace, "Tools/TacticalAnimation/MotionReview.json.gz"); Directory.CreateDirectory(Path.GetDirectoryName(output));
            using (var stream = File.Create(output))
            using (var gzip = new GZipStream(stream, System.IO.Compression.CompressionLevel.Optimal))
            using (var writer = new StreamWriter(gzip, new UTF8Encoding(false))) writer.Write(JsonUtility.ToJson(review));
            Debug.Log("Exported 8 motion reviews: " + output);
        }
    }
}
