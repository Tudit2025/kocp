using UnityEngine;

namespace Kocp.PlayerVisualHints.Vision
{
    public readonly struct VisionHighlight
    {
        public readonly Renderer Renderer;
        public readonly int SubmeshCount;
        public readonly bool Friendly;
        public VisionHighlight(Renderer renderer, int submeshCount, bool friendly)
        { Renderer = renderer; SubmeshCount = submeshCount; Friendly = friendly; }
    }
}
