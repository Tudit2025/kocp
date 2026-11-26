using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.WeaponGameplay.Samples
{
    public sealed class WeaponAudioDemoControls:MonoBehaviour
    {
        public WeaponInteractionDemo Demo;
        GUIStyle label,button;Font font;
        void Update(){if(Demo.KeyboardControls&&Keyboard.current!=null&&Keyboard.current.mKey.wasPressedThisFrame)WeaponAudioWorld.Muted=!WeaponAudioWorld.Muted;}
        void OnGUI()
        {
            if(!Demo||!Demo.ShowInterface)return;
            if(label==null){font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Arial"},14);label=new GUIStyle(GUI.skin.label){font=font,fontSize=14};button=new GUIStyle(GUI.skin.button){font=font,fontSize=14};}
            float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/1440f,Screen.height/900f));var old=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            GUI.Label(new Rect(850,84,125,30),"枪声 "+Mathf.RoundToInt(WeaponAudioWorld.Volume*100)+"%",label);
            WeaponAudioWorld.Volume=GUI.HorizontalSlider(new Rect(960,96,180,20),WeaponAudioWorld.Volume,0,1);
            if(GUI.Button(new Rect(1154,84,230,34),WeaponAudioWorld.Muted?"M 恢复枪声":"M 静音枪声",button))WeaponAudioWorld.Muted=!WeaponAudioWorld.Muted;
            GUI.matrix=old;
        }
        void OnDestroy(){if(font)Destroy(font);}
    }
}
