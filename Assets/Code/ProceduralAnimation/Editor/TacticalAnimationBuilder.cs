using Kocp.CharacterMotion;
using System;
using System.IO;
using Kocp.ProceduralAnimation.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.ProceduralAnimation.Editor
{
    public static class TacticalAnimationBuilder
    {
        public const string Output = "Assets/Game/ProceduralAnimation";
        public const string CharacterPath = Output + "/Prefabs/Prototype02_Tactical.prefab";
        public const string DemoPath = Output + "/Preview/TacticalAnimation_Demo.unity";
        const string Profiles = Output + "/Profiles";
        const string Materials = Output + "/Materials";
        const string Source = "Assets/Art/Characters/Prototype02/Prototype02.prefab";

        public static void BuildBatch()
        {
            try { Build(); ExportPoses(); MotionReviewExporter.Export(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        [MenuItem("Tools/KOCP/Animation/Build Tactical Animation Demo")]
        public static void Build()
        {
            foreach (string folder in new[] { Profiles, Materials, Output + "/Prefabs", Output + "/Preview" })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var profile = AssetDatabase.LoadAssetAtPath<AnimationProfile>(Profiles + "/TacticalProfile.asset");
            if (!profile) { profile = ScriptableObject.CreateInstance<AnimationProfile>(); AssetDatabase.CreateAsset(profile, Profiles + "/TacticalProfile.asset"); }
            if (profile.Settings.Details == null) profile.Settings.Details = new DetailSettings();
            EditorUtility.SetDirty(profile);
            InteractionProfile press = Interaction("Press", new Vector3(0, .04f, -.04f), new Vector3(0, 0, .025f));
            Interaction("Pull", new Vector3(0, .03f, -.04f), new Vector3(0, 0, -.12f));
            Interaction("Pickup", new Vector3(0, .09f, 0), new Vector3(0, .12f, -.03f));
            Material floor = Material("Floor", new Color(.15f, .19f, .21f));
            Material metal = Material("Weapon", new Color(.10f, .12f, .14f));
            Material orange = Material("Target", new Color(1, .38f, .09f));
            Material pale = Material("Markers", new Color(.36f, .48f, .51f));
            Material flash = Material("Flash", new Color(1, .88f, .18f));

            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (!source) throw new InvalidOperationException("Prototype02 prefab is missing.");
            GameObject actor = (GameObject)PrefabUtility.InstantiatePrefab(source);
            actor.name = "Prototype02_Tactical";
            var binding = actor.AddComponent<HumanoidRigBinding>(); binding.MapAndCapture();
            var ground = actor.AddComponent<PhysicsGroundProbe>(); ground.IgnoreRoot = actor.transform;
            var animation = actor.AddComponent<ProceduralAnimator>(); animation.Rig = binding; animation.Ground = ground; animation.Profile = profile;
            var weaponObject = new GameObject("ProceduralWeapon"); weaponObject.transform.SetParent(actor.transform, false);
            var weapon = weaponObject.AddComponent<WeaponRig>(); animation.Weapon = weapon;
            weapon.Visual = new GameObject("Visual"); weapon.Visual.transform.SetParent(weapon.transform, false);
            Block("Receiver", weapon.Visual.transform, new Vector3(0, 0, .14f), new Vector3(.065f, .075f, .34f), metal, false);
            Block("Stock", weapon.Visual.transform, new Vector3(0, -.012f, -.11f), new Vector3(.055f, .09f, .19f), metal, false);
            Block("Barrel", weapon.Visual.transform, new Vector3(0, .005f, .37f), new Vector3(.027f, .027f, .18f), metal, false);
            Block("Magazine", weapon.Visual.transform, new Vector3(0, -.09f, .12f), new Vector3(.045f, .13f, .065f), metal, false);
            WeaponGripData grips = WeaponGripData.Rifle;
            weapon.RightGrip = Marker("RightWrist", weapon.transform, grips.RightPosition, grips.RightRotation);
            weapon.LeftGrip = Marker("LeftWrist", weapon.transform, grips.LeftPosition, grips.LeftRotation);
            weapon.Muzzle = Marker("Muzzle", weapon.transform, new Vector3(0, .005f, .48f), Quaternion.identity);
            GameObject flashObject = Block("MuzzleFlash", weapon.Muzzle, Vector3.zero, new Vector3(.09f, .09f, .13f), flash, false);
            flashObject.SetActive(false);
            var effect = actor.AddComponent<MuzzleFlash>(); effect.Animation = animation; effect.Flash = flashObject;
            PrefabUtility.SaveAsPrefabAsset(actor, CharacterPath);
            UnityEngine.Object.DestroyImmediate(actor);
            GameObject tactical = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);

            Block("Ground", null, new Vector3(0, -.12f, 2), new Vector3(20, .24f, 18), floor, true);
            GameObject slope = Block("Slope_Test", null, new Vector3(5, .32f, -2), new Vector3(2, .3f, 3), pale, true);
            slope.transform.rotation = Quaternion.Euler(12, 0, 0);
            Block("Low_Ceiling", null, new Vector3(-4, 1.57f, -2), new Vector3(2.5f, .16f, 2), pale, true);
            Block("Console", null, new Vector3(0, .48f, .1f), new Vector3(.5f, .96f, .35f), metal, true);
            var button = Block("Interaction_Button", null, new Vector3(.17f, 1.16f, -.1f), new Vector3(.13f, .13f, .07f), orange, false);
            InteractionTarget target = button.AddComponent<InteractionTarget>();
            target.Profile = press;
            target.transform.rotation = Quaternion.Euler(0, -90, 0);
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera"; camera.transform.position = new Vector3(0, 12, -12);
            camera.transform.LookAt(new Vector3(0, .5f, 2)); camera.orthographic = true; camera.orthographicSize = 7.5f;
            camera.nearClipPlane = .1f; camera.farClipPlane = 60; camera.backgroundColor = new Color(.08f, .10f, .12f);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.gameObject.AddComponent<AudioListener>();
            var light = new GameObject("Sun").AddComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(45, -35, 0); light.intensity = 2; light.shadows = LightShadows.Soft;
            RenderSettings.ambientLight = new Color(.55f, .59f, .63f);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(tactical);
            player.name = "Player"; player.transform.position = new Vector3(0, .03f, -.62f);
            var capsule = player.AddComponent<CharacterController>(); capsule.height = 1.8f; capsule.radius = .22f;
            capsule.center = new Vector3(0, .9f, 0); capsule.skinWidth = .015f; capsule.stepOffset = .22f;
            var motor = player.AddComponent<CharacterMotor>();
            var input = player.AddComponent<TacticalDemoInput>(); input.Motor = motor; input.Animation = player.GetComponent<ProceduralAnimator>();
            input.Camera = camera; input.Targets = new[] { target }; input.Animation.StateSource = input;
            for (int i = 0; i < 6; i++)
            {
                GameObject example = (GameObject)PrefabUtility.InstantiatePrefab(tactical);
                example.name = "Example_" + (ShowcaseAction)i;
                example.transform.position = new Vector3(-5 + i * 2, 0, 2.3f);
                var showcase = example.AddComponent<ActionShowcase>(); showcase.Action = (ShowcaseAction)i;
                showcase.Animation = example.GetComponent<ProceduralAnimator>(); showcase.Camera = camera;
                showcase.Animation.VariationSeed = 17 + i * 31;
                showcase.Animation.StateSource = showcase;
                Block("Lane_" + i, null, new Vector3(-5 + i * 2, .002f, 3.9f), new Vector3(.025f, .004f, 3.6f), pale, false);
            }
            EditorSceneManager.SaveScene(scene, DemoPath); AssetDatabase.SaveAssets();
            Debug.Log("Tactical animation prefab and six-action demo built: " + DemoPath);
            if(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance/Player_Appearance.prefab"))
                EditorApplication.ExecuteMenuItem("Tools/KOCP/Character Demo/Build Unified Demo");
        }
        static Material Material(string name, Color color)
        {
            string path = Materials + "/M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .25f); EditorUtility.SetDirty(material); return material;
        }
        static InteractionProfile Interaction(string name, Vector3 approach, Vector3 contact)
        {
            string path = Profiles + "/Interaction_" + name + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<InteractionProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<InteractionProfile>(); profile.ApproachOffset = approach; profile.ContactOffset = contact;
                AssetDatabase.CreateAsset(profile, path);
            }
            return profile;
        }
        static Transform Marker(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            Transform t = new GameObject(name).transform; t.SetParent(parent, false); t.SetLocalPositionAndRotation(position, rotation); return t;
        }
        static GameObject Block(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        sealed class FlatGround : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact hit)
            { hit = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        [Serializable] sealed class PoseExport { public string name; public Vector3[] vertices; public int[] triangles; public Vector3[] joints; public Vector3 weaponPosition; public Quaternion weaponRotation; public float maximumFootError, maximumHandError; }
        [Serializable] sealed class Exports { public PoseExport[] poses; }
        static void ExportPoses()
        {
            var data = new Exports { poses = new PoseExport[6] };
            for (int action = 0; action < 6; action++)
            {
                GameObject actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath));
                var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.Initialize(new FlatGround());
                float speed = action == 0 ? 1.25f : action == 1 ? 2.8f : action == 4 ? .65f : 0;
                float footError = 0, handError = 0;
                for (int step = 0; step < 81; step++)
                {
                    actor.transform.position += Vector3.forward * speed / 60;
                    if (action == 2 && step % 8 == 0) animation.Fire();
                    if (action == 5 && step == 60) animation.BeginInteraction(new InteractionRequest(HandSide.Left,
                        new Pose(new Vector3(.22f, 1.18f, .36f), Quaternion.Euler(0, -90, 0))));
                    CharacterPose pose = animation.Evaluate(new AnimationInput { Velocity = Vector3.forward * speed, Grounded = true,
                        Crouch = action == 3 || action == 4 ? 1 : 0, Sprint = action == 1 ? 1 : 0, Aim = action == 2 ? 1 : 0,
                        Weapon = action == 5 ? 0 : 1, AimPoint = actor.transform.position + new Vector3(0, 1.25f, 10) }, 1f / 60);
                    if (step > 20)
                    {
                        footError = Mathf.Max(footError, Vector3.Distance(animation.Rig[BoneId.LeftFoot].Transform.position, pose.LeftFoot.Position),
                            Vector3.Distance(animation.Rig[BoneId.RightFoot].Transform.position, pose.RightFoot.Position));
                        handError = Mathf.Max(handError, Vector3.Distance(animation.Rig[BoneId.LeftHand].Transform.position, pose.LeftHand.Position),
                            Vector3.Distance(animation.Rig[BoneId.RightHand].Transform.position, pose.RightHand.Position));
                    }
                }
                var renderer = actor.GetComponentInChildren<SkinnedMeshRenderer>(); var baked = new Mesh(); renderer.BakeMesh(baked);
                Vector3[] vertices = baked.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = actor.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertices[i]));
                Vector3[] joints = new Vector3[(int)BoneId.Count];
                for (int i = 0; i < joints.Length; i++) joints[i] = actor.transform.InverseTransformPoint(animation.Rig.Bones[i].Transform.position);
                data.poses[action] = new PoseExport { name = ((ShowcaseAction)action).ToString(), vertices = vertices, triangles = baked.triangles, joints = joints,
                    weaponPosition = actor.transform.InverseTransformPoint(animation.CurrentPose.WeaponPose.position), weaponRotation = animation.CurrentPose.WeaponPose.rotation,
                    maximumFootError = footError, maximumHandError = handError };
                UnityEngine.Object.DestroyImmediate(baked); UnityEngine.Object.DestroyImmediate(actor);
            }
            string export = Path.GetFullPath("../../../TacticalAnimation"); Directory.CreateDirectory(export);
            File.WriteAllText(Path.Combine(export, "PoseReview.json"), JsonUtility.ToJson(data));
        }
    }
}
