using Kocp.Combat;
using Kocp.Combat.CharacterMotion;
using Kocp.Health;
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
            if(d.gunplayVersion>=6)return;
            if(d.slot!=WeaponSlot.Primary)
            {
                ConvertSpread(d);
                return;
            }
            if(d.gunplayVersion<1)
            {
                d.gunplayVersion=1;d.penetration=2;d.baseAccuracy=.8f;d.bloomPerShot=.045f;d.bloomRecovery=.22f;
                d.recoilPerShot=.12f;d.recoilRecovery=.65f;d.maximumRecoil=1.2f;d.suppressionEfficiency=.2f;d.pelletSpacingDegrees=3;
                if(d.id=="bm4"||d.id=="m500")
                {
                    d.pellets=7;d.damage=d.id=="m500"?33:28;d.penetration=1;d.baseAccuracy=.65f;d.range=12;d.bloomPerShot=.10f;d.bloomRecovery=.15f;
                    d.secondsPerShot=Mathf.Max(.5f,d.secondsPerShot);d.recoilPerShot=.26f;
                }
                if(d.id=="sr25sr93j1"||d.id=="sscm"){d.baseAccuracy=1.05f;d.penetration=3;d.bloomPerShot=.12f;d.recoilPerShot=.25f;}
                if(d.id=="hks"||d.id=="hkt"){d.penetration=1;d.recoilPerShot=.085f;}
            }
            if(d.gunplayVersion<2)
            {
                d.bloomPerShot*=1.5f;d.gunplayVersion=2;
            }
            if(d.gunplayVersion<3)
            {
                d.bloomRecovery*=2;d.unaimedAccuracyMultiplier=.6f;d.gunplayVersion=3;
            }
            if(d.gunplayVersion<4)
            {
                // Raise rested aim by 20%, retaining the previous moving/unaimed absolute baseline.
                d.baseAccuracy*=1.2f;d.unaimedAccuracyMultiplier/=1.2f;d.gunplayVersion=4;
            }
            if(d.gunplayVersion<5){d.bloomPerShot*=2;d.bloomRecovery*=2;}
            ConvertSpread(d);
        }
        static void ConvertSpread(WeaponDefinition d)
        {
            // The former score was normalized by baseAccuracy. Convert each authored increment
            // into degrees over the widened cone while retaining the old exponential time scale.
            d.maxHalfAngleDegrees=WeaponSpreadMath.MaximumHalfAngleDegrees;
            d.aimedHalfAngleDegrees=d.baseAccuracy>0?WeaponSpreadMath.MinimumHalfAngleDegrees:d.maxHalfAngleDegrees;
            d.unaimedHalfAngleDegrees=Mathf.Lerp(d.maxHalfAngleDegrees,d.aimedHalfAngleDegrees,d.unaimedAccuracyMultiplier);
            d.bloomPerShotDegrees=d.baseAccuracy>0?d.bloomPerShot*d.SpreadSpanDegrees/d.baseAccuracy:0;
            d.spreadRecoveryRate=d.baseAccuracy>0?d.bloomRecovery*d.accuracyRecoveryElasticity/d.baseAccuracy:0;
            d.Validate();
            d.gunplayVersion=6;
            EditorUtility.SetDirty(d);
        }
        public static DamageableTarget BindActor(GameWeaponController weapons,int stableId)
        {
            var target=weapons.GetComponent<DamageableTarget>();if(!target)target=weapons.gameObject.AddComponent<DamageableTarget>();
            target.StableId=stableId;target.HealthConfiguration=HealthSettings.ForArmor(ArmorClass.Medium);
            if(!weapons.GetComponent<HealthMovementAdapter>())weapons.gameObject.AddComponent<HealthMovementAdapter>();
            var rig=weapons.Animation.Rig;
            Kocp.Appearance.Editor.CurrentCharacterBody.ConfigureHitZones(target,rig);
            weapons.Combatant=target;weapons.RandomSeed=1337+stableId*17;
            CharacterRagdollSetup.Configure(weapons);
            EditorUtility.SetDirty(weapons);EditorUtility.SetDirty(target);return target;
        }
    }
}
