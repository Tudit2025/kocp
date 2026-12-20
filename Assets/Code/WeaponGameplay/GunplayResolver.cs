using Kocp.Combat;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public sealed class AimCandidate
    {
        public DamageableTarget Target;
        public readonly float[] Weights=new float[4],Probabilities=new float[4];
        public readonly Vector3[] Centers=new Vector3[4];
        public readonly int[] Multipliers=new int[4];
        public bool[] Visible;
        public float Weight,Threat,Distance;
    }
    public sealed class PelletResolution
    {
        public Vector3 NominalSample,Sample,End,TargetOffset;
        public Vector3 NominalDirection,Direction;
        public Vector2 AngularOffsetDegrees;
        // Physical contact for presentation only. AA damage may succeed without a collider contact.
        public RaycastHit SurfaceHit;
        public bool HasSurfaceHit => SurfaceHit.collider;
        public readonly List<AimCandidate> Candidates=new List<AimCandidate>();
        public DamageableTarget Target;
        public HitZone Zone;
        public float PreArmorDamage;
        public TargetHit Damage;
    }
    public sealed class ThreatResolution
    {
        public DamageableTarget Target;
        public float Threat,Before,After;
    }
    public sealed class GunplayShot
    {
        public uint Seed;
        public Vector3 Origin,Cursor;
        public float Suppression,BloomDegrees,StanceSpreadDegrees,SpreadHalfAngleDegrees;
        public bool Blocked;
        public PelletResolution[] Pellets;
        public readonly List<ThreatResolution> Threats=new List<ThreatResolution>();
        public int Hits {get{int n=0;foreach(var p in Pellets)if(p.Target)n++;return n;}}
        public float HealthDamage {get{float n=0;foreach(var p in Pellets)n+=p.Damage.HealthDamage;return n;}}
        public float ArmorDamage {get{float n=0;foreach(var p in Pellets)n+=p.Damage.ArmorDamage;return n;}}
    }
    public static class GunplayResolver
    {
        // Capture every candidate and random outcome before applying any damage or suppression.
        public static GunplayShot Resolve(WeaponDefinition weapon,Vector3 origin,Vector3 cursor,
            float bloomDegrees,float shooterSuppression,IReadOnlyList<DamageableTarget> targets,Func<DamageableTarget,int,bool> visible,
            uint seed,bool blocked=false,Vector3 obstruction=default,Func<float> random=null,float stanceSpreadDegrees=0,
            Func<float> spreadRandom=null,Func<Vector3,float> unobstructedDistance=null,
            Func<PelletResolution,RaycastHit> surfaceHitResolver=null,Func<DamageableTarget,Vector3> targetOffset=null)
        {
            var shot=new GunplayShot{Seed=seed,Origin=origin,Cursor=cursor,BloomDegrees=bloomDegrees,StanceSpreadDegrees=stanceSpreadDegrees,Suppression=shooterSuppression,
                Blocked=blocked,Pellets=new PelletResolution[weapon.pellets]};
            var rng=new ShotRandom(seed);if(random==null)random=rng.Next;
            // Dispersion has its own stream: sampling never consumes the AA damage rolls.
            var dispersion=new ShotRandom(seed^0x51633e2du);if(spreadRandom==null)spreadRandom=dispersion.Next;
            shot.SpreadHalfAngleDegrees=WeaponSpreadMath.HalfAngleDegrees(weapon,stanceSpreadDegrees,bloomDegrees,shooterSuppression);
            var snapshots=new List<AimCandidate>();
            if(!blocked)foreach(var target in targets)
            {
                if(!target||!target.Alive)continue;
                CombatTrace.Observe(target);
                Vector3 translation=targetOffset?.Invoke(target)??Vector3.zero;
                var snapshot=new AimCandidate{Target=target,Distance=Vector3.Distance(origin,target.ZoneCenter(1)+translation),
                    Visible=CombatTrace.Enabled?new bool[4]:null};
                if(snapshot.Distance>=2*weapon.range)
                {
                    if(CombatTrace.Enabled)CombatTrace.Write(new WeaponCandidateTrace{kind="target_excluded",target=new TraceActor(target),
                        reason="outside_max_range",distance=snapshot.Distance,rangeFactor=0});
                    continue;
                }
                // Accuracy and shooter status already determine the actual ray's dispersion.
                // Once sampled, hit probability depends only on geometry and range falloff.
                float rangeFactor=GunplayMath.RangeFactor(snapshot.Distance,weapon.range);
                for(int z=0;z<4;z++)
                {
                    snapshot.Centers[z]=target.ZoneCenter(z)+translation;snapshot.Multipliers[z]=target.Zones[z].DamageMultiplier;
                    bool zoneVisible=visible==null||visible(target,z);
                    if(snapshot.Visible!=null)snapshot.Visible[z]=zoneVisible;
                    snapshot.Weights[z]=zoneVisible?rangeFactor:0;
                }
                snapshots.Add(snapshot);
            }
            var threatMisses=new Dictionary<DamageableTarget,float>();
            for(int k=0;k<weapon.pellets;k++)
            {
                if(CombatTrace.Enabled)CombatTrace.CurrentPellet=k;
                Vector3 nominal=GunplayMath.Sample(origin,cursor,k,weapon.pellets,weapon.pelletSpacingDegrees);
                Vector3 nominalDirection=(nominal-origin).normalized;
                Vector2 angularOffset=WeaponSpreadMath.SampleAngularOffset(spreadRandom,shot.SpreadHalfAngleDegrees);
                Vector3 direction=WeaponSpreadMath.RotateDirection(nominalDirection,angularOffset);
                // Diagnostic marker on the already-rotated ray. This is not an intended impact point.
                Vector3 sample=origin+direction*Vector3.Distance(origin,nominal);
                float clearDistance=unobstructedDistance!=null?Mathf.Clamp(unobstructedDistance(direction),0,weapon.range*2):weapon.range*2;
                var pellet=new PelletResolution{NominalSample=nominal,Sample=sample,NominalDirection=nominalDirection,Direction=direction,
                    AngularOffsetDegrees=angularOffset,End=blocked?obstruction:origin+direction*clearDistance};shot.Pellets[k]=pellet;
                foreach(var snap in snapshots)
                {
                    var c=new AimCandidate{Target=snap.Target,Distance=snap.Distance};float miss=1;
                    for(int z=0;z<4;z++)
                    {
                        var zone=c.Target.Zones[z];c.Centers[z]=snap.Centers[z];c.Multipliers[z]=snap.Multipliers[z];
                        float d=GunplayMath.RayDistance(origin,direction,c.Centers[z]);
                        float depth=Vector3.Dot(c.Centers[z]-origin,direction);
                        c.Weights[z]=depth<=clearDistance?GunplayMath.BaseWeight(d,zone.InnerRadius,zone.OuterRadius)*snap.Weights[z]:0;
                        c.Probabilities[z]=Mathf.Clamp01(c.Weights[z]);c.Weight+=c.Weights[z];miss*=1-c.Probabilities[z];
                    }
                    c.Threat=1-miss;
                    WeaponTrace.Candidate(weapon,c,snap,origin,direction,clearDistance);
                    if(c.Weight<=0)continue;
                    pellet.Candidates.Add(c);
                    float previous;threatMisses.TryGetValue(c.Target,out previous);
                    threatMisses[c.Target]=(threatMisses.ContainsKey(c.Target)?previous:1)*(1-c.Threat);
                }
                pellet.Candidates.Sort((a,b)=>{int cmp=b.Weight.CompareTo(a.Weight);if(cmp==0)cmp=a.Distance.CompareTo(b.Distance);if(cmp==0)cmp=a.Target.StableId.CompareTo(b.Target.StableId);if(cmp==0)cmp=a.Target.GetInstanceID().CompareTo(b.Target.GetInstanceID());return cmp;});
                foreach(var c in pellet.Candidates)
                {
                    for(int z=0;z<4;z++)
                    {
                        if(!(c.Probabilities[z]>0))continue;
                        float roll=random();
                        bool passed=roll<c.Probabilities[z];
                        if(CombatTrace.Enabled)CombatTrace.Write(new WeaponRollTrace{kind="hit_roll",target=new TraceActor(c.Target),
                            zone=((HitZone)z).ToString(),probability=c.Probabilities[z],roll=roll,passed=passed});
                        if(!passed)continue;
                        pellet.Target=c.Target;pellet.Zone=(HitZone)z;
                        pellet.TargetOffset=c.Centers[z]-c.Target.ZoneCenter(z);
                        // Damage, impulses and feedback all follow the sampled muzzle ray.
                        pellet.End=origin+direction*Vector3.Dot(c.Centers[z]-origin,direction);
                        pellet.PreArmorDamage=weapon.damage*c.Multipliers[z];break;
                    }
                    if(pellet.Target)break;
                }
            }
            // Snapshot contacts before lethal damage can move or disable colliders. No second damage query.
            if(surfaceHitResolver!=null)foreach(var pellet in shot.Pellets)pellet.SurfaceHit=surfaceHitResolver(pellet);
            // One attack context per struck target, captured before death can move/disable its bones.
            // A lethal shotgun shell transfers all of its landed pellets once, regardless of which pellet killed.
            var impacts=new Dictionary<DamageableTarget,(Vector3 Impulse,Vector3 Points,int Count)>();
            foreach(var p in shot.Pellets)if(p.Target)
            {
                impacts.TryGetValue(p.Target,out var sum);
                sum.Impulse+=p.Direction*(weapon.damage*weapon.impactImpulsePerDamage);
                sum.Points+=p.End-p.TargetOffset;sum.Count++;impacts[p.Target]=sum;
            }
            for(int k=0;k<shot.Pellets.Length;k++)
            {
                var p=shot.Pellets[k];
                if(CombatTrace.Enabled)CombatTrace.CurrentPellet=k;
                if(p.Target)
                {
                    var sum=impacts[p.Target];
                    p.Damage=p.Target.ApplyHit(p.Zone,p.PreArmorDamage,weapon.penetration,p.Direction,
                        new HitImpact(sum.Impulse,sum.Points/sum.Count));
                }
                WeaponTrace.Pellet(shot,p);
            }
            if(CombatTrace.Enabled)CombatTrace.CurrentPellet=-1;
            foreach(var pair in threatMisses)
            {
                var threat=new ThreatResolution{Target=pair.Key,Threat=1-pair.Value,Before=pair.Key.Suppression};
                pair.Key.ApplySuppression(threat.Threat,weapon.suppressionEfficiency);threat.After=pair.Key.Suppression;shot.Threats.Add(threat);
                if(CombatTrace.Enabled)CombatTrace.Write(new WeaponSuppressionTrace{kind="suppression",target=new TraceActor(pair.Key),
                    threat=threat.Threat,before=threat.Before,after=threat.After});
            }
            return shot;
        }
    }
}
