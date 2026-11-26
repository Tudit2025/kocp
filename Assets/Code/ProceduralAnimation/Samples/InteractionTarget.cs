using UnityEngine;
using UnityEngine.Events;

namespace Kocp.ProceduralAnimation.Samples
{
    public sealed class InteractionTarget : MonoBehaviour
    {
        public HandSide Hand = HandSide.Left;
        public InteractionProfile Profile;
        public float Reach = .3f, Hold = .35f, Return = .3f;
        public UnityEvent OnContact;
        public Pose TargetPose => new Pose(transform.position, transform.rotation);
        public InteractionRequest Request => Profile ? Profile.CreateRequest(TargetPose) : new InteractionRequest(Hand, TargetPose, Reach, Hold, Return);
        public void Contact() { OnContact?.Invoke(); }
    }
}
