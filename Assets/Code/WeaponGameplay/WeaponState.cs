using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Ammo belongs to this per-player, per-weapon state, never to the shared definition.
    public sealed class WeaponState
    {
        public readonly WeaponDefinition Definition;
        public int Rounds { get; private set; }
        public int Reserve { get; private set; }
        public bool MagazineInstalled { get; internal set; }=true;
        public bool CoverOpen { get; internal set; }
        public bool NeedsCycle { get; internal set; }
        public bool Reloading { get; internal set; }
        public float NextShotTime { get; private set; }
        public int ShotCount { get; private set; }
        public float Bloom {get;private set;}
        public WeaponAccuracyState AccuracyState {get;private set;} = WeaponAccuracyState.Unaimed;
        public float AccuracyBaseline => Definition.baseAccuracy *
            (AccuracyState == WeaponAccuracyState.Aimed ? 1 : Definition.unaimedAccuracyMultiplier);
        // State loss remains above its new floor until recovery has earned the better accuracy.
        public float StanceLoss {get;private set;}
        public float AccuracyLoss => Mathf.Min(Definition.baseAccuracy, StanceLoss + Bloom);
        public float Accuracy => Mathf.Max(0, Definition.baseAccuracy - AccuracyLoss);
        public Vector3 RecoilOffset {get;private set;}
        public bool MechanismReady=>MagazineInstalled&&!CoverOpen&&!NeedsCycle;
        public WeaponState(WeaponDefinition definition,int rounds=-1,int reserve=-1)
        {
            Definition=definition??throw new ArgumentNullException(nameof(definition));
            Rounds=rounds<0?definition.capacity:rounds;Reserve=reserve<0?definition.initialReserve:reserve;
            if(Rounds<0||Rounds>definition.capacity||Reserve<0)throw new ArgumentOutOfRangeException(nameof(rounds));
            StanceLoss=definition.baseAccuracy-AccuracyBaseline;
        }
        public void SetAccuracyState(WeaponAccuracyState value)
        {
            if(value!=WeaponAccuracyState.Unaimed&&value!=WeaponAccuracyState.Aimed)throw new ArgumentOutOfRangeException(nameof(value));
            AccuracyState=value;
            StanceLoss=Mathf.Max(StanceLoss,Definition.baseAccuracy-AccuracyBaseline);
            Bloom=Mathf.Min(Bloom,Mathf.Max(0,Definition.baseAccuracy-StanceLoss));
        }
        public bool TryFire(float now,bool permitted)
        {
            if(!CanFire(now,permitted))return false;
            Rounds--;ShotCount++;NextShotTime=now+Definition.secondsPerShot;
            if(Definition.manualCycle)NeedsCycle=true;
            return true;
        }
        public bool CanFire(float now,bool permitted)=>float.IsFinite(now)&&permitted&&!Reloading&&MechanismReady&&Rounds>0&&now+1e-6f>=NextShotTime;
        public void AddGunplayImpulse(Vector3 direction)
        {
            Bloom=Mathf.Min(Mathf.Max(0,Definition.baseAccuracy-StanceLoss),Bloom+Definition.bloomPerShot);
            RecoilOffset=Vector3.ClampMagnitude(RecoilOffset+direction.normalized*Definition.recoilPerShot,Definition.maximumRecoil);
        }
        public void RecoverGunplay(float dt)
        {
            if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
            float recovery=Definition.bloomRecovery*dt;
            float recoveredBloom=Mathf.Min(Bloom,recovery);
            Bloom-=recoveredBloom;
            StanceLoss=Mathf.MoveTowards(StanceLoss,Definition.baseAccuracy-AccuracyBaseline,recovery-recoveredBloom);
            RecoilOffset=Vector3.MoveTowards(RecoilOffset,Vector3.zero,Definition.recoilRecovery*dt);
        }
        internal int Insert(int requested)
        {
            int n=Math.Min(Math.Max(0,requested),Math.Min(Definition.capacity-Rounds,Reserve));
            Rounds+=n;Reserve-=n;return n;
        }
        public void RefillReserve(int amount)
        {if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));Reserve=Math.Min(Definition.capacity*20,Reserve+amount);}
        public void CompleteCycle(){NeedsCycle=false;}
    }
}
