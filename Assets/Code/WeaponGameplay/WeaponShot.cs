using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public readonly struct WeaponShot
    {
        public readonly string WeaponId;public readonly Vector3 Origin,End;public readonly bool Hit;
        public WeaponShot(string id,Vector3 origin,Vector3 end,bool hit){WeaponId=id;Origin=origin;End=end;Hit=hit;}
    }
}
