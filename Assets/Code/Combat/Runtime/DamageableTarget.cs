using System;
using System.Collections.Generic;
using Kocp.Health;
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
        public float SphereRadius=.2f,InnerRadius=.04f,OuterRadius=.4025f;
        public int DamageMultiplier=1;
        public Vector3 Center(Transform owner)=>(Anchor?Anchor:owner).TransformPoint(LocalCenter);
    }
    public readonly struct TargetHit
    {
        public readonly HitZone Zone;
        public readonly float HealthDamage,ArmorDamage,DeferredDamage,HealthLost;
        public readonly bool Periodic;
        public readonly bool ArmorBroken,Killed;
        public readonly Vector3 Direction;
        // Null preserves legacy directional hits; an explicit zero impulse requests a natural collapse.
        public readonly HitImpact? Impact;
        public TargetHit(HitZone zone,float health,float armor,bool broken,bool killed,Vector3 direction=default,HitImpact? impact=null,
            float deferred=0,float? healthLost=null,bool periodic=false)
        {Zone=zone;HealthDamage=health;ArmorDamage=armor;ArmorBroken=broken;Killed=killed;Direction=direction;Impact=impact;
            DeferredDamage=deferred;HealthLost=healthLost??health-deferred;Periodic=periodic;}
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "DamageableTarget")]
    [DisallowMultipleComponent]
    public sealed class DamageableTarget:MonoBehaviour
    {
        static readonly List<DamageableTarget> active=new List<DamageableTarget>();
        public static IReadOnlyList<DamageableTarget> Active=>active;
        public int StableId;
        public int DiagnosticLife {get;private set;}=1;
        public HealthSettings HealthConfiguration=new HealthSettings();
        // Setters author the next reset; reads always describe the current life once initialized.
        public float MaximumHealth {get=>replica != null ? replica.Vitals.MaximumHealth : initialized?vitality.MaximumHealth:HealthConfiguration.MaximumHealth;set=>HealthConfiguration.MaximumHealth=value;}
        public float MaximumArmor {get=>replica != null ? replica.Vitals.MaximumArmor : initialized?vitality.MaximumArmor:HealthConfiguration.MaximumArmor;set=>HealthConfiguration.MaximumArmor=value;}
        public int ArmorGrade {get=>replica != null ? replica.Vitals.ArmorGrade : initialized?vitality.ArmorGrade:HealthConfiguration.ArmorGrade;set=>HealthConfiguration.ArmorGrade=value;}
        [Min(0)] public float HitMultiplier=1,SuppressionRecovery=.2f;
        public HitZoneSettings[] Zones={
            new HitZoneSettings{LocalCenter=new Vector3(0,1.77f,0),SphereRadius=.16f,InnerRadius=.025f,OuterRadius=.28f,DamageMultiplier=2},
            new HitZoneSettings{LocalCenter=new Vector3(0,1.36f,0),SphereRadius=.24f,InnerRadius=.04f,OuterRadius=.42f},
            new HitZoneSettings{LocalCenter=new Vector3(0,1.04f,0),SphereRadius=.22f,InnerRadius=.035f,OuterRadius=.4025f},
            new HitZoneSettings{LocalCenter=new Vector3(0,.67f,0),SphereRadius=.24f,InnerRadius=.04f,OuterRadius=.4375f}};
        HealthState vitality;
        public float Health {get{Initialize();return replica != null ? replica.Vitals.Health : vitality.Health;}}
        public float Armor {get{Initialize();return replica != null ? replica.Vitals.Armor : vitality.Armor;}}
        public float TemporaryArmor {get{Initialize();return replica != null ? replica.Vitals.TemporaryArmor : vitality.TemporaryArmor;}}
        public float TemporaryArmorLimit {get{Initialize();return replica != null ? replica.TemporaryArmorLimit : vitality.TemporaryArmorLimit;}}
        public float PendingDamage {get{Initialize();return replica != null ? replica.Vitals.PendingDamage : vitality.PendingDamage;}}
        public float AccuracyMultiplier {get{Initialize();return replica != null ? replica.Vitals.Statuses.AccuracyMultiplier : vitality.Statuses.AccuracyMultiplier;}}
        public float MovementMultiplier {get{Initialize();return replica != null ? replica.Vitals.Statuses.MovementMultiplier : vitality.Statuses.MovementMultiplier;}}
        public float EffectiveHitMultiplier {get{Initialize();return HitMultiplier*(replica != null ? replica.Vitals.Statuses.HitMultiplier : vitality.Statuses.HitMultiplier);}}
        public HealthSnapshot Vitals {get{Initialize();return replica != null ? replica.Vitals : vitality.Snapshot;}}
        public float Suppression {get;private set;}=1;
        public float LastThreat {get;private set;}
        public int HitCount {get;private set;}
        public TargetHit LastHit {get;private set;}
        public event Action<TargetHit> Damaged;
        public event Action<TargetHit> Incapacitated;
        public event Action<RestorationResult> Restored;
        public event Action Reset;
        public bool Alive=>Health>0&&isActiveAndEnabled;
        bool initialized;
        public bool AutomaticSimulation { get; set; } = true;
        public bool HasSimulationAuthority { get; set; } = true;
        bool applyingHit;
        HitZone currentZone;
        Vector3 currentDirection,previousPosition;
        HitImpact? currentImpact;
        CombatHealthTrace traceAdvance;
        bool traceAdvancing;
        TraceVitals traceBeforeHit;
        float traceIncoming;
        int tracePenetration;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ClearRegistry(){active.Clear();}
        void Awake(){Initialize();}
        void OnEnable(){Initialize();previousPosition=transform.position;if(!active.Contains(this))active.Add(this);}
        void OnDisable(){active.Remove(this);}
        void Initialize()
        {
            if(initialized)return;
            Validate();vitality=new HealthState(HealthConfiguration);vitality.Damaged+=OnHealthDamage;
            vitality.Restored+=OnRestored;
            initialized=true;previousPosition=transform.position;
        }
        public void Validate()
        {
            if(HealthConfiguration==null)throw new InvalidOperationException("Missing health configuration: "+name);
            HealthConfiguration.Validate();
            if(Zones==null||Zones.Length!=4||!float.IsFinite(HitMultiplier)||HitMultiplier<0||
               !float.IsFinite(SuppressionRecovery)||SuppressionRecovery<0)
                throw new InvalidOperationException("Invalid combat target: "+name);
            foreach(var zone in Zones)if(zone==null||!float.IsFinite(zone.InnerRadius)||!float.IsFinite(zone.OuterRadius)||zone.OuterRadius<=0||zone.OuterRadius<=zone.InnerRadius||
                !float.IsFinite(zone.SphereRadius)||zone.SphereRadius<=0||zone.DamageMultiplier<1)throw new InvalidOperationException("Invalid hit zones: "+name);
        }
        public Vector3 ZoneCenter(int zone)=>Zones[zone].Center(transform);
        public void ApplyDamage(float amount){ApplyHit(HitZone.UpperChest,amount,0);}
        // Input includes the zone multiplier exactly once. Every zone and pellet uses the same full-body armor pool.
        public TargetHit ApplyHit(HitZone zone,float damage,int penetration,Vector3 direction=default,HitImpact? impact=null)
        {
            if(!HasSimulationAuthority)return default;
            if(!float.IsFinite(damage)||damage<=0||Health<=0)
            {
                if(CombatTrace.Enabled)CombatTrace.Write(new CombatHealthTrace{kind="damage_ignored",target=new TraceActor(this),
                    reason=Health<=0?"already_dead":"invalid_damage",after=new TraceVitals(Vitals)});
                return default;
            }
            if((int)zone<0||(int)zone>=4)throw new ArgumentOutOfRangeException(nameof(zone));
            bool wasApplying=applyingHit;var oldZone=currentZone;var oldDirection=currentDirection;var oldImpact=currentImpact;
            var oldTraceBefore=traceBeforeHit;float oldIncoming=traceIncoming;int oldPenetration=tracePenetration;
            if(CombatTrace.Enabled)
            {CombatTrace.Observe(this);traceBeforeHit=new TraceVitals(Vitals);traceIncoming=damage;tracePenetration=Mathf.Clamp(penetration,0,5);}
            applyingHit=true;currentZone=zone;currentDirection=direction;currentImpact=impact;
            try
            {
                var result=vitality.ApplyDamage(damage,Mathf.Clamp(penetration,0,5));
                return ToHit(result,zone,direction,impact);
            }
            finally{applyingHit=wasApplying;currentZone=oldZone;currentDirection=oldDirection;currentImpact=oldImpact;
                traceBeforeHit=oldTraceBefore;traceIncoming=oldIncoming;tracePenetration=oldPenetration;}
        }
        static TargetHit ToHit(HealthDamage result,HitZone zone,Vector3 direction,HitImpact? impact)=>
            new TargetHit(zone,result.HealthDamageAmount,result.ArmorDamage,result.ArmorBroken,result.Killed,direction,impact,
                result.DeferredDamage,result.HealthLost,result.Kind!=HealthDamageKind.Direct);
        void OnHealthDamage(HealthDamage result)
        {
            bool direct=applyingHit&&result.Kind==HealthDamageKind.Direct;
            if(CombatTrace.Enabled)
            {
                var record=!direct&&traceAdvancing?(traceAdvance??(traceAdvance=new CombatHealthTrace{kind="health_tick"})):new CombatHealthTrace{kind="damage",target=new TraceActor(this),
                    before=direct?traceBeforeHit:null,after=new TraceVitals(Vitals),damageKind=result.Kind.ToString(),
                    zone=direct?currentZone.ToString():null,incoming=direct?traceIncoming:0,penetration=direct?tracePenetration:0,sourceId=result.SourceId};
                record.healthDamage+=result.HealthDamageAmount;record.healthLost+=result.HealthLost;record.armorDamage+=result.ArmorDamage;
                record.temporaryArmorDamage+=result.TemporaryArmorDamage;record.deferredDamage+=result.DeferredDamage;
                record.killed|=result.Killed;record.armorBroken|=result.ArmorBroken;
                if(record==traceAdvance&&result.Killed)record.after=new TraceVitals(Vitals);
                if(!direct)record.periodicKinds|=1<<(int)result.Kind;
                if(record!=traceAdvance)CombatTrace.Write(record);
            }
            // Debt and status deaths have no fresh ballistic impulse and do not replay an earlier hit.
            var hit=ToHit(result,direct?currentZone:HitZone.UpperChest,direct?currentDirection:Vector3.zero,
                direct?currentImpact:new HitImpact(Vector3.zero,ZoneCenter((int)HitZone.UpperChest)));
            if(direct)HitCount++;
            LastHit=hit;
            if(hit.Killed)Incapacitated?.Invoke(hit);
            Damaged?.Invoke(hit);
        }
        void OnRestored(RestorationResult result)
        {
            if(CombatTrace.Enabled)
            {
                if(traceAdvancing)
                {
                    if(traceAdvance==null)traceAdvance=new CombatHealthTrace{kind="health_tick"};
                    traceAdvance.restoredHealth+=result.Health;traceAdvance.restoredArmor+=result.Armor;
                }
                else CombatTrace.Write(new CombatHealthTrace{kind="restoration",target=new TraceActor(this),after=new TraceVitals(Vitals),
                    restoredHealth=result.Health,restoredArmor=result.Armor,sourceId=result.SourceId,reason=result.Kind.ToString()});
            }
            Restored?.Invoke(result);
        }
        public float Heal(float amount,int sourceId=0){if(!HasSimulationAuthority)return 0;Initialize();return vitality.Heal(amount,sourceId);}
        public float RepairArmor(float amount,int sourceId=0){if(!HasSimulationAuthority)return 0;Initialize();return vitality.RepairArmor(amount,sourceId);}
        public float AddTemporaryArmor(float amount){if(!HasSimulationAuthority)return 0;Initialize();return vitality.AddTemporaryArmor(amount);}
        public float AddTemporaryArmor(float amount,float limit,float duration){if(!HasSimulationAuthority)return 0;Initialize();return vitality.AddTemporaryArmor(amount,limit,duration);}
        public bool ApplyStatus(HealthStatus status,float intensity,int sourceId=0){if(!HasSimulationAuthority)return false;Initialize();return vitality.ApplyStatus(status,intensity,sourceId);}
        public bool Cleanse(){if(!HasSimulationAuthority)return false;Initialize();return vitality.Cleanse();}
        public bool TryActivateDeferral(){if(!HasSimulationAuthority)return false;Initialize();return vitality.TryActivateDeferral();}
        public bool SetRestoration(int sourceId,float healthPerSecond,float armorPerSecond,float duration)
        {if(!HasSimulationAuthority)return false;Initialize();return vitality.SetRestoration(sourceId,healthPerSecond,armorPerSecond,duration);}
        public void RemoveRestoration(int sourceId){if(!HasSimulationAuthority)return;Initialize();vitality.RemoveRestoration(sourceId);}
        public void ApplySuppression(float threat,float efficiency){if(!HasSimulationAuthority)return;LastThreat=threat;Suppression=CombatMath.Suppress(Suppression,efficiency,threat);}
        public void Recover(float dt){if(HasSimulationAuthority)Suppression=Mathf.Min(1,Suppression+SuppressionRecovery*dt);}
        public void Advance(float dt,bool moving=false)
        {
            if(!HasSimulationAuthority)return;
            Initialize();
            if(!CombatTrace.Enabled){vitality.Advance(dt,moving);Recover(dt);return;}
            CombatTrace.Observe(this);
            var before=Vitals;int life=DiagnosticLife;
            var previous=traceAdvance;bool wasAdvancing=traceAdvancing;traceAdvance=null;traceAdvancing=true;
            try{vitality.Advance(dt,moving);Recover(dt);}
            finally
            {
                var record=traceAdvance;traceAdvance=previous;traceAdvancing=wasAdvancing;
                var after=Vitals;
                if(record!=null||before.TemporaryArmor!=after.TemporaryArmor||before.PendingDamage!=after.PendingDamage)
                {
                    if(record==null)record=new CombatHealthTrace{kind="health_tick"};
                    record.target=new TraceActor(this);record.target.life=life;
                    record.before=new TraceVitals(before);
                    if(life==DiagnosticLife)record.after=new TraceVitals(after);
                    if(life!=DiagnosticLife)record.reason="life_reset_during_advance";
                    using var traceScope=CombatTrace.UseShot(0);
                    CombatTrace.Write(record);
                }
            }
        }
        void Update()
        {
            if(!AutomaticSimulation)return;
            float dt=Time.deltaTime;
            bool moving=Vector3.ProjectOnPlane(transform.position-previousPosition,Vector3.up).sqrMagnitude>dt*dt*.01f;
            previousPosition=transform.position;Advance(dt,moving);
        }
        public void ResetTarget()
        {
            if(!HasSimulationAuthority)return;
            Initialize();Validate();vitality.Reset(HealthConfiguration);
            DiagnosticLife++;CombatTrace.Observe(this);
            Suppression=1;LastThreat=0;HitCount=0;LastHit=default;previousPosition=transform.position;
            Reset?.Invoke();
        }
        void OnDrawGizmosSelected(){if(Zones!=null)foreach(var z in Zones)if(z!=null){Gizmos.color=Color.yellow;Gizmos.DrawWireSphere(z.Center(transform),z.SphereRadius);}}
    
        CombatReplicaState replica;
        public CombatReplicaState CaptureReplica()
        {
            var v = Vitals; var s = v.Statuses;
            return new CombatReplicaState { Life = DiagnosticLife, Hits = HitCount, Grade = v.ArmorGrade,
                Health = v.Health, MaximumHealth = v.MaximumHealth, Armor = v.Armor, MaximumArmor = v.MaximumArmor,
                TemporaryArmor = v.TemporaryArmor, TemporaryArmorLimit = TemporaryArmorLimit, PendingDamage = v.PendingDamage,
                RegenerationWait = v.RegenerationWait, DeferralRemaining = v.DeferralRemaining, DeferralCooldown = v.DeferralCooldown,
                Suppression = Suppression, LastThreat = LastThreat, Burning = s.Burning, Bleeding = s.Bleeding,
                Poison = s.Poison, Concussion = s.Concussion, Revealed = s.Revealed,
                BleedingImmunity = s.BleedingImmunity, PoisonImmunity = s.PoisonImmunity,
                MovementMultiplier = s.MovementMultiplier, AccuracyMultiplier = s.AccuracyMultiplier, HitMultiplier = s.HitMultiplier };
        }
        // State replacement emits no damage or restoration transaction. Transient feedback is delivered separately.
        public void ApplyReplica(CombatReplicaState value)
        {
            if (HasSimulationAuthority) throw new InvalidOperationException("Cannot overwrite authoritative health with a replica.");
            if (value == null || !value.IsValid) throw new ArgumentException("Invalid combat replica.");
            replica = value; DiagnosticLife = value.Life; HitCount = value.Hits;
            Suppression = value.Suppression; LastThreat = value.LastThreat;
        }
        public void PresentReplicaHit(TargetHit hit)
        { if (HasSimulationAuthority) return; LastHit = hit; Damaged?.Invoke(hit); }
    
    }
}
