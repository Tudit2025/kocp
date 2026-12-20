// Copied into an isolated Unity project's Editor folder by record_armed_run.ps1.
// Calls the project's runtime animation and weapon solvers; never saves scene/assets.
using System;
using System.IO;
using System.Collections.Generic;
using Kocp.CharacterMotion;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Kocp.WeaponAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    public static class ArmedRunReviewCapture
    {
        sealed class FlatGround : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        [Serializable] sealed class Sample
        {
            public float time, speed, phase, torsoPitch, hipsY, headY, weaponPitch, gripError, primaryGripError, supportGripError;
            public bool leftPlanted, rightPlanted;
            public bool leftSupported, rightSupported;
            public Vector3 root, leftFoot, rightFoot, leftTarget, rightTarget, weaponCarryEuler;
            public Vector3 stock, stockTarget, weaponForward;
            public Vector3[] bones;
        }
        [Serializable] sealed class Report
        {
            public string unityVersion, scene, actor, weapon, captureMethod;
            public int simulationFps = 60, videoFps = 30, videoFrames = 300;
            public float runSpeed, acceleration, deceleration, legLength;
            public AnimationSettings settings;
            public string[] boneNames;
            public List<Sample> samples = new List<Sample>();
        }
        public static void Run()
        {
            try { Capture(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void Capture()
        {
            string output = Environment.GetEnvironmentVariable("KOCP_ARMED_RUN_OUTPUT");
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("KOCP_ARMED_RUN_OUTPUT missing");
            string[] views = { "side", "front", "three_quarter" };
            foreach (var view in views) Directory.CreateDirectory(Path.Combine(output, "frames", view));
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            var actor = GameObject.Find("Player");
            if (!actor) throw new InvalidOperationException("CharacterDemo Player missing");
            actor.transform.SetParent(null, true);
            actor.SetActive(true);
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) if (root != actor) root.SetActive(false);
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animation = actor.GetComponent<ProceduralAnimator>();
            var weapons = actor.GetComponent<GameWeaponController>();
            var motor = actor.GetComponent<CharacterMotor>();
            animation.AutomaticEvaluation = false; animation.StateSource = null;
            animation.Initialize(new FlatGround()); weapons.Initialize();
            int rifle = Array.FindIndex(weapons.Catalog.weapons, w => w.id == "hka");
            if (rifle < 0) throw new InvalidOperationException("HK416 missing");
            weapons.RequestEquip(rifle);
            // Serialized editor showcase weapons are not part of this equipped loadout.
            foreach (var preview in actor.GetComponentsInChildren<WeaponRig>(true))
                if (preview != animation.Weapon) preview.gameObject.SetActive(false);
            foreach (var preview in actor.GetComponentsInChildren<WeaponAssetBinding>(true))
                if (preview != weapons.Equipped) preview.gameObject.SetActive(false);
            var rendererInfo = new List<string>();
            foreach (var r in actor.GetComponentsInChildren<Renderer>())
            {
                string path=r.name; for(var p=r.transform.parent;p&&p!=actor.transform;p=p.parent) path=p.name+"/"+path;
                rendererInfo.Add(path+" active="+r.enabled+" position="+r.transform.position);
            }
            File.WriteAllLines(Path.Combine(output,"renderers.txt"),rendererInfo);
            if (weapons.Combatant) weapons.Combatant.ResetTarget();
            var report = new Report {
                unityVersion = Application.unityVersion, scene = "Assets/Scenes/CharacterDemo.unity",
                actor = actor.name, weapon = weapons.Catalog.weapons[rifle].displayName,
                captureMethod = "Deterministic runtime ProceduralAnimator.Evaluate + GameWeaponController.Tick, Unity Camera.Render, all active skins BakeMesh. Scripted flat-ground trajectory, not keyboard gameplay capture.",
                runSpeed = motor.RunSpeed, acceleration = motor.Acceleration, deceleration = motor.Deceleration,
                settings = animation.Profile.Settings, legLength = animation.Rig.CreateMetrics().LegLength,
                boneNames = Enum.GetNames(typeof(BoneId))
            };
            var skins = new List<SkinnedMeshRenderer>(); var meshes = new List<Mesh>();
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                var baked = new Mesh(); var obj = new GameObject("Review baked skin", typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(skin.transform, false);
                obj.GetComponent<MeshFilter>().sharedMesh = baked;
                obj.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                skins.Add(skin); meshes.Add(baked); skin.enabled = false;
            }
            var floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMaterial.color = new Color(.22f, .25f, .28f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.055f, 20); floor.transform.localScale = new Vector3(90, .1f, 90);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var gridMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")); gridMaterial.color = new Color(.36f,.40f,.43f);
            for (int i = -10; i <= 45; i++)
            {
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube); line.name = "1m ground grid";
                line.transform.position = new Vector3(0, -.003f, i); line.transform.localScale = new Vector3(90,.003f,.012f);
                line.GetComponent<Renderer>().sharedMaterial = gridMaterial;
                var cross = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cross.transform.position = new Vector3(i, -.003f, 20); cross.transform.localScale = new Vector3(.012f,.003f,90);
                cross.GetComponent<Renderer>().sharedMaterial = gridMaterial;
            }
            var light = new GameObject("ReviewLight").AddComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35,-35,0); light.intensity = 2;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f,.68f,.72f); RenderSettings.fog = false;
            var camera = new GameObject("ReviewCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.055f,.075f,.10f);
            camera.orthographic = true; camera.orthographicSize = 1.08f; camera.nearClipPlane = .05f; camera.farClipPlane = 100;
            var rt = new RenderTexture(560, 640, 24); rt.Create(); camera.targetTexture = rt;
            var image = new Texture2D(560,640,TextureFormat.RGB24,false);
            float speed = 0;
            const float dt = 1f/60;
            Vector3[] offsets = { new Vector3(5,.15f,0), new Vector3(0,.15f,5), new Vector3(3,1.8f,4) };
            for (int step = -120; step < 600; step++)
            {
                float t = step * dt;
                bool run = t >= 1 && t < 8;
                float targetSpeed = run ? motor.RunSpeed : 0;
                speed = Mathf.MoveTowards(speed,targetSpeed,(run?motor.Acceleration:motor.Deceleration)*dt);
                float yaw = t < 6 ? 0 : Mathf.Clamp01(t-6)*90;
                actor.transform.rotation = Quaternion.Euler(0,yaw,0);
                var velocity = actor.transform.forward * speed;
                actor.transform.position += velocity * dt;
                var input = new AnimationInput { Grounded=true, Weapon=1, Sprint=run?1:0,
                    Velocity=velocity, AimPoint=actor.transform.position+actor.transform.forward*10+Vector3.up*1.35f };
                weapons.SetCommand(false,false,run,input.AimPoint,false,speed>.05f); weapons.Tick(dt);
                var pose = animation.Evaluate(input,dt); weapons.ProcessFire();
                if (step < 0) continue;
                var rig = animation.Rig;
                Vector3 torso = PoseComposer.ChestRotation(pose)*Vector3.up;
                var sample = new Sample { time=t,speed=speed,phase=pose.GaitPhase,
                    torsoPitch=Mathf.Atan2(torso.z,torso.y)*Mathf.Rad2Deg,
                    hipsY=rig[BoneId.Hips].Transform.position.y,headY=rig[BoneId.Head].Transform.position.y,
                    weaponPitch=-Mathf.Asin(Mathf.Clamp((weapons.Equipped.transform.rotation*Vector3.forward).y,-1,1))*Mathf.Rad2Deg,
                    root=actor.transform.position, leftPlanted=pose.LeftFoot.Planted,rightPlanted=pose.RightFoot.Planted,
                    leftSupported=pose.LeftSupport>0,rightSupported=pose.RightSupport>0,
                    leftFoot=rig[BoneId.LeftFoot].Transform.position,rightFoot=rig[BoneId.RightFoot].Transform.position,
                    leftTarget=pose.LeftFoot.Position,rightTarget=pose.RightFoot.Position,weaponCarryEuler=pose.WeaponCarryEuler,
                    stock=actor.transform.InverseTransformPoint(weapons.Equipped.StockContact.position),
                    stockTarget=actor.transform.InverseTransformPoint(WeaponPoseModel.ShoulderContact(rig.Frame,rig.CreateMetrics(),pose)),
                    weaponForward=actor.transform.InverseTransformDirection(weapons.Equipped.transform.forward),
                    bones=new Vector3[(int)BoneId.Count] };
                foreach (BoneId b in Enum.GetValues(typeof(BoneId))) if (b != BoneId.Count && rig[b]?.Transform)
                    sample.bones[(int)b] = actor.transform.InverseTransformPoint(rig[b].Transform.position);
                foreach (var b in new[]{BoneId.LeftHand,BoneId.RightHand})
                {
                    var hand=rig[b]; var grip=hand.ModelPosition.x>0?weapons.Equipped.PrimaryGrip:weapons.Equipped.SupportGrip;
                    float error=Vector3.Distance(hand.Transform.position,grip.position);
                    if(hand.ModelPosition.x>0) sample.primaryGripError=error; else sample.supportGripError=error;
                    sample.gripError=Mathf.Max(sample.gripError,error);
                }
                report.samples.Add(sample);
                if (step%2!=0) continue;
                for (int k=0;k<skins.Count;k++) skins[k].BakeMesh(meshes[k]);
                var focus=actor.transform.position+Vector3.up*.88f;
                for (int view=0;view<views.Length;view++)
                {
                    camera.transform.position=focus+actor.transform.rotation*offsets[view]; camera.transform.LookAt(focus);
                    camera.Render(); if(step==0) camera.Render(); RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,560,640),0,0); image.Apply(); RenderTexture.active=null;
                    File.WriteAllBytes(Path.Combine(output,"frames",views[view],(step/2).ToString("D4")+".png"),image.EncodeToPNG());
                }
                if(step%60==0) Debug.Log("ARMED_RUN_FRAME "+step/2+"/300");
            }
            File.WriteAllText(Path.Combine(output,"capture-data.json"),JsonUtility.ToJson(report,true));
            Debug.Log("ARMED_RUN_CAPTURE_OK frames=300 samples=600 skins="+skins.Count);
        }
    }
}
