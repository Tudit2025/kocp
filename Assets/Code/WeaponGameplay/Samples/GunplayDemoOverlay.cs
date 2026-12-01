using Kocp.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Vision;
using Kocp.PlayerVisualHints.Weapons;

namespace Kocp.WeaponGameplay.Samples
{
    // Presentation only: all displayed numbers come from the same resolver used by the player and bots.
    public sealed class GunplayDemoOverlay:MonoBehaviour
    {
        public WeaponInteractionDemo Demo;
        public GunplayOpponent Opponent;
        public bool ShowZones=true;
        GUIStyle label,small,panel,button;
        Font font;
        public PlayerVisualHintSystem VisualHints { get; private set; }
        CombatPlayerVisualSource visualSource;
        WeaponPlayerVisualSource weaponVisualSource;
        PlayerHealthHint healthHint;
        ScreenSpaceVisionHint visionHint;
        void Start()
        {
            var root=new GameObject("Player Visual Hints");root.transform.SetParent(transform,false);
            visualSource=root.AddComponent<CombatPlayerVisualSource>();
            weaponVisualSource=root.AddComponent<WeaponPlayerVisualSource>();weaponVisualSource.PlayerSource=visualSource;
            VisualHints=root.AddComponent<PlayerVisualHintSystem>();VisualHints.Bind(weaponVisualSource);
            VisualHints.Register(root.AddComponent<PlayerCrosshairHint>());
            healthHint=root.AddComponent<PlayerHealthHint>();healthHint.AutomaticDraw=false;
            VisualHints.Register(healthHint);
            visionHint=root.AddComponent<ScreenSpaceVisionHint>();VisualHints.Register(visionHint);
        }
        void LateUpdate()
        {
            if(!VisualHints)return;
            var weapon=Demo&&Demo.Player?Demo.Observed:null;
            visualSource.Actor=weapon?weapon.transform:null;
            visualSource.Combatant=weapon?weapon.Combatant:null;
            visualSource.IsSelected=Demo&&Demo.View==0;
            weaponVisualSource.Weapons=weapon;weaponVisualSource.ViewCamera=Demo?Demo.Camera:null;
            weaponVisualSource.ShowCrosshair=Demo&&Demo.View==0&&Demo.Player.CrosshairVisible;
            visionHint.ViewCamera=Demo?Demo.Camera:null;
            visionHint.IgnoreRoot=weapon?weapon.transform:null;
            VisualHints.Visible=Demo&&Demo.isActiveAndEnabled&&Demo.ShowInterface&&weapon&&weapon.State!=null;
        }
        void OnEnable(){if(VisualHints)VisualHints.enabled=true;}
        void OnDisable(){if(VisualHints)VisualHints.enabled=false;}
        static readonly string[] zoneNames={"头","胸","腹","下身"};
        public void ResetCombat()
        {
            foreach(var t in DamageableTarget.Active)t.ResetTarget();
            if(Opponent)Opponent.Firing=false;
        }
        void Update()
        {
            var k=Keyboard.current;if(k==null||!Demo.KeyboardControls)return;
            if(k.gKey.wasPressedThisFrame)ShowZones=!ShowZones;
            if(k.bKey.wasPressedThisFrame&&Opponent)Opponent.Firing=!Opponent.Firing;
            if(k.uKey.wasPressedThisFrame)ResetCombat();
        }
        void Styles()
        {
            if(label!=null)return;
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Noto Sans CJK SC","Arial"},16);
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=16,wordWrap=true};small=new GUIStyle(label){fontSize=13};
            panel=new GUIStyle(GUI.skin.box);button=new GUIStyle(GUI.skin.button){font=font,fontSize=14};
        }
        void OnGUI()
        {
            if(!Demo||!Demo.ShowInterface||Demo.Observed?.State==null)return;
            Styles();float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/1440f,Screen.height/900f)),w=Screen.width/scale,h=Screen.height/scale;
            var previous=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            var weapon=Demo.Observed;var state=weapon.State;var shot=weapon.LastShot;
            float side=w-354;
            GUI.Box(new Rect(side,454,334,235),GUIContent.none,panel);
            GUI.Label(new Rect(side+14,464,306,24),"AA 概率命中 · 原型参数 v0.2",label);
            string accuracyState=state.AccuracyState==WeaponAccuracyState.Aimed?"瞄准":"步行 / 未瞄准";
            GUI.Label(new Rect(side+14,494,306,58),$"精度 {weapon.CurrentAccuracy:F2} / 基准 {state.AccuracyBaseline:F2} · {accuracyState}\n状态损失 {state.StanceLoss:F2} · 连射扩散 {state.Bloom:F2}\n后坐 {state.RecoilOffset.magnitude:F2} m · 压制 {weapon.ShooterSuppression:F2}",small);
            if(healthHint)healthHint.Draw(new Rect(side+14,556,306,38),small);
            string result=shot==null?"等待射击":shot.Blocked?"枪口被掩体阻挡":$"本发 {shot.Hits}/{shot.Pellets.Length} 命中 · 候选 {shot.Threats.Count}\n生命伤害 {shot.HealthDamage:F1} · 护甲损失 {shot.ArmorDamage:F1}";
            if(shot!=null&&shot.Hits>0)
            {
                bool killed=false,broken=false;int zone=-1;
                foreach(var p in shot.Pellets)if(p.Target){killed|=p.Damage.Killed;broken|=p.Damage.ArmorBroken;if(zone<0)zone=(int)p.Zone;}
                result+="\n"+(killed?"击倒":broken?"破甲":shot.ArmorDamage>0?"护甲命中":"生命命中")+" · "+zoneNames[zone];
            }
            GUI.Label(new Rect(side+14,601,306,78),result,small);
            if(Demo.View==0||Demo.View==5)
            {
                GUI.Box(new Rect(20,158,294,310),GUIContent.none,panel);
                GUI.Label(new Rect(34,171,266,25),"判定观察",label);
                if(GUI.Button(new Rect(34,202,266,30),ShowZones?"G 隐藏受击中心 / 采样点":"G 显示受击中心 / 采样点",button))ShowZones=!ShowZones;
                if(Opponent&&GUI.Button(new Rect(34,240,266,30),Opponent.Firing?"B 停止对射压制":"B 开启对射压制（真实伤害）",button))Opponent.Firing=!Opponent.Firing;
                if(GUI.Button(new Rect(34,278,266,30),"U 复位生命、护甲与压制",button))ResetCombat();
                GUI.Label(new Rect(34,320,266,136),"前方三靶：无甲 / 装甲 / 局部掩体。\n白色十字范围表示实时扩散，灰色点为鼠标输入。黄色点是霰弹采样位置。\n停火可观察扩散、后坐与压制恢复。\n霰弹：7 丸 / 3° / 10 伤害为建议初值。",small);
                GUI.Box(new Rect(20,478,294,160),GUIContent.none,panel);
                string diagnostic="上发候选判定\n对准目标射击后显示权重与四部位概率。";
                if(shot!=null)
                {
                    int k=shot.Pellets.Length/2;var candidates=shot.Pellets[k].Candidates;
                    diagnostic=$"上发第 {k+1} 丸 · {candidates.Count} 个候选";
                    if(candidates.Count>0)
                    {
                        var c=candidates[0];diagnostic+=$"\n首选权重 W {c.Weight:F2} · 威胁 Q {c.Threat:F2}\n距离 {c.Distance:F1} m · 射程 {state.Definition.range:F0} m\n头 {c.Probabilities[0]:P0}   胸 {c.Probabilities[1]:P0}\n腹 {c.Probabilities[2]:P0}   下身 {c.Probabilities[3]:P0}\n按部位依次独立判定，不归一化。";
                    }
                    else diagnostic+="\n此采样点没有有效候选。";
                }
                GUI.Label(new Rect(34,489,266,142),diagnostic,small);
                DrawTargets(scale,h,weapon);
            }
            if(Demo.View==0&&Demo.Player.ControlsEnabled&&!Demo.Player.ExternalPointerOverUI)
            {
                if(ShowZones)Mark(weapon.InputAimPoint,"·",Color.gray,scale,h);
                if(ShowZones&&state.Definition.pellets>1&&weapon.Equipped)
                    for(int k=0;k<state.Definition.pellets;k++)Mark(GunplayMath.Sample(weapon.Equipped.Muzzle.position,weapon.EffectiveAimPoint,k,state.Definition.pellets,state.Definition.pelletSpacingDegrees),"·",Color.yellow,scale,h);
            }
            GUI.matrix=previous;
        }
        void DrawTargets(float scale,float height,GameWeaponController weapon)
        {
            for(int i=0;i<Demo.PracticeTargets.Length;i++)
            {
                var t=Demo.PracticeTargets[i];Vector3 p=Demo.Camera.WorldToScreenPoint(t.transform.position+Vector3.up*2.1f)/scale;
                if(p.z<=0)continue;
                float cardWidth=(Screen.width/scale-710)/3,x=330+i*cardWidth,y=height-252;
                GUI.Box(new Rect(x,y,cardWidth-8,52),GUIContent.none,panel);
                GUI.Label(new Rect(x+8,y+5,cardWidth-22,45),$"{i+1}  HP {t.Health:F0}  S {t.Suppression:F2}\n头甲 {t.HeadArmor:F0} / 身甲 {t.TorsoArmor:F0}",small);
                Mark(t.transform.position+Vector3.up*2.1f,(i+1).ToString(),Color.white,scale,height);
                if(ShowZones)for(int z=0;z<4;z++)
                {
                    Mark(t.ZoneCenter(z),"·",new Color(1,.85f,.4f),scale,height);
                    Vector3 origin=weapon.Equipped?weapon.Equipped.Muzzle.position:weapon.transform.position;
                    Ring(t.ZoneCenter(z),t.Zones[z].OuterRadius,(t.ZoneCenter(z)-origin).normalized,scale,height);
                }
            }
        }
        void Mark(Vector3 world,string text,Color color,float scale,float height)
        {
            Vector3 p=Demo.Camera.WorldToScreenPoint(world)/scale;if(p.z<=0)return;
            Color old=GUI.color;GUI.color=color;GUI.Label(new Rect(p.x-6,height-p.y-10,40,24),text,small);GUI.color=old;
        }
        void Ring(Vector3 centre,float radius,Vector3 normal,float scale,float height)
        {
            Vector3 right=Vector3.Cross(normal,Vector3.up).normalized;if(right.sqrMagnitude<.1f)right=Vector3.right;
            for(int i=0;i<16;i++)Mark(centre+Quaternion.AngleAxis(i*22.5f,normal)*right*radius,"·",new Color(1,.8f,.3f,.55f),scale,height);
        }
        void OnDestroy(){if(font)Destroy(font);if(VisualHints)Destroy(VisualHints.gameObject);}
    }
}
