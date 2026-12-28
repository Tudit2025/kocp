// Copied to an isolated Editor folder. Measures actual output bones without saving assets.
using System;
using System.Collections.Generic;
using System.IO;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Kocp.Weapons.Editor
{
    public static class RifleRunShoulderReview
    {
        sealed class Ground:IGroundProbe
        {public bool Sample(Vector3 p,Vector3 up,float above,float below,out GroundContact c){c=new GroundContact(new Vector3(p.x,0,p.z),Vector3.up);return true;}}
        [Serializable] sealed class Sample {public string weapon;public float pitch,yaw,stockGap,gripError,rightWristSweep,rightElbowSweep;}
        [Serializable] sealed class Report {public List<Sample> samples=new List<Sample>();}
        public static void Run()
        {
            try
            {
                var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"));
                var animation=actor.GetComponent<ProceduralAnimator>();var weapons=actor.GetComponent<GameWeaponController>();
                animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize(new Ground());weapons.Initialize();
                var rig=animation.Rig;var metrics=rig.CreateMetrics();bool rightInLeft=metrics.LeftShoulder.x>metrics.RightShoulder.x;
                var right=rig[rightInLeft?BoneId.LeftHand:BoneId.RightHand].Transform;
                var left=rig[rightInLeft?BoneId.RightHand:BoneId.LeftHand].Transform;
                var elbow=rig[rightInLeft?BoneId.LeftLowerArm:BoneId.RightLowerArm].Transform;
                var shoulder=rig[rightInLeft?BoneId.LeftUpperArm:BoneId.RightUpperArm].Transform;
                var report=new Report();
                for(int w=0;w<weapons.Catalog.weapons.Length;w++)
                {
                    weapons.RequestEquip(w);weapons.Tick(5);if(!weapons.Equipped.StockContact)continue;
                    var setting=Array.Find(weapons.Equipped.profile.poses,p=>p.name=="Sprint");var original=setting.euler;
                    foreach(float pitch in new[]{20f,35f,55f})foreach(float yaw in new[]{-30f,-50f,-70f})
                    {
                        setting.euler=new Vector3(pitch,yaw,original.z);animation.ResetSimulation();actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                        var sample=new Sample{weapon=weapons.State.Definition.id,pitch=pitch,yaw=yaw};
                        float handMin=99,handMax=-99,elbowMin=99,elbowMax=-99;
                        for(int i=0;i<240;i++)
                        {
                            actor.transform.rotation=Quaternion.Euler(0,Mathf.Clamp01((i-120)/60f)*90,0);
                            var input=new AnimationInput{Grounded=true,Weapon=1,Sprint=1,Velocity=actor.transform.forward*4.2f};
                            actor.transform.position+=input.Velocity/60;input.AimPoint=actor.transform.position+actor.transform.forward*10+Vector3.up*1.35f;
                            weapons.SetCommand(false,false,true,input.AimPoint);weapons.Tick(1f/60);var pose=animation.Evaluate(input,1f/60);
                            if(i<60)continue;
                            sample.stockGap=Mathf.Max(sample.stockGap,Vector3.Distance(weapons.Equipped.StockContact.position,WeaponPoseModel.ShoulderContact(rig.Frame,metrics,pose)));
                            sample.gripError=Mathf.Max(sample.gripError,Vector3.Distance(right.position,weapons.Equipped.PrimaryGrip.position),Vector3.Distance(left.position,weapons.Equipped.SupportGrip.position));
                            float x=actor.transform.InverseTransformVector(right.position-shoulder.position).x;
                            float e=actor.transform.InverseTransformVector(elbow.position-shoulder.position).x;
                            handMin=Mathf.Min(handMin,x);handMax=Mathf.Max(handMax,x);elbowMin=Mathf.Min(elbowMin,e);elbowMax=Mathf.Max(elbowMax,e);
                        }
                        sample.rightWristSweep=handMax-handMin;sample.rightElbowSweep=elbowMax-elbowMin;report.samples.Add(sample);
                    }
                    setting.euler=original;
                }
                File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("KOCP_ARMED_RUN_OUTPUT"),"shoulder-calibration.json"),JsonUtility.ToJson(report,true));
                Object.DestroyImmediate(actor);EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
