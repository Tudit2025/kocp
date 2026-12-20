using System;
using UnityEngine;

namespace Kocp.WeaponAssets
{
    [Serializable] public class WeaponMovingPart
    {
        public string role;public Transform part,handle;
        public Vector3 localAxis;public float visualTravel;public bool angular;
    }
    // Data only. Does not fire, transfer ownership, spawn ammunition or drive reload events.
    public sealed class WeaponAssetBinding : MonoBehaviour
    {
        public WeaponAssetProfile profile;
        public Transform AimFrame,Muzzle,PrimaryGrip,SupportGrip,StockContact;
        // +Z points out of the ejection port. Optional for older visual prefabs.
        public Transform EjectionPort;
        public bool EjectsCasings=true;
        public Transform MagazineSocket,MagazineGrip,Magazine,LoadingPort,FeedTray;
        public Vector3 magazineWithdrawalAxis=Vector3.down;
        public float magazineWithdrawalDistance;
        public Transform[] ActionHandles;
        public WeaponMovingPart[] movingParts;
    }
}
