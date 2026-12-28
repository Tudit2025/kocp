using System;
using UnityEngine;

namespace Kocp.WeaponAssets
{
    public enum FeedStyle { Magazine, Tube, Belt, Cylinder, Launcher, Crossbow }
    [Serializable] public class WeaponPoseSetting
    {
        public string name; public Vector3 offset,euler; public float primaryWeight=1,supportWeight=1,transitionSeconds=.2f;
        public Vector3 primaryElbow=new Vector3(.35f,-.2f,0),supportElbow=new Vector3(-.35f,-.2f,.2f);
    }
    [Serializable] public class VisualRecoilSetting
    {
        public Vector3 positionImpulse=new Vector3(0,0,-.015f),rotationImpulse=new Vector3(-2,0,0);
        public float recoverySpeed=18,maximumDistance=.06f,maximumAngle=8,shoulderFraction=.25f;
    }
    [Serializable] public class ReloadStageSetting
    {
        public string name,hand="Support",targetMarker,eventName;
        public float seconds=.3f,supportWeight;
        [Range(0,1)] public float handCurl=.7f;
        public bool interruptible=true;
        public Vector3 approachOffset;
        public Vector3 weaponTilt;
        public float eventTimeNormalized=.85f;
        public Vector3[] handPathOffsets;
    }
    [CreateAssetMenu(menuName="KOCP/Weapon Asset Profile")]
    public sealed class WeaponAssetProfile : ScriptableObject
    {
        public string id,displayName,dimensionSource,dimensionNote;
        public FeedStyle feedStyle;public float referenceLength;
        public WeaponPoseSetting[] poses;
        [Min(.05f)] public float lowerWeaponSeconds=.18f,raiseWeaponSeconds=.24f;
        public float aimingTorsoYaw=0;
        [Range(0,1)] public float primaryHandCurl=.85f,supportHandCurl=.55f;
        public VisualRecoilSetting recoil=new VisualRecoilSetting();
        public ReloadStageSetting[] reloadStages;
        public string freshAmmunitionSource="Provided by character equipment; not stored on weapon";
        public string integrationStatus="Visual data consumed by GameWeaponController and WeaponPoseDriver; requires a WeaponDefinition and character equipment markers.";
    }
}
