using System;
using UnityEngine;
using Kocp.WeaponAssets;

namespace Kocp.WeaponGameplay
{
    [Serializable]
    public sealed class WeaponReplicaState
    {
        public int Index, Rounds, Reserve, Shots, ReloadStage;
        public bool Holstered, Reloading, Switching, Sprinting, Magazine, Cover, Cycle;
        public float ReloadProgress, SwitchWeight, CycleVisual, Bloom, Stance, AimSpeed;
        public Vector3 Aim, Recoil;
        public WeaponAccuracyState Accuracy;
        public bool IsValid => Index >= 0 && Rounds >= 0 && Reserve >= 0 && Shots >= 0 &&
            Finite(ReloadProgress) && ReloadProgress <= 1 && Finite(SwitchWeight) && SwitchWeight <= 1 &&
            Finite(CycleVisual) && Finite(Bloom) && Finite(Stance) && Finite(AimSpeed) &&
            float.IsFinite(Aim.sqrMagnitude) && float.IsFinite(Recoil.sqrMagnitude) &&
            (Accuracy == WeaponAccuracyState.Aimed || Accuracy == WeaponAccuracyState.Unaimed);
        static bool Finite(float v) => float.IsFinite(v) && v >= 0;
    }
    
    
    
}
