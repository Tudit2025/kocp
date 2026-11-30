using System.Collections.Generic;
using UnityEngine;

namespace Kocp.AI
{
    public sealed class AiCoverPoint : MonoBehaviour
    {
        static readonly List<AiCoverPoint> points = new List<AiCoverPoint>();
        public static IReadOnlyList<AiCoverPoint> Active => points;
        public Vector3 PeekOffset = new Vector3(1, 0, 0);
        public AiBrain Occupant { get; private set; }
        public Vector3 PeekPosition => transform.TransformPoint(PeekOffset);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearRegistry() { points.Clear(); }
        void OnEnable() { if (!points.Contains(this)) points.Add(this); }
        void OnDisable() { points.Remove(this); Occupant = null; }
        public bool Reserve(AiBrain brain) { if (Occupant && Occupant != brain) return false; Occupant = brain; return true; }
        public void Release(AiBrain brain) { if (Occupant == brain) Occupant = null; }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position + Vector3.up * .1f, .3f);
            Gizmos.DrawLine(transform.position, PeekPosition); Gizmos.DrawWireSphere(PeekPosition, .15f);
        }
    }
}
