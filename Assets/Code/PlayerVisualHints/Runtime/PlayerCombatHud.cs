using System;
using UnityEngine;
namespace Kocp.PlayerVisualHints
{
    // Presentation only. Half-size composition anchored to the bottom center.
    public sealed class PlayerCombatHud : MonoBehaviour, IPlayerVisualHint
    {
        [Range(0,1)] public float BackgroundOpacity=.3f;
        public string LocationName="中央公园", WeaponStatus="", SkillKey="";
        public bool CanInteract, ShowWeapon=true;
        public float Heading, SkillCalibration;
        public int SkillCharges=-1;
        public float RemainingSeconds=-1; // No provider: do not invent a running match clock.
        public bool SkillDetailsVisible=>false;
        public PlayerVitals? Vitals {get;private set;}
        public CombatHudWeapon EquippedWeapon {get;private set;}
        public bool HasActor {get;private set;}
        public event Action<int> WeaponSlotRequested;
        readonly CombatHudWeapon[] slots=new CombatHudWeapon[3];
        readonly CombatHudConsumable[] consumables=new CombatHudConsumable[2];
        GUIStyle text,click; Font font; Texture2D cap,bolt;
        public float Scale=>Mathf.Max(.2f,Mathf.Min(Screen.width/1920f,Screen.height/1080f));
        float Center=>Screen.width/Scale*.5f;
        float Bottom=>Screen.height/Scale;
        public Rect DockRect=>new Rect(Center-110.5f,Bottom-90,221,85);
        public Rect EquippedRect=>new Rect(Center-47.5f,Bottom-90,158,85);
        public Rect HealthRect=>default;
        public CombatHudWeapon Slot(int i)=>i>=0&&i<3?slots[i]:default;
        public void SetConsumable(int i,CombatHudConsumable v){if(i>=0&&i<2)consumables[i]=v;}
        public void SetSlot(int i,CombatHudWeapon v){if(i>=0&&i<3)slots[i]=v;}
        public void SetWeapon(CombatHudWeapon v)=>EquippedWeapon=v;
        public void Present(PlayerVisualState state){HasActor=state.IsSelected;Vitals=state.Vitals;}
        public void Hide(){HasActor=false;Vitals=null;}
        public bool ContainsScreenPoint(Vector2 point)
        {
            if(!isActiveAndEnabled||!HasActor)return false;
            var p=new Vector2(point.x,Screen.height-point.y)/Scale;
            return DockRect.Contains(p)||new Rect(Center-60,Bottom-145,120,54).Contains(p);
        }
        void Initialize()
        {
            if(text!=null)return;
            font=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial","Microsoft YaHei"},20);
            text=new GUIStyle(GUI.skin.label){font=font,padding=new RectOffset(),alignment=TextAnchor.MiddleCenter};text.normal.textColor=Color.white;
            click=new GUIStyle();
            cap=HudDrawing.Texture(1128,330,(x,y)=>Mathf.Clamp01((650-Vector2.Distance(new Vector2(x-564,y-650),Vector2.zero))/4)*Mathf.Clamp01((325-y)/4));
            Vector2[] polygon={new Vector2(58,10),new Vector2(38,34),new Vector2(50,34),new Vector2(44,55),new Vector2(70,28),new Vector2(58,28),new Vector2(64,10)};
            bolt=HudDrawing.Texture(108,64,(x,y)=>HudDrawing.Inside(new Vector2(x,y),polygon)?1:0);
        }
        void Label(Rect r,string value,int size=10,Color? color=null,TextAnchor anchor=TextAnchor.MiddleCenter)
        {
            text.fontSize=size;text.alignment=anchor;
            var shadow=r;shadow.position+=new Vector2(0,1);
            GUI.color=new Color(0,0,0,.9f);GUI.Label(shadow,value,text);
            GUI.color=color??Color.white;GUI.Label(r,value,text);GUI.color=Color.white;
        }
        static void Icon(Rect r,Texture2D icon,Color tint){if(!icon)return;GUI.color=tint;GUI.DrawTexture(r,icon,ScaleMode.ScaleToFit);GUI.color=Color.white;}
        void OnGUI()
        {
            if(!HasActor)return;Initialize();var matrix=GUI.matrix;var color=GUI.color;bool enabled=GUI.enabled;
            try{GUI.matrix=Matrix4x4.Scale(Vector3.one*Scale);GUI.color=Color.white;DrawCompass();DrawActions();DrawWeapons();DrawTimeline();}
            finally{GUI.matrix=matrix;GUI.color=color;GUI.enabled=enabled;}
        }
        Vector2 Point(float angle,float radius){float a=angle*Mathf.Deg2Rad;return new Vector2(Center+Mathf.Sin(a)*radius,Bottom+160-Mathf.Cos(a)*radius);}
        void DrawCompass()
        {
            GUI.color=new Color(72/255f,72/255f,72/255f,BackgroundOpacity);GUI.DrawTexture(new Rect(Center-282,Bottom-165,564,165),cap);GUI.color=Color.white;
            for(int i=-60;i<60;i++)HudDrawing.Line(Point(i,325),Point(i+1,325),.5f,new Color(1,1,1,.4f));
            float heading=float.IsFinite(Heading)?Mathf.Repeat(Heading,360):0;
            for(int bearing=Mathf.CeilToInt((heading-60)/5)*5;bearing<=heading+60;bearing+=5)
            {
                bool major=bearing%15==0;HudDrawing.Line(Point(bearing-heading,325),Point(bearing-heading,major?319:322),.6f,new Color(1,1,1,major?.8f:.4f));
                if(!major)continue;int n=(bearing%360+360)%360;string name=n==0?"N":n==90?"E":n==180?"S":n==270?"W":n.ToString();
                var p=Point(bearing-heading,333);Label(new Rect(p.x-15,p.y-8,30,10),name,7);
            }
            HudDrawing.Triangle(new Rect(Center-2.5f,Bottom-172.5f,5,3.5f),1,Color.white,Color.white);
            Label(new Rect(Center-54,Bottom-156,20,10),"G",7);Label(new Rect(Center+34,Bottom-156,20,10),"H",7);
            Label(new Rect(Center-91,Bottom-86,20,10),SkillKey,7);Label(new Rect(Center+6,Bottom-12,50,10),"1 / 2 / 3",7);
        }
        void DrawActions()
        {
            Icon(new Rect(Center-110.5f,Bottom-77,59.4f,35.2f),bolt,Color.white);
            Label(new Rect(Center-65,Bottom-60,14,14),SkillCharges<0?"\u2014":SkillCharges.ToString(),11);
            var center=new Vector2(Center-80.8f,Bottom-30);HudDrawing.Arc(center,7.15f,1.4f,0,360,new Color(1,1,1,.2f));
            HudDrawing.Arc(center,7.15f,1.4f,-90,360*Mathf.Clamp01(SkillCalibration),Color.white);
            for(int i=0;i<2;i++)
            {
                float x=Center-60+i*88;var item=consumables[i];Icon(new Rect(x,Bottom-138,32,32),item.Icon,Color.white);
                Label(new Rect(x+28,Bottom-109,18,14),Mathf.Max(0,item.Count).ToString(),10);
                if(item.Prepared)HudDrawing.Line(new Vector2(x+7,Bottom-95),new Vector2(x+25,Bottom-95),1,Color.white);
            }
        }
        void DrawWeapons()
        {
            var r=EquippedRect;int other=0;
            for(int i=0;i<3;i++)
            {
                var item=slots[i];bool selected=item.Id==EquippedWeapon.Id&&EquippedWeapon.IsValid;
                Rect tile=selected?new Rect(r.x,r.y,102,85):new Rect(r.x+107,r.y+20+other++*23.25f,51,21.25f);
                if(!item.IsValid||(selected&&!ShowWeapon))continue;
                CombatHudWeaponDrawing.Draw(tile,item,item.Rounds==0?new Color32(255,85,85,255):Color.white);
                bool saved=GUI.enabled;GUI.enabled=saved&&CanInteract;if(GUI.Button(tile,GUIContent.none,click))WeaponSlotRequested?.Invoke(i);GUI.enabled=saved;
            }
            if(!ShowWeapon||!EquippedWeapon.IsValid)return;
            Color ammo=EquippedWeapon.Rounds==0?new Color32(255,85,85,255):Color.white;
            Label(new Rect(r.x+4,r.y+61,24,17),EquippedWeapon.Rounds.ToString(),13,ammo,TextAnchor.MiddleLeft);
            Label(new Rect(r.x+28,r.y+64,30,13),"/"+EquippedWeapon.Capacity,9,ammo,TextAnchor.MiddleLeft);
            Label(new Rect(r.x+66,r.y+64,32,13),EquippedWeapon.Reserve.ToString(),10,null,TextAnchor.MiddleRight);
        }
        void DrawTimeline()
        {
            if(!float.IsFinite(RemainingSeconds)||RemainingSeconds<0)return;
            float remaining=Mathf.Max(0,RemainingSeconds),width=Screen.width/Scale;
            for(int seconds=Mathf.Max(0,Mathf.FloorToInt((remaining-width/4.8f)/10)*10);seconds<remaining+width/4.8f;seconds+=10)
            {
                float x=Center+(remaining-seconds)*2.4f;bool major=seconds%60==0;
                HudDrawing.Line(new Vector2(x,0),new Vector2(x,major?18:seconds%30==0?12:7),1,new Color(1,1,1,.75f));
                if(major)Label(new Rect(x-20,19,40,15),(seconds/60).ToString(),13,new Color(1,1,1,.75f));
            }
            for(int y=0;y<9;y++)HudDrawing.Fill(new Rect(Center-y,37+y,y*2+1,1),new Color(1,1,1,.75f));
        }
        void OnDisable()=>Hide();
        void OnDestroy(){Release(font);Release(cap);Release(bolt);}
        static void Release(UnityEngine.Object item){if(!item)return;if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);}
    }
}
