using Kocp.Combat;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Vision;
using Kocp.PlayerVisualHints.Weapons;

namespace Kocp.WeaponGameplay.Samples
{
    // Presentation only: all displayed numbers come from the same resolver used by the player and bots.
    [DefaultExecutionOrder(-300)]
    public sealed class GunplayDemoOverlay:MonoBehaviour
    {
        public WeaponInteractionDemo Demo;
        public GunplayOpponent Opponent;
        public bool ShowZones=true;
        PlayerCombatHud hud;
        PlayerVitalsRingHint rings;
        EnemyMarkerHint markers;
        double clockStarted;
        readonly Dictionary<string,Texture2D> icons=new Dictionary<string,Texture2D>();
        readonly WeaponAttachmentHudCache attachmentHud=new WeaponAttachmentHudCache();
        public PlayerVisualHintSystem VisualHints { get; private set; }
        CombatPlayerVisualSource visualSource;
        WeaponPlayerVisualSource weaponVisualSource;
        PlayerHealthHint healthHint;
        ScreenSpaceVisionHint visionHint;
        public HitZoneDebugOverlay HitZones { get; private set; }
        void Start()
        {
            clockStarted=Time.timeAsDouble;ShowZones=false;
            var root=new GameObject("Player Visual Hints");root.transform.SetParent(transform,false);
            visualSource=root.AddComponent<CombatPlayerVisualSource>();
            weaponVisualSource=root.AddComponent<WeaponPlayerVisualSource>();weaponVisualSource.PlayerSource=visualSource;
            VisualHints=root.AddComponent<PlayerVisualHintSystem>();VisualHints.Bind(weaponVisualSource);
            VisualHints.Register(root.AddComponent<PlayerCrosshairHint>());
            VisualHints.Register(root.AddComponent<PlayerAimObstructionHint>());
            healthHint=root.AddComponent<PlayerHealthHint>();healthHint.AutomaticDraw=false;
            VisualHints.Register(healthHint);
            hud=root.AddComponent<PlayerCombatHud>();VisualHints.Register(hud);hud.WeaponSlotRequested+=Equip;
            rings=root.AddComponent<PlayerVitalsRingHint>();VisualHints.Register(rings);
            markers=root.AddComponent<EnemyMarkerHint>();markers.ShowAllies=true;VisualHints.Register(markers);
            visionHint=root.AddComponent<ScreenSpaceVisionHint>();VisualHints.Register(visionHint);
            var characters=root.AddComponent<CombatVisionPresentation>();characters.Bind(visionHint);markers.Visibility=characters;
            HitZones=root.AddComponent<HitZoneDebugOverlay>();
            weaponVisualSource.TargetVisibility=characters.CanSeeNow;
        }
        void LateUpdate()
        {
            if(!VisualHints)return;
            hud.enabled=Demo&&Demo.ShowInterface;
            rings.enabled=Demo&&Demo.ShowInterface;
            rings.ViewCamera=Demo?Demo.Camera:null;
            markers.ViewCamera=Demo?Demo.Camera:null;
            markers.Observer=Demo&&Demo.Player?Demo.Player.Weapons.Combatant:null;
            if(Demo&&Demo.Player&&Demo.Player.Weapons.State!=null)
            {
                var weapons=Demo.Player.Weapons;
                hud.Heading=Demo.Camera?Demo.Camera.transform.eulerAngles.y:0;
                hud.RemainingSeconds=Mathf.Max(0,1500-(float)(Time.timeAsDouble-clockStarted));
                hud.CanInteract=Demo.View==0&&Demo.Player.ControlsEnabled&&!Demo.Player.PointerCaptured&&(!weapons.Combatant||weapons.Combatant.Alive);
                hud.ShowWeapon=!weapons.Holstered;
                hud.SetWeapon(Snapshot(weapons.State,true));
                for(int i=0;i<3;i++){int slot=weapons.SlotIndex(i);hud.SetSlot(i,slot>=0?Snapshot(weapons.StateAt(slot),slot==weapons.CurrentIndex):default);}
            }
            var weapon=Demo&&Demo.Player?Demo.Observed:null;
            visualSource.Actor=weapon?weapon.transform:null;
            visualSource.Combatant=weapon?weapon.Combatant:null;
            visualSource.ShowVitals=Demo&&Demo.ShowInterface;
            visualSource.IsSelected=Demo&&Demo.View==0;
            weaponVisualSource.Weapons=weapon;weaponVisualSource.ViewCamera=Demo?Demo.Camera:null;
            weaponVisualSource.ShowCrosshair=Demo&&Demo.ShowInterface&&Demo.View==0&&Demo.Player&&Demo.Player.CrosshairVisible;
            visionHint.ViewCamera=Demo?Demo.Camera:null;
            visionHint.IgnoreRoot=weapon?weapon.transform:null;
            VisualHints.Visible=Demo&&Demo.isActiveAndEnabled&&weapon&&weapon.State!=null;
            HitZones.Observer=weapon?weapon.Combatant:null;HitZones.ViewCamera=Demo?Demo.Camera:null;
            HitZones.AimOrigin=weapon&&weapon.Equipped?weapon.Equipped.Muzzle:null;
            HitZones.Visible=VisualHints.Visible&&Demo.ShowInterface&&ShowZones&&(Demo.View==0||Demo.View==5);
        }
        void OnEnable(){if(VisualHints)VisualHints.enabled=true;if(HitZones)HitZones.enabled=true;}
        void OnDisable(){if(VisualHints)VisualHints.enabled=false;if(HitZones)HitZones.enabled=false;}
        CombatHudWeapon Snapshot(WeaponState state,bool selected)
        {
            var d=state.Definition;
            if(!icons.TryGetValue(d.id,out var icon)){icon=d.hudIcon?d.hudIcon:Resources.Load<Texture2D>("CombatHud/Weapons/"+d.id);icons[d.id]=icon;}
            return new CombatHudWeapon(d.id,d.displayName,icon,state.Rounds,state.Reserve,selected,d.capacity,attachmentHud.Read(d));
        }
        void Equip(int slot)
        {
            if(Demo&&Demo.View==0&&Demo.Player&&Demo.Player.ControlsEnabled&&(!Demo.Player.Weapons.Combatant||Demo.Player.Weapons.Combatant.Alive))Demo.Player.CommandSink.Request(Kocp.PlayerControl.PlayerAction.EquipWeapon,Demo.Player.Weapons.SlotIndex(slot));
        }
        public void ResetCombat()
        {
            if (Demo && Demo.NetworkSession) return;
            foreach(var t in DamageableTarget.Active)t.ResetTarget();
            if(Opponent)Opponent.Firing=false;
        }
        void Update()
        {
            if(!Demo||!Demo.Player)return;
            if(hud&&Mouse.current!=null&&!Demo.Player.PointerCaptured)
                Demo.Player.ExternalPointerOverUI|=hud.ContainsScreenPoint(Mouse.current.position.ReadValue());
            var k=Keyboard.current;if(k==null)return;
            if(Demo.Player.PointerCaptured&&!k.leftAltKey.isPressed&&!k.rightAltKey.isPressed)
            {
                if(k.digit1Key.wasPressedThisFrame)Equip(0);
                if(k.digit2Key.wasPressedThisFrame)Equip(1);
                if(k.digit3Key.wasPressedThisFrame)Equip(2);
            }
            if(!Demo.KeyboardControls)return;
            if(k.f8Key.wasPressedThisFrame)ShowZones=!ShowZones;
            if(k.f9Key.wasPressedThisFrame&&Opponent)Opponent.Firing=!Opponent.Firing;
            if(k.uKey.wasPressedThisFrame)ResetCombat();
        }
        void OnDestroy(){if(hud)hud.WeaponSlotRequested-=Equip;if(VisualHints)Destroy(VisualHints.gameObject);}
    }
}
