using System.Collections.Generic;
using Kocp.Combat;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Combat
{
    /// <summary>Read-only Game-view diagnostics. Draws enemy regions, including behind cover.</summary>
    [DisallowMultipleComponent]
    public sealed class HitZoneDebugOverlay : MonoBehaviour
    {
        public Camera ViewCamera;
        public DamageableTarget Observer;
        public Transform AimOrigin;
        public bool Visible = true;
        public const string Legend = "<color=#FF6666>头部</color>　<color=#FFC04D>上胸</color>　<color=#4DE5DF>腹部</color>　<color=#BE8AFF>下身</color>\n实线：球体　虚线：命中概率外圈（调试透视）";
        static readonly Color[] Colors = { new Color(1, .4f, .4f), new Color(1, .75f, .3f), new Color(.3f, .9f, .875f), new Color(.745f, .54f, 1) };
        const int Segments = 40;
        readonly List<Region> regions = new List<Region>();

        public readonly struct Region
        {
            public readonly DamageableTarget Target;
            public readonly int Zone;
            public readonly Vector3 Center;
            public readonly float SphereRadius, ProbabilityRadius;
            public Region(DamageableTarget target, int zone, Vector3 offset = default)
            {
                Target = target; Zone = zone; Center = target.ZoneCenter(zone) + offset;
                SphereRadius = target.Zones[zone].SphereRadius;
                ProbabilityRadius = target.Zones[zone].OuterRadius;
            }
        }

        public bool IsEnemy(DamageableTarget target)
        {
            if (!Observer || !target || target == Observer || !target.isActiveAndEnabled || !target.Alive) return false;
            if (!Kocp.Spatial.WorldSpace.SharesSpace(Observer.transform, target.transform)) return false;
            var owner = Observer.GetComponentInParent<ICombatAffiliation>();
            var other = target.GetComponentInParent<ICombatAffiliation>();
            return owner != null && other != null && owner.Team >= 0 && other.Team >= 0 && owner.Team != other.Team;
        }

        public void CollectRegions(List<Region> output)
        {
            output.Clear();
            if (!Visible || !isActiveAndEnabled) return;
            foreach (var target in DamageableTarget.Active)
            {
                if (!IsEnemy(target) || target.Zones == null) continue;
                for (int zone = 0; zone < Mathf.Min(4, target.Zones.Length); zone++)
                    if (target.Zones[zone] != null) output.Add(new Region(target, zone,
                        Kocp.Spatial.WorldSpace.Nearest(Observer.transform, target.transform.position) - target.transform.position));
            }
        }

        void OnGUI()
        {
            if (!Visible || !ViewCamera || Event.current.type != EventType.Repaint) return;
            CollectRegions(regions);
            var matrix = GUI.matrix; var color = GUI.color; int depth = GUI.depth;
            try
            {
                GUI.matrix = Matrix4x4.identity; GUI.depth = 10;
                foreach (var region in regions)
                {
                    var point = ViewCamera.WorldToScreenPoint(region.Center);
                    if (point.z <= ViewCamera.nearClipPlane) continue;
                    Color tint = Colors[region.Zone]; tint.a = .8f;
                    Circle(region.Center, region.SphereRadius, Vector3.right, Vector3.up, tint, false);
                    Circle(region.Center, region.SphereRadius, Vector3.right, Vector3.forward, tint, false);
                    Circle(region.Center, region.SphereRadius, Vector3.up, Vector3.forward, tint, false);
                    Vector3 origin = AimOrigin ? AimOrigin.position : Observer.transform.position + Vector3.up * 1.4f;
                    Vector3 normal = (region.Center - origin).normalized;
                    if (normal.sqrMagnitude < .001f) normal = ViewCamera.transform.forward;
                    Vector3 right = Vector3.Cross(normal, Vector3.up).normalized;
                    if (right.sqrMagnitude < .001f) right = Vector3.right;
                    Vector3 up = Vector3.Cross(normal, right).normalized;
                    tint.a = 1;
                    Circle(region.Center, region.ProbabilityRadius, right, up, tint, true);
                    GUI.color = tint;
                    GUI.DrawTexture(new Rect(point.x - 2, Screen.height - point.y - 2, 4, 4), Texture2D.whiteTexture);
                }
            }
            finally { GUI.matrix = matrix; GUI.color = color; GUI.depth = depth; }
        }

        void Circle(Vector3 center, float radius, Vector3 right, Vector3 up, Color color, bool dashed)
        {
            if (radius <= 0) return;
            for (int i = 0; i < Segments; i++)
            {
                if (dashed && (i & 1) == 1) continue;
                float a = i * Mathf.PI * 2 / Segments, b = (i + 1) * Mathf.PI * 2 / Segments;
                Line(center + radius * (right * Mathf.Cos(a) + up * Mathf.Sin(a)),
                    center + radius * (right * Mathf.Cos(b) + up * Mathf.Sin(b)), color, dashed ? 2 : 1.25f);
            }
        }

        void Line(Vector3 from, Vector3 to, Color color, float width)
        {
            Vector3 a = ViewCamera.WorldToScreenPoint(from), b = ViewCamera.WorldToScreenPoint(to);
            // Never project a segment behind the camera into a full-screen streak.
            if (a.z <= ViewCamera.nearClipPlane || b.z <= ViewCamera.nearClipPlane) return;
            Vector2 p = new Vector2(a.x, Screen.height - a.y), delta = new Vector2(b.x - a.x, a.y - b.y);
            var matrix = GUI.matrix; GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, p);
            GUI.DrawTexture(new Rect(p.x, p.y - width * .5f, delta.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
        }
    }
}
