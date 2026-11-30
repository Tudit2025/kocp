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
        // Fixed 75 degree aim plane. Camera zoom never changes its world-space AA radii.
        public Vector3 AimPlaneNormal=new Vector3(0,-.9659258f,.258819f);
        public Vector3 InputAimPoint=>aimPoint;
        public Vector3 EffectiveAimPoint=>aimPoint+(State!=null?State.RecoilOffset:Vector3.zero);
        public float ShooterSuppression=>Combatant?Combatant.Suppression:1;
        public float CurrentAccuracy=>State==null?0:Mathf.Max(0,State.Definition.baseAccuracy-State.Bloom)*ShooterSuppression;
        public GunplayShot LastShot {get;private set;}
        public event Action<GunplayShot> GunplayResolved;
        public WeaponAssetBinding Equipped {get;private set;}
        public WeaponState State=>states!=null?states[CurrentIndex]:null;
        public WeaponReloadSession Reload {get;private set;}
        public int CurrentIndex {get;private set;}
        public bool Holstered {get;private set;}
        public bool IsReloading=>Reload!=null&&Reload.Active;
        public bool CanBeginUpperBodyAction=>!IsReloading&&(!initialized||poses.RecoveryRemaining<=0)&&cycleRemaining<=0&&pendingIndex<0&&!pendingHolster&&(!Combatant||Combatant.Alive);
        public float CycleVisual=>cycleRemaining>0?Mathf.Sin((1-cycleRemaining/cycleDuration)*Mathf.PI):0;
        public event Action<WeaponShot> ShotFired;
        // Optional policies keep weapon gameplay independent of AI and faction implementations.
        public Func<DamageableTarget,bool> TargetFilter;
        public Func<bool> FireAuthorization;
        public event Action<int> EquippedChanged;
        WeaponState[] states;
        GameObject[] instances;
        WeaponPoseDriver poses;
        DamageableTarget observedCombatant;
        bool triggerHeld,triggerPressed,sprinting,wasTriggerHeld,initialized;
        Vector3 aimPoint;
        float clock,cycleRemaining,cycleDuration,semiPending;
        int pendingIndex=-1;
        bool pendingHolster;
        public void Initialize()
        {
            if(initialized)return;
            if(!Animation||!Catalog||!AmmunitionSource||!AmmunitionCarry)throw new InvalidOperationException("Assign animation, catalog and character-owned equipment markers");
            Catalog.Validate();
            foreach(var definition in Catalog.weapons)
                if(!definition.visualPrefab.GetComponent<WeaponRig>()) throw new InvalidOperationException("Character weapon requires WeaponRig: "+definition.id);
            if(AimPlaneNormal.sqrMagnitude<.01f)throw new InvalidOperationException("Aim plane requires a normal");
            AimPlaneNormal.Normalize();states=new WeaponState[Catalog.weapons.Length];instances=new GameObject[states.Length];
            for(int i=0;i<states.Length;i++)states[i]=new WeaponState(Catalog.weapons[i]);
            poses=new WeaponPoseDriver(this,Animation.Rig.CreateMetrics());Animation.PoseModifier=this;initialized=true;
            EquipNow(Mathf.Clamp(StartingWeapon,0,states.Length-1));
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
        public void SetCommand(bool held,bool pressed,bool sprint,Vector3 aim)
        {triggerHeld=held;triggerPressed|=pressed;sprinting=sprint;aimPoint=aim;}
        public void ClearCommand()
        {triggerHeld=triggerPressed=wasTriggerHeld=false;semiPending=0;}
        public WeaponState StateAt(int index){Initialize();return states[index];}
        public void RequestEquip(int index)
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return;
            Initialize();if(index<0||index>=states.Length||index==CurrentIndex)return;
            pendingIndex=index;triggerHeld=triggerPressed=false;semiPending=0;
            if(IsReloading)Reload.Cancel();
            if(!IsReloading&&poses.RecoveryRemaining<=0)EquipNow(index);
        }
        public void CycleWeapon(int delta){Initialize();RequestEquip((CurrentIndex+delta+states.Length)%states.Length);}
        public void ToggleHolster()
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return;
            Initialize();triggerHeld=triggerPressed=false;semiPending=0;
            if(IsReloading||poses.RecoveryRemaining>0){pendingHolster=true;if(IsReloading)Reload.Cancel();}
            else Holstered=!Holstered;
        }
        public bool RequestReload()
        {
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return false;
            Initialize();if(Holstered||sprinting||cycleRemaining>0||poses.RecoveryRemaining>0)return false;
            semiPending=0;return Reload.Begin();
        }
        public bool CancelReload(){Initialize();return Reload.Cancel();}
        void EquipNow(int index)
        {
            if(Equipped){poses.Restore();Equipped.gameObject.SetActive(false);}
            CurrentIndex=index;pendingIndex=-1;cycleRemaining=0;wasTriggerHeld=false;Holstered=false;
            if(!instances[index])
            {
                instances[index]=Instantiate(Catalog.weapons[index].visualPrefab,Animation.Rig.transform);instances[index].name="Equipped_"+Catalog.weapons[index].id;
                foreach(var collider in instances[index].GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var part in instances[index].GetComponentsInChildren<Transform>(true))part.gameObject.layer=2;
            }
            instances[index].SetActive(true);Equipped=instances[index].GetComponent<WeaponAssetBinding>();
            var rig=instances[index].GetComponent<WeaponRig>();rig.MatchCharacterSize=false;rig.StockContact=Equipped.StockContact;Animation.SetWeapon(rig);
            Equipped.transform.localScale=Vector3.one;poses.Bind(Equipped);
            Reload=new WeaponReloadSession(State);Reload.StageStarted+=poses.StageStarted;Reload.EventCommitted+=poses.EventCommitted;
            Reload.Finished+=cancelled=>{poses.Finish(cancelled);if(cancelled&&Equipped.profile.feedStyle==FeedStyle.Tube&&State.Rounds>0&&State.NeedsCycle)StartCycle();};
            if(State.NeedsCycle&&State.Definition.manualCycle&&State.MagazineInstalled&&!State.CoverOpen&&State.Rounds>0)StartCycle();
            EquippedChanged?.Invoke(index);
        }
        public void Tick(float dt)
        {
            if(Animation&&Animation.PhysicsOwnsPose)return;
            if(Animation&&Animation.ThrowActive){triggerHeld=triggerPressed=wasTriggerHeld=false;semiPending=0;}
            Initialize();BindDamage();if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));clock+=dt;
            foreach(var state in states)state.RecoverGunplay(dt);
            if(cycleRemaining>0){cycleRemaining=Mathf.Max(0,cycleRemaining-dt);if(cycleRemaining==0)State.CompleteCycle();}
            Reload.Tick(dt);
            if(!IsReloading&&poses.RecoveryRemaining<=0)
            {if(pendingIndex>=0)EquipNow(pendingIndex);if(pendingHolster){pendingHolster=false;Holstered=!Holstered;}}
            semiPending=Mathf.Max(0,semiPending-dt);
            if(triggerPressed&&!wasTriggerHeld)semiPending=.22f;
            wasTriggerHeld=triggerHeld;triggerPressed=false;
            if(triggerHeld&&IsReloading&&Equipped.profile.feedStyle==FeedStyle.Tube&&State.Rounds>0)Reload.Cancel();
        }
        void Update(){Tick(Time.deltaTime);}
        void StartCycle(){cycleDuration=State.Definition.manualCycle?State.Definition.cycleSeconds:Mathf.Min(.09f,State.Definition.secondsPerShot*.65f);cycleRemaining=cycleDuration;}
        public void ModifyPose(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {Initialize();poses.Evaluate(frame,input,dt,pose);}
        public void PrepareBody(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {Initialize();poses.PrepareBody(input,dt,pose);}
        void LateUpdate(){ProcessFire();}
        public bool ProcessFire()
        {
            if(FireAuthorization!=null&&!FireAuthorization()){ClearCommand();return false;}
            if(Animation&&(Animation.PhysicsOwnsPose||Animation.ThrowActive))return false;
            Initialize();var def=State.Definition;
            bool wants=def.fireMode==WeaponFireMode.Automatic?triggerHeld:semiPending>0;
            bool permitted=(!Combatant||Combatant.Alive)&&!Holstered&&!sprinting&&pendingIndex<0&&!pendingHolster&&poses.RecoveryRemaining<=0&&Animation.Controller.InteractionPhase==InteractionPhase.None;
            if(!wants||!State.CanFire(clock,permitted))return false;
            Vector3 origin=Equipped.Muzzle.position;
            Vector3 cursor=EffectiveAimPoint;
            bool blocked=Closest(Equipped.AimFrame.position,(origin-Equipped.AimFrame.position).normalized,Vector3.Distance(origin,Equipped.AimFrame.position),out var obstruction);
            uint seed=unchecked((uint)RandomSeed+(uint)(State.ShotCount+1)*747796405u+(uint)CurrentIndex*2891336453u);
            LastShot=GunplayResolver.Resolve(def,origin,cursor,AimPlaneNormal,State.Bloom,ShooterSuppression,DamageableTarget.Active,
                (target,zone)=>ZoneVisible(origin,target,zone),seed,blocked,obstruction.point);
            foreach(var pellet in LastShot.Pellets)
            {
                // Miss traces stop at scenery, but this visual ray never decides a character hit.
                if(!blocked&&!pellet.Target&&Closest(origin,(pellet.End-origin).normalized,def.range*2,out var wall))pellet.End=wall.point;
            }
            State.TryFire(clock,true);State.AddGunplayImpulse(Vector3.ProjectOnPlane(cursor-origin,AimPlaneNormal));
            var recoil=Equipped.profile.recoil;
            semiPending=0;Animation.Fire(new RecoilImpulse(recoil.positionImpulse,recoil.rotationImpulse,recoil.recoverySpeed,
                recoil.maximumDistance,recoil.maximumAngle,recoil.shoulderFraction));StartCycle();
            GunplayResolved?.Invoke(LastShot);
            // Exactly one accepted-shot event, regardless of pellet count or hit count.
            ShotFired?.Invoke(new WeaponShot(def.id,origin,LastShot.Pellets[0].End,LastShot.Hits>0));return true;
        }
        bool ZoneVisible(Vector3 origin,DamageableTarget target,int zone)
        {
            if(TargetFilter!=null&&!TargetFilter(target))return false;
            if(target==Combatant||target.transform.IsChildOf(Animation.Rig.transform))return false;
            Vector3 centre=target.ZoneCenter(zone);float radius=target.Zones[zone].SphereRadius*.75f;
            // Centre plus sphere silhouette samples allow partially exposed zones, not shots through cover.
            Vector3 right=Vector3.Cross((centre-origin).normalized,Vector3.up).normalized;
            foreach(var offset in new[]{Vector3.zero,Vector3.up*radius,-Vector3.up*radius,right*radius,-right*radius})
            {
                Vector3 delta=centre+offset-origin;
                if(!Closest(origin,delta.normalized,delta.magnitude,out _))return true;
            }
            return false;
        }
        bool Closest(Vector3 origin,Vector3 direction,float distance,out RaycastHit closest)
        {
            closest=default;float best=float.PositiveInfinity;
            if(distance<=.0001f||direction.sqrMagnitude<.5f)return false;
            foreach(var hit in Physics.RaycastAll(origin,direction,distance,HitMask,QueryTriggerInteraction.Ignore))
            {if(hit.collider.transform.IsChildOf(Animation.Rig.transform)||hit.collider.GetComponentInParent<DamageableTarget>()||hit.distance>=best)continue;closest=hit;best=hit.distance;}
            return best<float.PositiveInfinity;
        }
        void OnDisable()
        {
            if(observedCombatant)observedCombatant.Damaged-=OnDamaged;
            observedCombatant=null;
            if(!initialized)return;
            Reload.Cancel(true);poses.Restore();triggerHeld=triggerPressed=wasTriggerHeld=false;semiPending=0;
            if(Animation&&Animation.PoseModifier==this)Animation.PoseModifier=null;
            if(Animation)Animation.SetWeapon(null);
            if(Equipped)Equipped.gameObject.SetActive(false);
        }
    }
}
