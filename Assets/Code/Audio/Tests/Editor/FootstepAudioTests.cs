using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.Audio.Animation;
using Kocp.Audio.Footsteps;
using Kocp.ProceduralAnimation;
using Kocp.SceneReview;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Audio.Tests
{
    public sealed class FootstepAudioTests
    {
        const string SetPath = "Assets/Audio/Footsteps/Resources/Audio/Footsteps/DefaultFootsteps.asset";
        FootstepSoundSet Set => AssetDatabase.LoadAssetAtPath<FootstepSoundSet>(SetPath);
        sealed class Output : ISoundPlayer
        {
            public readonly List<SoundRequest> Requests = new List<SoundRequest>();
            public int Released;
            public bool TryPlay(in SoundRequest request) { Requests.Add(request); return true; }
            public void ReleaseEmitter(int emitter) { Released++; }
        }
        sealed class Surface : IFootstepSurfaceResolver
        {
            public bool Present = true;
            public FootstepSurfaceKind Kind = FootstepSurfaceKind.Grass;
            public bool TryResolve(Vector3 p, out FootstepSurfaceKind surface) { surface = Kind; return Present; }
        }
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float a, float b, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }

        [Test]
        public void SixBanksContainThirtyPreloadedClipsAndRunningHasMoreEnergy()
        {
            Assert.That(Set, Is.Not.Null); var clips = new HashSet<AudioClip>();
            foreach (var surface in Set.Surfaces)
            {
                Assert.That(surface.Walk.IsValid && surface.Run.IsValid, Is.True);
                foreach (var cue in new[] { surface.Walk, surface.Run })
                {
                    Assert.That(cue.Clips.Length, Is.EqualTo(5));
                    foreach (var clip in cue.Clips)
                    {
                        clips.Add(clip); Assert.That(clip.frequency, Is.EqualTo(48000)); Assert.That(clip.channels, Is.EqualTo(1));
                        var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                        Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
                        Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM));
                        Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.True);
                        Assert.That(new SerializedObject(importer).FindProperty("m_Normalize").boolValue, Is.False);
                    }
                }
                for (int i = 0; i < 5; i++) Assert.That(Energy(surface.Run.Clips[i]), Is.GreaterThan(Energy(surface.Walk.Clips[i]) * 1.3));
            }
            Assert.That(clips.Count, Is.EqualTo(30));
        }
        static double Energy(AudioClip clip)
        { var data = new float[clip.samples]; Assert.That(clip.GetData(data, 0), Is.True); return data.Sum(x => (double)x * x) / data.Length; }

        [Test]
        public void ContactUsesActualMotionAndExplicitSurfaceWithoutKnowingPlayerOrAnimation()
        {
            var actor = new GameObject("Emitter test"); var emitter = actor.AddComponent<FootstepEmitter>();
            try
            {
                var output = new Output(); var surface = new Surface(); emitter.Sounds = Set; emitter.Bind(output, surface);
                Assert.That(emitter.Emit(new FootstepContact(Vector3.zero, Vector3.zero, true, 1, 0)), Is.False, "Held sprint while blocked is silent");
                Assert.That(emitter.Emit(new FootstepContact(Vector3.zero, Vector3.forward * 4, false, 1, 0)), Is.False, "Airborne is silent");
                Assert.That(emitter.Emit(new FootstepContact(Vector3.zero, Vector3.forward * 1.5f, true, 1, 0)), Is.True);
                Assert.That(output.Requests.Last().Cue, Is.SameAs(Set.Select(surface.Kind, false)), "Acceleration still uses walk while actually slow");
                Assert.That(emitter.Emit(new FootstepContact(Vector3.zero, Vector3.forward * 4.2f, true, 1, 0)), Is.True);
                Assert.That(output.Requests.Last().Cue, Is.SameAs(Set.Select(surface.Kind, true)));
                surface.Kind = FootstepSurfaceKind.Wood;
                emitter.Emit(new FootstepContact(Vector3.zero, Vector3.forward, true, 1, 1));
                Assert.That(output.Requests.Last().Cue, Is.SameAs(Set.Select(surface.Kind, false)));
                Assert.That(output.Requests.Last().GainDb, Is.EqualTo(Set.CrouchGainDb));
                surface.Present = false; Assert.That(emitter.Emit(new FootstepContact(Vector3.zero, Vector3.forward, true, 0, 0)), Is.False);
                emitter.enabled = false; Assert.That(emitter.Emit(new FootstepContact(Vector3.zero,Vector3.forward,true,0,0)),Is.False);
                emitter.Release(); Assert.That(output.Released, Is.GreaterThan(0));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [TestCase(1)][TestCase(2)][TestCase(5)]
        public void VariantsDoNotRepeatOrConsumeUnityGameplayRandom(int count)
        {
            var saved = UnityEngine.Random.state; int last = -1; var used = new HashSet<int>(); var random = new System.Random(17);
            for (uint i = 0; i < 100; i++) { int next = SoundPlaybackSystem.PickVariant(count, last, (uint)random.Next()); if (count > 1) Assert.That(next, Is.Not.EqualTo(last)); used.Add(next); last = next; }
            Assert.That(used.Count, Is.EqualTo(count)); Assert.That(UnityEngine.Random.state, Is.EqualTo(saved));
        }

        [Test]
        public void SurfaceQueryIgnoresSelfAndTriggersAndUsesNearestTaggedFloor()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var actor = new GameObject("actor"); var self = actor.AddComponent<BoxCollider>(); self.size = new Vector3(.4f, .2f, .4f);
            var resolver = actor.AddComponent<PhysicsFootstepSurfaceResolver>(); resolver.IgnoreRoot = actor.transform;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = Vector3.down * .5f; floor.transform.localScale = new Vector3(10, 1, 10);
            floor.AddComponent<FootstepSurface>().Kind = FootstepSurfaceKind.Grass;
            var trigger = GameObject.CreatePrimitive(PrimitiveType.Cube); trigger.transform.position = Vector3.up * .1f; trigger.transform.localScale = new Vector3(1,.1f,1); trigger.GetComponent<Collider>().isTrigger = true;
            trigger.AddComponent<FootstepSurface>().Kind = FootstepSurfaceKind.Wood;
            Physics.SyncTransforms(); Assert.That(resolver.TryResolve(Vector3.zero, out var kind), Is.True); Assert.That(kind, Is.EqualTo(FootstepSurfaceKind.Grass));
            trigger.GetComponent<Collider>().isTrigger = false; Physics.SyncTransforms();
            Assert.That(resolver.TryResolve(Vector3.zero, out kind), Is.True); Assert.That(kind, Is.EqualTo(FootstepSurfaceKind.Wood));
            Object.DestroyImmediate(actor); Object.DestroyImmediate(trigger); Object.DestroyImmediate(floor);
        }

        [Test]
        public void BakedParkMapSeparatesVisualPavingFromGrassWithoutAddingColliders()
        {
            var map = Resources.Load<FootstepSurfaceMap>("Audio/Footsteps/ParkSurfaceMap"); Assert.That(map, Is.Not.Null);
            Assert.That(map.TrySample(Vector3.zero, out var path), Is.True); Assert.That(path, Is.EqualTo(FootstepSurfaceKind.Concrete));
            Assert.That(map.TrySample(new Vector3(30, 0, 26), out var grass), Is.True); Assert.That(grass, Is.EqualTo(FootstepSurfaceKind.Grass));
            Assert.That(map.TrySample(Vector3.right * 1000, out _), Is.False);
        }

        [Test]
        public void AnimationContactsDriveCadenceAndIdleAirborneTeleportStaySilent()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ParkPrototype03/Characters/Alpha03_Player.prefab");
            var actor = Object.Instantiate(prefab);
            try
            {
                var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
                var emitter = actor.AddComponent<FootstepEmitter>(); var output = new Output(); emitter.Sounds = Set; emitter.Bind(output, new Surface());
                var adapter = actor.AddComponent<ProceduralFootstepAdapter>(); adapter.Animation = animation; adapter.Emitter = emitter; adapter.Bind();
                int movingContacts = 0;
                animation.FootPlanted += plant =>
                {
                    if (plant.Input.Grounded && Vector3.ProjectOnPlane(plant.Input.Velocity, Vector3.up).magnitude >= Set.MinimumSpeed)
                        movingContacts++;
                };
                int walk = Simulate(1.5f, 0, true, 240), run = Simulate(4.2f, 1, true, 240);
                Assert.That(walk, Is.GreaterThan(3));
                Assert.That(run, Is.InRange(11, 13), "Four seconds near the reference's 3 contacts/s; one sound per landing, none for heel rise");
                Assert.That(emitter.LastWasRun, Is.True, "Slower cadence must still select the running sound bank");
                Assert.That(Simulate(0, 1, true, 180), Is.EqualTo(0));
                int beforeTurns = output.Requests.Count;
                for (int i = 0; i < 90; i++)
                { actor.transform.rotation = Quaternion.Euler(0, i * 8, 0); animation.Evaluate(AnimationInput.Idle(actor.transform.position + actor.transform.forward * 10), 1f / 60); }
                Assert.That(output.Requests.Count, Is.EqualTo(beforeTurns), "Mouse-like stationary turns do not make movement footsteps");
                Assert.That(Simulate(4.2f, 1, false, 120), Is.EqualTo(0));
                animation.ResetSimulation(); int before = output.Requests.Count;
                var input = new AnimationInput { Grounded = true, Velocity = Vector3.forward * 2, AimPoint = Vector3.forward * 10 };
                actor.transform.position += Vector3.right * 100; animation.Evaluate(input, 1f/60);
                Assert.That(output.Requests.Count, Is.EqualTo(before));
                animation.Evaluate(input, 0); Assert.That(output.Requests.Count, Is.EqualTo(before));
                adapter.enabled = false; Simulate(4.2f, 1, true, 120); Assert.That(output.Requests.Count, Is.EqualTo(before));
                int Simulate(float speed, float sprint, bool grounded, int frames)
                {
                    animation.ResetSimulation(); int count = output.Requests.Count, contacts = movingContacts;
                    for (int i = 0; i < frames; i++)
                    {
                        actor.transform.position += Vector3.forward * (speed/60);
                        var state = new AnimationInput { Grounded = grounded, Velocity = Vector3.forward * speed, Sprint = sprint, AimPoint = actor.transform.position + Vector3.forward * 10 };
                        animation.Evaluate(state, 1f/60);
                    }
                    if (adapter.enabled)
                        Assert.That(output.Requests.Count-count, Is.EqualTo(movingContacts-contacts), "One sound per moving foot contact");
                    return output.Requests.Count-count;
                }
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [UnityTest]
        public IEnumerator ListenerIgnoresCameraAndAimMotionAndPoolIsBounded()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); yield return new EnterPlayMode();
            var camera = new GameObject("view").AddComponent<Camera>(); var fallback = camera.gameObject.AddComponent<AudioListener>();
            var actor = new GameObject("player"); var root = new GameObject("audio");
            var hearing = root.AddComponent<CharacterAudioListener>(); hearing.Target = actor.transform; hearing.CameraListener = fallback; hearing.ListeningYaw = 30; hearing.Follow();
            var player = root.AddComponent<SoundPlaybackSystem>(); var cue = ScriptableObject.CreateInstance<SoundCue>();
            cue.Clips = new[] { AudioClip.Create("long test", 48000, 1, 48000, false) }; cue.Cooldown = 0; cue.Priority = 10;
            for (int i = 0; i < 15; i++)
            {
                camera.transform.SetPositionAndRotation(new Vector3(i*5,20,-i), Quaternion.Euler(i*5,i*19,8));
                actor.transform.rotation = Quaternion.Euler(0,i*29,0); actor.transform.position = new Vector3(i*.1f,0,0); yield return null;
                Assert.That(Vector3.Distance(hearing.RuntimeListener.transform.position, actor.transform.position + hearing.WorldOffset), Is.LessThan(.00001));
                Assert.That(Quaternion.Angle(hearing.RuntimeListener.transform.rotation,Quaternion.Euler(0,30,0)), Is.LessThan(.001));
                Assert.That(hearing.RuntimeListener.transform.parent, Is.Null);
            }
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(x=>x.enabled), Is.EqualTo(1));
            for(int i=0;i<SoundPlaybackSystem.VoiceLimit;i++) Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,i)),Is.True);
            cue.Priority=255; Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,99)),Is.False);
            cue.Priority=10; Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,99)),Is.True);
            Assert.That(player.Stolen,Is.EqualTo(1)); Assert.That(root.GetComponentsInChildren<AudioSource>().Length,Is.EqualTo(32));
            player.ReleaseEmitter(99); Assert.That(player.HistoryCount,Is.EqualTo(32));
            player.StopAll(); cue.Cooldown=1;
            Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,1)),Is.True);
            Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,1)),Is.False);
            Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,2)),Is.True,"Cooldown is per emitter");
            player.Muted=true; Assert.That(player.TryPlay(new SoundRequest(cue,Vector3.zero,3)),Is.False);yield return null;
            Assert.That(root.GetComponentsInChildren<AudioSource>().All(s=>s.mute),Is.True);
            hearing.enabled=false; Assert.That(fallback.enabled,Is.True); Assert.That(hearing.RuntimeListener.enabled,Is.False);
            hearing.enabled=true; hearing.Target=null; hearing.Follow(); Assert.That(fallback.enabled,Is.True);
            Object.Destroy(cue.Clips[0]);Object.Destroy(cue);Object.Destroy(root);Object.Destroy(actor);Object.Destroy(camera.gameObject);
            yield return null; yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator ParkPlayerWalksRunsStopsAndProducesRealAudioAtCharacterPosition()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity"); yield return new EnterPlayMode(); Time.captureDeltaTime=1f/60; yield return null;
            var review=Object.FindFirstObjectByType<ParkVisualReview>();var actor=review.Player;
            var encounter=Object.FindFirstObjectByType<Kocp.AI.ParkDemo.ParkAiEncounter>();foreach(var guard in encounter.Guards)guard.gameObject.SetActive(false);
            actor.SetControlsEnabled(false); var animator=actor.GetComponent<ProceduralAnimator>(); animator.StateSource=null;
            var emitter=actor.GetComponent<FootstepEmitter>(); Assert.That(emitter,Is.Not.Null); Assert.That(review.Hearing.Target,Is.SameAs(actor.transform));
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(x=>x.enabled),Is.EqualTo(1));
            var samples=new List<float>();int walk=0,run=0;float peak=0;
            Assert.That(AudioRenderer.Start(),Is.True);
            try
            {
                for(int phase=0;phase<3;phase++)
                {
                    review.ResetPlayer(); int before=emitter.Played;
                    for(int f=0;f<150;f++)
                    {
                        actor.Motor.SetCommand(phase==2?Vector3.zero:Vector3.forward,Vector3.forward,phase==1,false);
                        animator.SetInput(new AnimationInput{Grounded=actor.Motor.Grounded,Velocity=actor.Motor.Velocity,Sprint=phase==1?1:0,AimPoint=actor.transform.position+Vector3.forward*10});
                        yield return null;
                        int count=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                        using(var buffer=new NativeArray<float>(count,Allocator.Temp))
                        { Assert.That(AudioRenderer.Render(buffer),Is.True);foreach(float s in buffer){samples.Add(s);peak=Mathf.Max(peak,Mathf.Abs(s));} }
                    }
                    if(phase==0)walk=emitter.Played-before;else if(phase==1)
                    {run=emitter.Played-before;Assert.That(emitter.LastWasRun,Is.True,"Sprint keeps the running sound bank");}
                    else Assert.That(emitter.Played-before,Is.EqualTo(0),"Stationary character is silent");
                }
            }
            finally { AudioRenderer.Stop(); }
            Assert.That(walk,Is.GreaterThan(2));
            Assert.That(run,Is.InRange(6,8),"2.5 seconds including acceleration at the reference's 3 contacts/s");
            Assert.That(peak,Is.GreaterThan(.001f).And.LessThan(.5f));
            Assert.That(Vector3.Distance(review.Hearing.RuntimeListener.transform.position,actor.transform.position+Vector3.up*1.4f),Is.LessThan(.001));
            Assert.That(review.Sounds.HistoryCount,Is.GreaterThan(0));emitter.enabled=false;
            Assert.That(review.Sounds.HistoryCount,Is.Zero,"Disabling the emitter releases live playback histories");emitter.enabled=true;
            Assert.That(emitter.Emit(new FootstepContact(actor.transform.position,Vector3.forward,true,0,0)),Is.True);
            actor.GetComponent<ProceduralFootstepAdapter>().enabled=false;
            Assert.That(review.Sounds.HistoryCount,Is.Zero,"Disabling the adapter unsubscribes and releases its emitter");
            string folder=Application.dataPath+"/Audio/Footsteps/Preview";Directory.CreateDirectory(folder);
            using(var writer=new BinaryWriter(File.Create(folder+"/WalkRunIdle.wav")))
            {
                int rate=AudioSettings.outputSampleRate;writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples.Count*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);writer.Write((short)1);writer.Write((short)2);writer.Write(rate);writer.Write(rate*4);writer.Write((short)4);writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples.Count*2);foreach(float s in samples)writer.Write((short)Mathf.RoundToInt(s*32767));
            }
            File.WriteAllText(folder+"/RuntimeReport.json",JsonUtility.ToJson(new Capture{walkSteps=walk,runSteps=run,peak=peak},true));
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [Serializable] sealed class Capture { public string status="PASS";public int walkSteps,runSteps;public float peak; }
        [UnityTearDown] public IEnumerator Cleanup() { Time.captureDeltaTime=0;Time.timeScale=1;if(Application.isPlaying)yield return new ExitPlayMode(); }
    }
}
