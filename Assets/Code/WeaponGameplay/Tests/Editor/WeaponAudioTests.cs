using Kocp.Audio;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Kocp.WeaponGameplay.Samples;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponAudioTests
    {
        [Test]
        public void AllDefinitionsHaveValidPreloadedMonoBanks()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");
            var clips=new HashSet<AudioClip>();var banks=new HashSet<WeaponAudioProfile>();
            foreach(var definition in catalog.weapons)
            {
                Assert.That(definition.shotAudio,Is.Not.Null,definition.id);definition.shotAudio.Validate();banks.Add(definition.shotAudio);
                foreach(var clip in definition.shotAudio.shots)
                {
                    clips.Add(clip);var importer=(AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                    Assert.That(importer.defaultSampleSettings.compressionFormat,Is.EqualTo(AudioCompressionFormat.PCM));
                    Assert.That(importer.defaultSampleSettings.loadType,Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
                    Assert.That(importer.defaultSampleSettings.preloadAudioData,Is.True);
                    Assert.That(new SerializedObject(importer).FindProperty("m_Normalize").boolValue,Is.False,"Preserve offline level matching");
                }
            }
            // ARM shares the 5.56 bank. The retained 7.62 source bank is no longer referenced by this roster.
            Assert.That(catalog.weapons.Single(d=>d.id=="gali").shotAudio,Is.SameAs(
                AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>("Assets/Audio/Weapons/Profiles/WA_Rifle556.asset")));
            Assert.That(banks.Count,Is.EqualTo(12));Assert.That(clips.Count,Is.EqualTo(35));
        }
        [TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void AdjacentShotVariantsNeverRepeat(int count)
        {
            var used=new HashSet<int>();int previous=-1;var random=new ShotRandom(1234);
            for(uint n=0;n<300;n++){int next=SoundPlaybackSystem.PickVariant(count,previous,(uint)(random.Next()*16777216));Assert.That(next,Is.Not.EqualTo(previous));used.Add(next);previous=next;}
            Assert.That(used.Count,Is.EqualTo(count));
        }
        [UnityTest]
        public IEnumerator AcceptedShotsProduceOneSoundIncludingShotgunsAndRejectedShotsStaySilent()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var demo=Object.FindFirstObjectByType<WeaponInteractionDemo>();demo.KeyboardControls=false;demo.Player.enabled=false;
            foreach(var station in demo.Stations)station.Automatic=false;
            var weapons=demo.Player.Weapons;var effects=weapons.GetComponent<WeaponEffects>();
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l=>l.enabled),Is.EqualTo(1));
            var focus=demo.Camera.GetComponent<WeaponAudioFocus>();Assert.That(Vector3.Distance(focus.RuntimeListener.transform.position,demo.Player.transform.position),Is.LessThan(2));
            Vector3 aim=demo.PracticeTargets[1].ZoneCenter(1);
            for(int i=0;i<weapons.Catalog.weapons.Length;i++)
            {
                weapons.SetCommand(false,false,false,aim);weapons.RequestEquip(i);for(int f=0;f<45;f++)yield return null;
                int before=effects.SoundRequests;weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(false,false,false,aim);yield return null;
                Assert.That(effects.SoundRequests,Is.EqualTo(before+1),weapons.State.Definition.id);
                CollectionAssert.Contains(weapons.State.Definition.shotAudio.shots,effects.LastSound);
                Assert.That(effects.LastVoice,Is.Not.Null);Assert.That(effects.LastVoice.spatialBlend,Is.EqualTo(1));
                Assert.That(effects.LastVoice.outputAudioMixerGroup,Is.SameAs(weapons.State.Definition.shotAudio.output));
                Assert.That(Vector3.Distance(effects.LastVoice.transform.position,weapons.LastShot.Origin),Is.LessThan(.0001f));
                weapons.ToggleHolster();weapons.SetCommand(true,true,false,aim);yield return null;weapons.SetCommand(false,false,false,aim);yield return null;
                Assert.That(effects.SoundRequests,Is.EqualTo(before+1),"Rejected fire cannot make a gunshot");weapons.ToggleHolster();
            }
            demo.SetView(3);focus.Follow();Assert.That(focus.Target,Is.SameAs(demo.Stations[2].transform));
            var world=WeaponAudioWorld.Ensure();var bank=weapons.State.Definition.shotAudio;world.StopAll();
            for(int i=0;i<60;i++)world.Play(bank,bank.shots[0],focus.RuntimeListener.transform.position,1,0);
            Assert.That(world.GetComponentsInChildren<AudioSource>().Length,Is.EqualTo(24));Assert.That(world.Stolen,Is.GreaterThan(0));
            WeaponAudioWorld.Muted=true;yield return null;Assert.That(world.GetComponentsInChildren<AudioSource>().All(s=>s.mute),Is.True);
            Assert.That(world.Play(bank,bank.shots[0],Vector3.zero,1,0),Is.Null);
            WeaponAudioWorld.Muted=false;Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator ActualMixedAudioIsAudibleAndHasHeadroom()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var demo=Object.FindFirstObjectByType<WeaponInteractionDemo>();demo.KeyboardControls=false;demo.Player.enabled=false;demo.SetView(0);
            var weapons=demo.Player.Weapons;weapons.RequestEquip(0);
            WeaponAudioWorld.Volume=1;var samples=new List<float>();float peak=0;double energy=0;
            Assert.That(AudioSettings.speakerMode,Is.EqualTo(AudioSpeakerMode.Stereo));
            Assert.That(AudioRenderer.Start(),Is.True);
            try
            {
                for(int f=0;f<240;f++)
                {
                    weapons.SetCommand(f<180,f==0,false,demo.PracticeTargets[1].ZoneCenter(1));yield return null;
                    int count=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                    using(var buffer=new NativeArray<float>(count,Allocator.Temp))
                    {
                        Assert.That(AudioRenderer.Render(buffer),Is.True);
                        foreach(float sample in buffer){samples.Add(sample);peak=Mathf.Max(peak,Mathf.Abs(sample));energy+=sample*sample;}
                    }
                }
            }
            finally{AudioRenderer.Stop();}
            Assert.That(samples.Count,Is.GreaterThan(48000));Assert.That(peak,Is.GreaterThan(.01f).And.LessThan(.98f));
            double rms=Math.Sqrt(energy/samples.Count);Assert.That(rms,Is.GreaterThan(.0001));
            string dir=Application.dataPath+"/Audio/Weapons/Preview";Directory.CreateDirectory(dir);
            WriteWave(dir+"/RuntimeMix.wav",samples,AudioSettings.outputSampleRate);
            File.WriteAllText(dir+"/RuntimeMix.json",JsonUtility.ToJson(new MixReport{sampleRate=AudioSettings.outputSampleRate,samples=samples.Count,peak=peak,rms=(float)rms,peakDb=20*Mathf.Log10(peak)},true));
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [Serializable] class MixReport {public string status="PASS";public int sampleRate,samples;public float peak,rms,peakDb;}
        static void WriteWave(string path,List<float> samples,int rate)
        {
            using(var writer=new BinaryWriter(File.Create(path)))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples.Count*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);writer.Write((short)1);writer.Write((short)2);writer.Write(rate);writer.Write(rate*4);writer.Write((short)4);writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples.Count*2);foreach(float value in samples)writer.Write((short)Mathf.RoundToInt(value*32767));
            }
        }
        [UnityTearDown] public IEnumerator Cleanup(){Time.captureDeltaTime=0;Time.timeScale=1;WeaponAudioWorld.Muted=false;if(Application.isPlaying)yield return new ExitPlayMode();}
    }
}
