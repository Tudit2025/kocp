using UnityEngine;

namespace Kocp.Appearance
{
    [CreateAssetMenu(menuName = "KOCP/Appearance/Surface Profile")]
    public sealed class AppearanceSurfaceProfile : ScriptableObject
    {
        public string id, displayName;
        public Texture2D pattern, normal, response;
        public float tileMetres = .5f, patternStrength = .3f, normalStrength = .2f;
        [Range(0, 1)] public float roughness = .8f, metallic, specular = .25f, roughnessVariation = .1f;
        public bool anatomy;
    }
}
