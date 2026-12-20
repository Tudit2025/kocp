using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropEmercom
    {
        static void Cot(string variant)
        {
            foreach(float x in new[]{-.37f,.37f})Rod(V(x,.58f,-1),V(x,.58f,1),.028f,Silver);
            foreach(float z in new[]{-.9f,0,.9f})
            {
                Rod(V(-.35f,.05f,z),V(.33f,.56f,z),.024f,Silver);
                Rod(V(.35f,.05f,z+.025f),V(-.33f,.56f,z+.025f),.024f,Silver);
                Bolt(V(0,.31f,z-.026f),Vector3.back,.024f);
                foreach(float x in new[]{-.35f,.35f})Foot(V(x,0,z),.095f,.1f);
            }
            foreach(float z in new[]{-1f,1f})Rod(V(-.39f,.58f,z),V(.39f,.58f,z),.025f,Silver);
            Fabric(V(-.35f,.58f,-.98f),V(.35f,.58f,-.98f),V(.35f,.58f,.98f),V(-.35f,.58f,.98f),Navy,5,10,-.035f);
            if(variant!="Bare")
            {
                Box(V(0,.635f,0),V(.69f,.09f,1.93f),Ivory,false);
                g.Sphere(V(0,.725f,.7f),V(.52f,.14f,.3f),Ivory,0,false,10,4);
                if(variant=="Blanket")
                {
                    Fabric(V(-.35f,.691f,-.96f),V(.35f,.691f,-.96f),V(.35f,.691f,.15f),V(-.35f,.691f,.15f),Grey,6,6,.025f,.025f);
                    Box(V(0,.72f,.15f),V(.69f,.06f,.1f),Grey,false);
                }
            }
            g.CollisionBox(V(0,.59f,0),V(.77f,.16f,2.03f));
        }
        static void Stretcher(string variant)
        {
            if(variant=="Folded")
            {
                foreach(float x in new[]{-.11f,.11f})Rod(V(x,.035f,-.59f),V(x,.035f,.59f),.025f,Silver);
                Box(V(0,.095f,0),V(.2f,.12f,.88f),Navy);
                Straps(V(0,.095f,0),.2f,.12f,.88f);
                foreach(float z in new[]{-.5f,.5f})Rod(V(-.13f,.06f,z),V(.13f,.06f,z),.023f,Steel);
                return;
            }
            float h=variant=="Raised"?.75f:.13f;
            foreach(float x in new[]{-.3f,.3f})
            {
                Rod(V(x,h,-1.12f),V(x,h,1.12f),.024f,Silver);
                foreach(float s in new[]{-1f,1f})Rod(V(x,h,s*.92f),V(x,h,s*1.12f),.032f,Black);
                foreach(float z in new[]{-.65f,.65f})
                {
                    Rod(V(x,.04f,z-.09f),V(x,h-.025f,z),.021f,Silver);
                    Foot(V(x,0,z-.09f),.09f,.1f);
                }
                Box(V(x,h,0),V(.07f,.075f,.12f),Steel,false);
            }
            foreach(float z in new[]{-.82f,.82f})Rod(V(-.3f,h-.02f,z),V(.3f,h-.02f,z),.022f,Silver);
            Fabric(V(-.28f,h,-.9f),V(.28f,h,-.9f),V(.28f,h,.9f),V(-.28f,h,.9f),Navy,5,10,-.025f);
            foreach(float z in new[]{-.4f,.4f})
            {Box(V(0,h+.019f,z),V(.62f,.018f,.045f),"Webbing_Sand",false);Box(V(0,h+.033f,z),V(.08f,.02f,.064f),Steel,false);}
            if(variant=="Raised")foreach(float z in new[]{-.65f,.65f})
                Rod(V(-.3f,.2f,z-.09f),V(.3f,h-.07f,z),.018f,Silver);
            g.CollisionBox(V(0,h,0),V(.65f,.08f,1.85f));
        }
        static void MedicalCart(string variant)
        {
            foreach(float x in new[]{-.3f,.3f})foreach(float z in new[]{-.23f,.23f})
            {Wheel(V(x,.068f,z));Rod(V(x,.14f,z),V(x,.92f,z),.019f,Silver);}
            Tray(V(0,.3f,0),.64f,.5f);Tray(V(0,.9f,0),.64f,.5f);
            using(g.Transform(V(0,.9f,.25f)))Handle(Vector3.zero,.55f,.16f);
            if(variant=="Drawers")
            {
                Box(V(0,.62f,0),V(.57f,.45f,.43f),White);
                for(int k=0;k<3;k++)
                {float y=.49f+k*.14f;Box(V(0,y,-.226f),V(.53f,.12f,.023f),Ivory,false);Handle(V(0,y-.03f,-.251f),.18f,.05f);}
            }
            else
            {
                Tray(V(.11f,.94f,0),.28f,.29f);
                foreach(float x in new[]{-.23f,-.14f})
                {g.Cylinder(V(x,.94f,.09f),.027f,.15f,White,10,-1,false);g.Cylinder(V(x,1.09f,.09f),.029f,.025f,Blue,8,-1,false);}
                Box(V(0,.37f,0),V(.36f,.1f,.3f),Grey,false);
            }
        }
        static void MedicalCase(string variant)
        {
            bool large=variant.StartsWith("Large"),open=variant.EndsWith("Open");
            float w=large?.9f:.55f,d=large?.55f:.38f,h=large?.5f:.34f;
            using(g.Group("Case",Vector3.zero))
            {
                Box(V(0,.04f,0),V(w,.08f,d),Olive);
                foreach(float x in new[]{-w/2+.028f,w/2-.028f})Box(V(x,h/2,0),V(.056f,h,d),Olive);
                foreach(float z in new[]{-d/2+.028f,d/2-.028f})Box(V(0,h/2,z),V(w-.1f,h,.056f),Olive);
                foreach(float x in new[]{-w*.3f,w*.3f})Box(V(x,h*.52f,-d/2-.018f),V(.07f,.15f,.04f),Steel,false);
                foreach(float x in new[]{-w/2,w/2})foreach(float z in new[]{-d/2,d/2})Box(V(x,h/2,z),V(.055f,h*.9f,.055f),Silver,false);
                Handle(V(0,h*.35f,-d/2-.055f),w*.35f,.09f,Black);
                Cross(V(0,h*.66f,-d/2-.032f),h*.45f,White);
                // Interior base and removable partitions are visible in the open state.
                Box(V(0,.09f,0),V(w-.12f,.025f,d-.12f),Grey,false);
                if(open)
                {
                    Box(V(0,h*.53f,0),V(.025f,h*.7f,d-.12f),White,false);
                    Box(V(-w*.22f,h*.53f,0),V(w*.4f,h*.7f,.025f),White,false);
                }
                foreach(float x in new[]{-w*.3f,w*.3f})Rod(V(x-.055f,h,d/2),V(x+.055f,h,d/2),.025f,Silver);
            }
            Vector3 pivot=V(0,h,d/2);
            using(g.Group("Lid",pivot))using(g.Transform(pivot,V(open?108:0,0,0)))
            {
                Box(V(0,.03f,-d/2),V(w+.025f,.06f,d+.025f),Olive);
                foreach(float x in new[]{-w*.3f,w*.3f})Box(V(x,-.009f,-d/2),V(.04f,.018f,d-.09f),Black,false);
                foreach(float z in new[]{-d+.045f,-.045f})Box(V(0,-.009f,z),V(w-.06f,.018f,.04f),Black,false);
                foreach(float x in new[]{-w*.3f,w*.3f})Box(V(x,.03f,-d-.025f),V(.06f,.09f,.035f),Silver,false);
            }
        }
        static void IV(string variant)
        {
            bool dual=variant=="Double";
            for(int k=0;k<5;k++)
            {float a=k*Mathf.PI*.4f;Vector3 p=V(Mathf.Cos(a)*.28f,.06f,Mathf.Sin(a)*.28f);Rod(V(0,.17f,0),p,.02f,Silver);Foot(p-V(0,.06f,0),.08f,.08f);}
            Rod(V(0,.1f,0),V(0,1.85f,0),.019f,Silver);Rod(V(0,1.03f,0),V(0,1.11f,0),.033f,Dark);
            Rod(V(-.25f,1.9f,0),V(.25f,1.9f,0),.014f,Silver);Rod(V(0,1.85f,0),V(0,1.9f,0),.014f,Silver);
            foreach(float x in dual?new[]{-.21f,.21f}:new[]{-.21f})
            {
                Cable(.011f,Silver,V(x,1.9f,0),V(x,1.94f,0),V(x+.04f,1.94f,0),V(x+.04f,1.87f,0));
                Box(V(x+.02f,1.67f,0),V(.15f,.28f,.055f),White,false);
                Box(V(x+.02f,1.68f,-.03f),V(.1f,.1f,.012f),Blue,false);
                Rod(V(x+.02f,1.53f,0),V(x+.02f,1.47f,0),.015f,White,false,6);
                Cable(.005f,Grey,V(x+.02f,1.47f,0),V(x+.09f,1.3f,0),V(.07f,1.05f,.06f),V(.12f,.78f,.05f));
            }
            g.CollisionBox(V(0,.95f,0),V(.07f,1.9f,.07f));
        }
        static void Screen(string variant)
        {
            int count=variant=="Triple"?3:1;
            for(int k=0;k<count;k++)using(g.Group("Panel"+(k+1),V((k-(count-1)*.5f)*.74f,0,0)))
            using(g.Transform(V((k-(count-1)*.5f)*.74f,0,0),V(0,k%2==0?-12:12,0)))
            {
                foreach(float x in new[]{-.36f,.36f})
                {Box(V(x,.03f,0),V(.08f,.06f,.48f),Dark);Rod(V(x,.06f,0),V(x,1.8f,0),.022f,Silver);}
                foreach(float y in new[]{.35f,1.8f})Rod(V(-.36f,y,0),V(.36f,y,0),.018f,Silver);
                Fabric(V(-.335f,.36f,0),V(.335f,.36f,0),V(.335f,1.77f,0),V(-.335f,1.77f,0),Ivory,8,6,.055f);
                foreach(float y in new[]{.6f,1.5f})Box(V(.37f,y,0),V(.06f,.08f,.055f),Silver,false);
                g.CollisionBox(V(0,1.05f,0),V(.74f,1.55f,.06f));
            }
        }
        static void OxygenBottle(Vector3 p)
        {
            using(g.Transform(p))
            {
                g.Cylinder(V(0,.03f,0),.115f,.77f,Blue,16,-1,true);
                g.Sphere(V(0,.79f,0),V(.23f,.18f,.23f),Blue,0,false,12,4);
                g.Cylinder(V(0,.85f,0),.035f,.1f,Silver,10,-1,false);
                Rod(V(-.07f,.95f,0),V(.07f,.95f,0),.013f,Silver);
                g.Cylinder(V(0,0,0),.12f,.045f,Steel,12,-1,false);
                foreach(float y in new[]{.2f,.6f})g.Cylinder(V(0,y,0),.117f,.035f,White,12,-1,false);
                Rod(V(0,.91f,0),V(0,.91f,-.09f),.025f,Silver);
                Rod(V(0,.91f,-.09f),V(0,.91f,-.12f),.043f,White,false,12);
                Cable(.01f,Black,V(.04f,.91f,-.04f),V(.16f,.81f,-.06f),V(.16f,.4f,-.08f),V(.09f,.25f,-.12f));
            }
        }
        static void Oxygen(string variant)
        {
            if(variant=="Single"){OxygenBottle(Vector3.zero);return;}
            Box(V(0,.14f,0),V(.62f,.04f,.38f),Steel);
            foreach(float x in new[]{-.17f,.17f})OxygenBottle(V(x,.16f,0));
            foreach(float x in new[]{-.3f,.3f})
            {Wheel(V(x,.13f,.12f),.13f,.06f);Rod(V(x,.14f,.14f),V(x,1.15f,.14f),.025f,Silver);}
            Handle(V(0,1.15f,.14f),.6f,.13f);
            foreach(float y in new[]{.43f,.8f})Box(V(0,y,-.12f),V(.58f,.045f,.025f),"Webbing_Olive",false);
            Foot(V(0,0,-.14f),.4f,.1f);
        }
    }
}
