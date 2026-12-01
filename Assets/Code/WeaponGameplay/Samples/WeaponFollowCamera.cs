using UnityEngine;

namespace Kocp.WeaponGameplay.Samples
{
    [DefaultExecutionOrder(-400)]
    public sealed class WeaponFollowCamera:MonoBehaviour
    {
        public Transform Target;
        public float Pitch=75,Distance=16;
        void LateUpdate()
        {
            if(!Target)return;Quaternion q=Quaternion.Euler(Pitch,0,0);
            transform.SetPositionAndRotation(Target.position+Vector3.up*.6f-q*Vector3.forward*Distance,q);
        }
    }
}
