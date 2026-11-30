using UnityEngine;

namespace Kocp.Throwables.Samples
{
    [RequireComponent(typeof(LineRenderer))]
    public sealed class ThrowableBurstVisual : MonoBehaviour
    {
        public float Radius = 4;
        public float Duration = .4f;
        LineRenderer line;
        float age;
        void Awake() { line = GetComponent<LineRenderer>(); line.useWorldSpace = false; line.loop = true; line.positionCount = 64; }
        void Update()
        {
            age += Time.deltaTime;
            float progress = Mathf.Clamp01(age / Mathf.Max(.01f, Duration));
            float radius = Mathf.Lerp(.1f, Radius, progress);
            line.widthMultiplier = Mathf.Lerp(.12f, .01f, progress);
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI * 2 / 64;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, .05f, Mathf.Sin(angle) * radius));
            }
            if (progress >= 1) Destroy(gameObject);
        }
    }
}
