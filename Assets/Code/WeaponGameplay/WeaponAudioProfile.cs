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
    }
}
