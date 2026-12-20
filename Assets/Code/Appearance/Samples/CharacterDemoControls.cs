using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.WeaponGameplay.Samples;

namespace Kocp.Appearance.Samples
{
    public sealed class CharacterDemoControls:MonoBehaviour
    {
        public WeaponInteractionDemo Demo;
        public AppearanceWardrobe Wardrobe;
        public CharacterOutline[] Characters;
        public bool WardrobeOpen {get;private set;}
        public bool OutlinesEnabled {get;private set;}
        int previousView;Vector3 previousPosition;Quaternion previousRotation;
        GUIStyle button;Font font;
        void Start(){Wardrobe.ExitRequested+=CloseWardrobe;}
        void Update()
        {
            if(Keyboard.current==null)return;
            if(Keyboard.current.f2Key.wasPressedThisFrame){if(WardrobeOpen)CloseWardrobe();else OpenWardrobe();}
            if(Keyboard.current.f3Key.wasPressedThisFrame)SetOutlines(!OutlinesEnabled);
            if(WardrobeOpen&&Keyboard.current.escapeKey.wasPressedThisFrame)CloseWardrobe();
        }
        public void SetOutlines(bool enabled)
        {OutlinesEnabled=enabled;foreach(var character in Characters)if(character)character.OutlineEnabled=enabled;}
        public void OpenWardrobe()
        {
            if(WardrobeOpen||Demo.Player.Weapons.Animation.PhysicsOwnsPose)return;
            previousView=Demo.View;previousPosition=Demo.Player.transform.position;previousRotation=Demo.Player.transform.rotation;
            Demo.SetSlowMotion(false);Demo.ShowInterface=false;Demo.KeyboardControls=false;Demo.enabled=false;
            var overlay=Demo.GetComponent<GunplayDemoOverlay>();if(overlay&&overlay.Opponent)overlay.Opponent.Firing=false;
            Demo.Player.SetControlsEnabled(false);Wardrobe.enabled=true;WardrobeOpen=true;
        }
        public void CloseWardrobe()
        {
            if(!WardrobeOpen)return;
            Wardrobe.enabled=false;Demo.Player.transform.SetPositionAndRotation(previousPosition,previousRotation);
            Demo.ShowInterface=true;Demo.KeyboardControls=true;Demo.enabled=true;Demo.SetView(previousView);WardrobeOpen=false;
        }
        void OnGUI()
        {
            if(button==null){font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Arial"},16);button=new GUIStyle(GUI.skin.button){font=font,fontSize=16};}
            float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/1440f,Screen.height/900f));var old=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float x=WardrobeOpen?Screen.width/scale-390:38,y=WardrobeOpen?20:94;
            bool guiEnabled=GUI.enabled;GUI.enabled=guiEnabled&&!Demo.Player.PointerCaptured;
            if(GUI.Button(new Rect(x,y,170,30),WardrobeOpen?"返回试玩（F2）":"换装 / 动作（F2）",button)){if(WardrobeOpen)CloseWardrobe();else OpenWardrobe();}
            if(GUI.Button(new Rect(x+180,y,170,30),OutlinesEnabled?"淡红描边：开（F3）":"淡红描边：关（F3）",button))SetOutlines(!OutlinesEnabled);
            GUI.matrix=old;GUI.enabled=guiEnabled;
        }
        void OnDestroy(){if(Wardrobe)Wardrobe.ExitRequested-=CloseWardrobe;if(font)Destroy(font);}
    }
}
