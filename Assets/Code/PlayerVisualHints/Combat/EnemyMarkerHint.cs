using System.Collections.Generic;
using Kocp.Combat;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Combat
{
    /// <summary>Red downward triangles above living, visible enemies.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.PlayerVisualHints.Combat", "Kocp.PlayerVisualHints.Combat", "EnemyHealthBarHint")]
    [DisallowMultipleComponent]
    public sealed class EnemyMarkerHint : MonoBehaviour, IPlayerVisualHint
    {
        public Camera ViewCamera;
        public bool ShowAllies;
        public DamageableTarget Observer;
        public CombatVisionPresentation Visibility;
        public Vector2 MarkerSize = new Vector2(20, 8);
        [Min(0)] public float HeadOffset = .16f;
        public bool IsShowing { get; private set; }
        readonly List<Marker> markers = new List<Marker>();

        public readonly struct Marker
        {
            public readonly DamageableTarget Target;
            public readonly Rect Rect;
            public Marker(DamageableTarget target, Rect rect)
            {
                Target = target; Rect = rect;
            }
        }

        public void Present(PlayerVisualState state) => IsShowing = state.IsValid;
        public void Hide() { IsShowing = false; markers.Clear(); }
        void OnDisable() => Hide();

        public void CollectMarkers(List<Marker> output)
        {
            output.Clear();
            if (!IsShowing || !isActiveAndEnabled || !Observer || !Observer.Alive ||
                !ViewCamera || !ViewCamera.isActiveAndEnabled) return;
            var owner = Observer.GetComponentInParent<ICombatAffiliation>();
            if (owner == null || owner.Team < 0) return;
            float scale = Mathf.Clamp(Screen.height / 1080f, .75f, 1.5f);
            Vector2 size = new Vector2(Mathf.Max(4, MarkerSize.x), Mathf.Max(4, MarkerSize.y)) * scale;
            foreach (var target in DamageableTarget.Active)
            {
                if (!target || target == Observer || !target.Alive || !WorldSpace.SharesSpace(Observer.transform, target.transform)) continue;
                var affiliation = target.GetComponentInParent<ICombatAffiliation>();
                if (affiliation == null || affiliation.Team < 0 || (affiliation.Team == owner.Team && !ShowAllies)) continue;
                if (Visibility && Visibility.isActiveAndEnabled && !Visibility.CanSeeNow(target)) continue;
                // The animated head anchor follows crouching; use the same wrapped image as the actor presentation.
                int head = (int)HitZone.Head;
                Vector3 position = target.ZoneCenter(head) + Vector3.up * (target.Zones[head].SphereRadius + HeadOffset);
                position += WorldSpace.Nearest(Observer.transform, target.transform.position) - target.transform.position;
                Vector3 viewport = ViewCamera.WorldToViewportPoint(position);
                if (viewport.z <= ViewCamera.nearClipPlane || viewport.z >= ViewCamera.farClipPlane ||
                    viewport.x < 0 || viewport.x > 1 || viewport.y < 0 || viewport.y > 1) continue;
                Vector3 screen = ViewCamera.WorldToScreenPoint(position);
                output.Add(new Marker(target, new Rect(screen.x - size.x * .5f, Screen.height - screen.y - size.y, size.x, size.y)));
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            CollectMarkers(markers);
            var matrix = GUI.matrix; var color = GUI.color; int depth = GUI.depth;
            try
            {
                GUI.matrix = Matrix4x4.identity; GUI.depth = 5;
                foreach (var marker in markers)
                {
                    var target = marker.Target;
                    bool ally = target.GetComponentInParent<ICombatAffiliation>().Team == Observer.GetComponentInParent<ICombatAffiliation>().Team;
                    var rect = marker.Rect;
                    HudDrawing.Triangle(rect, target.MaximumHealth > 0 ? target.Health / target.MaximumHealth : 0,
                        ally ? new Color32(31,77,50,255) : new Color32(102,31,37,255),
                        ally ? new Color32(85,213,132,255) : new Color32(255,59,59,255));
                    var border = new Rect(rect.x-2,rect.y-1.5f,rect.width+4,rect.height+3);
                    HudDrawing.ShieldTriangle(border,target.MaximumArmor > 0 ? target.Armor / target.MaximumArmor : 0,
                        target.TemporaryArmor > 0 ? HudDrawing.Plating : HudDrawing.Shield);
                }
            }
            finally { GUI.matrix = matrix; GUI.color = color; GUI.depth = depth; }
        }
    }
}
