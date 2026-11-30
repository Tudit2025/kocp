using UnityEngine;

namespace Kocp.Throwables.Samples
{
    // Example of an independent presentation effect. No damage or projectile lifecycle ownership.
    public sealed class ThrowableBurstEffect : MonoBehaviour, IThrowableEffect
    {
        public ThrowableBurstVisual VisualPrefab;
        public void Execute(ThrowableDetonation detonation)
        {
            if (VisualPrefab) Instantiate(VisualPrefab, detonation.Position, Quaternion.identity);
        }
    }
}
