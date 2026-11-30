using UnityEngine;

namespace Kocp.Combat
{
    public static class CombatMath
    {
        public static float Suppress(float current,float efficiency,float threat)=>Mathf.Clamp(current*(1-efficiency*threat),.3f,1);
        public static ArmorDamage SplitDamage(float damage,int penetration,int grade,float durability)
        {
            float fraction=penetration+grade==0?1:penetration/(float)(penetration+grade);
            float armor=Mathf.Min(Mathf.Max(0,durability),damage*(1-fraction));
            return new ArmorDamage(damage-armor,armor);
        }
    }
    public readonly struct ArmorDamage
    {
        public readonly float Health,Armor;
        public ArmorDamage(float health,float armor){Health=health;Armor=armor;}
    }
}
