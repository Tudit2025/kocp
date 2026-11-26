using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.ProceduralAnimation.Samples;

namespace Kocp.WeaponGameplay.Samples
{
    [DefaultExecutionOrder(-400)]
    public sealed class WeaponInteractionDemo:MonoBehaviour
    {
        public Camera Camera;
        public WeaponGameInput Player;
        public WeaponInteractionShowcase[] Stations;
        public DamageableTarget[] PracticeTargets;
        public int InitialView;
        public int View {get;private set;}
        public bool ClosePlayer {get;private set;}
        public bool SlowMotion {get;private set;}
        public bool KeyboardControls=true;
        public bool ShowInterface=true;
        public string[] ViewNames={"自由试玩","弹匣换弹","逐发装填","弹链装填","栓动操作","场景总览"};
        GUIStyle title,label,small,button,panel;
        Font font;
        float originalTimeScale=1;
        bool started;
        float UIScale=>Mathf.Min(Screen.width/1440f,Screen.height/900f);
        public GameWeaponController Observed=>View>=1&&View<=Stations.Length?Stations[View-1].Weapons:Player.Weapons;
        void Start()
        {
            originalTimeScale=Time.timeScale;started=true;
            Player.ShowHUD=false;SetView(InitialView);
        }
        public void SetView(int view)
        {
            View=Mathf.Clamp(view,0,Stations.Length+1);
            Player.SetControlsEnabled(View==0);
            Player.ExternalPointerOverUI=false;
            var audioFocus=Camera?Camera.GetComponent<WeaponAudioFocus>():null;if(audioFocus)audioFocus.Target=Observed.transform;
            ApplyCamera();
        }
        public void SetSlowMotion(bool value){SlowMotion=value;Time.timeScale=value?originalTimeScale*.35f:originalTimeScale;}
        public void TogglePlayerClose(){if(View!=0)SetView(0);ClosePlayer=!ClosePlayer;ApplyCamera();}
        void Update()
        {
            if(!started)return;
            if(KeyboardControls&&Keyboard.current!=null)
            {
                var k=Keyboard.current;
                if(k.digit0Key.wasPressedThisFrame||k.escapeKey.wasPressedThisFrame)SetView(0);
                if(k.digit1Key.wasPressedThisFrame)SetView(1);if(k.digit2Key.wasPressedThisFrame)SetView(2);
                if(k.digit3Key.wasPressedThisFrame)SetView(3);if(k.digit4Key.wasPressedThisFrame)SetView(4);
                if(k.digit5Key.wasPressedThisFrame)SetView(5);
                if(k.vKey.wasPressedThisFrame)TogglePlayerClose();if(k.spaceKey.wasPressedThisFrame)SetSlowMotion(!SlowMotion);
            }
            if(Mouse.current!=null)
            {
                float scale=Mathf.Max(.1f,UIScale);Vector2 p=Mouse.current.position.ReadValue()/scale;
                p.y=Screen.height/scale-p.y;
                Player.ExternalPointerOverUI=ShowInterface&&PointerOverPanel(p,Screen.width/scale,Screen.height/scale);
            }
        }
        public static bool PointerOverPanel(Vector2 p,float width,float height)=>
            new Rect(20,20,width-40,118).Contains(p)||new Rect(20,height-190,width-40,170).Contains(p)||new Rect(width-354,158,334,531).Contains(p)||new Rect(20,158,294,480).Contains(p);
        void LateUpdate(){ApplyCamera();}
        public void ApplyCamera()
        {
            if(!Camera||!Player)return;
            Camera.orthographic=true;
            if(View==5)
            {
                Camera.orthographicSize=12.5f;Quaternion q=Quaternion.Euler(65,0,0);
                Camera.transform.SetPositionAndRotation(new Vector3(0,0,1.5f)-q*Vector3.forward*25,q);
            }
            else if(View==0&&!ClosePlayer)
            {
                Camera.orthographicSize=6.2f;Quaternion q=Quaternion.Euler(75,0,0);
                Camera.transform.SetPositionAndRotation(Player.transform.position+Vector3.up*.6f+Vector3.forward*1.2f-q*Vector3.forward*18,q);
            }
            else
            {
                Transform actor=View==0?Player.transform:Stations[View-1].transform;
                Vector3 focus=actor.position+Vector3.up*1.05f;
                Camera.orthographicSize=1.7f;
                // A fixed player-camera bearing avoids mouse aim feeding back into camera rotation.
                Camera.transform.position=focus+(View==0?Quaternion.identity:actor.rotation)*new Vector3(2.7f,1.15f,2.5f);
                Camera.transform.LookAt(focus);
            }
        }
        void Styles()
        {
            if(title!=null)return;
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Noto Sans CJK SC","Arial"},18);
            title=new GUIStyle(GUI.skin.label){font=font,fontSize=23,fontStyle=FontStyle.Bold};
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=17,wordWrap=true};
            small=new GUIStyle(label){fontSize=14};
            button=new GUIStyle(GUI.skin.button){font=font,fontSize=16};
            panel=new GUIStyle(GUI.skin.box){font=font,fontSize=17,alignment=TextAnchor.UpperLeft,padding=new RectOffset(16,16,12,12)};
        }
        void OnGUI()
        {
            if(!ShowInterface||!started||!Player||Observed?.State==null)return;
            Styles();float scale=Mathf.Max(.1f,UIScale),w=Screen.width/scale,h=Screen.height/scale;
            Matrix4x4 matrix=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            GUI.Box(new Rect(20,20,w-40,118),GUIContent.none,panel);
            GUI.Label(new Rect(38,30,340,35),"枪械互动 · Gunplay v0.2",title);
            GUI.Label(new Rect(38,68,350,54),"AA 命中、护甲、压制与真实换弹。\n0 自由试玩 · 1–4 近景 · 5 总览",small);
            float x=400,tab=(w-440)/6;
            for(int i=0;i<ViewNames.Length;i++)
                if(GUI.Button(new Rect(x+i*tab,34,tab-6,38),(View==i?"● ":"")+i+" "+ViewNames[i],button))SetView(i);
            if(GUI.Button(new Rect(x,84,210,34),SlowMotion?"慢动作 0.35×（空格）":"正常速度（空格切换）",button))SetSlowMotion(!SlowMotion);
            if(GUI.Button(new Rect(x+224,84,210,34),ClosePlayer&&View==0?"V 返回俯视试玩":"V 近距离观察玩家",button))TogglePlayerClose();

            var state=Observed.State;float side=w-354;
            GUI.Box(new Rect(side,158,334,286),GUIContent.none,panel);
            GUI.Label(new Rect(side+16,172,302,52),state.Definition.displayName,label);
            GUI.Label(new Rect(side+16,224,302,30),$"弹药 {state.Rounds} / {state.Definition.capacity}    备弹 {state.Reserve}",label);
            string phase=View>=1&&View<=4?Stations[View-1].Phase:Observed.IsReloading?"换弹："+WeaponInteractionShowcase.StageLabel(Observed.Reload.Stage.name):Observed.Holstered?"已收枪":"自由操作";
            if(Observed.Combatant&&!Observed.Combatant.Alive)phase="已倒地 · 按 U 复位";
            GUI.Label(new Rect(side+16,262,302,65),phase,label);
            if(Observed.IsReloading)
            {
                GUI.Box(new Rect(side+16,331,302,10),GUIContent.none);
                GUI.Box(new Rect(side+16,331,302*Observed.Reload.Progress,10),GUIContent.none);
            }
            string mechanism=!state.MagazineInstalled?"弹匣已拆下":state.CoverOpen?"供弹盖打开":state.NeedsCycle?"机构循环中":"供弹机构就绪";
            GUI.Label(new Rect(side+16,350,302,28),mechanism,small);
            if(View>=1&&View<=4)
            {
                var station=Stations[View-1];GUI.Label(new Rect(side+16,385,302,40),$"命中 {station.Hits}    装填完成 {station.ReloadCompletions}\n每三轮展示一次空仓换弹",small);
            }
            else
            {
                int hits=0;foreach(var target in PracticeTargets)if(target)hits+=target.HitCount;
                GUI.Label(new Rect(side+16,385,302,28),"练习靶命中："+hits,small);
            }
            GUI.Box(new Rect(20,h-190,w-40,170),GUIContent.none,panel);
            if(View==0)
            {
                GUI.Label(new Rect(38,h-180,w-76,30),"WASD 移动 · Shift 奔跑 · Ctrl 下蹲 · 右键瞄准 · 左键射击 · R 换弹 · 滚轮/Q 切枪 · Tab 收枪",label);
                GUI.Label(new Rect(38,h-150,w-76,25),"靠近展台按 E 取枪；F 补充备弹，T 重置练习靶。也可直接点击下方武器。",small);
                float cell=(w-76)/6;
                for(int i=0;i<Player.Weapons.Catalog.weapons.Length;i++)
                    if(GUI.Button(new Rect(38+(i%6)*cell,h-116+(i/6)*40,cell-8,34),Player.Weapons.Catalog.weapons[i].displayName,button))Player.Weapons.RequestEquip(i);
            }
            else
            {
                GUI.Label(new Rect(38,h-178,w-76,32),View>=1&&View<=4?Stations[View-1].Title:"四个自动展示位持续运行；南侧为可操作的射击练习区。",title);
                GUI.Label(new Rect(38,h-135,w-76,65),"演示使用真实弹药状态、命中与换弹事件。弹匣展示位还会在拆下弹匣后切枪，再返回继续装填。\n点击“自由试玩”接管玩家；使用近景和慢动作观察双手、枪机、泵柄与供弹盖。",label);
            }
            // Effective reticle and raw mouse marker are drawn by GunplayDemoOverlay.
            GUI.matrix=matrix;
        }
        void OnDisable()
        {
            if(started)Time.timeScale=originalTimeScale;
            if(Player){Player.ExternalPointerOverUI=false;Player.SetControlsEnabled(true);}
        }
        void OnDestroy(){if(font)Destroy(font);}
    }
}
