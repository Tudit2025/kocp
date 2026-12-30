using System;
using UnityEngine;
using Kocp.Operations;

namespace Kocp.WeaponGameplay
{
    // Ammo belongs to this per-player, per-weapon state, never to the shared definition.
    public sealed class WeaponState : IDisposable
    {
        public readonly WeaponDefinition BaseDefinition;
        public readonly WeaponDefinition Definition;
        bool disposed;
        public int Rounds { get; private set; }
        int standaloneReserve;
        ResourceBag bag;
        ItemKey ammunition;
        public int Reserve => bag == null ? standaloneReserve : (int)bag.Count(ammunition);
        public void BindInventory(ResourceBag inventory,int resourceId)
        {
            if(inventory==null||resourceId<1||resourceId>5)throw new ArgumentException("Invalid ammunition inventory.");
            bag=inventory;ammunition=new ItemKey("Resource",resourceId);standaloneReserve=0;
        }
        public int DrainMagazine(){int n=Rounds;Rounds=0;return n;}
        public bool MagazineInstalled { get; internal set; }=true;
        public bool CoverOpen { get; internal set; }
        public bool NeedsCycle { get; internal set; }
        public bool Reloading { get; internal set; }
        public float NextShotTime { get; private set; }
        public int ShotCount { get; private set; }
        public float BloomDegrees {get;private set;}
        public WeaponAccuracyState AccuracyState {get;private set;} = WeaponAccuracyState.Unaimed;
        public float StanceHalfAngleDegrees => AccuracyState == WeaponAccuracyState.Aimed
            ? Definition.aimedHalfAngleDegrees : Definition.unaimedHalfAngleDegrees;
        public float AimAngularSpeed {get;private set;}
        public float TurnSpreadDegrees => (Definition.maxHalfAngleDegrees-StanceHalfAngleDegrees) * Definition.rotationAccuracyMaxLoss *
            Mathf.InverseLerp(Definition.rotationAccuracyFreeSpeed,Definition.rotationAccuracyMaxSpeed,AimAngularSpeed);
        public float RecoveryHalfAngleDegrees => StanceHalfAngleDegrees + TurnSpreadDegrees;
        // Extra degrees above settled aim. Widen immediately and earn a tighter cone through recovery.
        public float StanceSpreadDegrees {get;private set;}
        public float SpreadHalfAngleDegrees => EffectiveHalfAngleDegrees(1);
        public float EffectiveHalfAngleDegrees(float stability) =>
            WeaponSpreadMath.HalfAngleDegrees(Definition,StanceSpreadDegrees,BloomDegrees,stability);
        public Vector3 RecoilOffset {get;private set;}
        public bool MechanismReady=>MagazineInstalled&&!CoverOpen&&!NeedsCycle;
        public WeaponState(WeaponDefinition definition,int rounds=-1,int reserve=-1)
        {
            BaseDefinition=definition??throw new ArgumentNullException(nameof(definition));
            Definition=WeaponAttachmentResolver.Resolve(definition);
            definition=Definition;
            Rounds=rounds<0?definition.capacity:rounds;standaloneReserve=reserve<0?definition.initialReserve:reserve;
            if(Rounds<0||Rounds>definition.capacity||Reserve<0){Dispose();throw new ArgumentOutOfRangeException(nameof(rounds));}
            StanceSpreadDegrees=StanceHalfAngleDegrees-definition.aimedHalfAngleDegrees;
        }
        public void SetAccuracyState(WeaponAccuracyState value)
        {
            if(value!=WeaponAccuracyState.Unaimed&&value!=WeaponAccuracyState.Aimed)throw new ArgumentOutOfRangeException(nameof(value));
            AccuracyState=value;
            ApplySpreadFloor();
        }
        public void SetAimAngularSpeed(float degreesPerSecond)
        {
            if(!float.IsFinite(degreesPerSecond)||degreesPerSecond<0)throw new ArgumentOutOfRangeException(nameof(degreesPerSecond));
            AimAngularSpeed=degreesPerSecond;
            ApplySpreadFloor();
        }
        void ApplySpreadFloor()
        {
            StanceSpreadDegrees=Mathf.Max(StanceSpreadDegrees,RecoveryHalfAngleDegrees-Definition.aimedHalfAngleDegrees);
            BloomDegrees=Mathf.Min(BloomDegrees,Mathf.Max(0,Definition.SpreadSpanDegrees-StanceSpreadDegrees));
        }
        public bool TryFire(float now,bool permitted)
        {
            if(!CanFire(now,permitted))return false;
            Rounds--;ShotCount++;NextShotTime=now+Definition.secondsPerShot;
            if(Definition.manualCycle||(Definition.animationProfile&&Definition.animationProfile.feedStyle==Kocp.WeaponAssets.FeedStyle.Crossbow))NeedsCycle=true;
            return true;
        }
        public bool CanFire(float now,bool permitted)=>float.IsFinite(now)&&permitted&&!Reloading&&MechanismReady&&Rounds>0&&now+1e-6f>=NextShotTime;
        public void AddGunplayImpulse(Vector3 direction, uint seed = 1337, float suppression = 1, Vector3 right = default)
        {
            float stability=1-Definition.SpreadFraction(EffectiveHalfAngleDegrees(suppression));
            Vector3 kick=WeaponRecoilMath.AimKick(direction,right,Definition.recoilPerShot,stability,seed);
            BloomDegrees=Mathf.Min(Mathf.Max(0,Definition.SpreadSpanDegrees-StanceSpreadDegrees),BloomDegrees+Definition.bloomPerShotDegrees);
            RecoilOffset=Vector3.ClampMagnitude(RecoilOffset+kick,Mathf.Min(Definition.maximumRecoil,WeaponRecoilMath.MaximumAimDistance));
        }
        public void RecoverGunplay(float dt)
        {
            if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
            float floor=RecoveryHalfAngleDegrees-Definition.aimedHalfAngleDegrees;
            float excess=BloomDegrees+Mathf.Max(0,StanceSpreadDegrees-floor);
            if(dt>0&&Definition.spreadRecoveryRate>0&&excess>0)
            {
                float remaining=excess*Mathf.Exp(-Definition.spreadRecoveryRate*dt);
                if(remaining<=Definition.SpreadSpanDegrees*.001f)remaining=0;
                // Spend the shared recovery on bloom first, then on the stance/turn penalty.
                float stanceExcess=Mathf.Min(remaining,Mathf.Max(0,StanceSpreadDegrees-floor));
                BloomDegrees=remaining-stanceExcess;
                StanceSpreadDegrees=floor+stanceExcess;
            }
            RecoilOffset=Vector3.MoveTowards(RecoilOffset,Vector3.zero,Definition.recoilRecovery*dt);
        }
        // A player cursor can absorb the impulse into its persistent aim position.
        // Other hosts retain the ordinary recovering world-space offset.
        public Vector3 ConsumeRecoilOffset()
        {
            Vector3 offset=RecoilOffset;RecoilOffset=Vector3.zero;return offset;
        }
        internal int Insert(int requested)
        {
            int n=Math.Min(Math.Max(0,requested),Math.Min(Definition.capacity-Rounds,Reserve));
            if(bag!=null)return bag.Spend(ammunition,n,()=>{Rounds+=n;return true;})?n:0;
            Rounds+=n;standaloneReserve-=n;return n;
        }
        public void RefillReserve(int amount)
        {if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));if(bag!=null)bag.Add(ammunition,amount);else standaloneReserve=Math.Min(Definition.capacity*20,standaloneReserve+amount);}
        public void CompleteCycle(){NeedsCycle=false;}
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            if(Definition!=BaseDefinition)WeaponRangeParameters.Release(Definition);
        }
    
        internal void ApplyReplica(WeaponReplicaState s)
        {
            Rounds = s.Rounds; if(bag==null)standaloneReserve = s.Reserve; ShotCount = s.Shots; MagazineInstalled = s.Magazine;
            CoverOpen = s.Cover; NeedsCycle = s.Cycle; Reloading = s.Reloading; BloomDegrees = s.Bloom;
            StanceSpreadDegrees = s.Stance; AimAngularSpeed = s.AimSpeed; RecoilOffset = s.Recoil; AccuracyState = s.Accuracy;
        }
    
    }
}
