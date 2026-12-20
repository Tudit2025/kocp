using System;
using System.Collections.Generic;
using System.IO;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kocp.Weapons.Editor
{
    public static class Slot23ReviewCapture
    {
        [Serializable] sealed class Metric {public string id,pose;public float primaryError,supportError;}
        [Serializable] sealed class Fit {public string id,pose;public int slot,samples;public float minimumGap;}
        [Serializable] sealed class Report {public List<Metric> entries=new List<Metric>();public List<Fit> backFits=new List<Fit>();}
        public static void Run()
        {
            try{Capture();Debug.Log("SLOT23_CAPTURE_OK");EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Capture()
        {
            string destination=Environment.GetEnvironmentVariable("KOCP_SLOT23_REVIEW")??"Assets/Art/Weapons/Preview/Slot23/Actions";Directory.CreateDirectory(destination);
            var scene=Kocp.SceneManagement.Editor.PreviewScenes.Create();SceneManager.SetActiveScene(scene);
            try
            {
                RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.8f,.84f,.9f);RenderSettings.ambientEquatorColor=new Color(.5f,.52f,.55f);RenderSettings.ambientGroundColor=new Color(.3f,.32f,.35f);
                foreach(var x in new[]{new Vector4(30,-50,0,1.3f),new Vector4(35,130,0,.8f)}){var light=new GameObject("Studio light").AddComponent<Light>();light.type=LightType.Directional;light.cullingMask=1<<31;light.intensity=x.w;light.transform.rotation=Quaternion.Euler(x.x,x.y,x.z);}
                var camera=new GameObject("Action camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=1.05f;camera.nearClipPlane=.01f;camera.farClipPlane=30;camera.clearFlags=CameraClearFlags.SolidColor;camera.cullingMask=1<<31;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                var actor=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Kocp.Appearance.Editor.AppearanceBuilder.PlayerPath));actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var appearance=actor.GetComponent<Kocp.Appearance.CharacterAppearance>();if(appearance)appearance.Apply(appearance.Selection);
                var animation=actor.GetComponent<ProceduralAnimator>();animation.StateSource=null;animation.AutomaticEvaluation=false;
                var weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();var carry=actor.GetComponent<WeaponBackCarry>();
                var metrics=animation.Rig.CreateMetrics();var primary=WeaponHandRoles.PrimaryFor(metrics)==HandSide.Left?BoneId.LeftHand:BoneId.RightHand;var support=primary==BoneId.LeftHand?BoneId.RightHand:BoneId.LeftHand;
                var report=new Report();var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,AimPoint=new Vector3(0,1.45f,15)};
                void Step(int count){for(int f=0;f<count;f++){weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}carry.Refresh();}
                void Shot(string id,string pose,Vector3 direction,bool measure=false)
                {
                    foreach(var t in actor.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                    bool back=pose.StartsWith("back");camera.orthographicSize=back?.78f:1.05f;
                    Vector3 at=new Vector3(0,back?1.18f:.92f,0);camera.transform.SetPositionAndRotation(at+direction.normalized*4,Quaternion.LookRotation(-direction.normalized,Vector3.up));
                    // A synchronous wardrobe swap can leave the GPU skinning buffer from
                    // the prior outfit. Bake the evaluated pose for this editor-only shot.
                    Mesh baked=null;GameObject body=null;bool wasEnabled=appearance&&appearance.Target.enabled;
                    try
                    {
                        if(appearance)
                        {
                            baked=new Mesh();appearance.Target.BakeMesh(baked);
                            body=new GameObject("Posed review body",typeof(MeshFilter),typeof(MeshRenderer));body.layer=31;
                            body.transform.SetParent(appearance.Target.transform,false);
                            body.GetComponent<MeshFilter>().sharedMesh=baked;body.GetComponent<MeshRenderer>().sharedMaterials=appearance.Target.sharedMaterials;
                            appearance.Target.enabled=false;
                            if(back&&pose!="back")
                            {
                                var surface=body.AddComponent<MeshCollider>();surface.sharedMesh=baked;Physics.SyncTransforms();
                                var chest=animation.Rig[BoneId.Chest];var frame=chest.Transform.rotation*Quaternion.Inverse(chest.ModelRotation);
                                foreach(int slot in new[]{0,2})
                                {
                                    var fit=new Fit{id=id,pose=pose,slot=slot,minimumGap=10};var visual=carry.VisualAt(slot);
                                    foreach(var filter in visual.GetComponentsInChildren<MeshFilter>())foreach(var v in filter.sharedMesh.vertices)
                                    {
                                        Vector3 point=filter.transform.TransformPoint(v),local=Quaternion.Inverse(frame)*(point-chest.Transform.position);
                                        if(local.y<-.30f||local.y>.16f||Mathf.Abs(local.x)>.24f)continue;
                                        var directionToBody=frame*Vector3.forward;
                                        if(!surface.Raycast(new Ray(point-directionToBody*2,directionToBody),out var hit,4))continue;
                                        fit.samples++;fit.minimumGap=Mathf.Min(fit.minimumGap,Vector3.Dot(hit.point-point,directionToBody));
                                    }
                                    report.backFits.Add(fit);
                                }
                            }
                        }
                        Slot23WeaponBuilder.Render(camera,Path.Combine(destination,id+"_"+pose+".png"),900,900,false);
                    }
                    finally
                    {
                        if(appearance)appearance.Target.enabled=wasEnabled;
                        if(body)UnityEngine.Object.DestroyImmediate(body);if(baked)UnityEngine.Object.DestroyImmediate(baked);
                    }
                    if(measure)report.entries.Add(new Metric{id=id,pose=pose,primaryError=Vector3.Distance(animation.Rig[primary].Transform.position,weapons.Equipped.PrimaryGrip.position),supportError=Vector3.Distance(animation.Rig[support].Transform.position,weapons.Equipped.SupportGrip.position)});
                }
                foreach(string id in Slot23WeaponBuilder.Ids)
                {
                    input.Aim=1;input.Sprint=input.Crouch=0;input.Velocity=Vector3.zero;
                    weapons.RequestEquip(Array.FindIndex(weapons.Catalog.weapons,d=>d.id==id));Step(55);
                    Shot(id,"aim",new Vector3(1,.1f,1.4f),true);
                    input.Aim=0;input.Sprint=1;input.Velocity=Vector3.forward*4;Step(65);Shot(id,"sprint",new Vector3(1,.1f,1),true);
                    input.Sprint=0;input.Velocity=Vector3.zero;input.Aim=1;input.Crouch=1;Step(100);Shot(id,"kneel",new Vector3(1,.1f,1),true);
                    input.Crouch=0;Step(60);weapons.State.TryFire(500,true);weapons.State.CompleteCycle();weapons.RequestReload();
                    int guard=0;while(weapons.IsReloading&&++guard<800)
                    {if(weapons.Reload.Stage.eventName=="InsertMagazine"||weapons.Reload.Stage.eventName=="LoadCylinder"||weapons.Reload.Stage.eventName=="LoadRound"||weapons.Reload.Stage.eventName=="InsertShell")break;Step(1);}
                    Step(8);Shot(id,"reload",new Vector3(-1,.15f,1.4f));
                    while(weapons.IsReloading&&++guard<1500)Step(1);Step(30);
                }
                foreach(string heavy in new[]{"m72","nlaw","chinalake","m32a1","r10","repeater"})
                {
                    weapons.RequestEquip(Array.FindIndex(weapons.Catalog.weapons,d=>d.id==heavy));Step(30);
                    weapons.RequestEquipSlot(1);Step(40);Shot(heavy,"back",new Vector3(.65f,.15f,-1.4f));
                    Shot(heavy,"back-side",new Vector3(1,.10f,.03f));
                    if(appearance)
                    {
                        var original=appearance.Selection;
                        foreach(string armor in new[]{"light","medium","heavy"})
                        {
                            var dressed=original.Copy();dressed.additions=new[]{new Kocp.Appearance.ItemSelection{id=armor=="medium"?"torso_vest":"torso_vest_"+armor}};
                            appearance.Apply(dressed);Step(10);Shot(heavy,"back-"+armor,new Vector3(1,.10f,.03f));
                        }
                        appearance.Apply(original);
                    }
                }
                File.WriteAllText(Path.Combine(destination,"PoseMetrics.json"),JsonUtility.ToJson(report,true));
                UnityEngine.Object.DestroyImmediate(actor);
            }
            finally{EditorSceneManager.CloseScene(scene,true);}
        }
    }
}
