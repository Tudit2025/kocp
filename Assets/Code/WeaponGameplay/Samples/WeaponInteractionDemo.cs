using Kocp.PlayerControl;
using Kocp.Audio;
using Kocp.Audio.Animation;
using Kocp.Combat;
using Kocp.Combat.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.WeaponGameplay.Samples
{
    [DefaultExecutionOrder(-400)]
    public sealed class WeaponInteractionDemo:MonoBehaviour
    {
        public Camera Camera;
        public WeaponGameInput Player;
        public WeaponInteractionShowcase[] Stations;
        public DamageableTarget[] PracticeTargets;
        public int InitialView;
        [Range(PerspectiveCameraBoom.MinimumLength,PerspectiveCameraBoom.MaximumLength)]
        public float CameraArmLength=15f,CloseArmLength=10f,OverviewArmLength=15f;
        public float ScrollMetersPerNotch=1f;
        public float ViewYaw;
        [Min(0)] public float OrbitDegreesPerSecond=90f;
        [Min(.001f)] public float OrbitDampingTime=.15f;
        float orbitVelocity;
        public float CurrentArmLength=>View==5?OverviewArmLength:View==0&&!ClosePlayer?CameraArmLength:CloseArmLength;
        public int View {get;private set;}
        public bool ClosePlayer {get;private set;}
        public bool SlowMotion {get;private set;}
        public bool KeyboardControls=true;
        public bool NetworkSession;
        public bool ShowInterface=true;
        public string[] ViewNames={"自由试玩","弹匣换弹","逐发装填","弹链装填","栓动操作","场景总览"};
        float originalTimeScale=1;
        bool started;
        float UIScale=>Mathf.Min(Screen.width/1440f,Screen.height/900f);
        public GameWeaponController Observed=>View>=1&&View<=Stations.Length?Stations[View-1].Weapons:Player.Weapons;
        void Start()
        {
            originalTimeScale=Time.timeScale;started=true;
            CombatAffiliation.AssignIfMissing(Player.gameObject,0);
            foreach(var station in Stations)if(station&&station.Weapons)CombatAffiliation.AssignIfMissing(station.Weapons.gameObject,0);
            foreach(var target in PracticeTargets)if(target)CombatAffiliation.AssignIfMissing(target.gameObject,1);
            foreach(var opponent in FindObjectsByType<GunplayOpponent>(FindObjectsSortMode.None))
                if(opponent.Weapons)CombatAffiliation.AssignIfMissing(opponent.Weapons.gameObject,1);
            Player.ShowHUD=false;SetView(InitialView);
            var soundRoot=new GameObject("Gameplay Audio");soundRoot.transform.SetParent(transform,false);
            var sounds=soundRoot.AddComponent<SoundPlaybackSystem>();
            CharacterFootstepSetup.Attach(Player.gameObject,sounds);
            DamageFeedbackWorld.AttachScene(soundRoot,sounds,Player.Weapons.Combatant,transform.parent?transform.root.gameObject:null);
        }
        public void SetView(int view)
        {
            View=Mathf.Clamp(view,0,Stations.Length+1);
            Player.SetControlsEnabled(View==0);
            Player.ExternalPointerOverUI=false;
            var audioFocus=Camera?Camera.GetComponent<WeaponAudioFocus>():null;if(audioFocus)audioFocus.Target=Observed.transform;
            ApplyCamera();
        }
        public void SetSlowMotion(bool value){if(NetworkSession)return;SlowMotion=value;Time.timeScale=value?originalTimeScale*.35f:originalTimeScale;}
        public void TogglePlayerClose(){if(View!=0)SetView(0);ClosePlayer=!ClosePlayer;ApplyCamera();}
        void Update()
        {
            if(!started)return;
            PerspectiveCameraBoom.StepOrbit(ref ViewYaw,ref orbitVelocity,KeyboardControls?PerspectiveCameraBoom.ReadOrbit():0,OrbitDegreesPerSecond,OrbitDampingTime,Time.unscaledDeltaTime);
            ApplyCamera();
            if(KeyboardControls&&Keyboard.current!=null)
            {
                var k=Keyboard.current;
                if(k.leftAltKey.isPressed||k.rightAltKey.isPressed)
                {
                if(k.digit0Key.wasPressedThisFrame)SetView(0);
                if(k.digit1Key.wasPressedThisFrame)SetView(1);if(k.digit2Key.wasPressedThisFrame)SetView(2);
                if(k.digit3Key.wasPressedThisFrame)SetView(3);if(k.digit4Key.wasPressedThisFrame)SetView(4);
                if(k.digit5Key.wasPressedThisFrame)SetView(5);
                }
                if(k.vKey.wasPressedThisFrame)TogglePlayerClose();if(k.spaceKey.wasPressedThisFrame)SetSlowMotion(!SlowMotion);
            }
            if(Mouse.current!=null)
            {
                float scroll=PerspectiveCameraBoom.ReadScroll();if(scroll!=0)ScrollCamera(scroll);
                Player.ExternalPointerOverUI=false;
            }
        }
        public static bool PointerOverPanel(Vector2 p,float width,float height)=>
            new Rect(20,20,width-40,118).Contains(p)||new Rect(20,height-190,width-40,170).Contains(p)||new Rect(width-354,158,334,531).Contains(p)||new Rect(20,158,294,480).Contains(p);
        void LateUpdate(){ApplyCamera();}
        public void ScrollCamera(float delta)
        {
            if(!Camera)return;
            if(View==5)PerspectiveCameraBoom.Scroll(ref OverviewArmLength,delta,ScrollMetersPerNotch,this);
            else if(View==0&&!ClosePlayer)PerspectiveCameraBoom.Scroll(ref CameraArmLength,delta,ScrollMetersPerNotch,this);
            else PerspectiveCameraBoom.Scroll(ref CloseArmLength,delta,ScrollMetersPerNotch,this);
            ApplyCamera();
        }
        public void ApplyCamera()
        {
            if(!Camera||!Player)return;
            CameraArmLength=PerspectiveCameraBoom.ClampLength(CameraArmLength);
            CloseArmLength=PerspectiveCameraBoom.ClampLength(CloseArmLength);
            OverviewArmLength=PerspectiveCameraBoom.ClampLength(OverviewArmLength);
            if(View==5)
            {
                PerspectiveCameraBoom.Apply(Camera,new Vector3(0,0,1.5f),Quaternion.Euler(65,ViewYaw,0),OverviewArmLength);
            }
            else if(View==0&&!ClosePlayer)
            {
                PerspectiveCameraBoom.Apply(Camera,Player.transform.position+Vector3.up*.6f+Vector3.forward*1.2f,Quaternion.Euler(75,ViewYaw,0),CameraArmLength);
            }
            else
            {
                Transform actor=View==0?Player.transform:Stations[View-1].transform;
                Vector3 focus=actor.position+Vector3.up*1.05f;
                // A fixed player-camera bearing avoids mouse aim feeding back into camera rotation.
                Vector3 offset=(View==0?Quaternion.identity:actor.rotation)*new Vector3(2.7f,1.15f,2.5f);
                PerspectiveCameraBoom.Apply(Camera,focus,Quaternion.AngleAxis(ViewYaw,Vector3.up)*Quaternion.LookRotation(-offset),CloseArmLength);
            }
        }
        void OnDisable()
        {
            orbitVelocity=0;
            if(started)Time.timeScale=originalTimeScale;
            if(Player){Player.ExternalPointerOverUI=false;Player.SetControlsEnabled(true);}
        }
    }
}
