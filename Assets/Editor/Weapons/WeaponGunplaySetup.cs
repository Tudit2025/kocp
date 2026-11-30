using Kocp.Combat;
using System;
using UnityEditor;
using UnityEngine;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;

namespace Kocp.Weapons.Editor
{
    public static class WeaponGunplaySetup
    {
        public static void Upgrade(WeaponDefinition d)
        {
            if(d.gunplayVersion>=1)return;
            d.gunplayVersion=1;d.penetration=2;d.baseAccuracy=.8f;d.bloomPerShot=.045f;d.bloomRecovery=.22f;
            d.recoilPerShot=.12f;d.recoilRecovery=.65f;d.maximumRecoil=1.2f;d.suppressionEfficiency=.2f;d.pelletSpacingDegrees=3;
            if(d.id=="bm4"||d.id=="m500")
            {
                d.pellets=7;d.damage=10;d.penetration=1;d.baseAccuracy=.65f;d.range=12;d.bloomPerShot=.10f;d.bloomRecovery=.15f;
                d.secondsPerShot=Mathf.Max(.5f,d.secondsPerShot);d.recoilPerShot=.26f;
            }
            if(d.id=="sr25sr93j1"||d.id=="sscm"){d.baseAccuracy=1.05f;d.penetration=3;d.bloomPerShot=.12f;d.recoilPerShot=.25f;}
            if(d.id=="hks"||d.id=="hkt"){d.penetration=1;d.recoilPerShot=.085f;}
            d.Validate();EditorUtility.SetDirty(d);
        }
        public static DamageableTarget BindActor(GameWeaponController weapons,int stableId)
        {
            var target=weapons.GetComponent<DamageableTarget>();if(!target)target=weapons.gameObject.AddComponent<DamageableTarget>();
            target.StableId=stableId;target.MaximumHealth=1000;target.MaximumHeadArmor=120;target.MaximumTorsoArmor=250;
            var rig=weapons.Animation.Rig;BoneId[] bones={BoneId.Head,BoneId.Chest,BoneId.Spine,BoneId.Hips};
            for(int z=0;z<4;z++){target.Zones[z].Anchor=rig[bones[z]].Transform;target.Zones[z].LocalCenter=Vector3.zero;}
            target.Zones[3].LocalCenter=new Vector3(0,-.17f,0);target.Validate();weapons.Combatant=target;weapons.RandomSeed=1337+stableId*17;
            CharacterRagdollSetup.Configure(weapons);
            EditorUtility.SetDirty(weapons);EditorUtility.SetDirty(target);return target;
        }
    }
}
