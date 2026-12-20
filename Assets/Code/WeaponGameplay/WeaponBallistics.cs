using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public static class WeaponBallistics
    {
        public static bool IsProjectile(WeaponDelivery delivery)=>delivery==WeaponDelivery.Grenade||delivery==WeaponDelivery.Rocket||delivery==WeaponDelivery.GuidedRocket;
        public static float FlightTime(Vector3 origin,Vector3 target,float speed)=>Mathf.Clamp(Vector3.Distance(origin,target)/Mathf.Max(1,speed),.12f,6);
    }
}
