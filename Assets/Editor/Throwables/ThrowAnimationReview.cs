using System;
using System.IO;
using Kocp.ProceduralAnimation;
using Kocp.Throwables.Animation;
using Kocp.Throwables.Samples;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.Throwables.Editor
{
    public static class ThrowAnimationReview
    {
        public static void ExportBatch()
        {
            try { Export(); Debug.Log("THROW_ANIMATION_REVIEW_OK"); EditorApplication.Exit(0); }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Export()
        {
            const string output="Tools/TacticalAnimation/.throw-review";Directory.CreateDirectory(output);
            var simulation=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
            try
            {
                for(int clip=0;clip<4;clip++)
                {
                    bool armed=clip==3;
                    EditorSceneManager.OpenScene(ThrowableSampleBuilder.ScenePath);
                    Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>().SetThrowMode(!armed);
                    GameObject actor=armed?GameObject.Find("Player"):Object.FindFirstObjectByType<ThrowableSampleInput>().gameObject;
                    var animation=actor.GetComponent<ProceduralAnimator>();animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize();
                    var appearance=actor.GetComponent<Kocp.Appearance.CharacterAppearance>();if(appearance)appearance.Apply(appearance.Selection);
                    foreach(var other in Object.FindObjectsByType<ProceduralAnimator>(FindObjectsSortMode.None))
                        if(other!=animation)foreach(var renderer in other.GetComponentsInChildren<Renderer>())renderer.enabled=false;
                    GameWeaponController weapons=null;
                    ProceduralThrowAdapter adapter;
                    if(armed)
                    {
                        weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();weapons.Combatant.ResetTarget();
                        var launcher=actor.AddComponent<ThrowableLauncher>();launcher.Owner=actor;launcher.Definition=AssetDatabase.LoadAssetAtPath<ThrowableDefinition>(ThrowableSampleBuilder.Output+"/Definitions/TD_Grenade.asset");
                        var spawner=actor.AddComponent<RigidbodyThrowableSpawner>();spawner.Prefab=AssetDatabase.LoadAssetAtPath<ThrowableProjectile>(ThrowableSampleBuilder.Output+"/Prefabs/Grenade.prefab");launcher.SpawnProvider=spawner;
                        adapter=actor.AddComponent<ProceduralThrowAdapter>();adapter.Animation=animation;adapter.Launcher=launcher;
                        var held=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.DestroyImmediate(held.GetComponent<Collider>());
                        held.transform.SetParent(actor.transform,false);held.transform.localScale=spawner.Prefab.transform.localScale;
                        held.GetComponent<Renderer>().sharedMaterial=spawner.Prefab.GetComponent<Renderer>().sharedMaterial;held.SetActive(false);adapter.HeldVisual=held;
                    }
                    else adapter=actor.GetComponent<ProceduralThrowAdapter>();
                    adapter.Initialize();
                    actor.transform.SetPositionAndRotation(new Vector3(0,.03f,-4),Quaternion.identity);
                    var input=new AnimationInput{Grounded=true,Weapon=armed?1:0,Crouch=clip==1?1:0,Velocity=clip==2?Vector3.forward*1.25f:Vector3.zero,AimPoint=new Vector3(0,1.3f,10)};
                    for(int i=0;i<100;i++) { weapons?.Tick(1f/60);animation.Evaluate(input,1f/60); }
                    foreach(var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))camera.enabled=false;
                    var view=new GameObject("Throw review camera").AddComponent<Camera>();view.orthographic=true;view.orthographicSize=1.35f;
                    view.nearClipPlane=.02f;view.farClipPlane=100;view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.12f,.16f,.19f);
                    var target=new RenderTexture(420,400,24);target.Create();view.targetTexture=target;var image=new Texture2D(420,400,TextureFormat.RGB24,false);
                    var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var mesh=new Mesh();
                    var baked=new GameObject("Recorded skin",typeof(MeshFilter),typeof(MeshRenderer));baked.transform.SetParent(skin.transform,false);
                    baked.GetComponent<MeshFilter>().sharedMesh=mesh;baked.GetComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
                    int releaseFrame=-1,frameIndex=0;adapter.Launcher.Released+=_=>releaseFrame=frameIndex;
                    try
                    {
                        for(frameIndex=0;frameIndex<48;frameIndex++)
                        {
                            if(frameIndex==6&&!adapter.TryThrow(Vector3.forward))throw new InvalidOperationException("Preview throw was rejected.");
                            for(int step=0;step<2;step++)
                            {
                                actor.transform.position+=input.Velocity/60;input.AimPoint=actor.transform.position+new Vector3(0,1.3f,10);
                                adapter.Launcher.Tick(1f/60);weapons?.Tick(1f/60);animation.Evaluate(input,1f/60);adapter.SyncHeld();Physics.Simulate(1f/60);
                            }
                            Vector3 focus=actor.transform.position+Vector3.up*(clip==1?.70f:1.02f);
                            view.transform.position=focus+new Vector3(-3,1.3f,2.5f);view.transform.LookAt(focus);
                            skin.BakeMesh(mesh);view.Render();view.Render();RenderTexture.active=target;
                            image.ReadPixels(new Rect(0,0,420,400),0,0);image.Apply();RenderTexture.active=null;
                            File.WriteAllBytes(output+"/"+clip+"_"+frameIndex.ToString("D3")+".png",image.EncodeToPNG());
                        }
                        File.WriteAllText(output+"/"+clip+".json","{\"releaseFrame\":"+releaseFrame+",\"fps\":30}");
                        if(releaseFrame<0)throw new InvalidOperationException("No physical projectile was released in the review.");
                    }
                    finally { view.targetTexture=null;RenderTexture.active=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(mesh); }
                }
            }
            finally { Physics.simulationMode=simulation; }
        }
    }
}
