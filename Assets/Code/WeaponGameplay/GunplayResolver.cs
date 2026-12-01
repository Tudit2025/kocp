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
        public float Weight,Threat,Distance;
    }
    public sealed class PelletResolution
    {
        public Vector3 Sample,End;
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
        public float Accuracy,Suppression,Bloom,StanceLoss;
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
            float bloom,float shooterSuppression,IReadOnlyList<DamageableTarget> targets,Func<DamageableTarget,int,bool> visible,
            uint seed,bool blocked=false,Vector3 obstruction=default,Func<float> random=null,float stanceLoss=0)
        {
            float loss=bloom+stanceLoss;
            var shot=new GunplayShot{Seed=seed,Origin=origin,Cursor=cursor,Bloom=bloom,StanceLoss=stanceLoss,Suppression=shooterSuppression,
                Accuracy=Mathf.Max(0,weapon.baseAccuracy-loss)*shooterSuppression,Blocked=blocked,Pellets=new PelletResolution[weapon.pellets]};
            var rng=new ShotRandom(seed);if(random==null)random=rng.Next;
            var snapshots=new List<AimCandidate>();
            if(!blocked)foreach(var target in targets)
            {
                if(!target||!target.Alive)continue;
                var snapshot=new AimCandidate{Target=target,Distance=Vector3.Distance(origin,target.ZoneCenter(1))};
                if(snapshot.Distance>=2*weapon.range)continue;
                float accuracy=GunplayMath.Accuracy(weapon.baseAccuracy,loss,snapshot.Distance,weapon.range,shooterSuppression)*target.HitMultiplier;
                for(int z=0;z<4;z++)
                {
                    snapshot.Centers[z]=target.ZoneCenter(z);snapshot.Multipliers[z]=target.Zones[z].DamageMultiplier;
                    snapshot.Weights[z]=visible==null||visible(target,z)?accuracy:0;
                }
                snapshots.Add(snapshot);
            }
            var threatMisses=new Dictionary<DamageableTarget,float>();
            for(int k=0;k<weapon.pellets;k++)
            {
                Vector3 sample=GunplayMath.Sample(origin,cursor,k,weapon.pellets,weapon.pelletSpacingDegrees);
                Vector3 direction=(sample-origin).normalized;
                var pellet=new PelletResolution{Sample=sample,End=blocked?obstruction:origin+direction*weapon.range*2};shot.Pellets[k]=pellet;
                foreach(var snap in snapshots)
                {
                    var c=new AimCandidate{Target=snap.Target,Distance=snap.Distance};float miss=1;
                    for(int z=0;z<4;z++)
                    {
                        var zone=c.Target.Zones[z];c.Centers[z]=snap.Centers[z];c.Multipliers[z]=snap.Multipliers[z];
                        float d=GunplayMath.RayDistance(origin,direction,c.Centers[z]);
                        c.Weights[z]=GunplayMath.BaseWeight(d,zone.InnerRadius,zone.OuterRadius)*snap.Weights[z];
                        c.Probabilities[z]=Mathf.Clamp01(c.Weights[z]);c.Weight+=c.Weights[z];miss*=1-c.Probabilities[z];
                    }
                    if(c.Weight<=0)continue;
                    c.Threat=1-miss;pellet.Candidates.Add(c);
                    float previous;threatMisses.TryGetValue(c.Target,out previous);
                    threatMisses[c.Target]=(threatMisses.ContainsKey(c.Target)?previous:1)*(1-c.Threat);
                }
                pellet.Candidates.Sort((a,b)=>{int cmp=b.Weight.CompareTo(a.Weight);if(cmp==0)cmp=a.Distance.CompareTo(b.Distance);if(cmp==0)cmp=a.Target.StableId.CompareTo(b.Target.StableId);if(cmp==0)cmp=a.Target.GetInstanceID().CompareTo(b.Target.GetInstanceID());return cmp;});
                foreach(var c in pellet.Candidates)
                {
                    for(int z=0;z<4;z++)if(c.Probabilities[z]>0&&random()<c.Probabilities[z])
                    {
                        pellet.Target=c.Target;pellet.Zone=(HitZone)z;
                        // Keep the trace on the muzzle-to-reticle ray, including probabilistic hits.
                        pellet.End=origin+direction*Vector3.Dot(c.Centers[z]-origin,direction);
                        pellet.PreArmorDamage=weapon.damage*c.Multipliers[z];break;
                    }
                    if(pellet.Target)break;
                }
            }
            // One attack context per struck target, captured before death can move/disable its bones.
            // A lethal shotgun shell transfers all of its landed pellets once, regardless of which pellet killed.
            var impacts=new Dictionary<DamageableTarget,(Vector3 Impulse,Vector3 Points,int Count)>();
            foreach(var p in shot.Pellets)if(p.Target)
            {
                impacts.TryGetValue(p.Target,out var sum);
                sum.Impulse+=(p.End-origin).normalized*(weapon.damage*weapon.impactImpulsePerDamage);
                sum.Points+=p.End;sum.Count++;impacts[p.Target]=sum;
            }
            foreach(var p in shot.Pellets)if(p.Target)
            {
                var sum=impacts[p.Target];
                p.Damage=p.Target.ApplyHit(p.Zone,p.PreArmorDamage,weapon.penetration,(p.End-origin).normalized,
                    new HitImpact(sum.Impulse,sum.Points/sum.Count));
            }
            foreach(var pair in threatMisses)
            {
                var threat=new ThreatResolution{Target=pair.Key,Threat=1-pair.Value,Before=pair.Key.Suppression};
                pair.Key.ApplySuppression(threat.Threat,weapon.suppressionEfficiency);threat.After=pair.Key.Suppression;shot.Threats.Add(threat);
            }
            return shot;
        }
    }
}
