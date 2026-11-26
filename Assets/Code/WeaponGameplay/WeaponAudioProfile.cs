using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Kocp.WeaponGameplay
{
    [CreateAssetMenu(menuName="KOCP/Game/Weapon Audio Profile")]
    public sealed class WeaponAudioProfile:ScriptableObject
    {
        public string id,sourceModel;
        public AudioClip[] shots;
        public AudioMixerGroup output;
        public float gainDb=-3,minDistance=2,maxDistance=70,pitchVariation=.015f;
        public void Validate()
        {
            if(string.IsNullOrEmpty(id)||shots==null||shots.Length<2||!output)throw new InvalidOperationException("Incomplete gun audio bank: "+name);
            foreach(var clip in shots)if(!clip||clip.channels!=1||clip.frequency!=48000||clip.length<=0||clip.length>1.5f)throw new InvalidOperationException("Invalid gunshot clip: "+name);
            if(!float.IsFinite(gainDb)||gainDb>0||gainDb< -30||!float.IsFinite(minDistance)||minDistance<=0||!float.IsFinite(maxDistance)||maxDistance<=minDistance||!float.IsFinite(pitchVariation)||pitchVariation<0||pitchVariation>.05f)
                throw new InvalidOperationException("Invalid gun audio tuning: "+name);
        }
        // Local audio randomness must never consume the hit resolver's random sequence.
        public static int PickVariant(int count,int previous,uint random)
        {
            if(count<=0)throw new ArgumentOutOfRangeException(nameof(count));
            if(count==1)return 0;
            if(previous<0||previous>=count)return (int)(random%(uint)count);
            int index=(int)(random%(uint)(count-1));return index>=previous?index+1:index;
        }
    }
}
