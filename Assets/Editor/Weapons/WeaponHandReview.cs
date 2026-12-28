using System;
using System.Collections.Generic;
using System.IO;
using Kocp.Appearance;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Kocp.SceneReview.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    public static class WeaponHandReview
    {
        [Serializable] sealed class Sample { public string weapon, pose; public bool hasStock; public float torsoYaw, stockGap, leftGripError, rightGripError, stockBodyRight, primaryArmBindX, rightShoulderDistance, leftShoulderDistance; }
        [Serializable] sealed class Report { public string primary = "Anatomical Right", support = "Anatomical Left", shoulder = "Anatomical Right", basis = "+Z forward, +Y up, +X character right; front view: right shoulder appears on image left"; public Sample[] samples; }
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }
        public static void ExportBatch()
        {
            try { Export(); Debug.Log("WEAPON_HAND_REVIEW_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void RefreshParkPoseBatch()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ParkPrototype03Builder.ScenePath);
                ParkPrototype03Builder.RefreshAppearancePreviews(true);
                AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
                Debug.Log("WEAPON_HAND_PARK_PREVIEW_OK"); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void Export()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string output = Environment.GetEnvironmentVariable("KOCP_HAND_REVIEW_OUTPUT") ?? "Tools/TacticalAnimation";
            Directory.CreateDirectory(output);
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"));
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var appearance = actor.GetComponent<CharacterAppearance>(); appearance.Apply(appearance.Catalog.defaults);
            var animation = actor.GetComponent<ProceduralAnimator>(); var weapons = actor.GetComponent<GameWeaponController>();
            animation.AutomaticEvaluation = false; animation.StateSource = null; animation.Initialize(new Ground()); weapons.Initialize();
            var skin = appearance.Target; var baked = new Mesh();
            var body = new GameObject("Baked actual pose", typeof(MeshFilter), typeof(MeshRenderer)); body.transform.SetParent(skin.transform, false);
            body.GetComponent<MeshFilter>().sharedMesh = baked; body.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials; skin.enabled = false;
            var light = new GameObject("Key").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f; light.transform.rotation = Quaternion.Euler(35, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.65f, .68f, .72f);
            var camera = new GameObject("Review").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = .77f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .18f);
            const int width = 480, height = 540;
            var rt = new RenderTexture(width, height, 24); rt.Create(); camera.targetTexture = rt;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false); var sheet = new Texture2D(width * 3, height * 2, TextureFormat.RGB24, false);
            var samples = new List<Sample>(); bool previousAsync = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var previousTarget = RenderTexture.active;
            bool sweep = Array.IndexOf(Environment.GetCommandLineArgs(), "-handCalibrationSweep") >= 0;
            try
            {
                for (int weapon = 0; weapon < weapons.Catalog.weapons.Length; weapon++)
                {
                    weapons.RequestEquip(weapon); weapons.Tick(5);
                    float originalYaw = weapons.Equipped.profile.aimingTorsoYaw;
                    foreach (float yaw in sweep ? new[] { -30f, -15f, 0f, 15f, 30f } : new[] { originalYaw })
                    {
                    weapons.Equipped.profile.aimingTorsoYaw = yaw;
                    for (int mode = 0; mode < 5; mode++)
                    {
                        animation.ResetSimulation(); actor.transform.position = Vector3.zero;
                        var input = new AnimationInput { Grounded = true, Weapon = 1, Aim = mode >= 3 ? 1 : 0, Crouch = mode == 1 || mode == 4 ? 1 : 0,
                            Velocity = mode == 2 ? Vector3.forward * 1.25f : Vector3.zero };
                        for (int step = 0; step < 150; step++)
                        {
                            actor.transform.position += input.Velocity / 60;
                            input.AimPoint = actor.transform.position + new Vector3(0, 1.35f, 10);
                            weapons.SetCommand(false, false, false, input.AimPoint, input.Aim > 0); weapons.Tick(1f / 60); animation.Evaluate(input, 1f / 60);
                        }
                        var rig = animation.Rig;
                        // Independent geometric review: never infer anatomy from Left/Right slot names.
                        bool leftSlotIsAnatomicalLeft = rig[BoneId.LeftUpperArm].ModelPosition.x < rig[BoneId.RightUpperArm].ModelPosition.x;
                        var anatomicalLeft = rig[leftSlotIsAnatomicalLeft ? BoneId.LeftHand : BoneId.RightHand];
                        var anatomicalRight = rig[leftSlotIsAnatomicalLeft ? BoneId.RightHand : BoneId.LeftHand];
                        var leftShoulder = rig[leftSlotIsAnatomicalLeft ? BoneId.LeftUpperArm : BoneId.RightUpperArm];
                        var rightShoulder = rig[leftSlotIsAnatomicalLeft ? BoneId.RightUpperArm : BoneId.LeftUpperArm];
                        samples.Add(new Sample { weapon = weapons.State.Definition.id, pose = new[] { "Ready", "CrouchReady", "Walk", "Aim", "CrouchAim" }[mode],
                            torsoYaw = yaw,
                            hasStock = weapons.Equipped.StockContact != null,
                            stockGap = weapons.Equipped.StockContact ? Vector3.Distance(weapons.Equipped.StockContact.position, WeaponPoseModel.ShoulderContact(rig.Frame, rig.CreateMetrics(), animation.CurrentPose)) : 0,
                            leftGripError = Vector3.Distance(anatomicalLeft.Transform.position, weapons.Equipped.SupportGrip.position),
                            rightGripError = Vector3.Distance(anatomicalRight.Transform.position, weapons.Equipped.PrimaryGrip.position),
                            primaryArmBindX = rightShoulder.ModelPosition.x,
                            stockBodyRight = weapons.Equipped.StockContact ? actor.transform.InverseTransformPoint(weapons.Equipped.StockContact.position).x : 0,
                            rightShoulderDistance = weapons.Equipped.StockContact ? Vector3.Distance(weapons.Equipped.StockContact.position, rightShoulder.Transform.position) : 0,
                            leftShoulderDistance = weapons.Equipped.StockContact ? Vector3.Distance(weapons.Equipped.StockContact.position, leftShoulder.Transform.position) : 0 });
                        if (sweep || weapon != 0 || (mode != 0 && mode != 3 && mode != 4)) continue;
                        int column = mode == 0 ? 0 : mode == 3 ? 1 : 2;
                        skin.BakeMesh(baked); baked.RecalculateBounds(); body.GetComponent<MeshRenderer>().ResetBounds();
                        for (int side = 0; side < 2; side++)
                        {
                            Vector3 focus = actor.transform.position + Vector3.up * (mode == 4 ? .82f : 1.13f);
                            camera.transform.position = focus + (side == 0 ? new Vector3(0, .12f, 3) : new Vector3(0, .12f, -3)); camera.transform.LookAt(focus);
                            camera.Render(); camera.Render(); RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                            sheet.SetPixels(column * width, (1 - side) * height, width, height, image.GetPixels());
                        }
                    }
                    }
                    weapons.Equipped.profile.aimingTorsoYaw = originalYaw;
                }
                if (!sweep) { sheet.Apply(); File.WriteAllBytes(Path.Combine(output,"RightShoulderReview.png"), sheet.EncodeToPNG()); }
                File.WriteAllText(Path.Combine(output,(sweep ? "RightTriggerCalibration" : "RightShoulderReview") + ".json"), JsonUtility.ToJson(new Report { samples = samples.ToArray() }, true) + "\n");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = previousAsync; RenderTexture.active = previousTarget; camera.targetTexture = null;
                rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(image); Object.DestroyImmediate(sheet); Object.DestroyImmediate(baked); Object.DestroyImmediate(actor);
            }
        }
    }
}
