using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.Appearance;
using Kocp.ProceduralAnimation;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    // Narrow production entry: preserve all other weapon assets and all existing gunplay tuning.
    public static class GalilArmAssetBuilder
    {
        const string Art = "Assets/Art/Weapons";
        const string Game = "Assets/Game/Weapons";
        const string Icon = "Assets/Resources/CombatHud/Weapons/gali.png";
        const string Review = "output/GalilARMReview";
        [Serializable] sealed class PoseError { public string pose; public float error; }
        [Serializable] sealed class Hold { public string id; public float handError; public Vector3 primary, support, stock; public PoseError[] poses; }
        [Serializable] sealed class Report { public string status; public int definitions; public float maximumHandError, maximumPoseError; public Hold[] weapons; }
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact hit)
            { hit = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        public static void BuildBatch()
        {
            try { Build(); Debug.Log("GALIL_ARM_OK"); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        [MenuItem("Tools/KOCP/Weapons/Rebuild Galil ARM")]
        public static void Build()
        {
            Directory.CreateDirectory(Review);
            WeaponLibraryBuilder.BuildSelected("gali");
            CaptureIcon();
            AssetDatabase.ImportAsset(Icon, ImportAssetOptions.ForceSynchronousImport);
            var d = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(Game + "/Definitions/WD_gali.asset");
            if (!d) throw new InvalidOperationException("Missing existing gali definition");
            d.displayName = "Galil ARM";
            d.visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Prefabs/W_gali.prefab");
            d.animationProfile = d.visualPrefab.GetComponent<WeaponAssetBinding>().profile;
            d.capacity = 50; d.initialReserve = 150;
            d.hudIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
            d.shotAudio = AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>("Assets/Audio/Weapons/Profiles/WA_Rifle556.asset");
            d.Validate(); EditorUtility.SetDirty(d); AssetDatabase.SaveAssets();
            string csv = Game + "/IntegrationCatalog.csv";
            if (File.Exists(csv)) File.WriteAllLines(csv, File.ReadAllLines(csv).Select(line => line.StartsWith("gali,") ?
                $"gali,{d.capacity},{d.initialReserve},{d.fireMode},{d.secondsPerShot},{d.pellets},{d.damage}" : line));
            ReviewEquipped(d);
            AssetDatabase.SaveAssets();
        }
        static void CaptureIcon()
        {
            var old = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = Kocp.SceneManagement.Editor.PreviewScenes.Create();
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Prefabs/W_gali.prefab"));
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
                var b = WeaponLibraryBuilder.BoundsOf(go);
                var c = new GameObject("Galil icon").AddComponent<Camera>();
                c.orthographic = true; c.aspect = 2; c.clearFlags = CameraClearFlags.SolidColor;
                c.nearClipPlane = .01f; c.farClipPlane = 10; c.cullingMask = 1 << 31;
                c.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                c.orthographicSize = Mathf.Max(b.extents.y, b.extents.z / 2) * 1.15f;
                c.transform.position = b.center + Vector3.right * 4; c.transform.LookAt(b.center);
                Directory.CreateDirectory(Path.GetDirectoryName(Icon));
                Slot23WeaponBuilder.Render(c, Icon, 512, 256, true);
            }
            finally { EditorSceneManager.CloseScene(scene, true); if (old.IsValid() && old.isLoaded) UnityEngine.SceneManagement.SceneManager.SetActiveScene(old); }
        }
        static float HandError(ProceduralAnimator a) => Mathf.Max(
            Vector3.Distance(a.Rig[BoneId.LeftHand].Transform.position, a.CurrentPose.LeftHand.Position),
            Vector3.Distance(a.Rig[BoneId.RightHand].Transform.position, a.CurrentPose.RightHand.Position));
        static void ReviewEquipped(WeaponDefinition definition)
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"));
                actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var appearance = actor.GetComponent<CharacterAppearance>(); appearance.Apply(appearance.Catalog.defaults);
                var a = actor.GetComponent<ProceduralAnimator>(); var w = actor.GetComponent<GameWeaponController>();
                a.AutomaticEvaluation = false; a.StateSource = null; a.Initialize(new Ground()); w.Initialize();
                w.RequestEquip(Array.FindIndex(w.Catalog.weapons, d => d.id == "gali")); w.Tick(5);
                if (w.State.Definition != definition) throw new InvalidOperationException("Catalog did not equip the replaced asset");
                var skin = appearance.Target; var baked = new Mesh();
                var body = new GameObject("Baked pose", typeof(MeshFilter), typeof(MeshRenderer)); body.transform.SetParent(skin.transform, false);
                body.GetComponent<MeshFilter>().sharedMesh = baked; body.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials; skin.enabled = false;
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.65f, .68f, .72f);
                var light = new GameObject("Key").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f; light.transform.rotation = Quaternion.Euler(35, -35, 0);
                var c = new GameObject("Equipped review").AddComponent<Camera>(); c.orthographic = true; c.orthographicSize = .9f;
                c.clearFlags = CameraClearFlags.SolidColor; c.nearClipPlane = .01f;
                c.transform.position = new Vector3(2.3f, 1.7f, 2.1f); c.transform.LookAt(new Vector3(0, 1.12f, .2f));
                void Capture(string name) { skin.BakeMesh(baked); baked.RecalculateBounds(); body.GetComponent<MeshRenderer>().ResetBounds(); Slot23WeaponBuilder.Render(c, Review + "/" + name + ".png", 1000, 1000, false); }
                var input = new AnimationInput { Grounded = true, Weapon = 1, AimPoint = new Vector3(0, 1.35f, 10) };
                var errors = new List<PoseError>(); var hold = new Hold { id = "gali" };
                foreach (string pose in new[] { "Ready", "Aim", "Walk", "Sprint", "CrouchAim", "CrouchReady" })
                {
                    input.Aim = pose == "Aim" || pose == "CrouchAim" ? 1 : 0;
                    input.Crouch = pose.StartsWith("Crouch") ? 1 : 0; input.Sprint = pose == "Sprint" ? 1 : 0;
                    input.Velocity = pose == "Walk" ? Vector3.forward * 1.25f : pose == "Sprint" ? Vector3.forward * 4 : Vector3.zero;
                    for (int i = 0; i < 150; i++) { w.SetCommand(false, false, false, input.AimPoint, input.Aim > 0); w.Tick(1f / 60); a.Evaluate(input, 1f / 60); }
                    errors.Add(new PoseError { pose = pose, error = HandError(a) });
                    if (pose == "Aim")
                    {
                        bool left = a.Rig[BoneId.LeftUpperArm].ModelPosition.x < a.Rig[BoneId.RightUpperArm].ModelPosition.x;
                        hold.primary = a.Rig[left ? BoneId.RightHand : BoneId.LeftHand].Transform.position;
                        hold.support = a.Rig[left ? BoneId.LeftHand : BoneId.RightHand].Transform.position;
                        hold.stock = w.Equipped.StockContact.position;
                        hold.handError = Mathf.Max(Vector3.Distance(hold.primary, w.Equipped.PrimaryGrip.position), Vector3.Distance(hold.support, w.Equipped.SupportGrip.position));
                    }
                    Capture(pose);
                }
                input.Aim = input.Crouch = input.Sprint = 0; input.Velocity = Vector3.zero;
                for (int i = 0; i < 120; i++) { w.Tick(1f / 60); a.Evaluate(input, 1f / 60); }
                for (int shot = 0; w.State.Rounds > 0; shot++) if (!w.State.TryFire(200 + shot * 2, true)) throw new Exception("Empty magazine setup failed");
                int reserve = w.State.Reserve; w.RequestReload(); float worst = 0; var captures = new HashSet<string>();
                for (int i = 0; i < 1800 && w.IsReloading; i++)
                {
                    w.Tick(1f / 60); a.Evaluate(input, 1f / 60); worst = Mathf.Max(worst, HandError(a));
                    var stage = w.Reload.Stage;
                    if (stage != null && w.Reload.Progress > .7f && captures.Add(stage.name)) Capture("Reload_" + stage.name);
                }
                if (w.IsReloading || w.State.Rounds != 50 || w.State.Reserve != reserve - 50 || !w.State.MechanismReady) throw new Exception("ARM reload did not conserve ammunition");
                errors.Add(new PoseError { pose = "EmptyReload", error = worst }); hold.poses = errors.ToArray();
                if (hold.handError > .04f || errors.Any(e => e.error > .04f)) throw new Exception("ARM wrist error exceeds 4 cm");
                File.WriteAllText(Review + "/Equipped.json", JsonUtility.ToJson(hold, true));
                string reportPath = Game + "/IntegrationReport.json";
                var report = JsonUtility.FromJson<Report>(File.ReadAllText(reportPath));
                report.weapons = report.weapons.Select(h => h.id == "gali" ? hold : h).ToArray();
                report.maximumHandError = report.weapons.Max(h => h.handError); report.maximumPoseError = report.weapons.SelectMany(h => h.poses).Max(p => p.error);
                report.status = report.maximumHandError <= .04f && report.maximumPoseError <= .04f ? "PASS" : "NEEDS_HAND_CALIBRATION";
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
                Object.DestroyImmediate(baked);
                Debug.Log("GALIL_ARM_REVIEW_OK maxError=" + errors.Max(e => e.error) + " rounds=" + w.State.Rounds);
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }
    }
}
