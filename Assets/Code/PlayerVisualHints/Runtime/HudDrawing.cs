using System;
using UnityEngine;
namespace Kocp.PlayerVisualHints
{
    public static class HudDrawing
    {
        public static readonly Color Shield = new Color32(92,171,245,255), Plating = new Color32(245,211,79,255);
        public static Color HealthColor(float f) => f>.5f ? Color.Lerp(Plating,new Color32(85,213,132,255),(f-.5f)*2) : Color.Lerp(new Color32(239,85,78,255),Plating,(f-.2f)/.3f);
        public static void Fill(Rect r,Color c) { var old=GUI.color; GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=old; }
        public static void Line(Vector2 a,Vector2 b,float width,Color c)
        {
            var matrix=GUI.matrix; GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);
            Fill(new Rect(a.x,a.y-width*.5f,Vector2.Distance(a,b),width),c); GUI.matrix=matrix;
        }
        public static void Arc(Vector2 center,float radius,float width,float start,float sweep,Color c)
        {
            int count=Mathf.CeilToInt(Mathf.Abs(sweep)/4);
            for(int i=0;i<count;i++)
            {
                float a=(start+sweep*i/count)*Mathf.Deg2Rad,b=(start+sweep*(i+1)/count)*Mathf.Deg2Rad;
                Line(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,width,c);
            }
        }
        public static void Triangle(Rect r,float fraction,Color background,Color fill)
        {
            int rows=Mathf.CeilToInt(r.height*2); float height=r.height/rows,edge=r.x+r.width*Mathf.Clamp01(fraction);
            for(int row=0;row<rows;row++)
            {
                float width=r.width*(1-(row+.5f)/rows),left=r.center.x-width*.5f;
                Fill(new Rect(left,r.y+row*height,width,height),background);
                if(edge>left)Fill(new Rect(left,r.y+row*height,Mathf.Min(width,edge-left),height),fill);
            }
        }
        public static void ShieldTriangle(Rect r,float fraction,Color color)
        {
            if(fraction<=0)return;
            var points=new[]{new Vector2(r.x,r.y),new Vector2(r.xMax,r.y),new Vector2(r.center.x,r.yMax),new Vector2(r.x,r.y)};
            float edge=r.x+r.width*Mathf.Clamp01(fraction);
            for(int i=0;i<3;i++)
            {
                var a=points[i];var b=points[i+1];if(a.x>edge&&b.x>edge)continue;
                if(a.x>edge)a=Vector2.Lerp(a,b,(a.x-edge)/(a.x-b.x));
                if(b.x>edge)b=Vector2.Lerp(b,a,(b.x-edge)/(b.x-a.x));
                Line(a,b,1,color);
            }
        }
        public static Texture2D Texture(int width,int height,Func<float,float,float> alpha)
        {
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)pixels[(height-1-y)*width+x]=new Color(1,1,1,alpha(x+.5f,y+.5f));
            texture.SetPixels(pixels);texture.Apply(false,true);return texture;
        }
        public static bool Inside(Vector2 p,Vector2[] poly)
        {
            bool inside=false;
            for(int i=0,j=poly.Length-1;i<poly.Length;j=i++)
                if((poly[i].y>p.y)!=(poly[j].y>p.y)&&p.x<(poly[j].x-poly[i].x)*(p.y-poly[i].y)/(poly[j].y-poly[i].y)+poly[i].x)inside=!inside;
            return inside;
        }
    }
}
