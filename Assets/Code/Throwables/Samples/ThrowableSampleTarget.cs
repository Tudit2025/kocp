using UnityEngine;

namespace Kocp.Throwables.Samples
{
    public sealed class ThrowableSampleTarget : MonoBehaviour, IThrowableHitReceiver
    {
        public float MaximumHealth = 100;
        public float Health { get; private set; }
        public int HitCount { get; private set; }
        void Awake() => ResetHealth();
        public void ResetHealth() { Health = MaximumHealth; HitCount = 0; }
        public void ReceiveHit(ThrowableHit hit)
        { if (Health <= 0) return; Health = Mathf.Max(0, Health - hit.Damage); HitCount++; }
        void OnGUI()
        {
            var camera = Camera.main;
            if (!camera) return;
            Vector3 point = camera.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
            if (point.z > 0) GUI.Label(new Rect(point.x - 90, Screen.height - point.y, 210, 42), $"{name}\nHP {Health:F0} | Hits {HitCount}");
        }
    }
}
