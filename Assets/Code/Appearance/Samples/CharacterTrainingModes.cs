using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.Appearance.Samples
{
    // Scene composition only: both ranges retain their own input and lifecycle contracts.
    public sealed class CharacterTrainingModes : MonoBehaviour
    {
        public GameObject WeaponRange, ThrowRange;
        public bool ThrowMode;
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
        }
        void OnGUI()
        {
            if (GUI.Button(new Rect(Screen.width - 240, Screen.height - 54, 224, 36),
                ThrowMode ? "F4  /  Weapon training" : "F4  /  Throwing training"))
                SetThrowMode(!ThrowMode);
        }
    }
}
