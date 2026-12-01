using Kocp.Combat;
using UnityEngine;
using Kocp.ProceduralAnimation;

namespace Kocp.WeaponGameplay.Samples
{
    // A presentation driver: all shooting, reloading and switching still use the game controller.
    [DefaultExecutionOrder(-250)]
    public sealed class WeaponInteractionShowcase:MonoBehaviour,IAnimationStateSource
    {
        public GameWeaponController Weapons;
        public DamageableTarget Target;
        public string Title;
        public int WeaponIndex,AlternateIndex=5,ShotsPerCycle=3;
        public bool DemonstrateInterruption;
        public bool Automatic=true;
        public int CompletedCycles {get;private set;}
        public int ReloadCompletions {get;private set;}
        public int Interruptions {get;private set;}
        public int Hits {get;private set;}
        public string Phase {get;private set;}="就绪";
        enum Step { Ready,Fire,RequestReload,Reload,SwitchAway,ShowAlternate,SwitchBack,Resume,Recover,Holster }
        Step step;
        float timer,shotTimer;
        int shotStart,quota,lastTargetHits;
        bool initialized,interrupted;
        Vector3 AimPoint=>Target?Target.ZoneCenter(1):transform.position+transform.forward*4+Vector3.up*1.25f;
        public void Initialize()
        {
            if(initialized)return;
            Weapons.Initialize();Weapons.RequestEquip(WeaponIndex);
            Weapons.Animation.StateSource=this;
            Weapons.ShotFired+=OnShot;
            initialized=true;timer=.8f;Phase="举枪瞄准";
        }
        void Start(){Initialize();}
        void OnShot(WeaponShot shot)
        {
            if(Target&&Target.HitCount>lastTargetHits)Hits++;
            if(Target)lastTargetHits=Target.HitCount;
        }
        void Update(){if(Automatic)Tick(Time.deltaTime);}
        public void Tick(float dt)
        {
            Initialize();timer-=dt;shotTimer-=dt;
            Weapons.SetCommand(false,false,false,AimPoint,true);
            switch(step)
            {
                case Step.Ready:
                    Phase="举枪瞄准";
                    if(timer<=0)
                    {
                        if(Target)Target.ResetTarget();lastTargetHits=0;
                        if(Weapons.State.Reserve<Weapons.State.Definition.capacity)Weapons.State.RefillReserve(Weapons.State.Definition.capacity*3);
                        interrupted=false;shotStart=Weapons.State.ShotCount;
                        quota=CompletedCycles%3==2?Weapons.State.Rounds:Mathf.Min(ShotsPerCycle,Weapons.State.Rounds);
                        step=Step.Fire;shotTimer=0;
                    }
                    break;
                case Step.Fire:
                    Phase=Weapons.State.NeedsCycle?"操作枪机 / 泵柄":"射击与后坐力";
                    if(Weapons.State.ShotCount-shotStart>=quota||Weapons.State.Rounds==0){step=Step.RequestReload;Phase="准备换弹";break;}
                    if(shotTimer<=0)
                    {
                        Weapons.SetCommand(true,true,false,AimPoint,true);
                        shotTimer=Mathf.Max(.18f,Mathf.Max(Weapons.State.Definition.secondsPerShot,Weapons.State.Definition.manualCycle?Weapons.State.Definition.cycleSeconds:0)+.08f);
                    }
                    break;
                case Step.RequestReload:
                case Step.Resume:
                    Phase=step==Step.Resume?"返回原枪，继续装填":"进入换弹姿态";
                    if(Weapons.RequestReload())step=Step.Reload;
                    break;
                case Step.Reload:
                    Phase="换弹："+StageLabel(Weapons.Reload.Stage?.name);
                    if(DemonstrateInterruption&&CompletedCycles%2==1&&!interrupted&&!Weapons.State.MagazineInstalled)
                    {
                        interrupted=true;Interruptions++;Weapons.RequestEquip(AlternateIndex);step=Step.SwitchAway;Phase="拆下弹匣后切枪";
                    }
                    else if(!Weapons.IsReloading){ReloadCompletions++;step=Step.Recover;timer=.65f;Phase="装填完成，双手回握";}
                    break;
                case Step.SwitchAway:
                    Phase="中断换弹，保留弹匣状态";
                    if(Weapons.CurrentIndex==AlternateIndex){step=Step.ShowAlternate;timer=.9f;}
                    break;
                case Step.ShowAlternate:
                    Phase="切至备用枪";
                    if(timer<=0){Weapons.RequestEquip(WeaponIndex);step=Step.SwitchBack;}
                    break;
                case Step.SwitchBack:
                    Phase="切回原枪，弹匣仍未安装";
                    if(Weapons.CurrentIndex==WeaponIndex)step=Step.Resume;
                    break;
                case Step.Recover:
                    Phase="回握与恢复";
                    if(timer<=0){Weapons.ToggleHolster();step=Step.Holster;timer=.9f;}
                    break;
                case Step.Holster:
                    Phase="收枪 → 再次持枪";
                    if(timer<=0){if(Weapons.Holstered)Weapons.ToggleHolster();CompletedCycles++;step=Step.Ready;timer=.9f;}
                    break;
            }
        }
        public AnimationInput ReadAnimationState()=>new AnimationInput
        {
            Grounded=true,Weapon=Weapons.Holstered?0:1,
            Aim=step==Step.Ready||step==Step.Fire?1:0,AimPoint=Weapons.EffectiveAimPoint
        };
        public static string StageLabel(string name)
        {
            switch(name)
            {
                case "EnterReload":return "进入换弹姿态";case "ReleaseSupport":return "支撑手离开握点";
                case "ReachMagazine":return "握住弹匣";case "RemoveMagazine":return "拔出弹匣";
                case "FetchFromEquipment":return "从装备处取弹匣";case "InsertMagazine":return "插入弹匣";
                case "FetchShellFromEquipment":return "取出单发弹药";case "InsertOneShell":return "逐发装填";
                case "OpenCover":return "打开供弹盖";case "FetchBeltFromEquipment":return "取出弹链";
                case "SeatBelt":return "放入弹链";case "CloseCover":return "关闭供弹盖";
                case "OperateAction":return "操作枪机 / 泵柄";case "Regrip":return "支撑手回握";
                case "Recover":return "恢复持枪";default:return name??"完成";
            }
        }
        void OnDestroy(){if(Weapons)Weapons.ShotFired-=OnShot;}
    }
}
