using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Tracks left/right turning of the weapon's +Z axis on the world horizontal plane.
    public sealed class WeaponAimMotion
    {
        Vector3 previous;
        bool hasSample;
        public void Reset(){hasSample=false;previous=Vector3.zero;}
        public float Sample(Vector3 forward,float deltaTime)
        {
            if(!float.IsFinite(deltaTime)||deltaTime<0)throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if(!float.IsFinite(forward.x)||!float.IsFinite(forward.y)||!float.IsFinite(forward.z)||forward.sqrMagnitude<.000001f)
            {Reset();return 0;}
            // Pitch and roll do not reduce precision. A vertical barrel has no horizontal heading.
            forward.Normalize();forward.y=0;
            if(forward.sqrMagnitude<.000001f){Reset();return 0;}
            forward.Normalize();
            float speed=0;
            if(hasSample&&deltaTime>0)
            {
                // atan2 remains stable for tiny turns and across the 0/360-degree boundary.
                float radians=Mathf.Atan2(Vector3.Cross(previous,forward).magnitude,Mathf.Clamp(Vector3.Dot(previous,forward),-1,1));
                speed=radians*Mathf.Rad2Deg/deltaTime;
            }
            previous=forward;hasSample=true;return speed;
        }
    }
}
