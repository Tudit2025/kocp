using Kocp.Combat;
using UnityEngine;
using Kocp.ProceduralAnimation;

namespace Kocp.WeaponGameplay.Samples
{
    [DefaultExecutionOrder(-250)]
    public sealed class GunplayOpponent:MonoBehaviour,IAnimationStateSource
    {
        public GameWeaponController Weapons;
        public DamageableTarget Target;
        public bool Firing;
        float timer;
        void Start(){Weapons.Initialize();Weapons.Animation.StateSource=this;}
        void Update()
        {
            if(!Target)return;
            timer-=Time.deltaTime;
            bool shoot=Firing&&Target.Alive&&Weapons.Combatant.Alive&&timer<=0;
            // A short burst and pause makes suppression buildup and recovery visible.
            float phase=Time.time%5;shoot&=phase<2;
            Vector3 aim=Target.ZoneCenter(1);
            Weapons.SetCommand(shoot,shoot,false,aim,Firing);
            if(shoot)timer=.25f;
            if(Firing&&Weapons.State.Rounds==0){Weapons.State.RefillReserve(Weapons.State.Definition.capacity);Weapons.RequestReload();}
        }
        public AnimationInput ReadAnimationState()=>new AnimationInput{Grounded=true,Weapon=1,Aim=Firing?1:0,AimPoint=Weapons.EffectiveAimPoint};
    }
}
