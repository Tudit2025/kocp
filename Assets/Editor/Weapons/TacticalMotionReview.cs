using Kocp.Combat;
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    // Renders the game actor and real runtime pipeline; no independent preview pose implementation.
    public static class TacticalMotionReview
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        [Serializable] sealed class Metrics
        {
            public string[] clips = { "Ready", "Walk", "Strafe", "Run", "Fire", "Hit", "Kneel", "Reload", "Backward", "Reverse", "Turn", "CrouchMove" };
            public int fps = 12, frames = 48;
            public float maximumRunTrail, maximumWristBend, maximumStockGap, maximumGripError;
            public float readyTorsoLeanDegrees, readyHipDropMeters;
            public float runningStepsPerSecond, runningFlightFraction, readyFootStaggerMeters, movingFootWidthMeters;
            public float maximumLegReachRatio, maximumMovingFootTrailRatio;
            public float maximumFootBalanceDifferenceDegrees;
            public int footBalanceComparisonFrame;
            public float gaitSpeedMultiplier, visualRecoilMultiplier;
            public float peakWeaponRecoilMeters, peakWeaponRecoilDegrees, peakTorsoRecoilDegrees;
            public float baselineWeaponRecoilMeters, baselineWeaponRecoilDegrees, baselineTorsoRecoilDegrees;
            public int renderedCharacterTriangles;
        }
        public static void ExportBatch()
        {
            try { Export(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        [MenuItem("Tools/KOCP/Animation/Review Tactical Fixes")]
        public static void Export()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try { ExportFrames(); }
            finally { if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(previous); }
        }
        static void ExportFrames()
        {
            var report = new Metrics(); string output = "Tools/TacticalAnimation/.review-work/frames";
            int runSamples = 0, flightSamples = 0;
            float previousRunPhase = 0, runCycles = 0;
            var strafeRoll = new float[report.frames];
            Directory.CreateDirectory(output);
            for (int review = 0; review <= report.clips.Length + 1; review++)
            {
                bool balanceBaseline = review == report.clips.Length;
                bool recoilBaseline = review == report.clips.Length + 1;
                int action = balanceBaseline ? 2 : recoilBaseline ? 4 : review;
                Quaternion fireRest = Quaternion.identity;
                EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
                var actor = GameObject.Find("Player");
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) if (root != actor) root.SetActive(false);
                var animation = actor.GetComponent<ProceduralAnimator>(); var weapons = actor.GetComponent<GameWeaponController>();
                AnimationProfile comparisonProfile = null;
                if (balanceBaseline || recoilBaseline)
                {
                    comparisonProfile = Object.Instantiate(animation.Profile);
                    if (balanceBaseline) comparisonProfile.Settings.Details.FootBalanceWeight = 0;
                    if (recoilBaseline) comparisonProfile.Settings.VisualRecoilMultiplier = 1;
                    animation.Profile = comparisonProfile;
                }
                animation.AutomaticEvaluation = false; animation.StateSource = null; animation.Initialize(new Ground()); weapons.Initialize();
                actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (weapons.Combatant) weapons.Combatant.ResetTarget();
                // Edit-mode Camera.Render can reuse skinning matrices from the first frame.
                // Bake the actual runtime bones for every sample, then render that mesh.
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                if (action == 0)
                {
                    report.gaitSpeedMultiplier = animation.Profile.Settings.GaitSpeedMultiplier;
                    report.visualRecoilMultiplier = animation.Profile.Settings.VisualRecoilMultiplier;
                    report.renderedCharacterTriangles = skin.sharedMesh.triangles.Length / 3;
                }
                var baked = new Mesh();
                var bakedObject = new GameObject("CurrentPoseMesh", typeof(MeshFilter), typeof(MeshRenderer));
                bakedObject.transform.SetParent(skin.transform, false);
                bakedObject.GetComponent<MeshFilter>().sharedMesh = baked;
                bakedObject.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                skin.enabled = false;
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name = "ReviewGround";
                ground.transform.position = new Vector3(0, -.07f, 0); ground.transform.localScale = new Vector3(100, .1f, 100);
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit")); material.color = new Color(.19f, .24f, .26f);
                ground.GetComponent<Renderer>().sharedMaterial = material;
                var light = new GameObject("ReviewLight").AddComponent<Light>(); light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(40, -35, 0); light.intensity = 1.8f;
                RenderSettings.ambientLight = new Color(.65f, .68f, .72f);
                var camera = new GameObject("ReviewCamera").AddComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.07f, .10f, .13f); camera.orthographic = true; camera.orthographicSize = 1.15f;
                camera.nearClipPlane = .1f; camera.farClipPlane = 50;
                var render = new RenderTexture(360, 480, 24); render.Create(); camera.targetTexture = render;
                var image = new Texture2D(360, 480, TextureFormat.RGB24, false);
                string folder = Path.Combine(output, balanceBaseline ? "BalanceBefore" : recoilBaseline ? "RecoilBefore" : report.clips[action]); Directory.CreateDirectory(folder);
                try
                {
                    for (int step = -120; step < 240; step++)
                    {
                        bool active = step >= 0;
                        if (action == 10 && active) actor.transform.rotation = Quaternion.Euler(0, step * 140f / 60, 0);
                        Vector3 velocity = !active ? Vector3.zero : action == 1 ? Vector3.forward * 1.25f : action == 2 ? Vector3.right * 1.1f :
                            action == 3 ? Vector3.forward * 2.8f : action == 8 ? Vector3.back * 1.25f :
                            action == 9 ? Vector3.forward * (step / 60 % 2 == 0 ? 2.8f : -2.8f) :
                            action == 10 ? actor.transform.forward * 2.8f : action == 11 ? Vector3.forward * .65f : Vector3.zero;
                        actor.transform.position += velocity / 60;
                        var input = new AnimationInput { Grounded = true, Weapon = 1, Velocity = velocity,
                            SuppressDetails = action == 4,
                            Crouch = action == 6 || action == 11 ? 1 : 0, Sprint = (action == 3 || action == 9 || action == 10) && active ? 1 : 0,
                            AimPoint = actor.transform.position + actor.transform.forward * 10 + Vector3.up * 1.35f };
                        bool fire = (action == 4 && step >= 24 && step < 120 && step % 12 == 0) || (action == 7 && step == -30);
                        weapons.SetCommand(fire, fire, input.Sprint > .5f, input.AimPoint); weapons.Tick(1f / 60);
                        if (action == 5 && (step == 24 || step == 120))
                            weapons.Combatant.ApplyHit(step == 24 ? HitZone.UpperChest : HitZone.Head, 35, 0, step == 24 ? Vector3.back : Vector3.right);
                        if (action == 7 && step == 10) weapons.RequestReload();
                        var pose = animation.Evaluate(input, 1f / 60); weapons.ProcessFire();
                        if (!active) continue;
                        if (action == 4)
                        {
                            if (step == 0) fireRest = PoseComposer.ChestRotation(pose);
                            float torso = Quaternion.Angle(fireRest, PoseComposer.ChestRotation(pose));
                            if (recoilBaseline)
                            {
                                report.baselineWeaponRecoilMeters = Mathf.Max(report.baselineWeaponRecoilMeters, pose.WeaponRecoilPosition.magnitude);
                                report.baselineWeaponRecoilDegrees = Mathf.Max(report.baselineWeaponRecoilDegrees, pose.WeaponRecoilEuler.magnitude);
                                report.baselineTorsoRecoilDegrees = Mathf.Max(report.baselineTorsoRecoilDegrees, torso);
                            }
                            else
                            {
                                report.peakWeaponRecoilMeters = Mathf.Max(report.peakWeaponRecoilMeters, pose.WeaponRecoilPosition.magnitude);
                                report.peakWeaponRecoilDegrees = Mathf.Max(report.peakWeaponRecoilDegrees, pose.WeaponRecoilEuler.magnitude);
                                report.peakTorsoRecoilDegrees = Mathf.Max(report.peakTorsoRecoilDegrees, torso);
                            }
                        }
                        var m = animation.Rig.CreateMetrics();
                        if (action == 0 && step == 0)
                        {
                            report.readyTorsoLeanDegrees = Vector3.Angle(Vector3.up, PoseComposer.ChestRotation(pose) * Vector3.up);
                            report.readyHipDropMeters = -pose.HipsOffset.y;
                            report.readyFootStaggerMeters = Mathf.Abs(pose.LeftFoot.Position.z - pose.RightFoot.Position.z);
                        }
                        if (action == 3)
                        {
                            if (step > 60)
                            {
                                report.maximumRunTrail = Mathf.Max(report.maximumRunTrail,
                                    (actor.transform.position.z - Mathf.Min(pose.LeftFoot.Position.z, pose.RightFoot.Position.z)) / m.LegLength);
                                runSamples++;
                                if (!pose.LeftFoot.Planted && !pose.RightFoot.Planted) flightSamples++;
                                runCycles += Mathf.Repeat(pose.GaitPhase - previousRunPhase, 1);
                                report.movingFootWidthMeters = Mathf.Abs(pose.LeftFoot.Position.x - pose.RightFoot.Position.x);
                            }
                            previousRunPhase = pose.GaitPhase;
                        }
                        if (action < 3 || action == 6) report.maximumStockGap = Mathf.Max(report.maximumStockGap,
                            Vector3.Distance(weapons.Equipped.StockContact.position, WeaponPoseModel.ShoulderContact(animation.Rig.Frame, m, pose)));
                        foreach (bool left in new[] { true, false })
                        {
                            Vector3 hip = animation.Rig[left ? BoneId.LeftUpperLeg : BoneId.RightUpperLeg].Transform.position;
                            Vector3 ankle = left ? pose.LeftFoot.Position : pose.RightFoot.Position;
                            float legLength = left ? m.LeftLegLength : m.RightLegLength;
                            report.maximumLegReachRatio = Mathf.Max(report.maximumLegReachRatio, Vector3.Distance(hip, ankle) / legLength);
                            if (velocity.sqrMagnitude > .01f && pose.KneelWeight == 0)
                                report.maximumMovingFootTrailRatio = Mathf.Max(report.maximumMovingFootTrailRatio,
                                    Vector3.Dot(hip - ankle, velocity.normalized) / legLength);
                            var hand = animation.Rig[left ? BoneId.LeftHand : BoneId.RightHand]; var lower = animation.Rig[left ? BoneId.LeftLowerArm : BoneId.RightLowerArm];
                            Vector3 fingers = hand.Transform.rotation * Quaternion.Inverse(hand.ModelRotation) * (hand.ModelPosition - lower.ModelPosition).normalized;
                            report.maximumWristBend = Mathf.Max(report.maximumWristBend, Vector3.Angle(fingers, hand.Transform.position - lower.Transform.position));
                            if (action < 3 || action == 6) report.maximumGripError = Mathf.Max(report.maximumGripError,
                                Vector3.Distance(hand.Transform.position, hand.ModelPosition.x > 0 ? weapons.Equipped.PrimaryGrip.position : weapons.Equipped.SupportGrip.position));
                        }
                        if (step % 5 != 0) continue;
                        if (action == 2)
                        {
                            Vector3 torsoUp = PoseComposer.ChestRotation(pose) * Vector3.up;
                            float roll = Mathf.Atan2(-torsoUp.x, torsoUp.y) * Mathf.Rad2Deg;
                            if (!balanceBaseline) strafeRoll[step / 5] = roll;
                            else
                            {
                                float difference = Mathf.Abs(Mathf.DeltaAngle(roll, strafeRoll[step / 5]));
                                if (difference > report.maximumFootBalanceDifferenceDegrees)
                                { report.maximumFootBalanceDifferenceDegrees = difference; report.footBalanceComparisonFrame = step / 5; }
                            }
                        }
                        skin.BakeMesh(baked);
                        Vector3 focus = actor.transform.position + Vector3.up * .9f;
                        camera.transform.position = focus + new Vector3(3, 1.2f, 4); camera.transform.LookAt(focus);
                        camera.Render(); camera.Render(); RenderTexture.active = render;
                        image.ReadPixels(new Rect(0, 0, 360, 480), 0, 0); image.Apply(); RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(folder, (step / 5).ToString("D3") + ".png"), image.EncodeToPNG());
                    }
                }
                finally
                {
                    camera.targetTexture = null; RenderTexture.active = null; render.Release();
                    Object.DestroyImmediate(render); Object.DestroyImmediate(image); Object.DestroyImmediate(material); Object.DestroyImmediate(baked);
                    if (comparisonProfile) Object.DestroyImmediate(comparisonProfile);
                }
            }
            report.runningStepsPerSecond = runCycles * 2 * 60 / runSamples;
            report.runningFlightFraction = (float)flightSamples / runSamples;
            ExportHands();
            File.WriteAllText("Tools/TacticalAnimation/TacticalFixesValidation.json", JsonUtility.ToJson(report, true));
            Debug.Log("TACTICAL_REVIEW_COMPLETE " + JsonUtility.ToJson(report));
        }
        static void ExportHands()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Prototype03/Prototype03.prefab"));
            var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            var wrist = Array.Find(skin.bones, t => t.name == "Hand_L");
            var elbow = Array.Find(skin.bones, t => t.name == "LowerArm_L");
            Vector3 forward = (wrist.position - elbow.position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            var baked = new Mesh();
            var body = new GameObject("HandPreview", typeof(MeshFilter), typeof(MeshRenderer));
            body.transform.SetParent(skin.transform, false);
            body.GetComponent<MeshFilter>().sharedMesh = baked; body.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials; skin.enabled = false;
            var light = new GameObject("HandLight").AddComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(45, -35, 0); light.intensity = 1.8f;
            RenderSettings.ambientLight = new Color(.7f, .72f, .75f);
            var camera = new GameObject("HandCamera").AddComponent<Camera>(); camera.orthographic = true;
            camera.orthographicSize = .14f; camera.nearClipPlane = .01f; camera.farClipPlane = 5;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .10f, .13f);
            Vector3 focus = wrist.position + forward * .085f - Vector3.up * .025f;
            camera.transform.position = focus + side * .4f - Vector3.up * .1f; camera.transform.LookAt(focus);
            var render = new RenderTexture(360, 300, 24); render.Create(); camera.targetTexture = render;
            var image = new Texture2D(360, 300, TextureFormat.RGB24, false);
            try
            {
                // A fresh edit-mode skin needs a render before its bind-pose matrices are available.
                // Warm up, then bake again for the recorded open-hand frame.
                skin.BakeMesh(baked); camera.Render();
                foreach (int curl in new[] { 0, 55, 100 })
                {
                    skin.SetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex(HandShapeChannels.LeftCurl), curl); skin.BakeMesh(baked);
                    camera.Render(); camera.Render(); RenderTexture.active = render; image.ReadPixels(new Rect(0, 0, 360, 300), 0, 0); image.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes("Tools/TacticalAnimation/.review-work/HandCurl" + curl + ".png", image.EncodeToPNG());
                }
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = null; render.Release();
                Object.DestroyImmediate(render); Object.DestroyImmediate(image); Object.DestroyImmediate(baked);
            }
        }
    }
}
