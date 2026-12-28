using System;
using System.Collections.Generic;
using System.IO;
using Kocp.Appearance;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    public static class ShoulderReloadReview
    {
        [Serializable] sealed class Sample
        {
            public string weapon, phase;
            public float progress, stockRight, stockForward, skinClearance, primaryError, magazineError, supportReachError;
            public bool skinHit, hasStock, magazineInstalled;
            public Vector3 rightWrist, rightElbow, rightShoulder;
        }
        [Serializable] sealed class Report { public List<Sample> samples = new List<Sample>(); }
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact hit) { hit = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }
        public static void ExportBatch()
        {
            try { Export(); Debug.Log("SHOULDER_RELOAD_REVIEW_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void Export()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string output = Environment.GetEnvironmentVariable("KOCP_HAND_REVIEW_OUTPUT") ?? "output/ShoulderReload";
            Directory.CreateDirectory(output);
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"));
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var appearance = actor.GetComponent<CharacterAppearance>(); appearance.Apply(appearance.Catalog.defaults);
            var a = actor.GetComponent<ProceduralAnimator>(); var w = actor.GetComponent<GameWeaponController>();
            a.AutomaticEvaluation = false; a.StateSource = null; a.Initialize(new Ground()); w.Initialize();
            var rig = a.Rig; bool rightInLeft = rig[BoneId.LeftUpperArm].ModelPosition.x > rig[BoneId.RightUpperArm].ModelPosition.x;
            var rightShoulder = rig[rightInLeft ? BoneId.LeftUpperArm : BoneId.RightUpperArm].Transform;
            var rightHand = rig[rightInLeft ? BoneId.LeftHand : BoneId.RightHand].Transform;
            var leftHand = rig[rightInLeft ? BoneId.RightHand : BoneId.LeftHand].Transform;
            var skin = appearance.Target; var mesh = new Mesh();
            var body = new GameObject("Baked skin", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider)); body.transform.SetParent(skin.transform, false);
            body.GetComponent<MeshFilter>().sharedMesh = mesh; body.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials; skin.enabled = false;
            var collider = body.GetComponent<MeshCollider>();
            var light = new GameObject("Key").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.4f; light.transform.rotation = Quaternion.Euler(35, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.65f, .68f, .72f);
            var camera = new GameObject("Review").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = .66f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .18f); camera.nearClipPlane = .01f;
            var report = new Report();
            void Bake() { skin.BakeMesh(mesh); mesh.RecalculateBounds(); body.GetComponent<MeshRenderer>().ResetBounds(); collider.sharedMesh = null; collider.sharedMesh = mesh; Physics.SyncTransforms(); }
            void Capture(string name)
            {
                Bake(); var focus = new Vector3(0, 1.23f, .12f);
                var directions = new[] { new Vector3(0, .08f, 3), new Vector3(0, .08f, -3), new Vector3(3, .08f, 0) };
                for (int view = 0; view < directions.Length; view++)
                { camera.transform.position = focus + directions[view]; camera.transform.LookAt(focus); Slot23WeaponBuilder.Render(camera, Path.Combine(output, name + "_" + new[] { "Front", "Back", "Right" }[view] + ".png"), 700, 700, false); }
            }
            void Record(string phase, float progress, bool surface)
            {
                var binding = w.Equipped; var sample = new Sample { weapon = w.State.Definition.id, phase = phase, progress = progress, hasStock = binding.StockContact,
                    primaryError = Vector3.Distance(rightHand.position, binding.PrimaryGrip.position), magazineInstalled = w.State.MagazineInstalled,
                    magazineError = binding.MagazineGrip ? Vector3.Distance(leftHand.position, binding.MagazineGrip.position) : 0 };
                sample.supportReachError=Vector3.Distance(leftHand.position,rightInLeft?a.CurrentPose.RightHand.Position:a.CurrentPose.LeftHand.Position);
                sample.rightWrist=rightHand.position;
                sample.rightElbow=rig[rightInLeft?BoneId.LeftLowerArm:BoneId.RightLowerArm].Transform.position;
                sample.rightShoulder=rightShoulder.position;
                if (binding.StockContact)
                {
                    Quaternion chest = rig.Frame.Rotation * PoseComposer.ChestRotation(a.CurrentPose);
                    Vector3 stock = binding.StockContact.position, forward = chest * Vector3.forward;
                    sample.stockRight = Vector3.Dot(stock - rig[BoneId.Chest].Transform.position, chest * Vector3.right);
                    sample.stockForward = Vector3.Dot(stock - rightShoulder.position, forward);
                    if (surface)
                    {
                        // Probe only the local pocket; a long ray hits the raised forearm first.
                        Bake(); sample.skinHit = collider.Raycast(new Ray(stock + forward * .13f, -forward), out var hit, .26f);
                        if (sample.skinHit) sample.skinClearance = Vector3.Dot(stock - hit.point, forward);
                    }
                }
                report.samples.Add(sample);
            }
            for (int index = 0; index < w.Catalog.weapons.Length; index++)
            {
                w.RequestEquip(index); w.Tick(5); a.ResetSimulation(); var id = w.State.Definition.id;
                bool pictures = id == "gali" || id == "hka" || id == "repeater";
                var input = new AnimationInput { Grounded = true, Weapon = 1, Aim = 1, AimPoint = new Vector3(0, 1.35f, 10) };
                void Step() { w.SetCommand(false, false, false, input.AimPoint, input.Aim > 0); w.Tick(1f / 60); a.Evaluate(input, 1f / 60); }
                for (int f = 0; f < 150; f++) Step(); Record("Aim", 1, true); if (pictures) Capture(id + "_Aim");
                for (int shot = 0; w.State.Rounds > 0; shot++) { w.State.CompleteCycle(); if (!w.State.TryFire(100 + shot * 2, true)) throw new Exception("Could not empty " + id); }
                w.State.CompleteCycle();
                if (!w.RequestReload()) throw new Exception("Could not reload " + id);
                var captured = new HashSet<string>();
                for (int f = 0; f < 1800 && w.IsReloading; f++)
                {
                    Step(); string phase = w.Reload.Stage?.name ?? "Finished"; float progress = w.Reload.Progress;
                    bool snapshot = progress >= .65f && captured.Add(phase);
                    Record(phase, progress, snapshot);
                    if (pictures && snapshot) Capture(id + "_" + phase);
                }
                for (int f = 0; f < 90; f++) Step(); Record("Recovered", 1, true);
                if(id=="hka")
                {
                    input.Aim=0;input.Sprint=1;input.Velocity=Vector3.forward*4.2f;
                    for(int f=0;f<300;f++){Step();if(f>=120)Record("Sprint",a.CurrentPose.GaitPhase,false);}
                    Capture(id+"_Sprint");
                }
            }
            File.WriteAllText(Path.Combine(output, "ShoulderReload.json"), JsonUtility.ToJson(report, true));
            Object.DestroyImmediate(mesh);
        }
    }
}
