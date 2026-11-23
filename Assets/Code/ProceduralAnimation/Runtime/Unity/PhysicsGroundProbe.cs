using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class PhysicsGroundProbe : MonoBehaviour, IGroundProbe
    {
        public LayerMask Layers = ~0;
        [Range(0, 89)] public float MaximumSlope = 55;
        public Transform IgnoreRoot;
        readonly RaycastHit[] hits = new RaycastHit[24];
        public bool Sample(Vector3 reference, Vector3 up, float above, float below, out GroundContact contact)
        {
            int count = Physics.RaycastNonAlloc(reference + up * above, -up, hits, above + below, Layers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            contact = default; bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if ((IgnoreRoot && hit.transform.IsChildOf(IgnoreRoot)) || hit.distance >= nearest ||
                    Vector3.Dot(hit.normal, up) < Mathf.Cos(MaximumSlope * Mathf.Deg2Rad)) continue;
                nearest = hit.distance; found = true; contact = new GroundContact(hit.point, hit.normal);
            }
            return found;
        }
    }
}
