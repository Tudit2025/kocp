using System;
using System.Linq;
using UnityEngine;
using Kocp.WeaponAssets;

namespace Kocp.WeaponGameplay
{
    public enum WeaponFireMode { SemiAutomatic, Automatic }
    public enum WeaponAccuracyState { Unaimed, Aimed }
    [CreateAssetMenu(menuName="KOCP/Game/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string id,displayName;
        public GameObject visualPrefab;
        public WeaponAssetProfile animationProfile;
        public WeaponFireMode fireMode;
        public int capacity=30,initialReserve=90,pellets=1;
        public float secondsPerShot=.12f,damage=25,range=80,spreadDegrees=.35f;
        public bool manualCycle;
        public float cycleSeconds=.55f;
        [Header("Gunplay v0.2 — prototype tuning")]
        public int gunplayVersion;
        [Range(0,5)] public int penetration=2;
        public float baseAccuracy=.8f;
        [Range(0,1), Tooltip("Fraction of normal accuracy while moving or holding without deliberate aim.")]
        public float unaimedAccuracyMultiplier=.6f;
        [Tooltip("Accuracy loss added once per accepted shot, including a whole shotgun shell.")]
        public float bloomPerShot=.0675f;
        [Tooltip("Accuracy recovered per second, shared by shot bloom and improving accuracy states.")]
        public float bloomRecovery=.44f;
        public float recoilPerShot=.12f,recoilRecovery=.65f,maximumRecoil=1.2f;
        public float pelletSpacingDegrees=3,suppressionEfficiency=.2f;
        [Header("Ragdoll impact")]
        [Tooltip("Impulse (N*s) per point of base projectile damage. Hit-zone multipliers and armor do not change momentum.")]
        [Min(0)] public float impactImpulsePerDamage=1.1f;
        [Header("Gunshot audio — category approximation")]
        public WeaponAudioProfile shotAudio;
        public float shotPitch=1,shotGainDb;
        public void Validate()
        {
            if(shotAudio)shotAudio.Validate();
            if(!float.IsFinite(shotPitch)||shotPitch<.8f||shotPitch>1.2f||!float.IsFinite(shotGainDb)||shotGainDb< -12||shotGainDb>3)throw new InvalidOperationException("Invalid shot audio tuning: "+id);
            if(string.IsNullOrWhiteSpace(id)||!visualPrefab||!animationProfile||animationProfile.id!=id)throw new InvalidOperationException("Invalid weapon identity/prefab/profile: "+name);
            if(capacity<=0||capacity>200||initialReserve<0||pellets<1||pellets>16||!float.IsFinite(secondsPerShot)||secondsPerShot<.04f||!float.IsFinite(damage)||damage<=0||!float.IsFinite(range)||range<=0||!float.IsFinite(spreadDegrees)||spreadDegrees<0||spreadDegrees>15||!float.IsFinite(cycleSeconds)||cycleSeconds<=0)throw new InvalidOperationException("Invalid gameplay values: "+id);
            var binding=visualPrefab.GetComponent<WeaponAssetBinding>();
            if(penetration<0||penetration>5||!float.IsFinite(baseAccuracy)||baseAccuracy<0||
               !float.IsFinite(unaimedAccuracyMultiplier)||unaimedAccuracyMultiplier<0||unaimedAccuracyMultiplier>1||
               !float.IsFinite(bloomPerShot)||bloomPerShot<0||!float.IsFinite(bloomRecovery)||bloomRecovery<0||
               !float.IsFinite(recoilPerShot)||recoilPerShot<0||!float.IsFinite(recoilRecovery)||recoilRecovery<0||!float.IsFinite(maximumRecoil)||maximumRecoil<0||
               !float.IsFinite(pelletSpacingDegrees)||pelletSpacingDegrees<0||(pellets-1)*pelletSpacingDegrees>180||
               !float.IsFinite(suppressionEfficiency)||suppressionEfficiency<0||suppressionEfficiency>1||
               !float.IsFinite(impactImpulsePerDamage)||impactImpulsePerDamage<0)
                throw new InvalidOperationException("Invalid gunplay values: "+id);
            if(!binding||binding.profile!=animationProfile||!binding.AimFrame||!binding.Muzzle||!binding.PrimaryGrip||!binding.SupportGrip||!binding.StockContact)throw new InvalidOperationException("Missing weapon bindings: "+id);
            if(visualPrefab.transform.localScale!=Vector3.one)throw new InvalidOperationException("Weapon must use metre scale: "+id);
            if(animationProfile.poses==null||animationProfile.poses.Length!=3||new[]{"Aim","Sprint","Reload"}.Any(n=>animationProfile.poses.Count(p=>p!=null&&p.name==n)!=1))throw new InvalidOperationException("Aim, Sprint and Reload poses are required: "+id);
            if(animationProfile.reloadStages==null||animationProfile.reloadStages.Length==0||animationProfile.reloadStages.Any(s=>s==null||!float.IsFinite(s.seconds)||s.seconds<.01f||!float.IsFinite(s.eventTimeNormalized)||s.eventTimeNormalized<0||s.eventTimeNormalized>1||(s.hand!="Primary"&&s.hand!="Support")))throw new InvalidOperationException("Invalid reload stages: "+id);
            switch(animationProfile.feedStyle)
            {
                case FeedStyle.Magazine:if(!binding.Magazine||!binding.MagazineSocket||!binding.MagazineGrip)throw new InvalidOperationException("Missing magazine markers: "+id);break;
                case FeedStyle.Tube:if(!binding.LoadingPort)throw new InvalidOperationException("Missing loading port: "+id);break;
                case FeedStyle.Belt:if(!binding.FeedTray)throw new InvalidOperationException("Missing feed tray: "+id);break;
            }
        }
    }
}
