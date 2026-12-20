using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.Vegetation;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

namespace Kocp.SceneReview.Editor
{
    /// <summary>Isolated Editor Play-mode grass workloads; never saves or modifies the authored scene.</summary>
    [InitializeOnLoad]
    public static class ParkSurfacePerformance
    {
        const string Key="KOCP.SurfacePerformance";
        [Serializable] sealed class Sample
        {
            public int tufts,frames,cpuSamples,gpuSamples,grassBatches,triangles,vertices;
            public double mainThreadMedianMs,mainThreadP95Ms,gpuMedianMs,gpuP95Ms;
            public long editorAllocatedBytes,meshBytes;
        }
        [Serializable] sealed class Report
        {
            public string device,unity,method="Editor Play mode, camera target 1280x720, 60 warmup + 300 frames, seed 91218. Grass receives shadows, casting off. Main Thread includes Editor overhead; raw FrameTimingManager GPU values are diagnostic only, not a validated Player GPU budget. Zero GPU samples means unavailable, not zero cost.";
            public Sample[] workloads;
        }
        static readonly List<Sample> samples=new List<Sample>();
        static readonly List<double> cpu=new List<double>(),gpu=new List<double>();
        static readonly FrameTiming[] timing=new FrameTiming[1];
        static ProfilerRecorder mainThread;
        static ParkGrassField field;
        static RenderTexture target;
        static int phase=-1,frame,lastFrame=-1;
        static double started;
        static ParkSurfacePerformance(){EditorApplication.update+=Update;}
        public static void Start()
        {
            if(!Application.dataPath.Replace('\\','/').Contains("/Temp/"))throw new InvalidOperationException("Profile in an isolated Temp project.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            PlayerSettings.enableFrameTimingStats=true;
            var camera=new GameObject("Benchmark camera",typeof(Camera)).GetComponent<Camera>();camera.tag="MainCamera";
            camera.orthographic=true;camera.orthographicSize=20;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.12f,.15f,.11f);camera.transform.rotation=Quaternion.Euler(75,30,0);
            camera.transform.position=-camera.transform.forward*34;camera.nearClipPlane=.1f;camera.farClipPlane=100;
            var sun=new GameObject("Benchmark sun",typeof(Light)).GetComponent<Light>();sun.type=LightType.Directional;
            sun.intensity=1.2f;sun.transform.rotation=Quaternion.Euler(55,30,0);
            var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);ground.transform.position=Vector3.down*.02f;ground.transform.localScale=Vector3.one*3;
            ground.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_Grass_Park.mat");
            var root=new GameObject("Grass benchmark");var controller=root.AddComponent<DynamicGrassController>();
            controller.Configure(AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Vegetation/Materials/M_GrassDynamic.mat"),Array.Empty<MeshRenderer>());
            root.AddComponent<ParkGrassField>().Controller=controller;
            var gameView=EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));gameView.Show();gameView.Focus();
            SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
        }
        static void Update()
        {
            if(!SessionState.GetBool(Key,false))return;
            try
            {
                if(started==0)started=EditorApplication.timeSinceStartup;
                if(EditorApplication.timeSinceStartup-started>240)throw new TimeoutException("Grass benchmark timed out.");
                if(!EditorApplication.isPlaying || EditorApplication.isCompiling || Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;
                if(!field)
                {
                    Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=120;
                    field=UnityEngine.Object.FindFirstObjectByType<ParkGrassField>();
                    target=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);target.Create();
                    Camera.main.targetTexture=target;Camera.main.aspect=1280f/720;
                    mainThread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",1);
                    SetPhase(0);return;
                }
                FrameTimingManager.CaptureFrameTimings();frame++;
                if(frame<=60)return;
                if(mainThread.Valid && mainThread.LastValue>0)cpu.Add(mainThread.LastValue/1000000.0);
                if(FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].gpuFrameTime>0)gpu.Add(timing[0].gpuFrameTime);
                if(frame<360)return;
                if(phase>0 && field.LastDrawCalls==0)throw new InvalidOperationException("No grass was rendered; benchmark is invalid.");
                samples.Add(new Sample {tufts=field.TuftCount,frames=300,cpuSamples=cpu.Count,gpuSamples=gpu.Count,
                    mainThreadMedianMs=Percentile(cpu,.5),mainThreadP95Ms=Percentile(cpu,.95),gpuMedianMs=Percentile(gpu,.5),gpuP95Ms=Percentile(gpu,.95),
                    grassBatches=field.LastDrawCalls,triangles=field.TriangleCount,vertices=field.Patches.Sum(p=>p.Positions.Length*p.Mesh.vertexCount),
                    editorAllocatedBytes=Profiler.GetTotalAllocatedMemoryLong(),meshBytes=field.Patches.Select(p=>p.Mesh).Distinct().Sum(m=>Profiler.GetRuntimeMemorySizeLong(m))});
                Debug.Log("GRASS_PROFILE tufts="+field.TuftCount+" frames=300 cpuSamples="+cpu.Count+" gpuSamples="+gpu.Count);
                if(phase<2){SetPhase(phase+1);return;}
                Directory.CreateDirectory("output/GroundSurfaces");
                var previous=RenderTexture.active;RenderTexture.active=target;
                var capture=new Texture2D(1280,720,TextureFormat.RGB24,false);
                capture.ReadPixels(new Rect(0,0,1280,720),0,0);capture.Apply();
                File.WriteAllBytes("output/GroundSurfaces/GrassPerformance_2000.png",capture.EncodeToPNG());
                RenderTexture.active=previous;UnityEngine.Object.Destroy(capture);
                File.WriteAllText("output/GroundSurfaces/GrassPerformance.json",JsonUtility.ToJson(new Report{device=SystemInfo.graphicsDeviceName,unity=Application.unityVersion,workloads=samples.ToArray()},true));
                mainThread.Dispose();SessionState.SetBool(Key,false);Debug.Log("GRASS_PROFILE_OK");EditorApplication.Exit(0);
            }
            catch(Exception error){if(mainThread.Valid)mainThread.Dispose();SessionState.SetBool(Key,false);Debug.LogException(error);EditorApplication.Exit(1);}
        }
        static double Percentile(List<double> values,double fraction)
        {if(values.Count==0)return 0;values.Sort();return values[(int)((values.Count-1)*fraction)];}
        static void SetPhase(int value)
        {
            phase=value;frame=0;cpu.Clear();gpu.Clear();
            int count=new[]{0,500,2000}[phase];
            var meshes=new[]{"Grass_LowMat","Grass_FineLawn","Grass_BroadLeaf","Grass_WildTuft","Grass_TallEdge","Grass_ReedClump","Grass_SeedHeads"}
                .Select(n=>AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Game/ParkVisualReview/Meshes/"+n+".asset")).ToArray();
            var buckets=new Dictionary<Vector3Int,List<(Vector3 p,float yaw)>>();var random=new System.Random(91218);
            for(int i=0;i<count;i++)
            {
                float choice=(float)random.NextDouble();int type=choice<.36f?0:choice<.65f?1:choice<.73f?2:choice<.84f?3:choice<.91f?4:choice<.94f?5:6;
                var p=new Vector3((float)random.NextDouble()*24-12,-.012f,(float)random.NextDouble()*24-12);
                var key=new Vector3Int(Mathf.FloorToInt(p.x/6),Mathf.FloorToInt(p.z/6),type);
                if(!buckets.TryGetValue(key,out var list)){list=new List<(Vector3,float)>();buckets.Add(key,list);}list.Add((p,(float)random.NextDouble()*360));
            }
            field.Patches=buckets.Select(pair=>{
                var positions=pair.Value.Select(v=>v.p).ToArray();var bounds=new Bounds(positions[0],Vector3.zero);
                foreach(var p in positions)bounds.Encapsulate(p);bounds.Expand(2);
                return new ParkGrassField.Patch {Mesh=meshes[pair.Key.z],Positions=positions,Yaws=pair.Value.Select(v=>v.yaw).ToArray(),Bounds=bounds};
            }).ToArray();field.enabled=false;field.enabled=true;
        }
    }
}
