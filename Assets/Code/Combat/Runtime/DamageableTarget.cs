using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Combat
{
    public enum HitZone { Head,UpperChest,Abdomen,LowerBody }
    /// <summary>World-space attack impulse (N*s) and application point. Independent of health/armor damage.</summary>
    public readonly struct HitImpact
    {
        public readonly Vector3 Impulse,Point;
        public HitImpact(Vector3 impulse,Vector3 point)
        {
            if(!Finite(impulse)||!Finite(point))throw new ArgumentException("Attack impact must be finite.");
            Impulse=impulse;Point=point;
        }
        static bool Finite(Vector3 value)=>float.IsFinite(value.x)&&float.IsFinite(value.y)&&float.IsFinite(value.z);
    }
    [Serializable]
    public sealed class HitZoneSettings
    {
        public Transform Anchor;
        public Vector3 LocalCenter;
        public float SphereRadius=.2f,InnerRadius=.04f,OuterRadius=.18f;
        public int DamageMultiplier=1;
        public Vector3 Center(Transform owner)=>(Anchor?Anchor:owner).TransformPoint(LocalCenter);
    }
    public readonly struct TargetHit
    {
        public readonly HitZone Zone;
        public readonly float HealthDamage,ArmorDamage;
        public readonly bool ArmorBroken,Killed;
        public readonly Vector3 Direction;
        // Null preserves legacy directional hits; an explicit zero impulse requests a natural collapse.
        public readonly HitImpact? Impact;
        public TargetHit(HitZone zone,float health,float armor,bool broken,bool killed,Vector3 direction=default,HitImpact? impact=null)
        {Zone=zone;HealthDamage=health;ArmorDamage=armor;ArmorBroken=broken;Killed=killed;Direction=direction;Impact=impact;}
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "DamageableTarget")]
    public sealed class DamageableTarget:MonoBehaviour
    {
        static readonly List<DamageableTarget> active=new List<DamageableTarget>();
        public static IReadOnlyList<DamageableTarget> Active=>active;
        public int StableId;
        public float MaximumHealth=200;
        [Range(0,5)] public int HeadArmorGrade=2,TorsoArmorGrade=2;
        public float MaximumHeadArmor,MaximumTorsoArmor;
        [Min(0)] public float HitMultiplier=1,SuppressionRecovery=.2f;
        public HitZoneSettings[] Zones={
            new HitZoneSettings{LocalCenter=new Vector3(0,1.77f,0),SphereRadius=.16f,InnerRadius=.025f,OuterRadius=.13f,DamageMultiplier=2},
            new HitZoneSettings{LocalCenter=new Vector3(0,1.36f,0),SphereRadius=.24f,InnerRadius=.04f,OuterRadius=.19f},
            new HitZoneSettings{LocalCenter=new Vector3(0,1.04f,0),SphereRadius=.22f,InnerRadius=.035f,OuterRadius=.18f},
            new HitZoneSettings{LocalCenter=new Vector3(0,.67f,0),SphereRadius=.24f,InnerRadius=.04f,OuterRadius=.20f}};
        public float Health {get;private set;}
        public float HeadArmor {get;private set;}
        public float TorsoArmor {get;private set;}
        public float Suppression {get;private set;}=1;
        public float LastThreat {get;private set;}
        public int HitCount {get;private set;}
        public TargetHit LastHit {get;private set;}
        public event Action<TargetHit> Damaged;
        public event Action<TargetHit> Incapacitated;
        public event Action Reset;
        public bool Alive=>Health>0&&isActiveAndEnabled;
        bool initialized;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ClearRegistry(){active.Clear();}
        void Awake(){Initialize();}
        void OnEnable(){Initialize();if(!active.Contains(this))active.Add(this);}
        void OnDisable(){active.Remove(this);}
        void Initialize(){if(initialized)return;Validate();initialized=true;ResetTarget();}
        public void Validate()
        {
            if(Zones==null||Zones.Length!=4||!float.IsFinite(MaximumHealth)||MaximumHealth<=0||!float.IsFinite(HitMultiplier)||HitMultiplier<0||
               !float.IsFinite(SuppressionRecovery)||SuppressionRecovery<0||HeadArmorGrade<0||HeadArmorGrade>5||TorsoArmorGrade<0||TorsoArmorGrade>5||
               !float.IsFinite(MaximumHeadArmor)||MaximumHeadArmor<0||!float.IsFinite(MaximumTorsoArmor)||MaximumTorsoArmor<0)
                throw new InvalidOperationException("Invalid combat target: "+name);
            foreach(var zone in Zones)if(zone==null||!float.IsFinite(zone.InnerRadius)||!float.IsFinite(zone.OuterRadius)||zone.OuterRadius<=0||zone.OuterRadius<=zone.InnerRadius||
                !float.IsFinite(zone.SphereRadius)||zone.SphereRadius<=0||zone.DamageMultiplier<1)throw new InvalidOperationException("Invalid hit zones: "+name);
        }
        public Vector3 ZoneCenter(int zone)=>Zones[zone].Center(transform);
        public void ApplyDamage(float amount){ApplyHit(HitZone.UpperChest,amount,0);}
        // Input damage already includes the zone multiplier. Torso zones and pellets share one live pool.
        public TargetHit ApplyHit(HitZone zone,float damage,int penetration,Vector3 direction=default,HitImpact? impact=null)
        {
            if(!float.IsFinite(damage)||damage<=0||Health<=0)return default;
            bool head=zone==HitZone.Head;float old=head?HeadArmor:TorsoArmor;
            var split=CombatMath.SplitDamage(damage,Mathf.Clamp(penetration,0,5),head?HeadArmorGrade:TorsoArmorGrade,old);
            if(head)HeadArmor=old-split.Armor;else TorsoArmor=old-split.Armor;
            Health=Mathf.Max(0,Health-split.Health);HitCount++;
            LastHit=new TargetHit(zone,split.Health,split.Armor,old>0&&old-split.Armor<=.0001f,Health==0,direction,impact);
            if(Health==0) Incapacitated?.Invoke(LastHit);
            Damaged?.Invoke(LastHit);return LastHit;
        }
        public void ApplySuppression(float threat,float efficiency){LastThreat=threat;Suppression=CombatMath.Suppress(Suppression,efficiency,threat);}
        public void Recover(float dt){Suppression=Mathf.Min(1,Suppression+SuppressionRecovery*dt);}
        void Update(){Recover(Time.deltaTime);}
        public void ResetTarget()
        {
            if(!initialized){Initialize();return;}
            Health=MaximumHealth;HeadArmor=MaximumHeadArmor;TorsoArmor=MaximumTorsoArmor;Suppression=1;LastThreat=0;HitCount=0;LastHit=default;
            Reset?.Invoke();
        }
        void OnDrawGizmosSelected(){if(Zones!=null)foreach(var z in Zones)if(z!=null){Gizmos.color=Color.yellow;Gizmos.DrawWireSphere(z.Center(transform),z.SphereRadius);}}
    }
}
