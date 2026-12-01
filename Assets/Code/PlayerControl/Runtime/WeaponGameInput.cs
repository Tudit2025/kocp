using Kocp.WeaponGameplay;
using Kocp.CharacterMotion;
using Kocp.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.ProceduralAnimation;

namespace Kocp.PlayerControl
{
    [DefaultExecutionOrder(-300)]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay.Samples", "Kocp.WeaponGameplay.Samples", "WeaponGameInput")]
    public sealed class WeaponGameInput:MonoBehaviour,IAnimationStateSource
    {
        public CharacterMotor Motor;
        public GameWeaponController Weapons;
        public Camera Camera;
        public WeaponPickup[] Pickups=new WeaponPickup[0];
        public DamageableTarget[] Targets=new DamageableTarget[0];
        bool aim,run,pointerOverUI;Vector3 aimPoint;
        string notice;float noticeTime;
        public bool ControlsEnabled=true;
        public bool ShowHUD=true;
        public bool CrosshairVisible=>isActiveAndEnabled&&ControlsEnabled&&!run&&!pointerOverUI&&!ExternalPointerOverUI;
        [System.NonSerialized] public bool ExternalPointerOverUI;
        public void SetControlsEnabled(bool value)
        {
            ControlsEnabled=value;
            if(value)return;
            aim=run=false;
            if(Weapons&&Weapons.Runtime!=null)Weapons.Runtime.AimPointResolver=null;
            if(Weapons)Weapons.SetCommand(false,false,false,transform.position+transform.forward*10+Vector3.up*1.25f);
            if(Motor)Motor.SetCommand(Vector3.zero,transform.forward,false,false);
        }
        void Start(){if(!Camera)Camera=UnityEngine.Camera.main;}
        void Update()
        {
            if(!ControlsEnabled)return;
            Keyboard k=Keyboard.current;Mouse m=Mouse.current;if(k==null||m==null||!Camera)return;
            if(Weapons.Combatant&&!Weapons.Combatant.Alive)
            {aim=run=false;Motor.SetCommand(Vector3.zero,transform.forward,false,false);Weapons.SetCommand(false,false,false,aimPoint);return;}
            bool overUI=ExternalPointerOverUI||(ShowHUD&&m.position.ReadValue().y<210&&m.position.ReadValue().x>Screen.width-420);
            pointerOverUI=overUI;
            Vector3 forward=Vector3.ProjectOnPlane(Camera.transform.forward,Vector3.up).normalized,right=Vector3.Cross(Vector3.up,forward);
            Vector3 move=right*((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0))+forward*((k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            bool canRaise=!Weapons.Holstered&&!Weapons.IsReloading&&!overUI;
            bool preciseAim=canRaise&&m.rightButton.isPressed;
            aim=canRaise&&(preciseAim||m.leftButton.isPressed);
            bool crouch=k.leftCtrlKey.isPressed||k.cKey.isPressed;
            run=k.leftShiftKey.isPressed&&!aim&&!Weapons.IsReloading&&!crouch&&move.sqrMagnitude>.001f;
            UpdateAimPoint(m.position.ReadValue());
            Motor.SetCommand(move,CharacterMotor.ResolveFacing(move,aimPoint-transform.position,run),run,crouch);
            bool moving=move.sqrMagnitude>.001f||Vector3.ProjectOnPlane(Motor.Velocity,Vector3.up).sqrMagnitude>.0025f;
            Weapons.SetCommand(!overUI&&m.leftButton.isPressed,!overUI&&m.leftButton.wasPressedThisFrame,run,aimPoint,preciseAim,moving);
            if(k.rKey.wasPressedThisFrame)Weapons.RequestReload();
            if(k.tabKey.wasPressedThisFrame)Weapons.ToggleHolster();
            if(k.qKey.wasPressedThisFrame)Weapons.CycleWeapon(-1);
            float wheel=m.scroll.ReadValue().y;if(Mathf.Abs(wheel)>.1f)Weapons.CycleWeapon(wheel>0?1:-1);
            if(k.eKey.wasPressedThisFrame)
            {
                WeaponPickup nearest=null;float best=1.8f;
                foreach(var p in Pickups){if(!p)continue;float d=Vector3.Distance(transform.position,p.transform.position);if(d<best){nearest=p;best=d;}}
                notice=nearest&&nearest.TryEquip(Weapons)?"Equipped from rack (ammo is preserved)":"Move closer to a weapon rack";noticeTime=2;
            }
            if(k.fKey.wasPressedThisFrame){Weapons.State.RefillReserve(Weapons.State.Definition.capacity*3);notice="Test range: reserve supplied";noticeTime=2;}
            if(k.tKey.wasPressedThisFrame){foreach(var t in Targets)if(t)t.ResetTarget();}
            noticeTime-=Time.deltaTime;
        }
        // Camera followers run earlier in LateUpdate; refresh before the animator and weapon fire.
        void LateUpdate()
        {
            if(ControlsEnabled&&Camera&&Mouse.current!=null&&(!Weapons.Combatant||Weapons.Combatant.Alive))
                UpdateAimPoint(Mouse.current.position.ReadValue());
        }
        public void UpdateAimPoint(Vector2 screenPoint)
        {
            if(!Camera||!Weapons)return;
            Weapons.Initialize();
            aimPoint=ResolveCameraRay(Camera.ScreenPointToRay(screenPoint));
            Weapons.Runtime.SetAimPoint(aimPoint);
            Weapons.Runtime.AimPointResolver=ResolveEffectiveAimPoint;
        }
        Vector3 ResolveCameraRay(Ray ray)=>WeaponAimRaycast.Resolve(ray,Camera.farClipPlane,Weapons.HitMask,transform);
        Vector3 ResolveEffectiveAimPoint(Vector3 requestedPoint)
        {
            // Recoil moves the reticle; resolve its new screen ray onto an actual surface too.
            return ResolveCameraRay(Camera.ScreenPointToRay(Camera.WorldToScreenPoint(requestedPoint)));
        }
        void OnDisable(){if(Weapons&&Weapons.Runtime!=null)Weapons.Runtime.AimPointResolver=null;}
        public AnimationInput ReadAnimationState()=>new AnimationInput{Velocity=Motor.Velocity,Grounded=Motor.Grounded,Crouch=Motor.Crouch,Sprint=run?1:0,Aim=aim?1:0,Weapon=Weapons.Holstered?0:1,AimPoint=Weapons.EffectiveAimPoint};
        void OnGUI()
        {
            if(!ShowHUD||!Weapons||Weapons.State==null)return;
            GUI.Box(new Rect(16,16,620,92),"KOCP / WEAPON FIELD");
            GUI.Label(new Rect(28,40,600,23),"WASD move | Shift run | Ctrl crouch | RMB aim | LMB fire | R reload");
            GUI.Label(new Rect(28,62,600,23),"Wheel / Q switch | E rack | Tab holster | F supply (range) | T reset targets");
            GUI.Label(new Rect(28,84,600,23),"Magazines, tube loading and belt covers retain their state when interrupted.");
            var state=Weapons.State;float x=Screen.width-408,y=Screen.height-200;
            GUI.Box(new Rect(x,y,392,184),state.Definition.displayName);
            GUI.Label(new Rect(x+14,y+26,365,24),$"{state.Rounds} / {state.Definition.capacity}    RESERVE {state.Reserve}    {state.Definition.fireMode}");
            string status=Weapons.Holstered?"HOLSTERED":Weapons.IsReloading?Weapons.Reload.Stage.name:!state.MagazineInstalled?"MAGAZINE REMOVED - R":state.CoverOpen?"COVER OPEN - R":state.NeedsCycle?"CYCLING":state.Rounds==0?"EMPTY - R":"READY";
            GUI.Label(new Rect(x+14,y+51,365,24),status);
            for(int i=0;i<Weapons.Catalog.weapons.Length;i++)
            {int index=i;if(GUI.Button(new Rect(x+10+(i%4)*94,y+80+(i/4)*30,88,26),Weapons.Catalog.weapons[i].id))Weapons.RequestEquip(index);}
            if(noticeTime>0)GUI.Label(new Rect(20,Screen.height-38,700,25),notice);
        }
    }
}
