using System.Linq;
using Kocp.Spatial;
﻿using Kocp.Skills.Characters;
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
        bool Request(SkillCommand command, int argument = 0)
        {
            if (command == SkillCommand.Select && Player && !Player.TrainingCommandsAllowed) return false;
            if (Actor.RequestRemote != null) return Actor.RequestRemote(command, argument);
            switch (command)
            {
                case SkillCommand.Cancel: Actor.Cancel(); return true;
                case SkillCommand.Recall: Actor.Recall(); return true;
                case SkillCommand.Select: return Actor.Select(argument);
                case SkillCommand.Prepare: return Actor.Prepare();
                case SkillCommand.Command: Actor.Command(); return true;
                case SkillCommand.Use: return Actor.Use(argument == 1);
                default: return false;
            }
        }
        void Start() { consumables=GetComponent<ConsumableController>(); Actor.Initialize(); }
        void Update()
        {
            if(!Actor||!Player)return;
            var k=Keyboard.current; var m=Mouse.current;
            if(k==null||m==null||!Player.ControlsAvailable||!Player.PointerCaptured||!Actor.Owner||!Actor.Owner.Alive)
            {Request(SkillCommand.Cancel); Player.SetActionBlock(this,false); hold=0;handled=true;mouseReady=false; return;}
            if(consumables&&(consumables.Prepared||consumables.Busy))
            {Request(SkillCommand.Cancel);if(Actor.Mode==SkillDelivery.HandService)Request(SkillCommand.Recall);Player.SetActionBlock(this,false);return;}
            if(Player.Camera)
            {
                var ray=Player.Camera.ScreenPointToRay(Player.CrosshairScreenPosition);
                var hits=WorldSpace.RaycastAll(transform,ray.origin,ray.direction,1000,Actor.WorldMask)
                    .Where(h=>!WorldSpace.BelongsTo(h.collider.transform,transform)).OrderBy(h=>h.distance).ToArray();
                if(hits.Length>0) Actor.SetAim(hits[0].point);
                else
                {
                    var plane=new Plane(Vector3.up,transform.position);
                    if(plane.Raycast(ray,out float distance))Actor.SetAim(ray.GetPoint(distance));
                }
            }
            KeyControl[] keys={k.digit4Key,k.digit5Key,k.digit6Key,k.digit7Key,k.digit8Key,k.digit9Key};
            for(int i=0;i<keys.Length;i++)if(keys[i].wasPressedThisFrame)Request(SkillCommand.Select,i);
            if(Actor.HasSimulationAuthority&&TrainingSupply&&Player.TrainingCommandsAllowed&&k.f11Key.wasPressedThisFrame)Actor.Session.Supply(100);
            if(k.jKey.wasPressedThisFrame)
            {
                hold=0;handled=false;
                if(Actor.Session.Phase==SkillPhase.Idle)
                { if(Player.Weapons.CanBeginUpperBodyAction)Request(SkillCommand.Prepare); handled=true;mouseReady=false; }
                else if(Actor.Session.Phase==SkillPhase.Prepared){Request(SkillCommand.Cancel);handled=true;}
            }
            if(k.jKey.isPressed&&!handled)
            {hold+=Time.deltaTime;if(hold>=1){Request(SkillCommand.Recall);handled=true;}}
            if(k.jKey.wasReleasedThisFrame&&!handled){Request(SkillCommand.Command);handled=true;}
            if(!m.leftButton.isPressed&&!m.rightButton.isPressed)mouseReady=true;
            bool used=false;
            if(mouseReady&&Actor.HandsBusy)
            {
                if(m.leftButton.wasPressedThisFrame)used=Request(SkillCommand.Use,0);
                else if(m.rightButton.wasPressedThisFrame)used=Request(SkillCommand.Use,1);
                if(used&&Actor.HoldingShield)Player.CommandSink.Request(PlayerAction.EquipWeapon,Player.Weapons.SlotIndex(1));
            }
            // Block the activation frame too; a successful deployment must not also fire a gun.
            Player.SetActionBlock(this,Actor.HandsBusy||used);
            if(Actor.RequestRemote==null&&Actor.HoldingShield&&!Player.Weapons.IsSwitching&&Player.Weapons.CurrentIndex!=Player.Weapons.SlotIndex(1))Request(SkillCommand.Recall);
        }
        void OnDisable(){if(Actor)Request(SkillCommand.Cancel);if(Player)Player.SetActionBlock(this,false);if(hud){hud.SkillCharges=-1;hud.SkillKey="";hud.SkillCalibration=0;}}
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
