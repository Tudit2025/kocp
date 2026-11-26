using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;

namespace Kocp.Weapons.Editor
{
    public static class WeaponAudioBuilder
    {
        public const string Root="Assets/Audio/Weapons";
        [Serializable] public class Catalog {public Bank[] banks;public Mapping[] weapons;}
        [Serializable] public class Bank {public string id,sourceModel;public string[] clips;}
        [Serializable] public class Mapping {public string weaponId,bank;public float pitch,gainDb;}
        const BindingFlags PublicInstance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        static Type EditorType(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).FirstOrDefault(t=>t!=null)??throw new InvalidOperationException("Unity editor audio API missing: "+name);
        static AudioMixerGroup Mixer()
        {
            string path=Root+"/Gunshots.mixer";var mixer=AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            if(!mixer)
            {
                // Editor-only API; the resulting asset uses the normal native runtime AudioMixer.
                var type=EditorType("UnityEditor.Audio.AudioMixerController");
                mixer=(AudioMixer)type.GetMethod("CreateMixerControllerAtPath",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{path});
                var master=type.GetProperty("masterGroup",PublicInstance).GetValue(mixer);
                var snapshot=type.GetProperty("startSnapshot",PublicInstance).GetValue(mixer);
                master.GetType().GetMethod("SetValueForVolume",PublicInstance).Invoke(master,new object[]{mixer,snapshot,-3f});
                var effectType=EditorType("UnityEditor.Audio.AudioMixerEffectController");
                var effect=(UnityEngine.Object)Activator.CreateInstance(effectType,new object[]{"Compressor"});
                effectType.GetMethod("PreallocateGUIDs").Invoke(effect,null);AssetDatabase.AddObjectToAsset(effect,mixer);
                master.GetType().GetMethod("InsertEffect",PublicInstance).Invoke(master,new object[]{effect,1});
                var set=effectType.GetMethod("SetValueForParameter");
                foreach(var value in new[]{new {name="Threshold",value=-6f},new {name="Attack",value=10f},new {name="Release",value=120f}})
                    set.Invoke(effect,new object[]{mixer,snapshot,value.name,value.value});
                EditorUtility.SetDirty(mixer);EditorUtility.SetDirty((UnityEngine.Object)master);EditorUtility.SetDirty((UnityEngine.Object)snapshot);EditorUtility.SetDirty(effect);
                AssetDatabase.SaveAssets();
            }
            return mixer.FindMatchingGroups("Master").Single();
        }
        public static void Build()
        {
            if(!File.Exists(Root+"/AudioCatalog.json"))throw new InvalidOperationException("Run Tools/WeaponAudio/prepare_audio.py first");
            Directory.CreateDirectory(Root+"/Profiles");AssetDatabase.Refresh();var mixer=Mixer();
            var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Root+"/AudioCatalog.json"));
            foreach(var bank in catalog.banks)
            {
                foreach(string clipPath in bank.clips)
                {
                    var importer=(AudioImporter)AssetImporter.GetAtPath(clipPath);
                    importer.forceToMono=true;importer.loadInBackground=false;
                    var data=importer.defaultSampleSettings;data.loadType=AudioClipLoadType.DecompressOnLoad;data.compressionFormat=AudioCompressionFormat.PCM;
                    data.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;data.sampleRateOverride=48000;data.preloadAudioData=true;importer.defaultSampleSettings=data;
                    var serialized=new SerializedObject(importer);var normalize=serialized.FindProperty("m_Normalize");if(normalize!=null){normalize.boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();}
                    importer.SaveAndReimport();
                }
                string path=Root+"/Profiles/WA_"+bank.id+".asset";var profile=AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>(path);
                if(!profile){profile=ScriptableObject.CreateInstance<WeaponAudioProfile>();AssetDatabase.CreateAsset(profile,path);}
                profile.id=bank.id;profile.sourceModel=bank.sourceModel;profile.output=mixer;profile.shots=bank.clips.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
                profile.Validate();EditorUtility.SetDirty(profile);
            }
            foreach(var mapping in catalog.weapons)
            {
                var definition=AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponGameBuilder.Output+"/Definitions/WD_"+mapping.weaponId+".asset");
                if(!definition)throw new InvalidOperationException("Missing weapon for audio: "+mapping.weaponId);
                bool first=!definition.shotAudio;definition.shotAudio=AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>(Root+"/Profiles/WA_"+mapping.bank+".asset");
                if(first){definition.shotPitch=mapping.pitch;definition.shotGainDb=mapping.gainDb;}
                definition.Validate();EditorUtility.SetDirty(definition);
            }
            AssetDatabase.SaveAssets();Debug.Log("WEAPON_AUDIO_BINDINGS_OK banks="+catalog.banks.Length+" weapons="+catalog.weapons.Length);
        }
        public static void ConfigureListener(Camera camera,Transform target)
        {
            var focus=camera.GetComponent<WeaponAudioFocus>();if(!focus)focus=camera.gameObject.AddComponent<WeaponAudioFocus>();
            focus.Target=target;focus.ViewCamera=camera;EditorUtility.SetDirty(focus);
        }
        public static void UpgradeGameplayScene()
        {
            if(!File.Exists(WeaponGameBuilder.ScenePath))return;
            var scene=EditorSceneManager.OpenScene(WeaponGameBuilder.ScenePath,OpenSceneMode.Single);
            var input=UnityEngine.Object.FindFirstObjectByType<WeaponGameInput>();
            if(input&&input.Camera){ConfigureListener(input.Camera,input.transform);EditorSceneManager.SaveScene(scene);}
        }
    }
}
