using UnityEngine;

namespace Kocp.MapPaths
{
    public enum PathWallCorner { PivotPier, Rounded }

    [CreateAssetMenu(menuName = "KOCP/Map Paths/Wall Profile")]
    public sealed class PathWallProfile : ScriptableObject
    {
        public PathWallCorner corner;
        [Min(.05f)] public float width = .3f;
        [Min(.2f)] public float height = 1.6f;
        [Min(.01f)] public float copingHeight = .1f;
        [Min(0)] public float copingOverhang = .05f;
        [Min(.1f)] public float pierRadius = .34f;
        [Min(.1f)] public float bendRadius = 1.2f;
        [Range(1, 20)] public float arcStepDegrees = 6;
        public Material bodyMaterial;
        public Material trimMaterial;
        [Min(0)] public float plinthHeight;
        [Min(0)] public float plinthOverhang;
        [Min(0)] public float beltHeight;
        [Min(0)] public float beltElevation;
        [Min(0)] public float beltOverhang;
        [Min(0)] public float edgeBevel;
    }
}
