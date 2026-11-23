using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    [CreateAssetMenu(menuName = "Kocp/Procedural Animation Profile")]
    public sealed class AnimationProfile : ScriptableObject
    {
        public AnimationSettings Settings = new AnimationSettings();
    }
}
