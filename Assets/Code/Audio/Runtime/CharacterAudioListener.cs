using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.Audio
{
    // Position follows the actor. Bearing is configured explicitly, never derived from aim or camera motion.
    [DefaultExecutionOrder(32000), DisallowMultipleComponent]
    public class CharacterAudioListener : MonoBehaviour
    {
        public Transform Target;
        public AudioListener CameraListener;
        public Vector3 WorldOffset = new Vector3(0, 1.4f, 0);
        public float ListeningYaw;
        public AudioListener RuntimeListener { get; private set; }
        AudioListener suppressed;
        bool previousEnabled;
        protected virtual void OnEnable() { if (Application.isPlaying) Follow(); }
        public void Follow()
        {
            if (!isActiveAndEnabled || !Target || !Target.gameObject.activeInHierarchy)
            { if (RuntimeListener) RuntimeListener.enabled = false; RestoreCamera(); return; }
            if (!RuntimeListener)
            {
                var root = new GameObject("Character Listening Point");
                SceneManager.MoveGameObjectToScene(root, gameObject.scene);
                RuntimeListener = root.AddComponent<AudioListener>(); RuntimeListener.enabled = false;
            }
            if (suppressed != CameraListener)
            {
                RestoreCamera(); suppressed = CameraListener;
                if (suppressed) previousEnabled = suppressed.enabled;
            }
            if (suppressed) suppressed.enabled = false;
            RuntimeListener.transform.SetPositionAndRotation(Target.position + WorldOffset, Quaternion.Euler(0, ListeningYaw, 0));
            RuntimeListener.enabled = true;
        }
        void LateUpdate() { Follow(); }
        void RestoreCamera() { if (suppressed) suppressed.enabled = previousEnabled; suppressed = null; }
        protected virtual void OnDisable() { if (RuntimeListener) RuntimeListener.enabled = false; RestoreCamera(); }
        protected virtual void OnDestroy()
        { if (RuntimeListener) { if (Application.isPlaying) Destroy(RuntimeListener.gameObject); else DestroyImmediate(RuntimeListener.gameObject); } }
    }
}
