using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.Audio;
using Kocp.Combat;
using Kocp.Combat.Presentation;
using Kocp.Throwables.Samples;

namespace Kocp.Appearance.Samples
{
    // Scene composition only: both ranges retain their own input and lifecycle contracts.
    public sealed class CharacterTrainingModes : MonoBehaviour
    {
        public GameObject WeaponRange, ThrowRange;
        public bool ThrowMode;
        DamageFeedbackWorld throwFeedback;
        void Start() => SetThrowMode(ThrowMode);
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f4Key.wasPressedThisFrame)
                SetThrowMode(!ThrowMode);
        }
        public void SetThrowMode(bool enabled)
        {
            Time.timeScale = 1;
            ThrowMode = enabled;
            if (WeaponRange) WeaponRange.SetActive(!enabled);
            if (ThrowRange) ThrowRange.SetActive(enabled);
            if (enabled && Application.isPlaying && ThrowRange && !throwFeedback)
            {
                var player = ThrowRange.GetComponentInChildren<ThrowableSampleInput>(true);
                if (player)
                {
                    var audio = new GameObject("Throwing Damage Feedback"); audio.transform.SetParent(ThrowRange.transform, false);
                    throwFeedback = DamageFeedbackWorld.AttachScene(audio, audio.AddComponent<SoundPlaybackSystem>(),
                        player.GetComponent<DamageableTarget>(), ThrowRange);
                }
            }
        }
        void OnGUI()
        {
            if (GUI.Button(new Rect(Screen.width - 240, Screen.height - 54, 224, 36),
                ThrowMode ? "F4  /  Weapon training" : "F4  /  Throwing training"))
                SetThrowMode(!ThrowMode);
        }
    }
}
