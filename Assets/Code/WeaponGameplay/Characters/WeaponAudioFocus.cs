using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Keep authored scene GUIDs and legacy inspection controls; the generic audio module owns the listener.
    [DefaultExecutionOrder(32000)]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kocp.WeaponGameplay", "Kocp.WeaponGameplay", "WeaponAudioFocus")]
    public sealed class WeaponAudioFocus : Kocp.Audio.CharacterAudioListener
    {
        public Camera ViewCamera;
        protected override void OnEnable()
        {
            CameraListener = GetComponent<AudioListener>();
            // Capture once; mouse aim, inspection turns and camera recoil never rotate the listening frame.
            ListeningYaw = ViewCamera ? ViewCamera.transform.eulerAngles.y : transform.eulerAngles.y;
            base.OnEnable();
        }
    }
}
