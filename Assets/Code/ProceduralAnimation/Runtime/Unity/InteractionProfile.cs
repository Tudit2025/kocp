using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    [CreateAssetMenu(menuName = "Kocp/Interaction Pose Profile")]
    public sealed class InteractionProfile : ScriptableObject
    {
        public HandSide Hand = HandSide.Left;
        public float Prepare = .1f, Reach = .3f, Hold = .35f, Return = .3f;
        public Vector3 ApproachOffset = new Vector3(0, .045f, -.04f);
        public Vector3 ContactOffset;
        [Range(0, 1)] public float Curl;
        public InteractionRequest CreateRequest(Pose target) => new InteractionRequest(Hand, target, Reach, Hold, Return, Prepare)
        { ApproachOffset = ApproachOffset, ContactOffset = ContactOffset, Curl = Curl };
    }
}
