using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Appearance
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CharacterOutline : MonoBehaviour
    {
        public const uint RenderingLayer = 1u << 31;
        static readonly HashSet<CharacterOutline> active = new HashSet<CharacterOutline>();
        public SkinnedMeshRenderer Target;
        [SerializeField] bool outlineEnabled;
        public bool OutlineEnabled { get => outlineEnabled; set { outlineEnabled=value; Refresh(); } }
        public static bool AnyEnabled => active.Count>0;
        void OnEnable() => Refresh();
        void OnValidate() => Refresh();
        void OnDisable() { active.Remove(this);if(Target)Target.renderingLayerMask&=~RenderingLayer; }
        void OnDestroy() => active.Remove(this);
        void Refresh()
        {
            if(!Target)Target=GetComponentInChildren<SkinnedMeshRenderer>();
            bool visible=isActiveAndEnabled&&outlineEnabled&&Target;
            if(visible)active.Add(this);else active.Remove(this);
            if(Target)Target.renderingLayerMask=visible?Target.renderingLayerMask|RenderingLayer:Target.renderingLayerMask&~RenderingLayer;
        }
    }
}
