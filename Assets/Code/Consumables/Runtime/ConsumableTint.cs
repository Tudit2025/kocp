using UnityEngine;
namespace Kocp.Consumables
{
    [ExecuteAlways]
    public sealed class ConsumableTint : MonoBehaviour
    {
        public Color Color = Color.white;
        public Renderer[] Bands = new Renderer[0];
        public void Apply()
        {
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", Color);
            foreach (var band in Bands) if (band) band.SetPropertyBlock(block);
        }
        void OnEnable() => Apply();
        void OnValidate() => Apply();
    }
}
