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
        public string SecondaryWeaponId="m9a3",HeavyWeaponId="chinalake";
        public WeaponLoadout Loadout {get;private set;}
        public LayerMask HitMask=~0;
        public DamageableTarget Combatant;
        public int RandomSeed=1337;
        public WeaponSystem Runtime {get;private set;}
        public Vector3 InputAimPoint=>Runtime?.InputAimPoint??Vector3.zero;
        public Vector3 EffectiveAimPoint=>Runtime?.EffectiveAimPoint??Vector3.zero;
        public Vector3 MuzzlePosition=>Equipped.Muzzle.position;
        public float ShooterSuppression=>Combatant?Combatant.Suppression:1;
        public float ShooterAccuracyMultiplier=>ShooterSuppression*(Combatant?Combatant.AccuracyMultiplier:1);
        public float SpreadHalfAngleDegrees=>Runtime?.SpreadHalfAngleDegrees(ShooterAccuracyMultiplier)??0;
        public GunplayShot LastShot=>Runtime?.LastShot;
        public event Action<GunplayShot> GunplayResolved;
        public WeaponAssetBinding Equipped {get;private set;}
        public WeaponState State=>Runtime?.State;
        public WeaponReloadSession Reload=>Runtime?.Reload;
        public int CurrentIndex=>Runtime?.CurrentIndex??0;
        public bool Holstered=>Runtime?.Holstered??false;
        public bool IsReloading=>Runtime?.IsReloading??false;
        public bool IsSprinting=>Runtime?.IsSprinting??false;
        public bool CanBeginUpperBodyAction=>(Runtime==null||Runtime.CanBeginAction)&&(!Combatant||Combatant.Alive);
        public float CycleVisual=>Runtime?.CycleVisual??0;
        public event Action<WeaponShot> ShotFired;
        // Optional policies keep weapon gameplay independent of AI and faction implementations.
        public Func<DamageableTarget,bool> TargetFilter;
        public string SelectedProjectileId;
        public Kocp.Projectiles.ProjectileRecipe SelectedProjectile
        {
            get
            {
                var catalog = Kocp.Projectiles.ProjectileCatalog.Load();
                var recipe = catalog ? catalog.Find(SelectedProjectileId) : null;
                if (recipe == null || !recipe.Profile || State == null) return null;
                var delivery = State.Definition.delivery;
                var family = recipe.Profile.Family;
                return (delivery == WeaponDelivery.Bolt && family == Kocp.Projectiles.ProjectileFamily.Bolt) ||
                    (delivery == WeaponDelivery.Grenade && family == Kocp.Projectiles.ProjectileFamily.LauncherRound) ||
                    ((delivery == WeaponDelivery.Rocket || delivery == WeaponDelivery.GuidedRocket) && family == Kocp.Projectiles.ProjectileFamily.Rocket) ? recipe : null;
            }
        }
        public Func<DamageableTarget,Vector3,bool> TargetPointFilter;
        public Func<bool> FireAuthorization;
        public event Action<int> EquippedChanged;
        GameObject[] instances;
        WeaponPoseDriver poses;
        PhysicsWeaponShotWorld shotWorld;
        HeavyWeaponShotWorld heavyWorld;
        DamageableTarget observedCombatant;
        readonly WeaponAimMotion aimMotion=new WeaponAimMotion();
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
            Runtime.DiagnosticOwner=Animation.Rig.transform;
            Loadout=new WeaponLoadout(Catalog.weapons,CurrentIndex,SecondaryWeaponId,HeavyWeaponId);
            Runtime.ActionReady=()=>poses.RecoveryRemaining<=0;
            Runtime.Equipping+=()=>{if(Equipped){poses.Restore();Equipped.gameObject.SetActive(false);}};
            Runtime.EquippedChanged+=EquipVisual;
            Runtime.ReloadStageStarted+=poses.StageStarted;Runtime.ReloadEventCommitted+=poses.EventCommitted;
            Runtime.ReloadFinished+=poses.Finish;
            Runtime.GunplayResolved+=OnGunplayResolved;
            Runtime.ShotFired+=shot=>ShotFired?.Invoke(shot);
            shotWorld=new PhysicsWeaponShotWorld();
            heavyWorld=new HeavyWeaponShotWorld(this);
            Animation.PoseModifier=this;initialized=true;
            EquipVisual(CurrentIndex);
            BindDamage();
        }
        void Start(){Initialize();}
        void OnEnable()
        {
            aimMotion.Reset();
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
            if(hit.Periodic||!Animation||!Animation.isActiveAndEnabled)return;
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
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive||Animation.Controller.InteractionPhase!=InteractionPhase.None))return;
            Initialize();Runtime.RequestEquip(index);
        }
        public void CycleWeapon(int delta){Initialize();RequestEquip(((CurrentIndex+delta)%Runtime.Count+Runtime.Count)%Runtime.Count);}
        public int SlotIndex(int slot){Initialize();return Loadout.IndexAt(slot);}
        public void RequestEquipSlot(int slot){int index=SlotIndex(slot);if(index>=0)RequestEquip(index);}
        public void ToggleHolster()
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive||Animation.Controller.InteractionPhase!=InteractionPhase.None))return;
            Initialize();Runtime.ToggleHolster();
        }
        public bool RequestReload()
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive||Animation.Controller.InteractionPhase!=InteractionPhase.None))return false;
            Initialize();return Runtime.RequestReload();
        }
        public bool CancelReload(){Initialize();return Runtime.CancelReload();}
        void EquipVisual(int index)
        {
            aimMotion.Reset();
            Loadout.Select(index);
            if(!instances[index])
            {
                instances[index]=Instantiate(Catalog.weapons[index].visualPrefab,Animation.Rig.transform);instances[index].name="Equipped_"+Catalog.weapons[index].id;
                foreach(var collider in instances[index].GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var part in instances[index].GetComponentsInChildren<Transform>(true))part.gameObject.layer=2;
            }
            instances[index].SetActive(true);Equipped=instances[index].GetComponent<WeaponAssetBinding>();
            var rig=instances[index].GetComponent<WeaponRig>();rig.MatchCharacterSize=false;rig.StockContact=Equipped.StockContact;
            bool primaryInLeftSlot=WeaponHandRoles.PrimaryFor(Animation.Rig.CreateMetrics())==HandSide.Left;
            rig.LeftGrip=primaryInLeftSlot?Equipped.PrimaryGrip:Equipped.SupportGrip;
            rig.RightGrip=primaryInLeftSlot?Equipped.SupportGrip:Equipped.PrimaryGrip;
            rig.LeftCurl=primaryInLeftSlot?Equipped.profile.primaryHandCurl:Equipped.profile.supportHandCurl;
            rig.RightCurl=primaryInLeftSlot?Equipped.profile.supportHandCurl:Equipped.profile.primaryHandCurl;
            Animation.SetWeapon(rig);
            Equipped.transform.localScale=Vector3.one;poses.Bind(Equipped);
            EquippedChanged?.Invoke(index);
        }
        public void Tick(float dt)
        {
            if(Animation&&Animation.PhysicsOwnsPose)return;
            Initialize();BindDamage();
            if(Animation&&(Animation.ThrowActive||Animation.Controller.InteractionPhase!=InteractionPhase.None))Runtime.ClearCommand();
            Runtime.Tick(dt);
        }
        void Update(){Tick(Time.deltaTime);}
        public void ModifyPose(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {Initialize();poses.Evaluate(frame,input,dt,pose);}
        public void PrepareBody(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {Initialize();poses.PrepareBody(input,dt,pose);}
        void LateUpdate(){SampleAimMotion(Time.deltaTime);ProcessFire();}
        // Animation has already written the weapon pose (order 1000); shooting follows this sample (1100).
        public void SampleAimMotion(float deltaTime)
        {
            if(!initialized)return;
            if(!Equipped||Holstered||IsReloading||(Combatant&&!Combatant.Alive)||
                (Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive)))
            {aimMotion.Reset();Runtime.SetAimAngularSpeed(0);return;}
            Runtime.SetAimAngularSpeed(aimMotion.Sample(Equipped.transform.forward,deltaTime));
        }
        public bool TryGetAimObstruction(out RaycastHit obstruction)
        {
            obstruction=default;
            if(Runtime==null||!Equipped||!Equipped.Muzzle||!Equipped.AimFrame||!Animation||!Animation.Rig)return false;
            shotWorld.ShooterRoot=Animation.Rig.transform;shotWorld.HitMask=HitMask;
            return shotWorld.TryGetAimObstruction(Equipped.AimFrame.position,Equipped.Muzzle.position,EffectiveAimPoint,out obstruction);
        }
        public bool ProcessFire()
        {
            if(FireAuthorization!=null&&!FireAuthorization()){Runtime?.TraceDenied("fire_authorization");ClearCommand();return false;}
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive)){Runtime?.TraceDenied("physics_pose_or_throw");return false;}
            Initialize();
            shotWorld.ShooterRoot=Animation.Rig.transform;shotWorld.Shooter=Combatant;shotWorld.HitMask=HitMask;
            shotWorld.TargetFilter=TargetFilter;shotWorld.TargetPointFilter=TargetPointFilter;
            shotWorld.ImpactProfile=SelectedProjectile != null ? SelectedProjectile.Profile : State.Definition.projectileProfile;
            bool permitted=(!Combatant||Combatant.Alive)&&Animation.Controller.InteractionPhase==InteractionPhase.None;
            IWeaponShotWorld world=WeaponBallistics.IsProjectile(State.Definition.delivery)?heavyWorld:shotWorld;
            if(WeaponBallistics.IsProjectile(State.Definition.delivery)&&!WeaponProjectileWorld.Ensure().CanLaunch)
            {Runtime.TraceDenied("projectile_pool_full");return false;}
            return Runtime.ProcessFire(world,MuzzlePosition,Equipped.AimFrame.position,ShooterAccuracyMultiplier,RandomSeed,permitted);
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
            aimMotion.Reset();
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
