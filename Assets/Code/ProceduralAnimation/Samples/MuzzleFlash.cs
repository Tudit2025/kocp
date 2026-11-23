using UnityEngine;

namespace Kocp.ProceduralAnimation.Samples
{
    public sealed class MuzzleFlash : MonoBehaviour
    {
        public ProceduralAnimator Animation;
        public GameObject Flash;
        float remaining;
        void OnEnable() { Animation.Fired += Fire; if (Flash) Flash.SetActive(false); }
        void OnDisable() { if (Animation) Animation.Fired -= Fire; }
        void Fire() { remaining = .045f; if (Flash) Flash.SetActive(true); }
        void Update() { if (remaining > 0 && (remaining -= Time.deltaTime) <= 0 && Flash) Flash.SetActive(false); }
    }
}
