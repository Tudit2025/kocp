using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // One bounded pool per scene. A shot tail stays at its firing position after switching/moving.
    public sealed class WeaponAudioWorld:MonoBehaviour
    {
        public const int VoiceLimit=24;
        static WeaponAudioWorld instance;
        static float master=.85f;
        static bool muted;
        public static float Volume {get=>master;set=>master=Mathf.Clamp01(value);}
        public static bool Muted {get=>muted;set=>muted=value;}
        public static WeaponAudioWorld Current=>instance;
        readonly AudioSource[] voices=new AudioSource[VoiceLimit];
        readonly float[] trims=new float[VoiceLimit];
        readonly double[] started=new double[VoiceLimit],ends=new double[VoiceLimit];
        float smoothed=.85f;
        public int Played {get;private set;}
        public int Stolen {get;private set;}
        public int ActiveVoices {get{int n=0;foreach(var s in voices)if(s&&s.isPlaying)n++;return n;}}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){instance=null;master=.85f;muted=false;}
        public static WeaponAudioWorld Ensure()
        {
            if(!instance)instance=new GameObject("Weapon Audio Voices").AddComponent<WeaponAudioWorld>();
            return instance;
        }
        void Awake()
        {
            instance=this;smoothed=master;
            for(int i=0;i<voices.Length;i++)
            {
                var child=new GameObject("Gunshot Voice "+i);child.transform.SetParent(transform,false);
                var s=child.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=false;s.spatialBlend=1;s.dopplerLevel=0;s.spread=0;
                s.rolloffMode=AudioRolloffMode.Custom;s.SetCustomCurve(AudioSourceCurveType.CustomRolloff,new AnimationCurve(new Keyframe(0,1),new Keyframe(.1f,.35f),new Keyframe(.4f,.08f),new Keyframe(1,0)));
                s.priority=80;s.reverbZoneMix=0;voices[i]=s;
            }
        }
        public AudioSource Play(WeaponAudioProfile bank,AudioClip clip,Vector3 position,float pitch,float trimDb)
        {
            if(muted||master<=.0001f)return null;
            double now=AudioSettings.dspTime;int index=-1;double earliest=double.MaxValue;
            for(int i=0;i<voices.Length;i++)
            {
                if(!voices[i].isPlaying||ends[i]<=now){index=i;break;}
                if(ends[i]<earliest){earliest=ends[i];index=i;}
            }
            var s=voices[index];if(s.isPlaying){Stolen++;s.Stop();}
            s.transform.position=position;s.clip=clip;s.outputAudioMixerGroup=bank.output;s.pitch=Mathf.Clamp(pitch,.8f,1.2f);
            s.minDistance=bank.minDistance;s.maxDistance=bank.maxDistance;
            trims[index]=Mathf.Pow(10,(bank.gainDb+trimDb)/20);s.volume=trims[index]*master;s.mute=false;
            started[index]=now;ends[index]=now+clip.length/s.pitch;s.Play();Played++;return s;
        }
        void Update()
        {
            smoothed=Mathf.Lerp(smoothed,master,1-Mathf.Exp(-20*Time.unscaledDeltaTime));
            for(int i=0;i<voices.Length;i++){voices[i].mute=muted;voices[i].volume=trims[i]*smoothed;}
        }
        public void StopAll(){foreach(var s in voices)if(s)s.Stop();}
        void OnDisable(){StopAll();}
        void OnDestroy(){if(instance==this)instance=null;}
    }
}
