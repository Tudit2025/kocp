using UnityEngine;

namespace Kocp.PlayerControl
{
    // Keeps the OS cursor boundary replaceable for hosts without an interactive window.
    public interface IPlayerPointerCapture
    {
        bool IsCaptured {get;}
        void Capture();
        void Release();
    }

    internal sealed class UnityPlayerPointerCapture : IPlayerPointerCapture
    {
        public bool IsCaptured=>Cursor.lockState==CursorLockMode.Locked;
        public void Capture(){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        public void Release(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
}
