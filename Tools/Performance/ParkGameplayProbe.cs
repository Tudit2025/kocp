// Copied only into a disposable project by park-gameplay.ps1.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.SceneReview;
using Kocp.WorldMap;
using Kocp.AI;
using Kocp.PlayerVisualHints.Vision;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.ProceduralAnimation;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace Kocp.Diagnostics
{
    [DefaultExecutionOrder(30000)]
    public sealed class ParkGameplayProbe : MonoBehaviour, IAnimationStateSource
    {
        public Material GrassFallback, RoughFallback, LightFallback, JointFallback;
        static ParkGameplayProbe owner;
        [Serializable] public sealed class Metric
        { public string name,unit; public int samples; public double mean,p50,p95,p99,max; }
        [Serializable] public sealed class CaseResult
        {
            public string id; public int width,height,frames,grassTufts,totalGrassTriangles,replicasStart,replicasEnd,wraps,shots,aliveFrames,gcCollections,guardsAliveStart,guardsAliveEnd;
            public float arm; public double seconds,over16msPercent,over33msPercent,over50msPercent;
            public long allocatedBytes,reservedBytes,managedBytes;
            public Vector3 startPosition,endPosition; public Metric[] metrics;
            public int contactObservers,presentationReplicas,contactOnlyReplicas;
        }
        [Serializable] public sealed class Report
        {
            public string unity,cpu,gpu,graphicsApi,quality,method;
            public int cores,ramMB,vramMB; public bool developmentBuild;
            public CaseResult[] cases;
        }
        sealed class Scenario
        {
            public string id,mode; public Vector3 position; public int width=1920,height=1080; public float arm=15;
            public Scenario(string id,string mode="full",float x=0,float z=0,float arm=15,int width=1920,int height=1080)
            {this.id=id;this.mode=mode;position=new Vector3(x,.05f,z);this.arm=arm;this.width=width;this.height=height;}
        }
        sealed class Series
        {
            public readonly string name,unit;
            public readonly List<double> values=new List<double>(32768);
            public ProfilerRecorder recorder;
            public bool recorded;
            public Series(string name,string unit){this.name=name;this.unit=unit;}
            public Metric Result()
            {
                if(values.Count==0)return new Metric{name=name,unit=unit};
                var a=values.ToArray();Array.Sort(a);
                if(a[a.Length-1]==0 && (name=="Draw Calls Count"||name=="SetPass Calls Count"||name=="Triangles Count"||name=="Vertices Count"||name=="Main Thread"||(!Debug.isDebugBuild&&name=="GC Allocated In Frame")))
                    return new Metric{name=name,unit=unit};
                return new Metric{name=name,unit=unit,samples=a.Length,mean=a.Average(),p50=a[(int)((a.Length-1)*.5)],
                    p95=a[(int)((a.Length-1)*.95)],p99=a[(int)((a.Length-1)*.99)],max=a[a.Length-1]};
            }
        }
        readonly List<Series> series=new List<Series>();
        readonly List<CaseResult> results=new List<CaseResult>();
        readonly FrameTiming[] timings=new FrameTiming[8];
        ParkVisualReview review; MapScene map; Scenario scenario;
        RenderTexture target;
        Series frame,gpu,cpuActive,renderActive,grassDraws,grassImages,replicaCount;
        int frameCount,shots,aliveFrames,replicasStart,wrapStart,gcStart,guardsAliveStart;
        double started,phaseStarted; ulong lastTimestamp; bool measuring,ready;
        string output; Report report;

        void Awake()
        {
            if(owner){Destroy(gameObject);return;}
            if(!Environment.GetCommandLineArgs().Contains("-parkPerformance")){Destroy(gameObject);return;}
            owner=this;DontDestroyOnLoad(gameObject);
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-parkOutput");
            output=index>=0?args[index+1]:Path.Combine(Application.persistentDataPath,"ParkPerformance");
            Directory.CreateDirectory(output);Application.runInBackground=true;Application.targetFrameRate=-1;
            QualitySettings.vSyncCount=0;AudioListener.volume=0;
            Application.logMessageReceived+=CheckError;
        }
        void CheckError(string message,string stack,LogType type)
        {
            if(type==LogType.Exception || type==LogType.Error)
                File.AppendAllText(Path.Combine(output,"RuntimeErrors.txt"),message+"\n"+stack+"\n");
            if(type==LogType.Exception)Application.Quit(1);
        }
        IEnumerator Start()
        {
            if(owner!=this)yield break;
            yield return null;yield return null;
            report=new Report {unity=Application.unityVersion,cpu=SystemInfo.processorType,gpu=SystemInfo.graphicsDeviceName,
                graphicsApi=SystemInfo.graphicsDeviceVersion,cores=SystemInfo.processorCount,ramMB=SystemInfo.systemMemorySize,
                vramMB=SystemInfo.graphicsMemorySize,quality=QualitySettings.names[QualitySettings.GetQualityLevel()],developmentBuild=Debug.isDebugBuild,
                method="Windows standalone, hidden offscreen D3D11 render target, full camera.Render once after gameplay LateUpdate; display presentation is excluded. Uncapped, VSync off, audio muted, authored PC quality. Overlay canvases render through the camera. Fresh scene per case; >=3 seconds/180 warmup frames, >=10 seconds/600 measured frames. Scripted motor/weapon/animation commands and fixed aim; native input capture disabled, crosshair retained. Characters have 100000 temporary health so death cannot reduce workload; AI perception and attacks remain active. FrameTiming API milliseconds with deduplicated timestamps; unavailable GPU counters are not zero cost. Custom CPU markers exist only in the disposable build. Low preset: 720p, one in three grass tufts, light shadows off. Panorama 45m is outside the normal 10-15m range."};
            frame=Add("frame","ms");gpu=Add("gpu","ms");cpuActive=Add("cpuActive","ms");renderActive=Add("renderActive","ms");
            grassDraws=Add("grassDraws","count");grassImages=Add("grassImageDraws","count");replicaCount=Add("replicas","count");
            Record(ProfilerCategory.Internal,"Main Thread","ms");
            Record(ProfilerCategory.Render,"Draw Calls Count","count");Record(ProfilerCategory.Render,"SetPass Calls Count","count");
            Record(ProfilerCategory.Render,"Triangles Count","count");Record(ProfilerCategory.Render,"Vertices Count","count");
            Record(ProfilerCategory.Memory,"GC Allocated In Frame","bytes");
            if(Debug.isDebugBuild)
            {
                Record(ProfilerCategory.Scripts,"KOCP.Profile.Replicas","ms");Record(ProfilerCategory.Scripts,"KOCP.Profile.ReplicaSync","ms");
                Record(ProfilerCategory.Scripts,"KOCP.Profile.CollisionBounds","ms");Record(ProfilerCategory.Scripts,"KOCP.Profile.GrassDraw","ms");
                Record(ProfilerCategory.Scripts,"KOCP.Profile.GrassTick","ms");Record(ProfilerCategory.Scripts,"KOCP.Profile.Vision","ms");
                Record(ProfilerCategory.Scripts,"KOCP.Profile.AI","ms");Record(ProfilerCategory.Scripts,"KOCP.Profile.Perception","ms");
            }
            var cases=new[] {
                new Scenario("spawn_1080_full"),new Scenario("spawn_1080_no_grass","no_grass"),
                new Scenario("spawn_1080_simple_ground","simple_ground"),new Scenario("spawn_1080_no_debris","no_debris"),
                new Scenario("spawn_1080_no_replicas","no_replicas"),new Scenario("spawn_1080_no_vision","no_vision"),
                new Scenario("spawn_1080_no_ai","no_ai"),new Scenario("grass_1080_full","full",12,-8),
                new Scenario("grass_1080_no_grass","no_grass",12,-8),new Scenario("close_1080_full","full",12,-8,10),
                new Scenario("edge_1080_walk","walk",36,-22),new Scenario("combat_1080","combat",0,-3),
                new Scenario("spawn_720_full","full",0,0,15,1280,720),new Scenario("spawn_720_low","low",0,0,15,1280,720),
                new Scenario("panorama_1080_stress","panorama",0,0,45),new Scenario("spawn_1080_repeat")};
            string selected=Arg("-parkCase");
            if(selected!=null)cases=cases.Where(c=>selected.Split(',').Contains(c.id)).ToArray();
            if(cases.Length==0)throw new InvalidOperationException("No matching benchmark cases.");
            for(int caseIndex=0;caseIndex<cases.Length;caseIndex++)
            {
                ready=false;measuring=false;
                if(caseIndex>0)yield return SceneManager.LoadSceneAsync("ParkPrototype03");
                yield return null;yield return null;
                scenario=cases[caseIndex];Configure();
                yield return null;
                int warmFrames=0;double warmStart=Time.realtimeSinceStartupAsDouble;
                while(warmFrames<180 || Time.realtimeSinceStartupAsDouble-warmStart<3){warmFrames++;yield return null;}
                DumpCounters();
                foreach(var item in series)item.values.Clear();
                GC.Collect();yield return null;yield return null;
                frameCount=shots=aliveFrames=0;lastTimestamp=0;gcStart=GC.CollectionCount(0);
                replicasStart=map.Replicas?map.Replicas.ReplicaCount:0;wrapStart=map.CameraTarget?map.CameraTarget.WrapCount:0;
                guardsAliveStart=FindObjectsByType<AiBrain>(FindObjectsSortMode.None).Count(b=>b.Actor!=null&&b.Actor.Alive);
                started=Time.realtimeSinceStartupAsDouble;measuring=true;
                while(frameCount<600 || Time.realtimeSinceStartupAsDouble-started<10)yield return null;
                measuring=false;SaveCase();
                var previous=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(output,scenario.id+".png"),image.EncodeToPNG());
                RenderTexture.active=previous;Destroy(image);
                for(int n=0;n<4;n++)yield return null;
            }
            foreach(var item in series)if(item.recorded)item.recorder.Dispose();
            Debug.Log("PARK_GAMEPLAY_PROFILE_OK");Application.Quit(0);
        }
        static string Arg(string key){var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,key);return i>=0?a[i+1]:null;}
        Series Add(string name,string unit){var value=new Series(name,unit);series.Add(value);return value;}
        void Record(ProfilerCategory category,string name,string unit)
        {
            var value=Add(name,unit);value.recorded=true;
            value.recorder=ProfilerRecorder.StartNew(category,name,1,ProfilerRecorderOptions.Default|ProfilerRecorderOptions.SumAllSamplesInFrame);
        }
        void DumpCounters()
        {
            var handles=new List<ProfilerRecorderHandle>();ProfilerRecorderHandle.GetAvailable(handles);
            File.WriteAllLines(Path.Combine(output,"AvailableCounters.txt"),handles.Select(h=>{
                var d=ProfilerRecorderHandle.GetDescription(h);return d.Category.Name+" | "+d.Name+" | "+d.UnitType;}).OrderBy(s=>s));
        }
        void Configure()
        {
            // Keep the native window fixed: resizing it can wake backbuffer/IMGUI repaint and skew the comparison.
            // Only the camera render target changes resolution between these hidden-window workloads.
            review=FindFirstObjectByType<ParkVisualReview>();map=FindFirstObjectByType<MapScene>();
            if(!review || !review.Player || !map)throw new InvalidOperationException("Playable park failed to initialize.");
            if(target){target.Release();Destroy(target);}
            target=new RenderTexture(scenario.width,scenario.height,24,RenderTextureFormat.ARGB32);target.Create();
            review.View.targetTexture=target;review.View.aspect=(float)scenario.width/scenario.height;
            foreach(var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if(canvas.renderMode==RenderMode.ScreenSpaceOverlay)
                {canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=review.View;canvas.planeDistance=1;}
            foreach(var target in FindObjectsByType<Kocp.Combat.DamageableTarget>(FindObjectsSortMode.None))
            {target.HealthConfiguration.MaximumHealth=100000;target.ResetTarget();}
            review.Player.SetControlsEnabled(false);review.SetView(0);review.CameraArmLength=Mathf.Min(15,scenario.arm);
            review.Player.Weapons.Animation.StateSource=this;
            review.gameObject.AddComponent<ProbeCrosshair>().Source=review.VisualHints.GetComponent<WeaponPlayerVisualSource>();
            var capsule=review.Player.GetComponent<CharacterController>();capsule.enabled=false;
            review.Player.transform.position=scenario.position;capsule.enabled=true;review.Player.Motor.Stop();
            review.Player.Weapons.ShotFired+=shot=>{if(measuring)shots++;};
            if(scenario.mode=="no_grass")review.GrassField.enabled=false;
            if(scenario.mode=="no_debris")GameObject.Find("11 Surface dressing").SetActive(false);
            if(scenario.mode=="no_replicas")map.Replicas.enabled=false;
            if(scenario.mode=="no_vision")review.VisualHints.GetComponent<ScreenSpaceVisionHint>().enabled=false;
            if(scenario.mode=="no_ai")foreach(var brain in FindObjectsByType<AiBrain>(FindObjectsSortMode.None))brain.enabled=false;
            if(scenario.mode=="simple_ground")foreach(var renderer in GameObject.Find("01 Ground and paving").GetComponentsInChildren<MeshRenderer>())
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)if(materials[i].shader.name=="KOCP/Ground/Layered")
                    materials[i]=materials[i].name.Contains("ParkGrass")?GrassFallback:materials[i].name.Contains("RoughPaving")?RoughFallback:
                        materials[i].name.Contains("LightPaving")?LightFallback:JointFallback;
                renderer.sharedMaterials=materials;var entity=renderer.GetComponentInParent<MapEntity>();if(entity)entity.InvalidatePresentation();
            }
            if(scenario.mode=="low")
            {
                foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))light.shadows=LightShadows.None;
                foreach(var patch in review.GrassField.Patches)
                {
                    patch.Positions=patch.Positions.Where((v,i)=>i%3==0).ToArray();
                    patch.Yaws=patch.Yaws.Where((v,i)=>i%3==0).ToArray();
                }
                review.GrassField.enabled=false;review.GrassField.enabled=true;
            }
            phaseStarted=Time.realtimeSinceStartupAsDouble;ready=true;
            Debug.Log("PARK_CASE_START "+scenario.id);
        }
        void Update()
        {
            if(!ready || !review || !review.Player)return;
            review.View.enabled=true;
            if(Time.realtimeSinceStartupAsDouble-phaseStarted>120)throw new TimeoutException("Case exceeded 120 seconds: "+scenario.id);
            Vector3 move=scenario.mode=="walk"&&measuring?Vector3.right:Vector3.zero;
            var aim=new Vector3(0,1.1f,12);
            review.Player.Motor.SetCommand(move,move.sqrMagnitude>0?move:aim-review.Player.transform.position,move.sqrMagnitude>0,false);
            bool fire=scenario.mode=="combat"&&measuring;
            review.Player.Weapons.SetCommand(fire,fire&&frameCount==1,false,aim,fire,false);
            if(fire && review.Player.Weapons.State.Rounds==0 && !review.Player.Weapons.IsReloading)
            {review.Player.Weapons.State.RefillReserve(300);review.Player.Weapons.RequestReload();}
            FrameTimingManager.CaptureFrameTimings();
            if(!measuring)return;
            frameCount++;frame.values.Add(Time.unscaledDeltaTime*1000.0);
            if(review.Player.Weapons.Combatant.Alive)aliveFrames++;
            foreach(var item in series)if(item.recorded && item.recorder.Valid)
                item.values.Add(item.recorder.LastValue*(item.unit=="ms"?1e-6:1));
            grassDraws.values.Add(review.GrassField.enabled?review.GrassField.LastDrawCalls:0);
            grassImages.values.Add(review.GrassField.enabled?review.GrassField.LastImageDrawCalls:0);
            replicaCount.values.Add(map.Replicas?map.Replicas.ReplicaCount:0);
            uint count=FrameTimingManager.GetLatestTimings(8,timings);
            ulong newest=lastTimestamp;
            for(int i=0;i<count;i++)
            {
                var value=timings[i];if(value.frameStartTimestamp<=lastTimestamp)continue;
                newest=Math.Max(newest,value.frameStartTimestamp);
                if(value.gpuFrameTime>0)gpu.values.Add(value.gpuFrameTime);
                if(value.cpuMainThreadFrameTime>0)cpuActive.values.Add(value.cpuMainThreadFrameTime);
                if(value.cpuRenderThreadFrameTime>0)renderActive.values.Add(value.cpuRenderThreadFrameTime);
            }
            lastTimestamp=newest;
        }
        void LateUpdate()
        {
            if(!ready)return;
            var camera=review.View;
            if(scenario.mode=="panorama")camera.transform.position=review.Player.transform.position+review.FollowOffset-camera.transform.forward*scenario.arm;
            camera.Render();
            // Camera stays available to gameplay/vision during Update and LateUpdate, but cannot submit a second automatic view.
            camera.enabled=false;
        }
        public AnimationInput ReadAnimationState()
        {
            if(!review || !review.Player)return AnimationInput.Idle(Vector3.forward);
            var motor=review.Player.Motor;var weapons=review.Player.Weapons;
            return new AnimationInput {Velocity=motor.Velocity,Grounded=motor.Grounded,Crouch=motor.Crouch,
                Sprint=scenario.mode=="walk"&&measuring?1:0,Aim=scenario.mode=="combat"&&measuring?1:0,
                Weapon=weapons.Holstered?0:1,AimPoint=weapons.EffectiveAimPoint};
        }
        void SaveCase()
        {
            if(review.GrassField.enabled && grassDraws.values.All(v=>v==0))throw new InvalidOperationException("No grass was actually rendered.");
            if(aliveFrames<frameCount*.99)throw new InvalidOperationException("Player death invalidated the workload.");
            var value=new CaseResult{id=scenario.id,width=target.width,height=target.height,arm=scenario.arm,frames=frameCount,
                grassTufts=review.GrassField.enabled?review.GrassField.TuftCount:0,totalGrassTriangles=review.GrassField.enabled?review.GrassField.TriangleCount:0,
                replicasStart=replicasStart,replicasEnd=map.Replicas?map.Replicas.ReplicaCount:0,wraps=map.CameraTarget.WrapCount-wrapStart,
                shots=shots,aliveFrames=aliveFrames,gcCollections=GC.CollectionCount(0)-gcStart,seconds=Time.realtimeSinceStartupAsDouble-started,
                guardsAliveStart=guardsAliveStart,guardsAliveEnd=FindObjectsByType<AiBrain>(FindObjectsSortMode.None).Count(b=>b.Actor!=null&&b.Actor.Alive),
                over16msPercent=frame.values.Count(v=>v>16.667)*100.0/frameCount,over33msPercent=frame.values.Count(v=>v>33.333)*100.0/frameCount,
                over50msPercent=frame.values.Count(v=>v>50)*100.0/frameCount,
                allocatedBytes=Profiler.GetTotalAllocatedMemoryLong(),reservedBytes=Profiler.GetTotalReservedMemoryLong(),managedBytes=GC.GetTotalMemory(false),
                contactObservers=map.Replicas.ContactObserverCount,
                presentationReplicas=map.Replicas.Replicas.Count(r=>r.HasPresentation),contactOnlyReplicas=map.Replicas.Replicas.Count(r=>!r.HasPresentation),
                startPosition=scenario.position,endPosition=review.Player.transform.position,metrics=series.Select(s=>s.Result()).ToArray()};
            results.Add(value);report.cases=results.ToArray();
            File.WriteAllText(Path.Combine(output,"GameplayPerformance.json"),JsonUtility.ToJson(report,true));
            foreach(var item in series)
                File.WriteAllLines(Path.Combine(output,scenario.id+"__"+item.name.Replace(' ','_').Replace('/','_')+".csv"),
                    new[]{item.unit}.Concat(item.values.Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
            Debug.Log("PARK_CASE_DONE "+scenario.id+" frames="+frameCount+" p50="+value.metrics[0].p50+" p95="+value.metrics[0].p95);
        }
    }
    [DefaultExecutionOrder(1190)]
    public sealed class ProbeCrosshair : MonoBehaviour
    {
        public WeaponPlayerVisualSource Source;
        void LateUpdate(){if(Source)Source.ShowCrosshair=true;}
    }
}
