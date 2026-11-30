using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    /// <summary>Reuses an authored marker and its materials; does not rotate or scale it with the actor.</summary>
    public sealed class PlayerSelectionRingHint : MonoBehaviour, IPlayerVisualHint
    {
        [Tooltip("A separate visual object, not the system or source object.")]
        public Transform Marker;
        public Vector3 WorldOffset;

        public void Present(PlayerVisualState state)
        {
            if (!Marker) return;
            Marker.position = state.FeetPosition + WorldOffset;
            Marker.gameObject.SetActive(state.IsSelected);
        }

        public void Hide() { if (Marker) Marker.gameObject.SetActive(false); }
        void OnDisable() => Hide();
    }
}
