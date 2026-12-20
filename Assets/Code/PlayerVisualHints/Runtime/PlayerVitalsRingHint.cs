using UnityEngine;
namespace Kocp.PlayerVisualHints
{
    // World-space ground rings: depth tested and camera-relative, never a screen-space decal.
    public sealed class PlayerVitalsRingHint : MonoBehaviour, IPlayerVisualHint
    {
        public Camera ViewCamera;
        public float Radius=.65f, GroundOffset=.035f;
        readonly LineRenderer[] rings=new LineRenderer[3];
        Material material;
        public Vector3 FeetPosition { get; private set; }
        public bool IsShowing { get; private set; }
        public static float StartAngle(float fraction)=>360*(1-Mathf.Clamp01(fraction));
        public void Present(PlayerVisualState state)
        {
            if(!state.IsSelected||!state.Vitals.HasValue){Hide();return;}
            FeetPosition=state.FeetPosition; IsShowing=true;
            if(!material)
            {
                var shader=Shader.Find("Kocp/HudGroundRing");
                if(!shader)return;
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                for(int i=0;i<3;i++)
                {
                    var go=new GameObject("Vitals Ring "+i);go.transform.SetParent(transform,false);
                    var line=go.AddComponent<LineRenderer>();rings[i]=line;
                    line.sharedMaterial=material;line.useWorldSpace=true;line.alignment=LineAlignment.View;
                    line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
                    line.numCornerVertices=2;line.numCapVertices=0;
                }
            }
            var v=state.Vitals.Value;
            Draw(0,state.FeetPosition,v.HealthFraction,46,6,HudDrawing.HealthColor(v.HealthFraction));
            Draw(1,state.FeetPosition,v.MaximumArmor>0?v.Armor/v.MaximumArmor:0,54,2,HudDrawing.Shield);
            Draw(2,state.FeetPosition,v.MaximumTemporaryArmor>0?v.TemporaryArmor/v.MaximumTemporaryArmor:0,60,2,new Color32(231,185,79,255));
        }
        void Draw(int index,Vector3 feet,float fraction,float radius,float width,Color color)
        {
            fraction=Mathf.Clamp01(fraction);var line=rings[index];line.enabled=fraction>0;if(fraction<=0)return;
            var toward=ViewCamera?Vector3.ProjectOnPlane(ViewCamera.transform.position-feet,Vector3.up).normalized:Vector3.back;
            if(toward.sqrMagnitude<.1f)toward=Vector3.back;
            var right=Vector3.Cross(Vector3.up,toward);
            bool full=fraction>=.99999f;int count=Mathf.Max(2,Mathf.CeilToInt(fraction*180));
            line.loop=full;line.positionCount=full?count:count+1;line.startWidth=line.endWidth=Radius*width/60;
            line.startColor=line.endColor=color;
            for(int i=0;i<line.positionCount;i++)
            {
                float angle=(StartAngle(fraction)+360*fraction*i/count)*Mathf.Deg2Rad;
                line.SetPosition(i,feet+Vector3.up*GroundOffset+(toward*Mathf.Cos(angle)+right*Mathf.Sin(angle))*(Radius*radius/60));
            }
        }
        public void Hide(){IsShowing=false;foreach(var ring in rings)if(ring)ring.enabled=false;}
        void OnDisable()=>Hide();
        void OnDestroy(){if(material){if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);}}
    }
}
