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
        public static Vector3 ShotUp(Vector3 direction)
        {
            if(direction.sqrMagnitude<.000001f)return Vector3.up;
            direction.Normalize();
            Vector3 right=Vector3.Cross(Vector3.up,direction);
            if(right.sqrMagnitude<.000001f)right=Vector3.Cross(Vector3.forward,direction);
            return Vector3.Cross(direction,right.normalized).normalized;
        }
        public static Vector3 Sample(Vector3 origin,Vector3 cursor,int pellet,int count,float spacing)
        {
            Vector3 direction=cursor-origin;
            return origin+Quaternion.AngleAxis(FanAngle(pellet,count,spacing),ShotUp(direction))*direction;
        }
        public static float RayDistance(Vector3 origin,Vector3 direction,Vector3 point)
        {
            if(direction.sqrMagnitude<.000001f)return float.PositiveInfinity;
            direction.Normalize();
            float depth=Vector3.Dot(point-origin,direction);
            return depth<0?float.PositiveInfinity:Vector3.Distance(point,origin+direction*depth);
        }
    }
    public sealed class ShotRandom
    {
        uint state;
        public ShotRandom(uint seed){state=seed==0?1:seed;}
        public float Next(){state^=state<<13;state^=state>>17;state^=state<<5;return (state>>8)*(1f/16777216f);}
    }
}
