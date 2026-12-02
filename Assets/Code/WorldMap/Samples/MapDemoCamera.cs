using UnityEngine;

namespace Kocp.WorldMap.Samples
{
    [DefaultExecutionOrder(15000)]
    public sealed class MapDemoCamera : MonoBehaviour
    {
        public Transform Target;
        public Vector3 Offset = new Vector3(0, 75, -48);
        void LateUpdate() { Follow(); }
        public void Follow()
        {
            if (!Target) return;
            transform.position = Target.position + Offset;
            transform.LookAt(Target.position);
        }
    }
}
