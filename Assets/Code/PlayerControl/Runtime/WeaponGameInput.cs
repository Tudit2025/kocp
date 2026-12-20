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
    public sealed class WeaponGameInput:MonoBehaviour,IAnimationStateSource,ICharacterCommandSource
    {
        public CharacterMotor Motor;
        public CharacterMotor ControlledMotor=>Motor;
        public GameWeaponController Weapons;
        public Camera Camera;
        public WeaponPickup[] Pickups=new WeaponPickup[0];
        public DamageableTarget[] Targets=new DamageableTarget[0];
        bool aim,run,pointerOverUI;Vector3 aimPoint;
        string notice;float noticeTime;
        public bool ControlsEnabled=true;
        public bool IsPrecisionAiming { get; private set; }
        // Training hosts can allow locomotion while the OS pointer is released for UI/file editing.
        [System.NonSerialized] public bool AllowMovementWithoutPointerCapture;
        public bool ShowHUD=true;
        public bool CameraFeedbackEnabled=true;
        [Min(0)] public float MouseSensitivity=1;
        [Min(0)] public float RecoilCursorMultiplier=3;
        WeaponCameraRecoil cameraRecoil;
        GameWeaponController observedWeapons;
        static WeaponGameInput pointerOwner;
        Vector2 cursorViewport=new Vector2(.5f,.5f);
        bool captureRequested=true,focused=true,suppressFireUntilReleased;
        public bool PointerCaptureEnabled {get;private set;}=true;
        public IPlayerPointerCapture PointerCapture {get;set;}=new UnityPlayerPointerCapture();
        public bool PointerCaptured=>pointerOwner==this&&PointerCapture.IsCaptured;
        public Vector2 CrosshairScreenPosition
        {
            get
            {
                Rect viewport=Camera?Camera.pixelRect:new Rect(0,0,Screen.width,Screen.height);
                return viewport.position+Vector2.Scale(cursorViewport,viewport.size);
            }
        }
        public bool CrosshairVisible=>isActiveAndEnabled&&ControlsEnabled&&PointerCaptured&&!pointerOverUI;
        [System.NonSerialized] public bool ExternalPointerOverUI;
        readonly System.Collections.Generic.HashSet<object> actionBlockers=new System.Collections.Generic.HashSet<object>();
        public bool ExternalActionActive => actionBlockers.Count > 0;
        public void SetActionBlock(object owner,bool active)
        {if(owner==null)return;if(active)actionBlockers.Add(owner);else actionBlockers.Remove(owner);}
        public void SetControlsEnabled(bool value)
        {
            if(value&&!ControlsEnabled)captureRequested=true;
            ControlsEnabled=value;
            if(value)return;
            ReleasePointer();
            ClearAimResolvers();
        }
        public void SetPointerCaptureEnabled(bool value)
        {
            if(value&&!PointerCaptureEnabled)captureRequested=true;
            PointerCaptureEnabled=value;
            if(!value)ReleasePointer();
        }
        public bool CapturePointer()
        {
            if(!Application.isPlaying||!isActiveAndEnabled||!ControlsEnabled||!PointerCaptureEnabled||!focused||!Camera||!Weapons||
                (Weapons.Combatant&&!Weapons.Combatant.Alive))return false;
            if(pointerOwner&&pointerOwner!=this)pointerOwner.ReleasePointer();
            pointerOwner=this;PointerCapture.Capture();
            captureRequested=false;suppressFireUntilReleased=true;pointerOverUI=false;ExternalPointerOverUI=false;
            Weapons.Initialize();Weapons.State.ConsumeRecoilOffset();
            UpdateAimPoint(CrosshairScreenPosition);
            return PointerCaptured;
        }
        public void ReleasePointer()
        {
            captureRequested=false;
            if(pointerOwner==this){pointerOwner=null;PointerCapture.Release();}
            StopCommands();
        }
        void StopCommands()
        {
            IsPrecisionAiming=false;
            aim=run=false;
            if(Weapons&&Weapons.Runtime!=null)
            {Weapons.ClearCommand();Weapons.Runtime.SetCommand(false,false,false,aimPoint);}
            if(Motor)Motor.SetCommand(Vector3.zero,transform.forward,false,false);
        }
        void OnEnable(){captureRequested=true;}
        void OnApplicationFocus(bool value){focused=value;if(!value)ReleasePointer();}
        void OnApplicationPause(bool value){if(value)ReleasePointer();}
        void Start(){if(!Camera)Camera=UnityEngine.Camera.main;}
        void Update()
        {
            // Once disabled, another host may supply commands (showcases and scripted reviews).
            if(!ControlsEnabled){if(pointerOwner==this)ReleasePointer();return;}
            if(!PointerCaptureEnabled||!focused){ReleasePointer();return;}
            Keyboard k=Keyboard.current;Mouse m=Mouse.current;
            if(k==null||m==null||!Camera||!Weapons){ReleasePointer();return;}
            if(Weapons.Combatant&&!Weapons.Combatant.Alive)
            {ReleasePointer();return;}
            if(k.escapeKey.wasPressedThisFrame){ReleasePointer();return;}
            // The editor or operating system may also release the native cursor.
            if(pointerOwner==this&&!PointerCaptured)ReleasePointer();
            bool overUI=!PointerCaptured&&(ExternalPointerOverUI||PointerOverHUD(m.position.ReadValue()));
            pointerOverUI=overUI;
            bool capturedThisFrame=false;
            if(!PointerCaptured)
            {
                if(captureRequested||(!overUI&&Camera.pixelRect.Contains(m.position.ReadValue())&&m.leftButton.wasPressedThisFrame))
                    capturedThisFrame=CapturePointer();
                if(!PointerCaptured)
                {
                    StopCommands();
                    if(AllowMovementWithoutPointerCapture)
                    {
                        Vector3 freeForward=Vector3.ProjectOnPlane(Camera.transform.forward,Vector3.up).normalized;
                        Vector3 freeRight=Vector3.Cross(Vector3.up,freeForward);
                        Vector3 freeMove=freeRight*((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0))+freeForward*((k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                        bool freeCrouch=k.leftCtrlKey.isPressed||k.cKey.isPressed;
                        run=k.leftShiftKey.isPressed&&!Weapons.IsReloading&&!freeCrouch&&freeMove.sqrMagnitude>.001f;
                        Motor.SetCommand(freeMove,freeMove.sqrMagnitude>.001f?freeMove:transform.forward,run,freeCrouch);
                        Weapons.SetCommand(false,false,run,Weapons.EffectiveAimPoint,false,freeMove.sqrMagnitude>.001f);
                    }
                    return;
                }
            }
            // Input System delta already accumulates events for this frame. Do not scale by dt or read it again in LateUpdate.
            if(!capturedThisFrame)MoveCrosshair(m.delta.ReadValue()*Mathf.Max(0,MouseSensitivity));
            if(!m.leftButton.isPressed&&!m.rightButton.isPressed)suppressFireUntilReleased=false;
            Vector3 forward=Vector3.ProjectOnPlane(Camera.transform.forward,Vector3.up).normalized,right=Vector3.Cross(Vector3.up,forward);
            Vector3 move=right*((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0))+forward*((k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            if(ExternalActionActive)suppressFireUntilReleased=true;
            bool canRaise=!ExternalActionActive&&!Weapons.Holstered&&!Weapons.IsReloading&&!suppressFireUntilReleased;
            bool preciseAim=canRaise&&m.rightButton.isPressed;
            IsPrecisionAiming=preciseAim;
            aim=canRaise&&(preciseAim||m.leftButton.isPressed);
            bool crouch=k.leftCtrlKey.isPressed||k.cKey.isPressed;
            run=k.leftShiftKey.isPressed&&!aim&&!Weapons.IsReloading&&!crouch&&move.sqrMagnitude>.001f;
            Motor.SetCommand(move,CharacterMotor.ResolveFacing(move,aimPoint-transform.position,run),run,crouch);
            bool moving=move.sqrMagnitude>.001f||Vector3.ProjectOnPlane(Motor.Velocity,Vector3.up).sqrMagnitude>.0025f;
            Weapons.SetCommand(!suppressFireUntilReleased&&m.leftButton.isPressed,!suppressFireUntilReleased&&m.leftButton.wasPressedThisFrame,run,aimPoint,preciseAim,moving);
            Weapons.Runtime.DiagnosticRole="player";
            if(!ExternalActionActive&&k.rKey.wasPressedThisFrame)Weapons.RequestReload();
            if(!ExternalActionActive&&k.tabKey.wasPressedThisFrame)Weapons.ToggleHolster();
            if(!ExternalActionActive&&k.zKey.wasPressedThisFrame)Weapons.CycleWeapon(-1);
            if(!ExternalActionActive&&k.xKey.wasPressedThisFrame)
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
            if(Camera&&(!cameraRecoil||cameraRecoil.gameObject!=Camera.gameObject))
            {
                if(cameraRecoil)cameraRecoil.Bind(null);
                cameraRecoil=Camera.GetComponent<WeaponCameraRecoil>();
                if(!cameraRecoil)cameraRecoil=Camera.gameObject.AddComponent<WeaponCameraRecoil>();
            }
            if(cameraRecoil)cameraRecoil.Bind(ControlsEnabled&&PointerCaptured&&CameraFeedbackEnabled?Weapons:null);
            if(ControlsEnabled&&PointerCaptured&&Camera&&Weapons&&(!Weapons.Combatant||Weapons.Combatant.Alive))
                UpdateAimPoint(CrosshairScreenPosition);
        }
        public void MoveCrosshair(Vector2 screenDelta)=>UpdateAimPoint(CrosshairScreenPosition+screenDelta);
        public void UpdateAimPoint(Vector2 screenPoint)
        {
            if(!Camera||!Weapons)return;
            Rect viewport=Camera.pixelRect;
            if(viewport.width<=0||viewport.height<=0||!float.IsFinite(screenPoint.x)||!float.IsFinite(screenPoint.y))return;
            // Keep the centre inside the viewport, including its exclusive right/top edges.
            screenPoint=new Vector2(Mathf.Clamp(screenPoint.x,viewport.xMin,viewport.xMax-.01f),Mathf.Clamp(screenPoint.y,viewport.yMin,viewport.yMax-.01f));
            cursorViewport=new Vector2((screenPoint.x-viewport.x)/viewport.width,(screenPoint.y-viewport.y)/viewport.height);
            Weapons.Initialize();
            if(observedWeapons!=Weapons)
            {
                if(observedWeapons)observedWeapons.GunplayResolved-=OnGunplayResolved;
                observedWeapons=Weapons;observedWeapons.GunplayResolved+=OnGunplayResolved;
            }
            aimPoint=ResolveCameraRay(Camera.ScreenPointToRay(screenPoint));
            Weapons.Runtime.SetAimPoint(aimPoint);
            Weapons.Runtime.AimPointResolver=ResolveEffectiveAimPoint;
        }
        void OnGunplayResolved(GunplayShot shot)
        {
            if(!ControlsEnabled||!PointerCaptured||!Camera)return;
            Vector3 recoil=Weapons.State.ConsumeRecoilOffset();
            Vector3 raw=Camera.WorldToScreenPoint(Weapons.InputAimPoint);
            Vector3 displaced=Camera.WorldToScreenPoint(Weapons.InputAimPoint+recoil);
            MoveCrosshair(WeaponRecoilMath.ClampScreenOffset((Vector2)(displaced-raw)*Mathf.Max(0,RecoilCursorMultiplier),Camera.pixelHeight));
        }
        bool PointerOverHUD(Vector2 point)=>ShowHUD&&
            (new Rect(16,Screen.height-108,620,92).Contains(point)||new Rect(Screen.width-408,16,392,184).Contains(point));
        Vector3 ResolveCameraRay(Ray ray)=>WeaponAimRaycast.Resolve(ray,Camera.farClipPlane,Weapons.HitMask,transform);
        Vector3 ResolveEffectiveAimPoint(Vector3 requestedPoint)
        {
            // Recoil moves the reticle; resolve its new screen ray onto an actual surface too.
            Vector3 raw=Camera.WorldToScreenPoint(Weapons.InputAimPoint);
            Vector3 displaced=Camera.WorldToScreenPoint(requestedPoint);
            Vector2 offset=WeaponRecoilMath.ClampScreenOffset((Vector2)(displaced-raw)*Mathf.Max(0,RecoilCursorMultiplier),Camera.pixelHeight);
            return ResolveCameraRay(Camera.ScreenPointToRay(raw+(Vector3)offset));
        }
        void ClearAimResolvers()
        {
            if(!Weapons||Weapons.Runtime==null)return;
            Weapons.Runtime.AimPointResolver=null;
        }
        void OnDisable()
        {
            ReleasePointer();ClearAimResolvers();if(cameraRecoil)cameraRecoil.Bind(null);
            if(observedWeapons)observedWeapons.GunplayResolved-=OnGunplayResolved;observedWeapons=null;
        }
        public AnimationInput ReadAnimationState()=>new AnimationInput{Velocity=Motor.Velocity,Grounded=Motor.Grounded,Crouch=Motor.Crouch,Sprint=run?1:0,Aim=aim?1:0,Weapon=Weapons.Holstered?0:1,AimPoint=Weapons.EffectiveAimPoint};
        void OnGUI()
        {
            if(!ShowHUD||!Weapons||Weapons.State==null)return;
            GUI.Box(new Rect(16,16,620,92),"KOCP / WEAPON FIELD");
            GUI.Label(new Rect(28,40,600,23),"WASD move | Shift run | Ctrl crouch | RMB aim | LMB fire | R reload");
            GUI.Label(new Rect(28,62,600,23),"Wheel zoom | Q/E orbit | Z switch | X rack | Tab holster | F supply | T reset targets");
            GUI.Label(new Rect(28,84,600,23),"Esc releases mouse | Click the world to capture | Move mouse to move the reticle");
            var state=Weapons.State;float x=Screen.width-408,y=Screen.height-200;
            GUI.Box(new Rect(x,y,392,184),state.Definition.displayName);
            GUI.Label(new Rect(x+14,y+26,365,24),$"{state.Rounds} / {state.Definition.capacity}    RESERVE {state.Reserve}    {state.Definition.fireMode}");
            string status=Weapons.Holstered?"HOLSTERED":Weapons.IsReloading?Weapons.Reload.Stage.name:!state.MagazineInstalled?"MAGAZINE REMOVED - R":state.CoverOpen?"COVER OPEN - R":state.NeedsCycle?"CYCLING":state.Rounds==0?"EMPTY - R":"READY";
            GUI.Label(new Rect(x+14,y+51,365,24),status);
            bool guiEnabled=GUI.enabled;GUI.enabled=guiEnabled&&!PointerCaptured;
            for(int i=0;i<Weapons.Catalog.weapons.Length;i++)
            {int index=i;if(GUI.Button(new Rect(x+10+(i%4)*94,y+80+(i/4)*30,88,26),Weapons.Catalog.weapons[i].id))Weapons.RequestEquip(index);}
            GUI.enabled=guiEnabled;
            if(noticeTime>0)GUI.Label(new Rect(20,Screen.height-38,700,25),notice);
        }
    }
}
