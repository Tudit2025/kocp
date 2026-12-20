using Kocp.Audio;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Kocp.WeaponGameplay
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "WeaponEffects")]
    public sealed class WeaponEffects:MonoBehaviour
    {
        public GameWeaponController Weapons;
        readonly LineRenderer[] traces=new LineRenderer[48];
        readonly float[] ttl=new float[48];int cursor;
        Light flash;float flashTime;
        readonly Dictionary<WeaponAudioProfile,int> lastVariants=new Dictionary<WeaponAudioProfile,int>();
        public int SoundRequests {get;private set;}
        public AudioClip LastSound {get;private set;}
        public int LastSoundIndex {get;private set;}=-1;
        public AudioSource LastVoice {get;private set;}
        void OnEnable(){if(!Weapons)Weapons=GetComponent<GameWeaponController>();if(Weapons)Weapons.ShotFired+=Shot;}
        void OnDisable(){if(Weapons)Weapons.ShotFired-=Shot;if(flash)flash.enabled=false;foreach(var trace in traces)if(trace)trace.enabled=false;}
        void Shot(WeaponShot shot)
        {
            var def=Weapons.State.Definition;var bank=def.shotAudio;
            if(def.delivery!=WeaponDelivery.Bolt)
                WeaponParticleWorld.Ensure().PlayShot(shot,Weapons.LastShot,Weapons.Equipped,Weapons.LastShot?.Seed??(uint)Weapons.RandomSeed);
            if(bank&&bank.shots!=null&&bank.shots.Length>0)
            {
                SoundRequests++;int previous;bool known=lastVariants.TryGetValue(bank,out previous);
                var random=new ShotRandom(unchecked((uint)Weapons.RandomSeed^((uint)SoundRequests*2654435761u)));
                LastSoundIndex=SoundPlaybackSystem.PickVariant(bank.shots.Length,known?previous:-1,(uint)(random.Next()*16777216));
                lastVariants[bank]=LastSoundIndex;LastSound=bank.shots[LastSoundIndex];
                float pitch=def.shotPitch*(1+(random.Next()*2-1)*bank.pitchVariation);
                LastVoice=WeaponAudioWorld.Ensure().Play(bank,LastSound,shot.Origin,pitch,def.shotGainDb);
            }
            if(WeaponBallistics.IsProjectile(def.delivery))return;
            if(Weapons.LastShot!=null)foreach(var pellet in Weapons.LastShot.Pellets)Trace(shot.Origin,pellet.End);
            else Trace(shot.Origin,shot.End);
            if(def.delivery==WeaponDelivery.Bolt)return;
            if(!flash){var obj=new GameObject("ShotLight");obj.transform.SetParent(transform,false);flash=obj.AddComponent<Light>();flash.type=LightType.Point;flash.color=new Color(1,.72f,.3f);flash.range=1.6f;flash.intensity=2;}
            flash.transform.position=shot.Origin;flash.enabled=true;flashTime=.045f;
        }
        void Trace(Vector3 origin,Vector3 end)
        {
            int i=cursor++%traces.Length;
            if(!traces[i])
            {
                var obj=new GameObject("ShotTrace");obj.transform.SetParent(transform,false);var line=obj.AddComponent<LineRenderer>();traces[i]=line;
                line.sharedMaterial=Weapons.Catalog.traceMaterial;line.useWorldSpace=true;line.positionCount=2;line.startWidth=.008f;line.endWidth=.003f;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
            }
            traces[i].SetPosition(0,origin);traces[i].SetPosition(1,end);traces[i].enabled=true;ttl[i]=.065f;
        }
        void Update()
        {
            for(int i=0;i<traces.Length;i++){ttl[i]-=Time.deltaTime;if(ttl[i]<=0&&traces[i])traces[i].enabled=false;}
            flashTime-=Time.deltaTime;if(flash&&flashTime<=0)flash.enabled=false;
        }
    }
}
