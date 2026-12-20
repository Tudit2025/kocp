using Kocp.Skills.Characters;
using Kocp.PlayerVisualHints;
using Kocp.PlayerControl;
using Kocp.Consumables.Characters;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Kocp.Skills.Samples
{
    [DefaultExecutionOrder(-325)]
    public sealed class SkillPlayerInput : MonoBehaviour
    {
        public SkillActor Actor;
        public WeaponGameInput Player;
        public bool TrainingSupply;
        float hold;
        bool handled, mouseReady;
        ConsumableController consumables;
        void Start() { consumables=GetComponent<ConsumableController>(); Actor.Initialize(); }
        void Update()
        {
            if(!Actor||!Player)return;
            var k=Keyboard.current; var m=Mouse.current;
            if(k==null||m==null||!Player.ControlsEnabled||!Player.PointerCaptured||!Actor.Owner||!Actor.Owner.Alive)
            {Actor.Cancel(); Player.SetActionBlock(this,false); hold=0;handled=true;mouseReady=false; return;}
            if(consumables&&(consumables.Prepared||consumables.Busy))
            {Actor.Cancel();if(Actor.Mode==SkillDelivery.HandService)Actor.Recall();Player.SetActionBlock(this,false);return;}
            if(Player.Camera)
            {
                var ray=Player.Camera.ScreenPointToRay(Player.CrosshairScreenPosition);
                var plane=new Plane(Vector3.up,transform.position);
                if(plane.Raycast(ray,out float distance))Actor.SetAim(ray.GetPoint(distance));
            }
            KeyControl[] keys={k.digit4Key,k.digit5Key,k.digit6Key,k.digit7Key,k.digit8Key,k.digit9Key};
            for(int i=0;i<keys.Length;i++)if(keys[i].wasPressedThisFrame)Actor.Select(i);
            if(TrainingSupply&&k.f11Key.wasPressedThisFrame)Actor.Session.Supply(100);
            if(k.jKey.wasPressedThisFrame)
            {
                hold=0;handled=false;
                if(Actor.Session.Phase==SkillPhase.Idle)
                { if(Player.Weapons.CanBeginUpperBodyAction)Actor.Prepare(); handled=true;mouseReady=false; }
                else if(Actor.Session.Phase==SkillPhase.Prepared){Actor.Cancel();handled=true;}
            }
            if(k.jKey.isPressed&&!handled)
            {hold+=Time.deltaTime;if(hold>=1){Actor.Recall();handled=true;}}
            if(k.jKey.wasReleasedThisFrame&&!handled){Actor.Command();handled=true;}
            if(!m.leftButton.isPressed&&!m.rightButton.isPressed)mouseReady=true;
            bool used=false;
            if(mouseReady&&Actor.HandsBusy)
            {
                if(m.leftButton.wasPressedThisFrame)used=Actor.Use(false);
                else if(m.rightButton.wasPressedThisFrame)used=Actor.Use(true);
                if(used&&Actor.HoldingShield)Player.Weapons.RequestEquipSlot(1);
            }
            // Block the activation frame too; a successful deployment must not also fire a gun.
            Player.SetActionBlock(this,Actor.HandsBusy||used);
            if(Actor.HoldingShield&&Player.Weapons.CurrentIndex!=Player.Weapons.SlotIndex(1))Actor.Recall();
        }
        void OnDisable(){if(Actor)Actor.Cancel();if(Player)Player.SetActionBlock(this,false);if(hud){hud.SkillCharges=-1;hud.SkillKey="";hud.SkillCalibration=0;}}
        PlayerCombatHud hud;
        void LateUpdate()
        {
            if (!Actor || !Player || !Actor.Definition) return;
            if (!hud) hud = FindFirstObjectByType<PlayerCombatHud>();
            if (!hud) return;
            // Current runtime has a battery, not discrete charges. Show affordable primary uses.
            float cost = Actor.Definition.Primary == SkillDelivery.Strike ? Actor.Definition.Cost : Actor.Definition.Deposit;
            hud.SkillCharges = cost > 0 ? Mathf.FloorToInt(Actor.Session.Battery / cost) : 0;
            hud.SkillKey = "J";
            // Calibration belongs to a future progression provider; never substitute battery/durability.
        }
    }
}
