using UnityEngine;

namespace Kocp.WorldMap
{
    [CreateAssetMenu(menuName = "KOCP/World Map/Tile")]
    public sealed class MapTileDefinition : ScriptableObject
    {
        public string Id;
        [Tooltip("200 x 200 XZ footprint; local origin is the lower-left corner. Gameplay runs only on this instance.")]
        public GameObject Prefab;
    }
}
