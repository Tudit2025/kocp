using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kocp.MapProps.Editor;

namespace Kocp.Weapons.Editor
{
    // Image coordinates define silhouette landmarks only. Every rendered surface is a 3D mesh.
    public sealed class WeaponGeometry
    {
        public readonly ScenePropGeometry mesh;
        public readonly WeaponItem item;
        public float scale;
        public string material = "Surface";
        public WeaponGeometry(WeaponItem item, Dictionary<string, Material> materials)
        { this.item=item;scale=item.length/(item.muzzle-item.butt);mesh=new ScenePropGeometry(materials); }
        public Vector3 P(float x,float y,float depth=0)=>new Vector3(depth,(item.axisY-y)*scale,(x-item.gripX)*scale);
        public void Part(string name,float x,float y,Action build)
        { using(mesh.Group(name,P(x,y)))build(); }
        public void Dark(Action build){string old=material;material="Detail";build();material=old;}
        // Same surface material on the panel and body: edge shading comes from geometry normals.
        public void ReliefPanel(float x,float y,float w,float h,float bodyWidth)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float offset=side*(bodyWidth/2+.0005f);
                Box(x-w/2+1,y,2,h,.0015f,offset);Box(x+w/2-1,y,2,h,.0015f,offset);
                Box(x,y-h/2+1,w-4,2,.0015f,offset);Box(x,y+h/2-1,w-4,2,.0015f,offset);
            }
        }
        public void Box(float x,float y,float w,float h,float depth,float offset=0)
            =>mesh.Box(P(x,y,offset),new Vector3(depth,h*scale,w*scale),material,false);
        public void Beam(float x,float y,float xx,float yy,float pixels,float depth,float offset=0)
            =>mesh.Beam(P(x,y,offset),P(xx,yy,offset),depth,material,false,pixels*scale);
        public void Rod(float x,float y,float xx,float yy,float radius,float offset=0,int sides=24)
        {
            Vector3 a=P(x,y,offset),b=P(xx,yy,offset);
            using(mesh.Transform(a,Quaternion.FromToRotation(Vector3.up,b-a).eulerAngles))
                mesh.Cylinder(Vector3.zero,radius,(b-a).magnitude,material,sides/2,-1,false);
        }
        public void Pin(float x,float y,float radius,float depth)
        {
            using(mesh.Transform(P(x,y,-depth/2),new Vector3(0,0,-90)))
                mesh.Cylinder(Vector3.zero,radius,depth,material,6,-1,false);
        }
        public void Screw(float x,float y,float bodyWidth)
        {
            Dark(()=>{Pin(x,y,.0035f,bodyWidth+.0015f);
                for(int side=-1;side<=1;side+=2)Box(x,y,2.5f,.7f,.0007f,side*(bodyWidth/2+.001f));});
        }
        // A chamfered, closed profile. Concavities are triangulated rather than filled with a fan.
        public void Poly(float width,params float[] xy)
        {
            var p=new List<Vector2>();for(int i=0;i<xy.Length;i+=2)p.Add(new Vector2((xy[i]-item.gripX)*scale,(item.axisY-xy[i+1])*scale));
            float area=0;for(int i=0;i<p.Count;i++){Vector2 a=p[i],b=p[(i+1)%p.Count];area+=a.x*b.y-a.y*b.x;}if(area<0)p.Reverse();
            Vector2 center=p.Aggregate(Vector2.zero,(a,b)=>a+b)/p.Count;
            float bevel=Mathf.Min(.0012f,width*.12f);int n=p.Count;
            var v=new List<Vector3>();var t=new List<int>();
            for(int ring=0;ring<4;ring++)for(int i=0;i<n;i++)
            {Vector2 q=p[i];if(ring==0||ring==3)q=Vector2.MoveTowards(q,center,bevel);float x=ring==0?-width/2:ring==1?-width/2+bevel:ring==2?width/2-bevel:width/2;v.Add(new Vector3(x,q.y,q.x));}
            var ears=Triangulate(p);
            for(int i=0;i<ears.Count;i+=3){t.AddRange(new[]{ears[i],ears[i+1],ears[i+2],3*n+ears[i+2],3*n+ears[i+1],3*n+ears[i]});}
            for(int r=0;r<3;r++)for(int i=0;i<n;i++)
            {int a=r*n+i,b=r*n+(i+1)%n;t.AddRange(new[]{a,b+n,b,a,a+n,b+n});}
            mesh.Raw(v.ToArray(),t.ToArray(),material,false);
        }
        static List<int> Triangulate(List<Vector2> p)
        {
            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            var remaining=Enumerable.Range(0,p.Count).ToList();var result=new List<int>();
            while(remaining.Count>3)
            {
                bool found=false;
                for(int j=0;j<remaining.Count;j++)
                {int a=remaining[(j+remaining.Count-1)%remaining.Count],b=remaining[j],c=remaining[(j+1)%remaining.Count];
                    if(Cross(p[b]-p[a],p[c]-p[b])<=1e-10f)continue;
                    bool inside=remaining.Any(k=>k!=a&&k!=b&&k!=c&&Cross(p[b]-p[a],p[k]-p[a])>=-1e-10f&&Cross(p[c]-p[b],p[k]-p[b])>=-1e-10f&&Cross(p[a]-p[c],p[k]-p[c])>=-1e-10f);
                    if(inside)continue;result.AddRange(new[]{a,b,c});remaining.RemoveAt(j);found=true;break;
                }
                if(!found)throw new InvalidOperationException("Invalid silhouette polygon");
            }
            result.AddRange(remaining);return result;
        }
        public void Guard(float x,float y,float w,float h,float depth=.013f)
        {
            // Four separate sides leave a real opening around the trigger.
            Beam(x,y,x+w-3,y,2.4f,depth);Beam(x+w-3,y,x+w,y+h-3,2.4f,depth);
            Beam(x+w,y+h-3,x+w-3,y+h,2.4f,depth);Beam(x+w-3,y+h,x+2,y+h,2.4f,depth);Beam(x+2,y+h,x,y,2.4f,depth);
            Dark(()=>{Beam(x+w*.45f,y+1,x+w*.48f,y+h*.55f,1.7f,.005f);Beam(x+w*.48f,y+h*.55f,x+w*.60f,y+h*.7f,1.7f,.005f);});
        }
        public void Rail(float x,float xx,float y,float width,float pitch=7)
        {
            Box((x+xx)/2,y+2,xx-x,3,width*.7f);
            for(float k=x+2;k<xx-2;k+=pitch)Box(k,y,pitch*.52f,3,width);
        }
        public void SlottedHandguard(float x,float xx,float y,float h,float width,int slots)
        {
            float border=h*.29f;
            Box((x+xx)/2,y+border/2,xx-x,border,width);Box((x+xx)/2,y+h-border/2,xx-x,border,width);
            float step=(xx-x)/slots;
            for(int i=0;i<=slots;i++)Box(x+Mathf.Clamp(i*step,2,xx-x-2),y+h*.5f,4,h-4,width);
            if(h>20)for(int side=-1;side<=1;side+=2)Box((x+xx)/2,y+h*.5f,xx-x,2,.003f,side*(width*.5f-.0015f));
            // Inner barrel visible through the side openings; empty openings remain actual holes.
            Dark(()=>Rod(x,y+h*.52f,xx,y+h*.52f,.009f));
            Rail(x+2,xx-2,y-2,width*.65f);
        }
        public void Muzzle(float start,float end,float y,float radius)
        {
            // Closed rear, annular front and recessed inner wall: no solid muzzle disk.
            int n=24;float inner=radius*.58f,lip=Mathf.Min(.003f,(end-start)*scale*.2f);
            Vector3 a=P(start,y),b=P(end,y);var v=new List<Vector3>();var t=new List<int>();
            float[] zs={a.z,b.z-lip,b.z,b.z,b.z-Mathf.Min(.025f,(end-start)*scale*.8f)};
            float[] rs={radius*.92f,radius,radius*.90f,inner,inner};
            for(int r=0;r<5;r++)for(int k=0;k<n;k++){float ang=k*2*Mathf.PI/n;v.Add(new Vector3(Mathf.Cos(ang)*rs[r],a.y+Mathf.Sin(ang)*rs[r],zs[r]));}
            for(int r=0;r<4;r++)for(int k=0;k<n;k++){int i=r*n+k,j=r*n+(k+1)%n;t.AddRange(new[]{i,j,j+n,i,j+n,i+n});}
            mesh.Raw(v.ToArray(),t.ToArray(),material,false);
            Dark(()=>{var q=new List<Vector3>{new Vector3(0,a.y,zs[4])};for(int k=0;k<n;k++)q.Add(v[4*n+k]);var f=new List<int>();for(int k=0;k<n;k++)f.AddRange(new[]{0,k+1,(k+1)%n+1});mesh.Raw(q.ToArray(),f.ToArray(),material,false);});
        }
        public void Sight(float x,float baseY,float topY,float width,bool ring=false)
        {
            Box(x,baseY,10,4,width);for(int side=-1;side<=1;side+=2)Box(x, (baseY+topY)/2,4,baseY-topY,width*.15f,side*width*.38f);
            Dark(()=>{Box(x,topY+3,2,6,.002f);if(ring)using(mesh.Transform(P(x,topY+4),new Vector3(90,0,0)))mesh.Torus(Vector3.zero,.006f,.0014f,material,default,360,12,false);});
        }
        public void GripRibs(float x,float y,float xx,float yy,float width,int count=6)
        {for(int i=1;i<count;i++){float f=i/(float)count;for(int side=-1;side<=1;side+=2)Box(Mathf.Lerp(x,xx,f),Mathf.Lerp(y,yy,f),10,1.3f,.0008f,side*(width*.5f+.0003f));}}
    }
}
