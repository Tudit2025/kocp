using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    // IMGUI overlay keeps the blocked part visible through the world that hides it.
    public sealed class PlayerAimObstructionHint : MonoBehaviour,IPlayerVisualHint
    {
        public Color Color=new Color(1,.2f,.12f,.9f);
        [Min(1)] public float LineWidth=2,DashLength=7,GapLength=4;
        public PlayerAimObstructionState? Obstruction {get;private set;}
        public bool IsShowing=>Obstruction.HasValue;
        public void Present(PlayerVisualState state)
        {
            var crosshair=state.Crosshair;
            Obstruction=state.IsSelected&&crosshair.HasValue&&crosshair.Value.IsValid&&!crosshair.Value.DotOnly&&
                crosshair.Value.Obstruction.HasValue&&crosshair.Value.Obstruction.Value.IsValid
                ?crosshair.Value.Obstruction:null;
        }
        public void Hide()=>Obstruction=null;
        void OnDisable()=>Hide();
        void OnGUI()
        {
            if(!IsShowing||Event.current.type!=EventType.Repaint)return;
            var segment=Obstruction.Value;
            var previousMatrix=GUI.matrix;var previousColor=GUI.color;int previousDepth=GUI.depth;
            GUI.matrix=Matrix4x4.identity;GUI.depth=1; // Draw behind the centre dot and existing HUD.
            Rect clip=new Rect(segment.Viewport.x,Screen.height-segment.Viewport.yMax,segment.Viewport.width,segment.Viewport.height);
            GUI.BeginClip(clip);
            try
            {
                Vector2 start=new Vector2(segment.ScreenStart.x,Screen.height-segment.ScreenStart.y)-clip.position;
                Vector2 end=new Vector2(segment.ScreenEnd.x,Screen.height-segment.ScreenEnd.y)-clip.position;
                Vector2 delta=end-start;
                float length=delta.magnitude,scale=Mathf.Max(.5f,Mathf.Min(segment.Viewport.width/1440f,segment.Viewport.height/900f));
                float width=Mathf.Max(1,LineWidth*scale),dash=Mathf.Max(1,DashLength*scale),gap=Mathf.Max(1,GapLength*scale);
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                for(float d=0;d<length;d+=dash+gap)
                {
                    float size=Mathf.Min(dash,length-d);
                    GUI.color=new Color(0,0,0,Color.a*.75f);
                    GUI.DrawTexture(new Rect(start.x+d,start.y-width*.5f-1,size,width+2),Texture2D.whiteTexture);
                    GUI.color=Color;
                    GUI.DrawTexture(new Rect(start.x+d,start.y-width*.5f,size,width),Texture2D.whiteTexture);
                }
            }
            finally
            {
                GUI.matrix=Matrix4x4.identity;GUI.EndClip();
                GUI.matrix=previousMatrix;GUI.color=previousColor;GUI.depth=previousDepth;
            }
        }
    }
}
