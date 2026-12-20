using System;
using System.IO;
using Kocp.Skills.Characters;
using Kocp.Skills.Samples;
using Kocp.PlayerControl;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.Skills.Editor
{
    [InitializeOnLoad]
    public static class SkillRuntimeSmoke
    {
        const string Key="KOCP.SkillSmoke";
        static double next;
        static int step;
        static SkillActor actor;
        static WeaponGameInput player;
        static bool initialized;
        static SkillRuntimeSmoke(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Tick;}
        public static void Begin()
        {
            string[] args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-skillOutput");
            SessionState.SetString(Key+"Output",i>=0?args[i+1]:Path.GetFullPath("output/Skills/Runtime"));
            SessionState.SetBool(Key,true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            EditorSceneManager.OpenScene("Assets/Game/Skills/SkillTraining.unity");
            EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
            try
            {
                if(!initialized)
                {
                    actor=Object.FindFirstObjectByType<SkillActor>();player=Object.FindFirstObjectByType<WeaponGameInput>();
                    if(!actor||!player)throw new InvalidOperationException("Training actor missing");
                    var input=actor.GetComponent<SkillPlayerInput>();input.enabled=false;player.SetControlsEnabled(false);
                    foreach(var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                        if(m.GetType().Name=="GunplayOpponent"||m.GetType().Name=="WeaponInteractionShowcase")m.enabled=false;
                    next=EditorApplication.timeSinceStartup+2;initialized=true;return;
                }
                if(EditorApplication.timeSinceStartup<next)return;
                if(step>=6){Finish(0);return;}
                actor.Recall();actor.Session.Advance(2);actor.Session.Supply(100);
                actor.Owner.HealthConfiguration.MaximumArmor=0;actor.Owner.HealthConfiguration.RegenerationPerSecond=0;
                actor.Owner.HealthConfiguration.CombatRestorationPerSecond=0;actor.Owner.ResetTarget();
                if(!actor.Select(step)||!actor.Prepare())throw new InvalidOperationException("Preparation failed "+step);
                actor.SetAim(actor.transform.position+actor.transform.forward*1.2f);
                if(step==2){actor.Owner.ApplyDamage(65);actor.SetAim(actor.transform.position);}
                if(step!=1&&!actor.Use(false))throw new InvalidOperationException("Activation failed "+step+": "+actor.Notice);
                if(step!=1&&(!actor.Device||!actor.DeviceHealth.Alive))throw new InvalidOperationException("Invalid runtime device");
                Capture(actor.Definition.Id);
                if(step==1&&!actor.Use(true))throw new InvalidOperationException("Hammer failed");
                Debug.Log("SKILL_PLAY_VERIFIED "+actor.Definition.Id);step++;next=EditorApplication.timeSinceStartup+1;
            }
            catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Capture(string id)
        {
            string folder=SessionState.GetString(Key+"Output","");Directory.CreateDirectory(folder);
            var camera=player.Camera;var position=camera.transform.position;var rotation=camera.transform.rotation;float fov=camera.fieldOfView;
            var rt=new RenderTexture(1440,900,24);var tex=new Texture2D(1440,900,TextureFormat.RGB24,false);var previous=RenderTexture.active;var target=camera.targetTexture;
            try
            {
                Vector3 focus=actor.transform.position+Vector3.up*.9f;
                camera.transform.position=focus+new Vector3(3.4f,2.8f,4.5f);camera.transform.LookAt(focus);camera.fieldOfView=43;
                camera.targetTexture=rt;bool async=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
                try{for(int i=0;i<3;i++)camera.Render();}finally{ShaderUtil.allowAsyncCompilation=async;}
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1440,900),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(folder,id+".png"),tex.EncodeToPNG());
            }
            finally{camera.targetTexture=target;RenderTexture.active=previous;camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);}
        }
        static void Finish(int code)
        {SessionState.SetBool(Key,false);EditorApplication.update-=Tick;if(code==0)Debug.Log("SKILL_PLAY_SMOKE_OK");EditorApplication.Exit(code);}
    }
}
