using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropEmercom
    {
        static void Sockets(Vector3 p,int count)
        {
            Box(p,V(count*.115f+.06f,.23f,.035f),Dark,false);
            for(int k=0;k<count;k++)
            {
                Vector3 q=p+V((k-(count-1)*.5f)*.115f,-.025f,-.021f);
                Pipe(q,q+V(0,0,-.028f),.039f,.008f,Blue,16);
                foreach(float x in new[]{-.012f,.012f})Box(q+V(x,0,-.008f),V(.007f,.016f,.008f),Black,false);
                Box(q+V(0,.085f,-.002f),V(.055f,.035f,.02f),White,false);
            }
        }
        static void Generator(string variant)
        {
            bool enclosed=variant=="Enclosed";float w=enclosed?1.65f:.95f,d=enclosed?.82f:.6f,h=enclosed?1.08f:.75f;
            Box(V(0,.105f,0),V(w,.13f,d),Steel);
            foreach(float x in new[]{-w*.4f,w*.4f})foreach(float z in new[]{-d*.35f,d*.35f})Foot(V(x,0,z),.15f,.16f);
            if(enclosed)
            {
                Box(V(0,.61f,0),V(w-.06f,.9f,d-.04f),Olive);
                foreach(float x in new[]{-w*.25f,w*.25f})
                {
                    Box(V(x,.6f,-d/2-.004f),V(w*.44f,.72f,.028f),Olive,false);
                    Handle(V(x,.68f,-d/2-.038f),.14f,.065f,Steel);
                    foreach(float y in new[]{.33f,.84f})Box(V(x-w*.2f,y,-d/2-.035f),V(.035f,.11f,.025f),Silver,false);
                }
                foreach(float x in new[]{-w/2,w/2})for(int k=0;k<7;k++)Box(V(x,.35f+k*.075f,0),V(.035f,.028f,.46f),Steel,false);
                using(g.Transform(V(-.42f,.91f,-d/2-.035f)))Sockets(Vector3.zero,3);
                Handle(V(0,1.07f,0),.35f,.12f,Steel);
                g.Cylinder(V(.48f,1.065f,0),.065f,.04f,Steel,12,-1,false);
            }
            else
            {
                foreach(float x in new[]{-w/2,w/2})
                {
                    Cable(.025f,Steel,V(x,.16f,-d/2),V(x,h-.06f,-d/2),V(x,h,.0f),V(x,h-.06f,d/2),V(x,.16f,d/2));
                    Rod(V(x,h-.09f,-d/2),V(x,h-.09f,d/2),.035f,Black);
                }
                foreach(float z in new[]{-d/2,d/2})Rod(V(-w/2,h-.1f,z),V(w/2,h-.1f,z),.022f,Steel);
                Box(V(.04f,.64f,0),V(.65f,.14f,.43f),Olive,false);
                g.Cylinder(V(.19f,.712f,0),.045f,.025f,Dark,12,-1,false);
                Rod(V(-.32f,.35f,0),V(.16f,.35f,0),.16f,Silver,false,16);
                Box(V(.2f,.35f,0),V(.24f,.3f,.3f),Steel);
                for(int k=0;k<6;k++)Box(V(.2f,.25f+k*.041f,0),V(.3f,.018f,.34f),Silver,false);
                Sockets(V(-.18f,.39f,-.3f),3);
                Box(V(.3f,.55f,.22f),V(.18f,.15f,.13f),Steel,false);
                Cable(.012f,Black,V(.2f,.56f,-.13f),V(.36f,.48f,-.18f),V(.36f,.28f,-.2f),V(.12f,.27f,-.17f));
            }
            // Exhaust has a genuine inner wall and rim, with a bracket to the enclosure/engine.
            Pipe(V(w*.32f,h*.73f,d*.3f),V(w*.32f,h*.73f,d*.55f),.035f,.009f,Steel);
            Box(V(w*.32f,h*.73f,d*.29f),V(.1f,.12f,.035f),Silver,false);
            g.CollisionBox(V(0,h/2,0),V(w,h,d));
        }
        static void LampHead(Vector3 p,float yaw=0)
        {
            using(g.Transform(p,V(18,yaw,0)))
            {
                // Closed rear, physical sidewalls and a recessed reflector tray.
                Box(V(0,0,.07f),V(.43f,.32f,.06f),Dark,false);
                foreach(float x in new[]{-.21f,.21f})Box(V(x,0,0),V(.025f,.34f,.14f),Dark,false);
                foreach(float y in new[]{-.16f,.16f})Box(V(0,y,0),V(.44f,.025f,.14f),Dark,false);
                Box(V(0,0,.033f),V(.38f,.27f,.018f),Silver,false);
                for(int k=0;k<4;k++)Box(V((k-1.5f)*.079f,0,.019f),V(.052f,.21f,.014f),"Emissive_WarmWhite",false);
                for(int k=0;k<5;k++)Box(V(0,(k-2)*.05f,.116f),V(.38f,.015f,.04f),Steel,false);
                foreach(float x in new[]{-.25f,.25f})
                {Box(V(x,-.11f,.06f),V(.035f,.25f,.07f),Silver,false);Bolt(V(x,0,.055f),Vector3.right,.026f);}
                Box(V(0,-.23f,.06f),V(.53f,.04f,.07f),Silver,false);
                Cable(.009f,Black,V(.1f,0,.13f),V(.18f,-.2f,.14f),V(0,-.28f,.08f));
            }
        }
        static void LightStand(string variant)
        {
            bool tower=variant=="Tower";float h=tower?4.5f:2.6f;
            using(g.Group("Stand",Vector3.zero))
            {
                int legs=tower?4:3;float radius=tower?.95f:.65f;
                for(int k=0;k<legs;k++)
                {
                    float a=k*2*Mathf.PI/legs;Vector3 end=V(Mathf.Cos(a)*radius,.07f,Mathf.Sin(a)*radius);
                    Vector3 hub=V(0,tower?.28f:.65f,0);
                    Rod(hub,end,.034f,Steel);Foot(end-V(0,.07f,0),.19f,.19f);
                    if(!tower)Rod(V(0,1,0),Vector3.Lerp(hub,end,.66f),.017f,Silver);
                    else Bolt(end+V(0,.027f,0),Vector3.up,.02f);
                }
                Rod(V(0,.18f,0),V(0,h*.53f,0),.055f,Dark,true,16);
                Rod(V(0,h*.5f,0),V(0,h,0),.036f,Silver,true,12);
                foreach(float y in new[]{h*.5f,h*.72f}){g.Cylinder(V(0,y,0),.065f,.07f,Dark,12,-1,false);Rod(V(0,y+.03f,0),V(.13f,y+.03f,0),.013f,Steel);}
                if(tower)
                {
                    Box(V(0,.48f,.15f),V(.55f,.53f,.42f),Olive);
                    Sockets(V(0,.53f,-.08f),2);Handle(V(0,.75f,.15f),.3f,.12f,Steel);
                    Rod(V(.14f,1,0),V(.25f,1,0),.075f,Steel,false,12);
                    Cable(.013f,Silver,V(.26f,1,0),V(.26f,1,-.16f),V(.32f,1,-.16f));
                }
                g.Beam(V(-.57f,h,0),V(.57f,h,0),.06f,Silver,false);
                Cable(.012f,Black,V(.1f,.15f,.08f),V(.075f,h*.5f,.07f),V(.055f,h-.04f,.06f));
                Box(V(.055f,h-.04f,.06f),V(.13f,.085f,.09f),Dark,false);
            }
            using(g.Group("Lights",V(0,h,0)))
            {
                void Head(Vector3 p,float yaw)
                {
                    LampHead(p,yaw);
                    Vector3 feed=p+Quaternion.Euler(18,yaw,0)*V(0,-.28f,.08f);
                    Cable(.009f,Black,V(.055f,h-.04f,.06f),V(p.x,h-.04f,.06f),feed);
                }
                foreach(float x in new[]{-.35f,.35f}){Rod(V(x,h,0),V(x,h+.16f,.06f),.023f,Silver);Head(V(x,h+.38f,0),x<0?-10:10);}
                if(tower)foreach(float x in new[]{-.35f,.35f})
                {Rod(V(x,h-.02f,0),V(x,h+.16f,.3f),.023f,Silver);Head(V(x,h+.38f,.38f),x<0?170:190);}
            }
            g.CollisionBox(V(0,h/2,0),V(.14f,h,.14f));
        }
        static void Power(string variant)
        {
            if(variant=="CableStraight"||variant=="CableCorner")
            {
                if(variant=="CableStraight")Cable(.018f,Black,V(0,.02f,-1),V(.045f,.02f,-.5f),V(-.04f,.02f,.5f),V(0,.02f,1));
                else Cable(.018f,Black,V(0,.02f,-1),V(0,.02f,-.2f),V(.06f,.02f,-.06f),V(.2f,.02f,0),V(1,.02f,0));
                return;
            }
            if(variant=="CableRamp")
            {
                g.Prism(new[]{new Vector2(-.5f,-.25f),new Vector2(.5f,-.25f),new Vector2(.5f,.25f),new Vector2(-.5f,.25f)},0,.065f,Black);
                Box(V(0,.072f,0),V(.94f,.025f,.2f),Yellow,false);
                for(int k=0;k<7;k++)Box(V(-.39f+k*.13f,.089f,0),V(.03f,.009f,.18f),Black,false);
                return;
            }
            Box(V(0,.45f,0),V(.55f,.65f,.32f),Olive);Sockets(V(0,.55f,-.178f),4);
            Box(V(0,.3f,-.18f),V(.3f,.1f,.03f),Dark,false);
            foreach(float x in new[]{-.2f,.2f}){Foot(V(x,0,0),.12f,.42f);Rod(V(x,.05f,0),V(x,.15f,0),.025f,Silver);}
            Handle(V(0,.78f,0),.3f,.14f,Steel);
            foreach(float x in new[]{-.245f,.245f})foreach(float y in new[]{.2f,.72f})Bolt(V(x,y,-.17f),Vector3.back);
        }
        static void Tap(Vector3 p)
        {
            Pipe(p,p+V(0,0,-.12f),.023f,.006f,Silver,24);
            Pipe(p+V(0,.005f,-.105f),p+V(0,-.065f,-.105f),.025f,.006f,Silver,24);
            Rod(p+V(0,.02f,-.04f),p+V(0,.065f,-.04f),.012f,Silver,false,8);
            Rod(p+V(-.05f,.065f,-.04f),p+V(.05f,.065f,-.04f),.01f,Blue,false,6);
        }
        static void Water(string variant)
        {
            if(variant=="Tank")
            {
                PalletBase();Box(V(0,.72f,0),V(1.03f,1.04f,.87f),White);
                foreach(float y in new[]{.24f,.55f,.88f,1.23f})
                {foreach(float z in new[]{-.46f,.46f})Rod(V(-.55f,y,z),V(.55f,y,z),.016f,Silver);foreach(float x in new[]{-.55f,.55f})Rod(V(x,y,-.46f),V(x,y,.46f),.016f,Silver);}
                foreach(float x in new[]{-.55f,-.28f,0,.28f,.55f})foreach(float z in new[]{-.46f,.46f})Rod(V(x,.2f,z),V(x,1.26f,z),.016f,Silver);
                foreach(float x in new[]{-.55f,.55f})foreach(float z in new[]{-.23f,0,.23f})Rod(V(x,.2f,z),V(x,1.26f,z),.016f,Silver);
                g.Cylinder(V(0,1.24f,0),.095f,.045f,Dark,16,-1,false);Tap(V(0,.35f,-.47f));
                Box(V(.25f,.8f,-.485f),V(.23f,.28f,.016f),Blue,false);
            }
            else
            {
                float baseY=variant=="BarrelStand"?.48f:0;
                if(variant=="BarrelStand")foreach(float x in new[]{-.22f,.22f})foreach(float z in new[]{-.22f,.22f})
                {Foot(V(x,0,z),.1f,.1f);Rod(V(x,.05f,z),V(x,.48f,z),.023f,Silver);}
                if(variant=="BarrelStand")Box(V(0,.47f,0),V(.55f,.04f,.55f),Steel);
                g.Cylinder(V(0,baseY,0),.29f,.62f,Blue,16,-1,true);
                foreach(float y in new[]{.08f,.5f})g.Cylinder(V(0,baseY+y,0),.299f,.035f,Blue,16,-1,false);
                g.Cylinder(V(0,baseY+.62f,0),.29f,.035f,Dark,16,-1,false);
                g.Cylinder(V(.1f,baseY+.656f,0),.035f,.02f,White,12,-1,false);
                Tap(V(0,baseY+.13f,-.29f));
            }
        }
        static void Jerrycan(Vector3 p)
        {
            using(g.Transform(p))
            {
                Box(V(0,.25f,0),V(.35f,.5f,.19f),Olive);
                Box(V(0,.515f,0),V(.29f,.06f,.17f),Olive,false);
                foreach(float z in new[]{-.055f,0,.055f})Handle(V(-.05f,.54f,z),.18f,.09f,Olive);
                g.Cylinder(V(.115f,.55f,0),.044f,.025f,Steel,12,-1,false);
                foreach(float z in new[]{-.1f,.1f})
                {g.Beam(V(-.13f,.1f,z),V(.13f,.4f,z),.025f,Olive,false);g.Beam(V(-.13f,.4f,z),V(.13f,.1f,z),.025f,Olive,false);}
            }
        }
        static void Fuel(string variant)
        {
            if(variant=="Jerrycan"){Jerrycan(Vector3.zero);return;}
            if(variant=="Group")
            {PalletBase();foreach(float x in new[]{-.28f,.15f})foreach(float z in new[]{-.24f,.13f})Jerrycan(V(x,.19f,z));return;}
            g.Cylinder(Vector3.zero,.3f,.88f,Olive,16,-1,true);
            foreach(float y in new[]{.015f,.28f,.6f,.85f})g.Cylinder(V(0,y,0),.311f,.025f,Steel,16,-1,false);
            foreach(float x in new[]{-.18f,.18f})g.Cylinder(V(x,.881f,0),x<0?.045f:.025f,.025f,Steel,12,-1,false);
            Box(V(0,.44f,-.301f),V(.17f,.2f,.015f),Yellow,false);
        }
        static void Basin(Vector3 p,float w=.48f,float d=.38f)
        {
            using(g.Transform(p))
            {
                Box(V(0,-.16f,0),V(w*.7f,.025f,d*.65f),Silver,false);
                foreach(float x in new[]{-w/2,w/2})Plate(new[]{V(x,0,-d/2),V(x,0,d/2),V(x*.7f,-.16f,d*.325f),V(x*.7f,-.16f,-d*.325f)},.018f,Silver);
                foreach(float z in new[]{-d/2,d/2})Plate(new[]{V(-w/2,0,z),V(w/2,0,z),V(w*.35f,-.16f,z*.65f),V(-w*.35f,-.16f,z*.65f)},.018f,Silver);
                foreach(float x in new[]{-w/2,w/2})Box(V(x,.005f,0),V(.035f,.025f,d+.03f),Silver,false);
                foreach(float z in new[]{-d/2,d/2})Box(V(0,.005f,z),V(w,.025f,.035f),Silver,false);
                Pipe(V(0,-.167f,0),V(0,-.2f,0),.027f,.007f,Steel,24);
            }
        }
        static void Sink(string variant)
        {
            int count=variant=="Double"?2:1;float w=count*.64f;
            foreach(float x in new[]{-w/2+.05f,w/2-.05f})foreach(float z in new[]{-.24f,.24f})
            {Foot(V(x,0,z));Rod(V(x,.05f,z),V(x,.9f,z),.025f,Silver);}
            foreach(float z in new[]{-.24f,.24f})Rod(V(-w/2,.86f,z),V(w/2,.86f,z),.025f,Silver);
            for(int k=0;k<count;k++)
            {
                float x=(k-(count-1)*.5f)*.64f;Basin(V(x,.92f,0));
                Rod(V(x,.78f,.2f),V(x,1.12f,.2f),.023f,Silver);Tap(V(x,1.12f,.2f));
                Cable(.017f,Black,V(x,.72f,0),V(x,.6f,0),V(x,.44f,-.08f));
                g.Cylinder(V(x,.025f,-.04f),.16f,.39f,White,12,-1,true);
                g.Cylinder(V(x,.415f,-.04f),.16f,.025f,Dark,12,-1,false);
                g.CollisionBox(V(x,.82f,0),V(.53f,.21f,.43f));
            }
            Box(V(0,.34f,.2f),V(w-.12f,.05f,.1f),Dark);
        }
        static void Toilet(string variant)
        {
            Box(V(0,.065f,0),V(1.22f,.13f,1.22f),Dark);
            using(g.Group("Walls",Vector3.zero))
            {
                foreach(float x in new[]{-.58f,.58f})
                {
                    Box(V(x,1.16f,0),V(.055f,2.08f,1.16f),Blue);
                    for(int k=0;k<5;k++)Box(V(x+Mathf.Sign(x)*.03f,1.12f,-.43f+k*.215f),V(.027f,1.7f,.04f),Blue,false);
                }
                Box(V(0,1.16f,.58f),V(1.16f,2.08f,.055f),Blue);
                foreach(float x in new[]{-.59f,.59f})foreach(float z in new[]{-.5f,.5f})
                {
                    Box(V(x,1.16f,z),V(.04f,2.06f,.055f),Blue,false);
                    foreach(float y in new[]{.23f,2.1f})Bolt(V(x+Mathf.Sign(x)*.025f,y,z),Vector3.right*Mathf.Sign(x),.012f);
                }
                foreach(float x in new[]{-.53f,.53f})Box(V(x,1.17f,-.58f),V(.12f,2.1f,.06f),White);
                Box(V(0,2.16f,-.58f),V(1.16f,.1f,.065f),White);
            }
            using(g.Group("Interior",Vector3.zero))
            {
                Box(V(0,.35f,.29f),V(.86f,.44f,.48f),White);
                Pipe(V(0,.58f,.2f),V(0,.61f,.2f),.2f,.045f,Dark,32);
                g.Cylinder(V(0,.576f,.2f),.154f,.008f,Steel,16,-1,false);
                Pipe(V(.44f,.58f,.44f),V(.44f,2.3f,.44f),.043f,.01f,Dark,24);
                Rod(V(-.48f,.89f,.13f),V(-.37f,.89f,.13f),.025f,Silver);
                Rod(V(-.44f,.89f,.05f),V(-.44f,.89f,.22f),.065f,Ivory,false,12);
            }
            Vector3 pivot=V(-.47f,.13f,-.615f);
            using(g.Group("Door",pivot))using(g.Transform(pivot,V(0,variant=="Open"?105:0,0)))using(g.Transform(-pivot))
            {
                Box(V(0,1.14f,-.615f),V(.93f,2.01f,.055f),Blue);
                Box(V(.31f,1.14f,-.66f),V(.1f,.16f,.035f),White,false);Handle(V(.29f,1.1f,-.69f),.07f,.1f,Silver);
                for(int k=0;k<5;k++)Box(V(0,1.81f+k*.047f,-.648f),V(.55f,.018f,.025f),Dark,false);
                foreach(float y in new[]{.43f,1.83f})Rod(V(-.48f,y,-.62f),V(-.48f,y+.13f,-.62f),.025f,Silver);
                Badge(V(0,1.48f,-.65f),.4f,"WC");
            }
            using(g.Group("Roof",V(0,2.24f,0)))Box(V(0,2.24f,0),V(1.26f,.12f,1.26f),White);
        }
        static void Litter(string variant)
        {
            if(variant=="Bag")
            {
                g.Sphere(V(0,.22f,0),V(.62f,.44f,.35f),Navy,0,true,10,5);
                Straps(V(0,.22f,0),.58f,.4f,.34f,"Webbing_Sand");Handle(V(0,.42f,0),.17f,.1f,"Webbing_Sand");
                Box(V(0,.25f,-.175f),V(.29f,.19f,.035f),Navy,false);
            }
            else if(variant=="Bedroll")
            {
                Rod(V(-.31f,.145f,0),V(.31f,.145f,0),.145f,Grey,false,16);
                foreach(float x in new[]{-.19f,.19f})using(g.Transform(V(x,.145f,0),V(0,0,90)))Pipe(V(0,-.018f,0),V(0,.018f,0),.151f,.012f,"Webbing_Olive",24);
                g.CollisionBox(V(0,.145f,0),V(.62f,.29f,.29f));
            }
            else if(variant=="TarpFolded")
            {for(int k=0;k<4;k++)Box(V(0,.022f+k*.035f,0),V(.72f-k*.012f,.04f,.5f),Navy);Straps(V(0,.08f,0),.72f,.16f,.5f);}
            else if(variant=="WasteBag")
            {
                g.Sphere(V(0,.27f,0),V(.47f,.53f,.43f),Black,3,false,10,6);
                g.Cylinder(V(0,.49f,0),.045f,.15f,Black,8,.018f,false);
                g.Cylinder(V(0,.55f,0),.039f,.018f,"Webbing_Sand",8,-1,false);
                g.CollisionBox(V(0,.27f,0),V(.44f,.54f,.4f));
            }
            else
            {
                // An empty tipped crate: four sides and a base, with exposed board seams.
                using(g.Transform(V(0,.28f,0),V(0,0,90)))
                {
                    Box(V(0,-.2f,0),V(.56f,.04f,.46f),"Wood_Natural");
                    foreach(float x in new[]{-.26f,.26f})for(int k=0;k<3;k++)Box(V(x,-.13f+k*.13f,0),V(.04f,.12f,.46f),"Wood_Natural");
                    foreach(float z in new[]{-.21f,.21f})for(int k=0;k<3;k++)Box(V(0,-.13f+k*.13f,z),V(.48f,.12f,.04f),"Wood_Natural");
                    foreach(float x in new[]{-.21f,.21f})foreach(float z in new[]{-.18f,.18f})Box(V(x,0,z),V(.045f,.4f,.045f),"Wood_Dark",false);
                }
            }
        }
    }
}
