using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropEmercom
    {
        static void Tent(float w,float d,float ridge,bool closed,string label)
        {
            const float eave=2.2f;float half=w/2;int bays=Mathf.RoundToInt(d/2);
            using(g.Group("Floor",Vector3.zero))Box(V(0,.022f,0),V(w,.044f,d),Grey);
            using(g.Group("Frame",Vector3.zero))
            {
                for(int k=0;k<=bays;k++)
                {
                    float z=-d/2+k*2;
                    foreach(float x in new[]{-half+.045f,half-.045f})
                    {
                        Box(V(x,.045f,z),V(.23f,.09f,.23f),Steel);
                        Rod(V(x,.09f,z),V(x,eave,z),.035f,Silver,true);
                        Rod(V(x,eave-.12f,z),V(x,eave+.06f,z),.05f,Steel);
                        foreach(float a in new[]{-.07f,.07f})Bolt(V(x+a,.094f,z),Vector3.up);
                    }
                }
                foreach(float x in new[]{-half+.045f,half-.045f})
                {Rod(V(x,.12f,-d/2),V(x,.12f,d/2),.03f,Silver);Rod(V(x,eave-.06f,-d/2),V(x,eave-.06f,d/2),.035f,Silver);}
                // Knee braces are attached to the upright and eave rails.
                foreach(float x in new[]{-half+.045f,half-.045f})foreach(float z in new[]{-d/2,d/2})
                    Rod(V(x,1.65f,z),V(x,2.14f,z-Mathf.Sign(z)*.6f),.023f,Silver);
            }
            using(g.Group("Roof",V(0,eave,0)))
            {
                for(int k=0;k<=bays;k++)
                {
                    float z=-d/2+k*2;
                    foreach(float side in new[]{-1f,1f})Rod(V(side*(half-.045f),eave-.035f,z),V(0,ridge-.065f,z),.034f,Silver);
                    Rod(V(0,ridge-.065f,z-.09f),V(0,ridge-.065f,z+.09f),.05f,Steel);
                }
                Rod(V(0,ridge-.065f,-d/2),V(0,ridge-.065f,d/2),.035f,Silver);
                for(int k=0;k<bays;k++)foreach(float side in new[]{-1f,1f})
                {
                    float z0=-d/2+2*k,z1=z0+2;
                    float front=k==0?z0-.04f:z0,back=k==bays-1?z1+.04f:z1;
                    Vector3 a=V(side*(half+.11f),eave,front),b=V(0,ridge,front),c=V(0,ridge,back),dd=V(side*(half+.11f),eave,back);
                    if(side>0)Fabric(dd,c,b,a,Navy,8,5,-.032f);else Fabric(a,b,c,dd,Navy,8,5,-.032f);
                    Rod(V(side*(half+.11f),eave,z0),V(side*(half+.11f),eave,z1),.025f,Navy);
                    // A narrow reinforced seam follows each structural frame, not a floating trim strip.
                    if(k==0)Rod(a,b,.022f,Grey,false,5);
                    Rod(dd,c,.022f,Grey,false,5);
                }
                // End gables remain hollow underneath, with no full-volume roof collider.
                foreach(float z in new[]{-d/2-.023f,d/2+.023f})
                {
                    Vector3[] tri=z<0?new[]{V(-half,eave,z),V(0,ridge,z),V(half,eave,z)}:new[]{V(half,eave,z),V(0,ridge,z),V(-half,eave,z)};
                    Plate(tri,.026f,Navy);
                    using(g.Transform(V(0,eave+.32f,z+(z<0?-.025f:.025f)),V(0,z<0?0:180,0)))Badge(Vector3.zero,2.05f,"EMERCOM",Blue,true);
                }
            }
            using(g.Group("Walls",Vector3.zero))
            {
                foreach(float side in new[]{-1f,1f})for(int k=0;k<bays;k++)
                {
                    float x=side*half,z0=-d/2+k*2,z1=z0+2;
                    void SidePanel(float lo,float hi,float y0,float y1,string mat)
                    {
                        Vector3 a=V(x,y0,lo),b=V(x,y0,hi),c=V(x,y1,hi),dd=V(x,y1,lo);
                        if(side>0)Fabric(a,dd,c,b,mat,4,3,.018f);else Fabric(a,b,c,dd,mat,4,3,.018f);
                    }
                    SidePanel(z0,z1,.07f,.55f,Navy);
                    SidePanel(z0,z1,.55f,1.03f,Ivory);SidePanel(z0,z1,1.72f,eave,Ivory);
                    SidePanel(z0,z0+.42f,1.03f,1.72f,Ivory);SidePanel(z1-.42f,z1,1.03f,1.72f,Ivory);
                    Box(V(x,1.375f,(z0+z1)/2),V(.014f,.66f,1.14f),"Glass_Clear",false);
                    foreach(float yy in new[]{1.02f,1.73f})Rod(V(x+side*.012f,yy,z0+.4f),V(x+side*.012f,yy,z1-.4f),.022f,Grey,false,5);
                    foreach(float zz in new[]{z0+.4f,z1-.4f})Rod(V(x+side*.012f,1.02f,zz),V(x+side*.012f,1.73f,zz),.022f,Grey,false,5);
                    Rod(V(x+side*.065f,1.82f,z0+.38f),V(x+side*.065f,1.82f,z1-.38f),.065f,Navy,false,8);
                    foreach(float zz in new[]{z0+.58f,z1-.58f})Box(V(x+side*.125f,1.82f,zz),V(.02f,.17f,.035f),"Webbing_Sand",false);
                    // Simplified side collision; the translucent window is not an entrance.
                    g.CollisionBox(V(x,1.1f,(z0+z1)/2),V(.07f,2.2f,2));
                }
                foreach(float z in new[]{-d/2,d/2})
                {
                    float door=label=="MEDICAL"?1.8f:1.6f;
                    foreach(float side in new[]{-1f,1f})
                    {
                        float x0=side<0?-half:door/2,x1=side<0?-door/2:half;
                        Fabric(V(x0,.06f,z),V(x1,.06f,z),V(x1,eave,z),V(x0,eave,z),Ivory,5,5,.025f);
                        Box(V((x0+x1)/2,.29f,z-.022f),V(x1-x0,.46f,.025f),Navy,false);
                        g.CollisionBox(V((x0+x1)/2,1.1f,z),V(x1-x0,2.2f,.08f));
                        Rod(V(side*door/2,.05f,z),V(side*door/2,2.13f,z),.026f,Silver);
                    }
                    using(g.Group(z<0?"DoorFront":"DoorRear",V(-door/2,2.12f,z)))
                    {
                        if(closed)
                        {
                            Fabric(V(-door/2,.06f,z-.03f),V(door/2,.06f,z-.03f),V(door/2,2.12f,z-.03f),V(-door/2,2.12f,z-.03f),Navy,8,6,.045f);
                            Box(V(0,1.1f,z-.065f),V(.025f,2.04f,.018f),"Webbing_Sand",false);
                            g.CollisionBox(V(0,1.07f,z),V(door,2.1f,.08f));
                        }
                        else
                        {
                            Rod(V(-door/2,2.13f,z-.06f),V(door/2,2.13f,z-.06f),.085f,Navy,false,12);
                            foreach(float x in new[]{-door*.32f,door*.32f})Box(V(x,2.13f,z-.146f),V(.04f,.2f,.025f),"Webbing_Sand",false);
                        }
                    }
                }
                Badge(V(-half*.67f,1.28f,-d/2-.05f),Mathf.Min(1.45f,half-.85f),label,Blue,true);
                if(label=="MEDICAL")Cross(V(half*.68f,1.32f,-d/2-.06f),.47f);
            }
            using(g.Group("Anchors",Vector3.zero))
            {
                foreach(float side in new[]{-1f,1f})for(int k=0;k<=bays;k++)
                {
                    float z=-d/2+k*2;Vector3 eye=V(side*(half+.06f),2.17f,z),peg=V(side*(half+.95f),.09f,z+.28f);
                    Rod(V(side*(half-.02f),2.17f,z),eye,.018f,Silver,false,6);
                    Cable(.013f,"Webbing_Sand",eye,Vector3.Lerp(eye,peg,.6f)+V(0,-.045f,0),peg);
                    Rod(peg-V(.025f,.09f,.015f),peg+V(.025f,.08f,.015f),.022f,Steel,false,6);
                    Box(Vector3.Lerp(eye,peg,.66f),V(.045f,.12f,.035f),Yellow,false);
                }
            }
        }
        static void Canopy(string variant)
        {
            float depth=variant=="Long"?6:3;int bays=variant=="Long"?2:1;
            using(g.Group("Frame",Vector3.zero))
            {
                foreach(float x in new[]{-1.45f,1.45f})for(int k=0;k<=bays;k++)
                {float z=-depth/2+k*3;Foot(V(x,0,z),.24f,.24f);Rod(V(x,.05f,z),V(x,2.35f,z),.035f,Silver,true);Rod(V(x,1.0f,z),V(x,1.15f,z),.048f,Dark);}
                foreach(float x in new[]{-1.45f,1.45f})Rod(V(x,2.28f,-depth/2),V(x,2.28f,depth/2),.03f,Silver);
                for(int k=0;k<=bays;k++){float z=-depth/2+k*3;foreach(float x in new[]{-1.45f,1.45f})Rod(V(x,2.3f,z),V(0,3,z),.027f,Silver);}
                Rod(V(0,3,-depth/2),V(0,3,depth/2),.03f,Silver);
                foreach(float x in new[]{-1.45f,1.45f})foreach(float z in new[]{-depth/2,depth/2})Rod(V(x,1.8f,z),V(x,2.28f,z-Mathf.Sign(z)*.6f),.018f,Silver);
            }
            if(variant!="Frame")using(g.Group("Roof",V(0,2.3f,0)))
            {
                foreach(float s in new[]{-1f,1f})Fabric(V(s*1.58f,2.35f,-depth/2-.12f),V(0,3.05f,-depth/2-.12f),V(0,3.05f,depth/2+.12f),V(s*1.58f,2.35f,depth/2+.12f),Navy,8,6,-.03f);
                foreach(float x in new[]{-1.58f,1.58f})Fabric(V(x,2.16f,-depth/2-.12f),V(x,2.16f,depth/2+.12f),V(x,2.35f,depth/2+.12f),V(x,2.35f,-depth/2-.12f),Navy,8,2,.01f);
                Badge(V(0,2.45f,-depth/2-.13f),2.1f,"EMERCOM");
            }
            if(variant=="Sidewall")using(g.Group("Sidewall",V(1.48f,2.3f,0)))
            {Fabric(V(1.48f,.1f,-1.5f),V(1.48f,.1f,1.5f),V(1.48f,2.3f,1.5f),V(1.48f,2.3f,-1.5f),Ivory,8,6,.06f);g.CollisionBox(V(1.48f,1.2f,0),V(.05f,2.2f,3));}
        }
        static void Corridor(string variant)
        {
            if(variant=="Corner")
            {
                using(g.Group("Frame",Vector3.zero))foreach(float x in new[]{-1f,1f})foreach(float z in new[]{-1f,1f})
                {Foot(V(x,0,z));Rod(V(x,.05f,z),V(x,2.35f,z),.03f,Silver,true);}
                using(g.Group("Roof",V(0,2.35f,0)))
                {
                    foreach(float z in new[]{-1f,1f})Rod(V(-1,2.35f,z),V(1,2.35f,z),.03f,Silver);
                    Fabric(V(-1.06f,2.4f,-1.06f),V(1.06f,2.4f,-1.06f),V(1.06f,2.4f,1.06f),V(-1.06f,2.4f,1.06f),Navy,6,6,-.06f);
                }
                using(g.Group("Walls",Vector3.zero))
                {
                    Fabric(V(-1,.05f,-1),V(-1,.05f,1),V(-1,2.35f,1),V(-1,2.35f,-1),Ivory,6,5,.025f);
                    Fabric(V(-1,.05f,1),V(1,.05f,1),V(1,2.35f,1),V(-1,2.35f,1),Ivory,6,5,.025f);
                    g.CollisionBox(V(-1,1.2f,0),V(.06f,2.4f,2));g.CollisionBox(V(0,1.2f,1),V(2,2.4f,.06f));
                }
                Box(V(0,.025f,0),V(2,.05f,2),Grey);
            }
            else CorridorSection(variant=="Connector"?.6f:3,true,variant=="Connector");
        }
        static void CorridorSection(float depth,bool bothSides,bool connector)
        {
            using(g.Group("Frame",Vector3.zero))foreach(float z in new[]{-depth/2,depth/2})
            {
                foreach(float x in new[]{-1f,1f}){Foot(V(x,0,z));Rod(V(x,.05f,z),V(x,2.35f,z),.03f,Silver,true);}
                Rod(V(-1,2.35f,z),V(1,2.35f,z),.03f,Silver);
            }
            using(g.Group("Roof",V(0,2.35f,0)))Fabric(V(-1.06f,2.4f,-depth/2),V(1.06f,2.4f,-depth/2),V(1.06f,2.4f,depth/2),V(-1.06f,2.4f,depth/2),Navy,6,4,-.08f);
            using(g.Group("Walls",Vector3.zero))foreach(float x in bothSides?new[]{-1f,1f}:new[]{-1f})
            {Fabric(V(x,.05f,-depth/2),V(x,.05f,depth/2),V(x,2.35f,depth/2),V(x,2.35f,-depth/2),Ivory,6,5,.025f);g.CollisionBox(V(x,1.2f,0),V(.06f,2.4f,depth));}
            if(connector)foreach(float z in new[]{-depth/2,depth/2})foreach(float x in new[]{-1f,1f})
                Box(V(x,1.2f,z),V(.09f,2.3f,.1f),"Webbing_Olive",false);
            Box(V(0,.025f,0),V(2,.05f,depth),Grey);
        }
        static void Floor(string variant)
        {
            if(variant=="Ramp")
            {
                var points=new[]{V(-.9f,0,-.6f),V(.9f,0,-.6f),V(.9f,0,.6f),V(-.9f,0,.6f),V(-.9f,.18f,.6f),V(.9f,.18f,.6f)};
                g.Raw(points,new[]{0,1,2,0,2,3,0,5,1,0,4,5,3,5,4,3,2,5,0,3,4,1,5,2},Dark,true);
                foreach(float x in new[]{-.88f,.88f})g.Beam(V(x,.009f,-.58f),V(x,.171f,.54f),.016f,Silver,false);
                for(int k=1;k<=4;k++){float z=-.6f+k*.22f;Box(V(0,.18f*((z+.6f)/1.2f)+.003f,z),V(1.72f,.006f,.025f),Black,false);}
                return;
            }
            float w=variant=="Narrow"?1:2;
            for(int k=0;k<8;k++)Box(V(0,.155f,-.875f+k*.25f),V(w-.05f,.05f,.238f),"Wood_Natural");
            foreach(float x in new[]{-w/2+.04f,w/2-.04f})Box(V(x,.14f,0),V(.08f,.08f,2),Silver);
            foreach(float z in new[]{-.96f,.96f})Box(V(0,.14f,z),V(w,.08f,.08f),Silver);
            foreach(float x in new[]{-w/2+.13f,w/2-.13f})foreach(float z in new[]{-.8f,.8f})
            {Foot(V(x,0,z),.2f,.2f);Rod(V(x,.05f,z),V(x,.13f,z),.035f,Steel);Bolt(V(x,.181f,z),Vector3.up);}
            if(variant=="Edge")Box(V(0,.1f,-.99f),V(w,.18f,.035f),Dark);
            g.CollisionBox(V(0,.14f,0),V(w,.08f,2));
        }
    }
}
