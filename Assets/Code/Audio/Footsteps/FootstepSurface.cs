using UnityEngine;

namespace Kocp.Audio.Footsteps
{
    [DisallowMultipleComponent]
    public sealed class FootstepSurface : MonoBehaviour
    {
        public FootstepSurfaceKind Kind;
        public FootstepSurfaceMap Map;
    }
}
