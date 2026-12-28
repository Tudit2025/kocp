using UnityEngine;

namespace Kocp.Audio.Footsteps
{
    // Optional baked visual-surface map for paving that has no separate collision mesh.
    [CreateAssetMenu(menuName = "KOCP/Audio/Footstep Surface Map")]
    public sealed class FootstepSurfaceMap : ScriptableObject
    {
        public Vector2 Origin;
        public float CellSize = .2f;
        public int Width, Height;
        public byte[] Cells;
        public bool Periodic;
        public bool TrySample(Vector3 position, out FootstepSurfaceKind surface)
        {
            surface = default;
            if (!float.IsFinite(position.sqrMagnitude) || CellSize <= 0 || Width <= 0 || Height <= 0 || Cells == null || Cells.Length != Width * Height) return false;
            int x = Mathf.FloorToInt((position.x - Origin.x) / CellSize), z = Mathf.FloorToInt((position.z - Origin.y) / CellSize);
            if (Periodic) { x = (x % Width + Width) % Width; z = (z % Height + Height) % Height; }
            else if (x < 0 || z < 0 || x >= Width || z >= Height) return false;
            surface = (FootstepSurfaceKind)Cells[z * Width + x]; return true;
        }
    }
}
