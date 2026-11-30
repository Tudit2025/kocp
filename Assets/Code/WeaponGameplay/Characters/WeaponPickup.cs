using UnityEngine;

namespace Kocp.WeaponGameplay
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "WeaponPickup")]
    public sealed class WeaponPickup:MonoBehaviour
    {
        public string weaponId;
        public bool TryEquip(GameWeaponController player)
        {
            if(Vector3.Distance(player.transform.position,transform.position)>1.8f)return false;
            for(int i=0;i<player.Catalog.weapons.Length;i++)if(player.Catalog.weapons[i].id==weaponId){player.RequestEquip(i);return true;}
            return false;
        }
    }
}
