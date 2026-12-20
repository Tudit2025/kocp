using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public enum FootSide { Left, Right }
    // Animation contact notification; consumers may produce sound, dust or decals independently.
    public readonly struct FootPlant
    {
        public readonly FootSide Side;
        public readonly Vector3 Position;
        public readonly AnimationInput Input;
        public FootPlant(FootSide side, Vector3 position, AnimationInput input)
        { Side = side; Position = position; Input = input; }
    }
}
