using Kocp.Audio;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Compatibility entry for the gunshot group; allocation/playback belongs to the shared audio layer.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "WeaponAudioWorld")]
    public sealed class WeaponAudioWorld:MonoBehaviour
    {
        public const int VoiceLimit=24;
        static WeaponAudioWorld instance;
        static float master=.85f;
        static bool muted;
        public static float Volume {get=>master;set=>master=Mathf.Clamp01(value);}
        public static bool Muted {get=>muted;set=>muted=value;}
        public static WeaponAudioWorld Current=>instance;
        SoundVoicePool pool;
        public System.Func<Vector3,Vector3> PositionResolver;
        static readonly AnimationCurve rolloff=new AnimationCurve(new Keyframe(0,1),new Keyframe(.1f,.35f),new Keyframe(.4f,.08f),new Keyframe(1,0));
        public int Played=>pool?.Played??0;
        public int Stolen=>pool?.Stolen??0;
        public int ActiveVoices=>pool?.ActiveVoices??0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){instance=null;master=.85f;muted=false;}
        public static WeaponAudioWorld Ensure()
        {
            if(!instance)instance=new GameObject("Weapon Audio Voices").AddComponent<WeaponAudioWorld>();
            return instance;
        }
        void Awake()
        {
            instance=this;pool=new SoundVoicePool(transform,VoiceLimit,master,20,stealEarliestEnding:true);
        }
        public AudioSource Play(WeaponAudioProfile bank,AudioClip clip,Vector3 position,float pitch,float trimDb)
        {
            if(!isActiveAndEnabled||!bank)return null;
            pool.Volume=master;pool.Muted=muted;pool.PositionResolver=PositionResolver;
            return pool.Play(new SoundVoiceRequest(clip,position,Mathf.Clamp(pitch,.8f,1.2f),bank.gainDb+trimDb,
                1,bank.minDistance,bank.maxDistance,80,output:bank.output,rolloff:rolloff));
        }
        void Update()
        {
            pool.Volume=master;pool.Muted=muted;pool.PositionResolver=PositionResolver;pool.Tick(Time.unscaledDeltaTime);
        }
        public void StopAll(){pool?.StopAll();}
        void OnDisable(){StopAll();}
        void OnDestroy(){if(instance==this)instance=null;}
    }
}
