using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // v0.2: world metres, never pixels. Keep F overflow; clamp only the roll probability q.
    public static class GunplayMath
    {
        public static float BaseWeight(float distance,float inner,float outer)=>Mathf.Max(0,(outer-distance)/(outer-inner));
        public static float RangeFactor(float distance,float range)=>Mathf.Clamp01((2*range-distance)/range);
        public static float Accuracy(float accuracy,float loss,float distance,float range,float suppression)=>Mathf.Max(0,accuracy-loss)*RangeFactor(distance,range)*suppression;
        public static float FanAngle(int pellet,int count,float spacing)=>(pellet-(count-1)*.5f)*spacing;
        public static Vector3 Sample(Vector3 origin,Vector3 cursor,Vector3 normal,int pellet,int count,float spacing)
        {
            Vector3 centre=cursor-Vector3.ProjectOnPlane(cursor-origin,normal);
            return centre+Quaternion.AngleAxis(FanAngle(pellet,count,spacing),normal)*(cursor-centre);
        }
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
    public sealed class ShotRandom
    {
        uint state;
        public ShotRandom(uint seed){state=seed==0?1:seed;}
        public float Next(){state^=state<<13;state^=state>>17;state^=state<<5;return (state>>8)*(1f/16777216f);}
    }
}
