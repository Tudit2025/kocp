using System;
using System.Linq;
using UnityEngine;
using Kocp.WeaponAssets;
using Kocp.Projectiles;

namespace Kocp.WeaponGameplay
{
    public enum WeaponFireMode { SemiAutomatic, Automatic, Burst }
    public enum WeaponSlot { Primary, Secondary, Heavy }
    public enum WeaponDelivery { Bullet, Bolt, Grenade, Rocket, GuidedRocket }
    public enum WeaponAccuracyState { Unaimed, Aimed }
    [CreateAssetMenu(menuName="KOCP/Game/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string id,displayName;
        // External tuning owns this value; existing serialized weapon assets retain their layout.
        [NonSerialized] public float viewDistanceMultiplier=1;
        public GameObject visualPrefab;
        public WeaponAssetProfile animationProfile;
        public WeaponFireMode fireMode;
        public WeaponSlot slot;
        public WeaponDelivery delivery;
        [Range(2,5)] public int burstCount=3;
        public float burstRecovery=.24f;
        public Texture2D hudIcon;
        [Header("Static attachments")]
        public WeaponAttachmentSlot[] attachmentSlots = Array.Empty<WeaponAttachmentSlot>();
        [Header("Heavy projectile prototype")]
        public float projectileSpeed=28,blastRadius=3;
        public ProjectileProfile projectileProfile;
        public ProjectileLaunchSettings projectileLaunch = ProjectileLaunchSettings.Contact();
        public int capacity=30,initialReserve=90,pellets=1;
        public float secondsPerShot=.12f,damage=19f,range=80;
        public bool manualCycle;
        public float cycleSeconds=.55f;
        [Header("Gunplay v0.2 — prototype tuning")]
        public int gunplayVersion;
        [Range(0,5)] public int penetration=2;
        [Header("Spread cone half-angles (degrees)")]
        [Min(0)] public float aimedHalfAngleDegrees=WeaponSpreadMath.MinimumHalfAngleDegrees;
        [Min(0)] public float unaimedHalfAngleDegrees=3.52f;
        [Min(0)] public float maxHalfAngleDegrees=WeaponSpreadMath.MaximumHalfAngleDegrees;
        [Min(0), Tooltip("Degrees added once per accepted shot, including a whole shotgun shell.")]
        public float bloomPerShotDegrees=.7425f;
        [Min(0), Tooltip("Exponential recovery rate (1/s) for both stance and shot spread.")]
        public float spreadRecoveryRate=5.5f;
        public float SpreadSpanDegrees => maxHalfAngleDegrees-aimedHalfAngleDegrees;
        public float SpreadFraction(float halfAngleDegrees) => Mathf.InverseLerp(aimedHalfAngleDegrees,maxHalfAngleDegrees,halfAngleDegrees);
#if UNITY_EDITOR
        // Serialized inputs for WeaponGunplaySetup's one-time conversion of pre-v6 definitions.
        [HideInInspector] public float baseAccuracy=.96f, unaimedAccuracyMultiplier=.5f, bloomPerShot=.135f, bloomRecovery=.88f, accuracyRecoveryElasticity=6;
#endif
        [Min(0), Tooltip("Horizontal left/right angular speed of the weapon's +Z direction below which aim remains stable (degrees/second).")]
        public float rotationAccuracyFreeSpeed=15;
        [Min(.01f), Tooltip("Horizontal angular speed that reaches the maximum rotation accuracy penalty (degrees/second).")]
        public float rotationAccuracyMaxSpeed=360;
        [Range(0,1), Tooltip("Fraction of the remaining spread range added at maximum turn speed.")]
        public float rotationAccuracyMaxLoss=.65f/3f;
        [Tooltip("Recoil strength drives bounded camera shake and accuracy-scaled aim jitter; recovery is world metres/second.")]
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
            WeaponAttachmentSlot.Validate(this);
            if(!float.IsFinite(viewDistanceMultiplier)||viewDistanceMultiplier<1||viewDistanceMultiplier>10)throw new InvalidOperationException("viewDistanceMultiplier must be between 1 and 10: "+id);
            if(projectileProfile)projectileProfile.Validate();
            if(shotAudio)shotAudio.Validate();
            if(!float.IsFinite(shotPitch)||shotPitch<.8f||shotPitch>1.2f||!float.IsFinite(shotGainDb)||shotGainDb< -12||shotGainDb>3)throw new InvalidOperationException("Invalid shot audio tuning: "+id);
            if(string.IsNullOrWhiteSpace(id)||!visualPrefab||!animationProfile||animationProfile.id!=id)throw new InvalidOperationException("Invalid weapon identity/prefab/profile: "+name);
            if(capacity<=0||capacity>200||initialReserve<0||pellets<1||pellets>16||!float.IsFinite(secondsPerShot)||secondsPerShot<.04f||!float.IsFinite(damage)||damage<=0||!float.IsFinite(range)||range<=0||!float.IsFinite(cycleSeconds)||cycleSeconds<=0)throw new InvalidOperationException("Invalid gameplay values: "+id);
            var binding=visualPrefab.GetComponent<WeaponAssetBinding>();
            if(penetration<0||penetration>5||!float.IsFinite(aimedHalfAngleDegrees)||aimedHalfAngleDegrees<0||
               !float.IsFinite(unaimedHalfAngleDegrees)||unaimedHalfAngleDegrees<aimedHalfAngleDegrees||
               !float.IsFinite(maxHalfAngleDegrees)||maxHalfAngleDegrees<unaimedHalfAngleDegrees||maxHalfAngleDegrees>=90||
               !float.IsFinite(bloomPerShotDegrees)||bloomPerShotDegrees<0||!float.IsFinite(spreadRecoveryRate)||spreadRecoveryRate<0||
               !float.IsFinite(rotationAccuracyFreeSpeed)||rotationAccuracyFreeSpeed<0||
               !float.IsFinite(rotationAccuracyMaxSpeed)||rotationAccuracyMaxSpeed<=rotationAccuracyFreeSpeed||
               !float.IsFinite(rotationAccuracyMaxLoss)||rotationAccuracyMaxLoss<0||rotationAccuracyMaxLoss>1||
               !float.IsFinite(recoilPerShot)||recoilPerShot<0||!float.IsFinite(recoilRecovery)||recoilRecovery<0||!float.IsFinite(maximumRecoil)||maximumRecoil<0||
               !float.IsFinite(pelletSpacingDegrees)||pelletSpacingDegrees<0||(pellets-1)*pelletSpacingDegrees>180||
               !float.IsFinite(suppressionEfficiency)||suppressionEfficiency<0||suppressionEfficiency>1||
               !float.IsFinite(impactImpulsePerDamage)||impactImpulsePerDamage<0)
                throw new InvalidOperationException("Invalid gunplay values: "+id);
            if(!Enum.IsDefined(typeof(WeaponSlot),slot)||!Enum.IsDefined(typeof(WeaponDelivery),delivery)||
                !Enum.IsDefined(typeof(WeaponFireMode),fireMode)||burstCount<2||burstCount>5||!float.IsFinite(burstRecovery)||burstRecovery<0||
                !float.IsFinite(projectileSpeed)||projectileSpeed<=0||!float.IsFinite(blastRadius)||blastRadius<=0)
                throw new InvalidOperationException("Invalid weapon slot / delivery: "+id);
            if(!binding||binding.profile!=animationProfile||!binding.AimFrame||!binding.Muzzle||!binding.PrimaryGrip||!binding.SupportGrip||
                (slot!=WeaponSlot.Secondary&&!binding.StockContact))throw new InvalidOperationException("Missing weapon bindings: "+id);
            if(visualPrefab.transform.localScale!=Vector3.one)throw new InvalidOperationException("Weapon must use metre scale: "+id);
            if(animationProfile.poses==null||animationProfile.poses.Length!=3||new[]{"Aim","Sprint","Reload"}.Any(n=>animationProfile.poses.Count(p=>p!=null&&p.name==n)!=1))throw new InvalidOperationException("Aim, Sprint and Reload poses are required: "+id);
            if(animationProfile.reloadStages==null||animationProfile.reloadStages.Length==0||animationProfile.reloadStages.Any(s=>s==null||!float.IsFinite(s.seconds)||s.seconds<.01f||!float.IsFinite(s.eventTimeNormalized)||s.eventTimeNormalized<0||s.eventTimeNormalized>1||(s.hand!="Primary"&&s.hand!="Support")))throw new InvalidOperationException("Invalid reload stages: "+id);
            switch(animationProfile.feedStyle)
            {
                case FeedStyle.Magazine:if(!binding.Magazine||!binding.MagazineSocket||!binding.MagazineGrip)throw new InvalidOperationException("Missing magazine markers: "+id);break;
                case FeedStyle.Tube:if(!binding.LoadingPort)throw new InvalidOperationException("Missing loading port: "+id);break;
                case FeedStyle.Belt:if(!binding.FeedTray)throw new InvalidOperationException("Missing feed tray: "+id);break;
                case FeedStyle.Cylinder:case FeedStyle.Launcher:case FeedStyle.Crossbow:
                    if(!binding.LoadingPort)throw new InvalidOperationException("Missing loading port: "+id);break;
            }
        }
    }
}
