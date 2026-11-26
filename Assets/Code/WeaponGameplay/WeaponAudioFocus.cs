using UnityEngine;

namespace Kocp.WeaponGameplay
{
    [DefaultExecutionOrder(1500)]
    public sealed class WeaponAudioFocus:MonoBehaviour
    {
        public Transform Target;
        public Camera ViewCamera;
        public AudioListener RuntimeListener {get;private set;}
        AudioListener cameraListener;
        bool wasEnabled;
        void OnEnable()
        {
            if(!Application.isPlaying)return;
            cameraListener=GetComponent<AudioListener>();if(cameraListener){wasEnabled=cameraListener.enabled;cameraListener.enabled=false;}
            if(!RuntimeListener){var obj=new GameObject("Grounded Audio Listener");obj.transform.SetParent(transform,false);RuntimeListener=obj.AddComponent<AudioListener>();}
            RuntimeListener.enabled=true;Follow();
        }
        public void Follow()
        {
            if(!RuntimeListener||!Target)return;
            RuntimeListener.transform.SetPositionAndRotation(Target.position+Vector3.up*1.4f,Quaternion.Euler(0,ViewCamera?ViewCamera.transform.eulerAngles.y:0,0));
        }
        void LateUpdate(){Follow();}
        void OnDisable(){if(RuntimeListener)RuntimeListener.enabled=false;if(cameraListener)cameraListener.enabled=wasEnabled;}
        void OnDestroy(){if(RuntimeListener)Destroy(RuntimeListener.gameObject);}
    }
}
