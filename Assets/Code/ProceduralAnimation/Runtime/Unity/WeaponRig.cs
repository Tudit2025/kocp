using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Weapon follows a procedural pose, independently of either hand. Grips are wrist targets.</summary>
    public sealed class WeaponRig : MonoBehaviour
    {
        public Transform RightGrip, LeftGrip, Muzzle;
        public GameObject Visual;
        [Tooltip("Legacy prototypes can scale with the skeleton. Metre-authored game weapons keep this disabled.")]
        public bool MatchCharacterSize = true;
        public WeaponGripData ReadGrips()
        {
            if (!RightGrip || !LeftGrip) return WeaponGripData.Rifle;
            return new WeaponGripData { RightPosition = transform.InverseTransformPoint(RightGrip.position),
                LeftPosition = transform.InverseTransformPoint(LeftGrip.position),
                RightRotation = Quaternion.Inverse(transform.rotation) * RightGrip.rotation,
                LeftRotation = Quaternion.Inverse(transform.rotation) * LeftGrip.rotation };
        }
        public void Apply(Pose pose, bool visible)
        {
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (Visual && Visual.activeSelf != visible) Visual.SetActive(visible);
        }
    }
}
