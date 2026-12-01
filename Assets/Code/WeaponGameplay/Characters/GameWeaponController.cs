using Kocp.Combat;
using System;
using UnityEngine;
using Kocp.ProceduralAnimation;
using Kocp.WeaponAssets;

namespace Kocp.WeaponGameplay
{
    [DefaultExecutionOrder(1100)]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "GameWeaponController")]
    public sealed class GameWeaponController:MonoBehaviour,IWeaponPoseModifier,IUpperBodyActionGate
    {
        public ProceduralAnimator Animation;
        public WeaponGameCatalog Catalog;
        public Transform AmmunitionSource,AmmunitionCarry;
        public int StartingWeapon;
        public LayerMask HitMask=~0;
        public DamageableTarget Combatant;
        public int RandomSeed=1337;
        public WeaponSystem Runtime {get;private set;}
        public Vector3 InputAimPoint=>Runtime?.InputAimPoint??Vector3.zero;
        public Vector3 EffectiveAimPoint=>Runtime?.EffectiveAimPoint??Vector3.zero;
        public float ShooterSuppression=>Combatant?Combatant.Suppression:1;
        public float CurrentAccuracy=>Runtime?.CurrentAccuracy(ShooterSuppression)??0;
        public GunplayShot LastShot=>Runtime?.LastShot;
        public event Action<GunplayShot> GunplayResolved;
        public WeaponAssetBinding Equipped {get;private set;}
        public WeaponState State=>Runtime?.State;
        public WeaponReloadSession Reload=>Runtime?.Reload;
        public int CurrentIndex=>Runtime?.CurrentIndex??0;
        public bool Holstered=>Runtime?.Holstered??false;
        public bool IsReloading=>Runtime?.IsReloading??false;
        public bool CanBeginUpperBodyAction=>(Runtime==null||Runtime.CanBeginAction)&&(!Combatant||Combatant.Alive);
        public float CycleVisual=>Runtime?.CycleVisual??0;
        public event Action<WeaponShot> ShotFired;
        // Optional policies keep weapon gameplay independent of AI and faction implementations.
        public Func<DamageableTarget,bool> TargetFilter;
        public Func<DamageableTarget,Vector3,bool> TargetPointFilter;
        public Func<bool> FireAuthorization;
        public event Action<int> EquippedChanged;
        GameObject[] instances;
        WeaponPoseDriver poses;
        PhysicsWeaponShotWorld shotWorld;
        DamageableTarget observedCombatant;
        bool initialized;
        public void Initialize()
        {
            if(initialized)return;
            if(!Animation||!Catalog||!AmmunitionSource||!AmmunitionCarry)throw new InvalidOperationException("Assign animation, catalog and character-owned equipment markers");
            Catalog.Validate();
            foreach(var definition in Catalog.weapons)
                if(!definition.visualPrefab.GetComponent<WeaponRig>()) throw new InvalidOperationException("Character weapon requires WeaponRig: "+definition.id);
            instances=new GameObject[Catalog.weapons.Length];
            poses=new WeaponPoseDriver(this,Animation.Rig.CreateMetrics());
            Runtime=new WeaponSystem(Catalog.weapons,StartingWeapon);
            Runtime.ActionReady=()=>poses.RecoveryRemaining<=0;
            Runtime.Equipping+=()=>{if(Equipped){poses.Restore();Equipped.gameObject.SetActive(false);}};
            Runtime.EquippedChanged+=EquipVisual;
            Runtime.ReloadStageStarted+=poses.StageStarted;Runtime.ReloadEventCommitted+=poses.EventCommitted;
            Runtime.ReloadFinished+=poses.Finish;
            Runtime.GunplayResolved+=OnGunplayResolved;
            Runtime.ShotFired+=shot=>ShotFired?.Invoke(shot);
            shotWorld=new PhysicsWeaponShotWorld();
            Animation.PoseModifier=this;initialized=true;
            EquipVisual(CurrentIndex);
            BindDamage();
        }
        void Start(){Initialize();}
        void OnEnable()
        {
            if(!initialized)return;
            Equipped.gameObject.SetActive(true);Animation.SetWeapon(Equipped.GetComponent<WeaponRig>());
            poses.Bind(Equipped);Animation.PoseModifier=this;
            BindDamage();
        }
        void BindDamage()
        {
            if(observedCombatant==Combatant)return;
            if(observedCombatant)observedCombatant.Damaged-=OnDamaged;
            observedCombatant=Combatant;
            if(observedCombatant)observedCombatant.Damaged+=OnDamaged;
        }
        void OnDamaged(TargetHit hit)
        {
            if(!Animation||!Animation.isActiveAndEnabled)return;
            Vector3 direction=hit.Direction.sqrMagnitude>.001f?hit.Direction:-Animation.Rig.transform.forward;
            HitRegion region=hit.Zone==HitZone.Head?HitRegion.Head:hit.Zone==HitZone.LowerBody?HitRegion.LowerBody:HitRegion.Torso;
            Animation.Hit(direction,Mathf.Clamp((hit.HealthDamage+hit.ArmorDamage)/35f,.3f,2),region);
        }
        public void SetCommand(bool held,bool pressed,bool sprint,Vector3 aim,bool aiming=false,bool moving=false)
        {Initialize();Runtime.SetCommand(held,pressed,sprint,aim,aiming,moving);}
        public void ClearCommand()
        {Runtime?.ClearCommand();}
        public WeaponState StateAt(int index){Initialize();return Runtime.StateAt(index);}
        public void RequestEquip(int index)
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return;
            Initialize();Runtime.RequestEquip(index);
        }
        public void CycleWeapon(int delta){Initialize();RequestEquip(((CurrentIndex+delta)%Runtime.Count+Runtime.Count)%Runtime.Count);}
        public void ToggleHolster()
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return;
            Initialize();Runtime.ToggleHolster();
        }
        public bool RequestReload()
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return false;
            Initialize();return Runtime.RequestReload();
        }
        public bool CancelReload(){Initialize();return Runtime.CancelReload();}
        void EquipVisual(int index)
        {
            if(!instances[index])
            {
                instances[index]=Instantiate(Catalog.weapons[index].visualPrefab,Animation.Rig.transform);instances[index].name="Equipped_"+Catalog.weapons[index].id;
                foreach(var collider in instances[index].GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var part in instances[index].GetComponentsInChildren<Transform>(true))part.gameObject.layer=2;
            }
            instances[index].SetActive(true);Equipped=instances[index].GetComponent<WeaponAssetBinding>();
            var rig=instances[index].GetComponent<WeaponRig>();rig.MatchCharacterSize=false;rig.StockContact=Equipped.StockContact;Animation.SetWeapon(rig);
            Equipped.transform.localScale=Vector3.one;poses.Bind(Equipped);
            EquippedChanged?.Invoke(index);
        }
        public void Tick(float dt)
        {
            if(Animation&&Animation.PhysicsOwnsPose)return;
            Initialize();BindDamage();
            if(Animation&&Animation.ThrowActive)Runtime.ClearCommand();
            Runtime.Tick(dt);
        }
        void Update(){Tick(Time.deltaTime);}
        public void ModifyPose(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {Initialize();poses.Evaluate(frame,input,dt,pose);}
        public void PrepareBody(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {Initialize();poses.PrepareBody(input,dt,pose);}
        void LateUpdate(){ProcessFire();}
        public bool ProcessFire()
        {
            if(FireAuthorization!=null&&!FireAuthorization()){ClearCommand();return false;}
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return false;
            Initialize();
            shotWorld.ShooterRoot=Animation.Rig.transform;shotWorld.Shooter=Combatant;shotWorld.HitMask=HitMask;
            shotWorld.TargetFilter=TargetFilter;shotWorld.TargetPointFilter=TargetPointFilter;
            bool permitted=(!Combatant||Combatant.Alive)&&Animation.Controller.InteractionPhase==InteractionPhase.None;
            return Runtime.ProcessFire(shotWorld,Equipped.Muzzle.position,Equipped.AimFrame.position,ShooterSuppression,RandomSeed,permitted);
        }
        void OnGunplayResolved(GunplayShot shot)
        {
            var recoil=Equipped.profile.recoil;
            Animation.Fire(new RecoilImpulse(recoil.positionImpulse,recoil.rotationImpulse,recoil.recoverySpeed,
                recoil.maximumDistance,recoil.maximumAngle,recoil.shoulderFraction));
            GunplayResolved?.Invoke(shot);
        }
        void OnDisable()
        {
            if(observedCombatant)observedCombatant.Damaged-=OnDamaged;
            observedCombatant=null;
            if(!initialized)return;
            Runtime.Suspend();poses.Restore();
            if(Animation&&Animation.PoseModifier==this)Animation.PoseModifier=null;
            if(Animation)Animation.SetWeapon(null);
            if(Equipped)Equipped.gameObject.SetActive(false);
        }
    }
}
