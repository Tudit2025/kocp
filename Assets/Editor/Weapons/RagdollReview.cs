using Kocp.Combat.ProceduralAnimation;
using Kocp.Combat;
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Object=UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    public static class RagdollReview
    {
        public static void ExportBatch()
        {
            try { Export(); Debug.Log("RAGDOLL_REVIEW_OK"); EditorApplication.Exit(0); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void Export()
        {
            const string output="Tools/TacticalAnimation/.ragdoll-review"; Directory.CreateDirectory(output);
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            var actor=GameObject.Find("Player"); var animation=actor.GetComponent<ProceduralAnimator>();
            var weapons=actor.GetComponent<GameWeaponController>(); var ragdoll=actor.GetComponent<HumanoidRagdoll>();
            animation.AutomaticEvaluation=false; animation.Initialize(); weapons.Initialize(); ragdoll.Initialize();
            actor.GetComponent<RagdollDamageAdapter>().Bind(); weapons.Combatant.ResetTarget();
            foreach(var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))camera.enabled=false;
            var view=new GameObject("Ragdoll Review Camera").AddComponent<Camera>(); view.orthographic=true; view.orthographicSize=1.85f;
            view.nearClipPlane=.05f; view.farClipPlane=100; view.clearFlags=CameraClearFlags.SolidColor; view.backgroundColor=new Color(.12f,.17f,.19f);
            var rt=new RenderTexture(520,460,24); rt.Create(); view.targetTexture=rt;
            var image=new Texture2D(520,460,TextureFormat.RGB24,false);
            var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>(); var baked=new Mesh();
            var visible=new GameObject("Review Skin",typeof(MeshFilter),typeof(MeshRenderer)); visible.transform.SetParent(skin.transform,false);
            visible.GetComponent<MeshFilter>().sharedMesh=baked; visible.GetComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials; skin.enabled=false;
            var previous=Physics.simulationMode; Physics.simulationMode=SimulationMode.Script;
            try
            {
                for(int mode=0;mode<3;mode++)
                {
                    weapons.Combatant.ResetTarget(); actor.transform.SetPositionAndRotation(new Vector3(0,.03f,mode==2?-9.6f:-4),Quaternion.identity);
                    animation.ResetSimulation();
                    var input=new AnimationInput{Grounded=true,Weapon=1,Crouch=mode==1?1:0,Sprint=mode==2?1:0,Velocity=mode==2?Vector3.forward*2.8f:Vector3.zero,AimPoint=new Vector3(0,1.3f,10)};
                    for(int i=0;i<120;i++)
                    {
                        actor.transform.position+=input.Velocity/60;
                        input.AimPoint=actor.transform.position+new Vector3(0,1.3f,10);
                        weapons.Tick(1f/60);animation.Evaluate(input,1f/60);
                    }
                    Vector3 focus=actor.transform.position+new Vector3(0,.6f,mode==2?.6f:-.4f);
                    view.transform.position=focus+new Vector3(3,2,3); view.transform.LookAt(focus);
                    skin.BakeMesh(baked); view.Render();
                    for(int frame=0;frame<60;frame++)
                    {
                        if(frame==6)weapons.Combatant.ApplyHit(HitZone.UpperChest,weapons.Combatant.Health+weapons.Combatant.TorsoArmor+1,5,Vector3.back);
                        if(frame>=6)for(int step=0;step<5;step++)Physics.Simulate(1f/60);
                        ragdoll.SyncAttachments();
                        skin.BakeMesh(baked); view.Render(); view.Render(); RenderTexture.active=rt;
                        image.ReadPixels(new Rect(0,0,520,460),0,0); image.Apply(); RenderTexture.active=null;
                        File.WriteAllBytes(output+"/"+mode+"_"+frame.ToString("D3")+".png",image.EncodeToPNG());
                    }
                }
            }
            finally
            {
                Physics.simulationMode=previous; view.targetTexture=null; RenderTexture.active=null; rt.Release();
                Object.DestroyImmediate(image); Object.DestroyImmediate(rt); Object.DestroyImmediate(baked);
            }
        }
    }
}
