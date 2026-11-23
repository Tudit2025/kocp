using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        static void Wheel(Vector3 p,float r=.35f,float width=.2f)
        {
            using(g.Transform(p,P(0,0,90)))
            {
                C(0,-width/2,0,r,width,Black,16);C(0,-width/2-.006f,0,r*.62f,width+.012f,Paint,12);
                foreach(float side in new[]{-1f,1f})
                {
                    float y=side*(width/2+.012f);g.Annulus(r*.53f,r*.64f,360,y-.012f,y+.012f,Silver,16,false);
                    C(0,y-.012f,0,r*.18f,.024f,Silver,8,-1,false);
                    for(int k=0;k<6;k++){float a=k*Mathf.PI/3;E(P(Mathf.Cos(a)*r*.16f,y,Mathf.Sin(a)*r*.16f),P(Mathf.Cos(a+.18f)*r*.56f,y,Mathf.Sin(a+.18f)*r*.56f),Mathf.Min(.045f,r*.13f),Silver,false);}
                }
                if(width>.1f)for(int k=0;k<24;k++){float a=k*Mathf.PI/12;using(g.Transform(P(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r),P(0,-a*Mathf.Rad2Deg,0)))B(0,0,0,.015f,width*.75f,r*.16f,Black,false);}
            }
        }
        static void Ladder(float height=2,float width=.6f)
        {B(-width/2,height/2,0,.055f,height,.055f,Silver);B(width/2,height/2,0,.055f,height,.055f,Silver);for(float y=.2f;y<height;y+=.28f)B(0,y,0,width,.04f,.045f,Silver);}
        static void Tripod(float h=1.5f,string m=Paint)
        {C(0,.2f,0,.025f,h-.2f,m,8);for(int k=0;k<3;k++){float a=k*Mathf.PI*2/3;E(P(0,.4f,0),P(Mathf.Cos(a)*.4f,0,Mathf.Sin(a)*.4f),.035f,m);}}
        static void Goal(float w=4,float h=2,bool net=true,bool frame=true)
        {
            if(frame){E(P(-w/2,0,0),P(-w/2,h,0),.09f,White);E(P(w/2,0,0),P(w/2,h,0),.09f,White);E(P(-w/2,h,0),P(w/2,h,0),.09f,White);foreach(float x in new[]{-w/2,w/2}){E(P(x,0,0),P(x,0,1.1f),.07f,White);E(P(x,0,1.1f),P(x,h,0),.05f,White);}}
            if(net){using(g.Transform(P(0,0,1)))Net(w,h,.3f,"Cloth_Ivory");foreach(float x in new[]{-w/2,w/2})using(g.Transform(P(x,0,.5f),P(0,90,0)))Net(1,h,.3f,"Cloth_Ivory");for(float x=-w/2;x<=w/2;x+=.3f)E(P(x,h,0),P(x,h,1),.018f,"Cloth_Ivory",false);}
        }
        static void Hoop(bool support=true,bool board=true,bool hoop=true)
        {
            if(support){B(0,.15f,.8f,1,.3f,1,Concrete);E(P(0,.3f,.8f),P(0,3.4f,.8f),.14f,Paint);E(P(0,3.3f,.8f),P(0,3.3f,0),.12f,Paint);}
            if(board){B(0,3.45f,0,1.8f,1.05f,.08f,White);B(0,3.25f,-.055f,.6f,.04f,.02f,Red,false);B(0,3.65f,-.055f,.6f,.04f,.02f,Red,false);foreach(float x in new[]{-.3f,.3f})B(x,3.45f,-.055f,.04f,.44f,.02f,Red,false);}
            if(hoop){g.Torus(P(0,3.05f,-.34f),.23f,.025f,Red);E(P(0,3.05f,-.08f),P(0,3.05f,-.18f),.035f,Red);for(int k=0;k<8;k++){float a=k*Mathf.PI/4;E(P(Mathf.Cos(a)*.23f,3.03f,-.34f+Mathf.Sin(a)*.23f),P(Mathf.Cos(a)*.16f,2.65f,-.34f+Mathf.Sin(a)*.16f),.015f,"Cloth_Ivory",false);}}
        }
        static void CourtLines(float w,float d)
        {foreach(float x in new[]{-w/2,w/2})B(x,.012f,0,.06f,.015f,d,White,false);foreach(float z in new[]{-d/2,0,d/2})B(0,.012f,z,w,.015f,.06f,White,false);}
        static void CourtDetails(int type,float w,float d)
        {
            if(type==0)foreach(float side in new[]{-1f,1f})using(g.Transform(P(0,0,side*d/2),P(0,side>0?180:0,0)))
            {
                B(0,.025f,5.6f,4.9f,.012f,.06f,White,false);
                using(g.Transform(P(0,0,5.6f)))g.Annulus(1.77f,1.83f,180,.02f,.032f,White,18,false);
                using(g.Transform(P(0,0,1.2f)))g.Annulus(6.7f,6.76f,180,.02f,.032f,White,32,false);
                foreach(float x in new[]{-6.73f,6.73f})B(x,.025f,.6f,.06f,.012f,1.2f,White,false);
            }
            else if(type==1)foreach(float side in new[]{-1f,1f})B(0,.026f,side*3.2f,.06f,.014f,6.4f,White,false);
            else foreach(float side in new[]{-1f,1f})
            {
                foreach(float x in new[]{-5f,5f})B(x,.025f,side*(d/2-2.5f),.06f,.014f,5,White,false);
                B(0,.025f,side*(d/2-5),10,.014f,.06f,White,false);
                C(0,.025f,side*(d/2-3.5f),.07f,.014f,White,8,-1,false);
            }
        }
        static void Bleachers(int rows=3,bool curved=false)
        {for(int k=0;k<rows;k++){float h=.45f+k*.42f,z=k*.75f;B(0,h-.08f,z,4,.12f,.65f,Paint);for(int j=0;j<5;j++)using(g.Transform(P((j-2)*.75f,h-.05f,z+(curved?.1f*(j-2)*(j-2):0)))){B(0,.05f,0,.65f,.1f,.45f,Blue);B(0,.28f,.2f,.65f,.45f,.06f,Blue);}foreach(float x in new[]{-1.7f,1.7f})B(x,h/2,z,.08f,h,.08f,Steel);}}
        static void Swing(int seats=2,bool frame=true,bool chains=true,bool seat=true)
        {
            float w=seats==1?1.8f:3.2f,h=2.5f;
            if(frame){foreach(float x in new[]{-w/2,w/2}){E(P(x,0,-.8f),P(x,h,0),.09f,Blue);E(P(x,0,.8f),P(x,h,0),.09f,Blue);}E(P(-w/2,h,0),P(w/2,h,0),.1f,Red);}
            for(int n=0;n<seats;n++){float x=(n-(seats-1)/2f)*1.3f;if(chains){E(P(x-.24f,.5f,0),P(x-.24f,h,0),.018f,Silver,false);E(P(x+.24f,.5f,0),P(x+.24f,h,0),.018f,Silver,false);}if(seat)B(x,.5f,0,.6f,.07f,.3f,Black);}
        }
        static void Slide(bool curved=false,bool platform=true)
        {
            float height=1.8f;
            if(platform){using(g.Transform(P(0,0,1.5f)))Legs(.8f,.8f,height,Blue,.07f);B(0,height,1.5f,1,.1f,1,Yellow);using(g.Transform(P(0,0,2)))Ladder(height,.7f);}
            int segments=curved?24:16;
            Vector3 Center(float t)=>P(curved?Mathf.Sin(t*Mathf.PI)*.6f:0,.12f+(height-.12f)*(1-t*t*(3-2*t)),1.1f-3*t);
            var section=new[]{new Vector2(-.44f,.2f),new Vector2(-.38f,.2f),new Vector2(-.38f,.02f),new Vector2(.38f,.02f),new Vector2(.38f,.2f),new Vector2(.44f,.2f),new Vector2(.44f,-.045f),new Vector2(-.44f,-.045f)};
            var rows=new Vector3[segments+1][];var directions=new Vector3[segments+1];
            for(int k=0;k<=segments;k++)
            {
                float t=k/(float)segments;Vector3 center=Center(t),forward=(Center(Mathf.Min(1,t+.002f))-Center(Mathf.Max(0,t-.002f))).normalized;
                Vector3 right=Vector3.Cross(forward,Vector3.up).normalized,up=Vector3.Cross(right,forward).normalized;directions[k]=forward;rows[k]=new Vector3[section.Length];
                for(int j=0;j<section.Length;j++)rows[k][j]=center+right*section[j].x+up*section[j].y;
            }
            for(int k=0;k<segments;k++)for(int j=0;j<section.Length;j++)
            {int next=(j+1)%section.Length;g.Raw(new[]{rows[k][j],rows[k][next],rows[k+1][next],rows[k+1][j]},new[]{0,1,2,0,2,3},j==2||j==6?Yellow:Red);}
            foreach(int k in new[]{0,segments})foreach(int[] quad in new[]{new[]{0,1,2,7},new[]{3,4,5,6},new[]{2,3,6,7}})
            {
                Vector3[] cap={rows[k][quad[0]],rows[k][quad[1]],rows[k][quad[2]],rows[k][quad[3]]};Vector3 expected=directions[k]*(k==0?-1:1);
                if(Vector3.Dot(Vector3.Cross(cap[1]-cap[0],cap[2]-cap[0]),expected)<0)System.Array.Reverse(cap);
                g.Raw(cap,new[]{0,1,2,0,2,3},quad[0]==2?Yellow:Red);
            }
            if(platform)foreach(float x in new[]{-.43f,.43f})Handrail(P(x,height,1.12f),P(x,height,1.92f),.55f,Blue);
            Vector3 mid=Center(.5f);foreach(float x in new[]{-.3f,.3f})B(mid.x+x,mid.y/2-.025f,mid.z,.06f,mid.y-.05f,.06f,Blue);
            B(0,.08f,-2.05f,.88f,.1f,.35f,Yellow);
        }
        static void Speaker(float w=.55f,float h=1,string material=Paint)
        {B(0,h/2,0,w,h,.4f,material);foreach(float y in new[]{h*.3f,h*.72f})using(g.Transform(P(0,y,-.21f),P(90,0,0))){C(0,0,0,w*.33f,.015f,Black,12);g.Annulus(w*.32f,w*.36f,360,0,.025f,Silver,12);}}
        static void Spotlight()
        {B(0,.05f,0,.4f,.1f,.3f,Paint);B(-.2f,.25f,0,.04f,.4f,.04f,Paint);B(.2f,.25f,0,.04f,.4f,.04f,Paint);using(g.Transform(P(0,.35f,0),P(45,0,0))){C(0,-.2f,0,.17f,.4f,Paint,10);C(0,.2f,0,.14f,.02f,Light,10,-1,false);}}
        static void Vehicle(int type)
        {
            float w=type==4?1.5f:1.8f,d=type==0?4.1f:type==1?4.5f:type==2?4.8f:type==3?4.8f:3.2f,h=type==2?2:type==1?1.8f:1.45f;
            string m=type==4?"PaintedMetal_Olive":type==1?Paint:type==2?"Polymer_Ivory":type==3?Blue:Red;
            B(0,.52f,0,w,.4f,d,m);B(0,.35f,0,w*.8f,.12f,d*.85f,Steel);
            // Bevelled beltline and a tapered cabin replace the original rectangular silhouette.
            B(0,.75f,0,w*.97f,.18f,d*.94f,m);
            if(type==2){B(0,1.25f,.4f,w*.95f,1.3f,d*.75f,m);B(0,1.6f,-d*.3f,w*.8f,.55f,.04f,Glass);B(0,h+.02f,.4f,w,.08f,d*.75f,m);}
            else
            {
                float cabinZ=type>=3?-.45f:0,cabinD=type>=3?1.15f:2,roofDepth=cabinD*.65f;
                Vector3[] shell={P(-w*.43f,.82f,cabinZ-cabinD/2),P(w*.43f,.82f,cabinZ-cabinD/2),P(w*.35f,h,cabinZ-roofDepth/2),P(-w*.35f,h,cabinZ-roofDepth/2),P(-w*.43f,.82f,cabinZ+cabinD/2),P(w*.43f,.82f,cabinZ+cabinD/2),P(w*.35f,h,cabinZ+roofDepth/2),P(-w*.35f,h,cabinZ+roofDepth/2)};
                g.Raw(shell,new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5},Glass);
                B(0,h+.02f,cabinZ,w*.74f,.1f,roofDepth+.12f,m);
                for(int side=0;side<2;side++){int f=side==0?0:1,b=side==0?4:5;E(shell[f],shell[f+2+(side==0?1:-1)],.055f,m);E(shell[b],shell[b+2+(side==0?1:-1)],.055f,m);E(P(side==0?-w*.43f:w*.43f,.82f,cabinZ+.14f),P(side==0?-w*.35f:w*.35f,h,cabinZ+.14f),.055f,m);}
                foreach(float z in new[]{cabinZ-cabinD/2,cabinZ+cabinD/2})E(P(-w*.43f,.82f,z),P(w*.43f,.82f,z),.05f,Black,false);
                if(type>=3){B(-w/2+.05f,.9f,1.1f,.1f,.5f,1.5f,m);B(w/2-.05f,.9f,1.1f,.1f,.5f,1.5f,m);B(0,.9f,1.85f,w,.5f,.1f,m);B(0,.8f,1.1f,w-.15f,.08f,1.5f,Black);}
            }
            foreach(float x in new[]{-w/2,w/2})foreach(float z in new[]{-d*.32f,d*.32f})Wheel(P(x,.38f,z),.37f,.22f);
            foreach(float z in new[]{-d/2-.03f,d/2+.03f}){B(0,.42f,z,w,.12f,.12f,Paint);foreach(float x in new[]{-w*.35f,w*.35f})B(x,.66f,z,.27f,.14f,.06f,z<0?Light:Red,false);B(0,.6f,z,.42f,.12f,.025f,White,false);}
            foreach(float x in new[]{-w*.55f,w*.55f})B(x,1.15f,-.7f,.14f,.12f,.2f,m);
            foreach(float side in new[]{-1f,1f})
            {
                foreach(float z in new[]{-d*.32f,d*.32f})using(g.Transform(P(side*(w/2+.015f),.38f,z),P(0,0,90)))using(g.Transform(Vector3.zero,P(0,90,0)))g.Annulus(.38f,.44f,180,-.045f,.045f,m,16,false);
                E(P(side*w*.5f,.43f,-d*.2f),P(side*w*.5f,.43f,d*.2f),.055f,Steel,false);
                foreach(float z in type>=3?new[]{-.3f}:new[]{-.55f,.55f}){B(side*w*.497f,.76f,z,.025f,.045f,.2f,Silver,false);E(P(side*w*.495f,.45f,z+.35f),P(side*w*.495f,.82f,z+.35f),.014f,Paint,false);}
                B(side*w*.56f,1.15f,-.71f,.045f,.09f,.15f,Silver,false);
                E(P(side*w*.38f,1.1f,-.7f),P(side*w*.54f,1.15f,-.7f),.045f,Paint,false);
            }
            B(0,.58f,-d/2-.095f,w*.45f,.18f,.035f,Black,false);
            for(int k=0;k<7;k++)B(-w*.19f+k*w*.063f,.58f,-d/2-.118f,.024f,.14f,.012f,Silver,false);
            B(0,.37f,-d/2-.135f,.42f,.1f,.02f,White,false);
            foreach(float x in new[]{-.32f,.32f}){E(P(x,.87f,-.88f),P(x+.15f,1.01f,-.75f),.016f,Black,false);B(x,.3f,d/2,.12f,.08f,.2f,Steel,false);}
        }
        static void Bicycle(bool motor=false)
        {
            float r=motor?.32f:.34f;foreach(float z in new[]{-.65f,.65f}){Wheel(P(0,r,z),r,motor?.18f:.045f);if(!motor)for(int k=0;k<8;k++){float a=k*Mathf.PI/4;E(P(.03f,r,z),P(.03f,r+Mathf.Cos(a)*r,z+Mathf.Sin(a)*r),.008f,Silver,false);}}
            E(P(0,r,-.65f),P(0,.9f,-.45f),.045f,Silver);E(P(0,.9f,-.45f),P(0,1.1f,-.5f),.035f,Silver);E(P(-.32f,1.1f,-.5f),P(.32f,1.1f,-.5f),.035f,Paint);
            E(P(0,r,.65f),P(0,.85f,.2f),.045f,Blue);E(P(0,.85f,.2f),P(0,r,0),.045f,Blue);E(P(0,r,0),P(0,r,.65f),.045f,Blue);E(P(0,.85f,.2f),P(0,.85f,-.45f),.045f,Blue);E(P(0,r,0),P(0,.85f,-.45f),.045f,Blue);B(0,.94f,.2f,.26f,.07f,.35f,Black);
            if(motor){S(0,.65f,-.1f,.45f,.4f,.7f,Red);B(0,.43f,.05f,.35f,.3f,.4f,Steel);B(0,.93f,.4f,.4f,.15f,.6f,Black);B(0,.9f,-.65f,.25f,.2f,.12f,Light,false);}
        }
        static void Radio()
        {B(0,.3f,0,.65f,.6f,.3f,"PaintedMetal_Olive");for(int k=0;k<6;k++)B(-.13f,.15f+k*.055f,-.16f,.25f,.018f,.02f,Black,false);B(.17f,.38f,-.16f,.2f,.13f,.03f,Glass,false);for(int k=0;k<3;k++)S(.1f+k*.07f,.2f,-.17f,.05f,.05f,.04f,Silver,0,false);E(P(-.25f,.6f,0),P(-.35f,1.6f,0),.018f,Silver,false);B(0,.68f,0,.3f,.035f,.035f,Black);B(-.15f,.63f,0,.035f,.12f,.035f,Black);B(.15f,.63f,0,.035f,.12f,.035f,Black);}
        static void Supply(bool lid=true,bool body=true,bool open=false)
        {
            float w=1.2f,d=.75f,h=.7f;
            if(body){Crate(w,h,d,"PaintedMetal_Olive",true);foreach(float x in new[]{-.5f,.5f})B(x,h/2,-d/2-.04f,.08f,h,.06f,Steel);B(0,.4f,-d/2-.07f,.12f,.16f,.06f,Silver);}
            if(lid)using(g.Group("Lid",P(0,h,d/2),P(open?100:0,0,0))){B(0,h+.05f,0,w+.06f,.1f,d+.06f,"PaintedMetal_Olive");B(0,h+.12f,0,.4f,.04f,.1f,Black);}
        }
        static bool BuildActivities(string id,string v,int i)
        {
            switch(id)
            {
                case "court":{float w=i==0?15:i==1?11:20,d=i==0?28:i==1?24:30;Tile(w+2,d+2,i==0?"Court_Red":"Court_Green");CourtLines(w,d);if(i==0){g.Annulus(1.75f,1.8f,360,.01f,.025f,White,24,false);foreach(float z in new[]{-d/2+1.2f,d/2-1.2f})using(g.Transform(P(0,0,z),P(0,z<0?180:0,0)))Hoop();foreach(float z in new[]{-d/2+2.8f,d/2-2.8f}){B(0,.006f,z,4.9f,.008f,5.6f,"Court_Blue",false);foreach(float x in new[]{-2.45f,2.45f})B(x,.02f,z,.06f,.015f,5.6f,White,false);}}else if(i==1){using(g.Transform(P(0,.04f,0)))Net(w,.9f,.3f,"Cloth_Ivory");foreach(float x in new[]{-w/2,w/2})C(x,0,0,.05f,1.1f,Paint);foreach(float x in new[]{-w/2+1.3f,w/2-1.3f})B(x,.02f,0,.06f,.02f,d,White,false);foreach(float z in new[]{-6.4f,6.4f})B(0,.02f,z,w-2.6f,.02f,.06f,White,false);}else{g.Annulus(2.95f,3,360,.01f,.025f,White,24,false);foreach(float z in new[]{-d/2,d/2})using(g.Transform(P(0,0,z),P(0,z<0?180:0,0)))Goal(5,2.2f);}break;}
                case "basketball":Hoop(i<2,i==0||i==2,i==0||i==3);break;
                case "tennis":if(i==0)C(0,0,0,.05f,1.1f,Paint);else if(i==1){Net(11,.9f,.25f,"Cloth_Ivory");B(0,.91f,0,11,.035f,.035f,White,false);}else{Legs(1,.9f,1.8f,Paint,.06f);B(0,1.8f,0,1.1f,.1f,1,Wood);using(g.Transform(P(0,1.8f,0)))Chair();using(g.Transform(P(0,0,-.5f)))Ladder(1.8f,.7f);}break;
                case "goal":Goal(i%2==0?5:2.5f,i%2==0?2.2f:1.5f,true,i<2);break;
                case "courtfence":if(i==3)B(0,.04f,0,4,.08f,.08f,Paint);else{Fence(4,3,"Wire",i==2);if(i==1)using(g.Transform(P(2,0,2),P(0,90,0)))Fence(4,3,"Wire");}break;
                case "seating":if(i==0)Bleachers();else Bench(false);break;
                case "floodlight":C(0,0,0,.2f,.3f,Concrete);C(0,.3f,0,.08f,5.5f,Paint);B(0,5.8f,0,i==0?.7f:2.6f,.1f,.1f,Paint);for(int k=0;k<(i==0?1:4);k++)using(g.Transform(P(i==0?0:-.9f+k*.6f,5.8f,0)))Spotlight();break;
                case "sportsequipment":if(i==0){Sign("00 00",2,.9f,true,Paint);}else if(i==1)Cabinet(1.2f,1.8f,.6f,Blue);else if(i==2){Crate(1,.7f,.65f,Paint,true);for(int k=0;k<6;k++)S((k%3-1)*.25f,.7f,k<3?-.16f:.16f,.24f,.24f,.24f,"Court_Red");foreach(float x in new[]{-.4f,.4f})foreach(float z in new[]{-.25f,.25f})Wheel(P(x,.1f,z),.1f,.04f);}else Shelf();break;
                case "playgroundfloor":if(i==0){for(int x=0;x<4;x++)for(int z=0;z<4;z++)B(x-.1f,-.04f,z-.1f,.98f,.08f,.98f,(x+z)%2==0?"Court_Red":"Court_Blue");}else if(i==1){Tile(4,4,"Soil_Sand");foreach(float x in new[]{-2f,2f})B(x,.12f,0,.2f,.24f,4.2f,Wood);foreach(float z in new[]{-2f,2f})B(0,.12f,z,4,.24f,.2f,Wood);}else B(0,.12f,0,4,.24f,.2f,Wood);break;
                case "slide":if(i<2)Slide(i==1);else if(i==2)Ladder(1.8f,.7f);else{Legs(.8f,.8f,1.8f,Blue,.07f);B(0,1.8f,0,1,.1f,1,Yellow);}break;
                case "swing":Swing(i==0?1:2,i<3,i<2||i==3,i<2||i==4);break;
                case "seesaw":B(0,.25f,0,.6f,.5f,.7f,Blue);B(0,.55f,0,3,.14f,.28f,Red,true,P(0,0,8));foreach(float x in new[]{-1.2f,1.2f}){B(x,.55f+x*.14f,0,.5f,.1f,i==0?.45f:1.1f,Yellow);E(P(x*.8f,.6f,0),P(x*.8f,.9f,0),.035f,Silver);B(x*.8f,.9f,0,.2f,.04f,.04f,Silver);}break;
                case "climbing":if(i==0){Legs(2,2,2.2f,Blue,.06f);for(int k=0;k<7;k++){B(0,2.2f,-1+k/3f,2,.04f,.04f,Red);B(0,.25f+k*.3f,-1,2,.04f,.04f,Red);}}else if(i==1){Legs(2,0,2.2f,Wood,.12f);B(0,2.2f,0,2.2f,.12f,.12f,Wood);Net(2,2.2f,.3f,"Cloth_Ivory");}else{B(0,1.2f,0,2,2.4f,.15f,Blue);for(int k=0;k<14;k++)S(Mathf.Sin(k*2)*.8f,.2f+k*.15f,-.13f,.15f,.08f,.13f,k%2==0?Yellow:Red,3);}break;
                case "playtower":if(i<2||i==5){float h=i==1?1:1.8f;Legs(1.4f,1.4f,h+1.2f,Wood,.12f);B(0,h,0,1.6f,.12f,1.6f,Wood);using(g.Group("Roof",P(0,h+1.2f,0)))g.Roof(P(0,h+1.2f,0),1.9f,1.9f,.7f,Red);using(g.Transform(P(0,0,.85f)))Ladder(h,.7f);if(i==5)using(g.Transform(P(0,0,-1.6f)))Slide(false,false);}else if(i==2){SlatFloor(3,.9f,.2f);foreach(float z in new[]{-.5f,.5f}){E(P(-1.5f,1,z),P(1.5f,1,z),.05f,Wood);for(int k=0;k<9;k++)B(-1.4f+k*.35f,.6f,z,.035f,.8f,.035f,Wood);}}else if(i==3)Ladder();else using(g.Transform(Vector3.zero,P(90,0,0)))g.Annulus(.45f,.52f,360,-1,1,Yellow,12);break;
                case "playtoy":if(i==0){C(0,0,0,.2f,.1f,Paint);for(int k=0;k<6;k++)g.Torus(P(0,.15f+k*.07f,0),.12f,.025f,Silver);S(0,.7f,0,.35f,.45f,.8f,Red);S(0,1,-.3f,.25f,.45f,.3f,Yellow);B(0,.85f,.1f,.35f,.07f,.3f,Blue);E(P(-.3f,.95f,-.2f),P(.3f,.95f,-.2f),.03f,Silver);}else{C(0,0,0,.2f,.3f,Paint);C(0,.3f,0,1.3f,.12f,Blue,16);C(0,.42f,0,.07f,.9f,Silver);for(int k=0;k<4;k++){float a=k*Mathf.PI/2;E(P(0,1,0),P(Mathf.Cos(a)*1.1f,1,Mathf.Sin(a)*1.1f),.035f,Silver);E(P(Mathf.Cos(a)*1.1f,.4f,Mathf.Sin(a)*1.1f),P(Mathf.Cos(a)*1.1f,1,Mathf.Sin(a)*1.1f),.035f,Silver);}}break;
                case "playentry":if(i==0){Post(-1.3f,0,1.6f,Blue);Post(1.3f,0,1.6f,Red);B(0,1.6f,0,2.8f,.3f,.15f,Yellow);g.Text("PLAY",P(0,1.6f,-.1f),.04f,White);}else Sign(i==1?"3-12":"SAFE",1,.6f,false,Blue);break;
                case "stage":if(i<2)B(0,.4f,0,i==0?4:2,.8f,2,DarkWood);else if(i==2)Steps(2,2,.8f,Wood,4);else g.Wedge(Vector3.zero,2,4,.8f,Wood);break;
                case "backdrop":if(i==0)B(0,1.8f,0,4,3.6f,.15f,DarkWood);else if(i==1){B(0,1.8f,0,1.3f,3.6f,.1f,"Cloth_Navy");B(0,.05f,0,1.5f,.1f,.7f,Paint);}else{B(-2,2,0,.12f,4,.12f,Silver);B(2,2,0,.12f,4,.12f,Silver);B(0,4,0,4,.12f,.12f,Silver);}break;
                case "truss":if(i==0){Legs(5,3,4,Silver,.1f);g.Roof(P(0,4,0),5.5f,3.5f,.6f,"Cloth_Ivory");}else{float len=i==1?4:3;using(g.Transform(Vector3.zero,i==1?Vector3.zero:P(0,0,90))){foreach(float x in new[]{-.15f,.15f})foreach(float z in new[]{-.15f,.15f})B(x,len/2,z,.04f,len,.04f,Silver);for(int k=0;k<(int)(len/.35f);k++){E(P(-.15f,k*.35f,-.15f),P(.15f,(k+1)*.35f,-.15f),.025f,Silver);E(P(.15f,k*.35f,.15f),P(-.15f,(k+1)*.35f,.15f),.025f,Silver);}}if(i==3){B(0,.15f,1.35f,.3f,.3f,3,Silver);}}break;
                case "audience":Bleachers(i==0?1:3,i==2);break;
                case "speaker":if(i==2)Tripod(1.7f);else using(g.Transform(Vector3.zero,i==1?P(-25,0,0):Vector3.zero))Speaker(i==1?.7f:.55f,i==1?.6f:1.1f);break;
                case "stagelight":if(i==0)Spotlight();else{Tripod(2.4f);if(i==1)using(g.Transform(P(0,2.4f,0)))Spotlight();else{B(0,2.4f,0,2,.06f,.06f,Paint);for(int k=0;k<4;k++)using(g.Transform(P(-.75f+k*.5f,2.4f,0)))Spotlight();}}break;
                case "performance":if(i==0){Tripod(1.4f);E(P(0,1.4f,0),P(0,1.6f,-.5f),.02f,Silver);E(P(0,1.6f,-.5f),P(0,1.65f,-.65f),.055f,Black);}else if(i==1){B(0,.04f,0,.8f,.08f,.6f,Wood);B(0,.6f,.1f,.7f,1.2f,.15f,Wood);B(0,1.2f,0,.85f,.08f,.65f,Wood,true,P(15,0,0));}else{Tripod(1.2f);B(0,1.3f,0,.55f,.4f,.035f,Paint,true,P(25,0,0));}break;
                case "backstage":if(i==0){Crate(1,.7f,.6f,Paint);foreach(float x in new[]{-.5f,.5f})B(x,.35f,-.32f,.05f,.7f,.04f,Silver);}else if(i==1){Table(1,.6f);B(0,.85f,0,.9f,.13f,.55f,Paint,true,P(8,0,0));for(int k=0;k<8;k++){B(-.35f+k*.1f,.93f,0,.015f,.015f,.3f,Silver,false);B(-.35f+k*.1f,.95f,Mathf.Sin(k)*.1f,.05f,.025f,.04f,White,false);}}else if(i==2){using(g.Transform(P(0,.3f,0),P(0,0,90))){C(0,-.15f,0,.3f,.04f,Blue);C(0,.15f,0,.3f,.04f,Blue);C(0,-.15f,0,.23f,.3f,Black);}Legs(.5f,.4f,.3f,Paint,.05f);}else{Fence(2,1.1f);B(-1,0,0,.1f,.05f,.7f,Paint);B(1,0,0,.1f,.05f,.7f,Paint);}break;
                case "fairway":if(i==0)Tile(4,3,"Grass_Lawn");else if(i==1)Tile(6,8,"Grass_Lawn");else if(i==2)C(0,-.08f,0,4,.08f,"Grass_Lawn",20);else if(i==3)Tile(4,4,"Grass_Forest");else g.Annulus(3.5f,4,90,-.1f,0,"Grass_Park");break;
                case "bunker":using(g.Transform(Vector3.zero,default,P(i==1?1.8f:1,1,i==1?.8f:1))){C(0,-.12f,0,i==0?1.5f:2.2f,.1f,"Soil_Sand",i==2?7:16);g.Annulus(i==0?1.5f:2.2f,i==0?1.7f:2.4f,360,-.12f,.08f,"Grass_Park",i==2?7:16);}break;
                case "golfhole":if(i<2)g.Annulus(.055f,.08f,360,-.15f,0,White,10);if(i==0||i==2)C(0,0,0,.015f,2.2f,White,8);if(i==0||i==3)B(.25f,1.9f,0,.5f,.35f,.015f,"Cloth_PlaidRedBlack",false);break;
                case "teemarker":foreach(float x in new[]{-.9f,.9f})S(x,.1f,0,.2f,.2f,.2f,new[]{Red,Yellow,Blue}[i]);break;
                case "golfsign":Sign(i==0?"HOLE 01":i==1?"150 M":"NEXT >",1.2f,.55f);break;
                case "golfequipment":if(i==0){E(P(0,.05f,0),P(0,.8f,1.4f),.035f,Wood);E(P(-.35f,.05f,0),P(.35f,.05f,0),.035f,Silver);for(int k=0;k<9;k++)E(P(-.32f+k*.08f,.05f,0),P(-.32f+k*.08f,0,-.12f),.015f,Silver);}else if(i==1){C(0,0,0,.22f,.8f,"Cloth_Navy",10);for(int k=0;k<5;k++){E(P(-.1f+k*.05f,.5f,0),P(-.1f+k*.05f,1.2f+k*.04f,0),.018f,Silver);B(-.07f+k*.05f,1.2f+k*.04f,0,.1f,.04f,.04f,Steel);}}else Shelf(1.2f,1.2f,.4f);break;
                case "golfcart":B(0,.4f,0,1.3f,.2f,2.4f,White);B(0,.75f,.5f,1.1f,.2f,.6f,Black);B(0,1,.8f,1.1f,.55f,.1f,Black);Legs(1.2f,2,1.8f,Paint,.04f);B(0,1.8f,0,1.5f,.1f,2.5f,White);foreach(float x in new[]{-.65f,.65f})foreach(float z in new[]{-.8f,.8f})Wheel(P(x,.26f,z),.26f,.16f);B(0,.65f,-.9f,1.2f,.5f,.25f,White);g.Torus(P(-.3f,1.1f,-.65f),.18f,.025f,Black,P(25,0,0));break;
                case "bay":{float w=i==1?3.5f:2.5f;Tile(w,5,"Asphalt_Dark");foreach(float x in new[]{-w/2+.05f,w/2-.05f})B(x,.01f,0,.08f,.02f,5,White,false,P(0,i==2?20:0,0));B(0,.01f,2.45f,w,.02f,.08f,White,false);if(i==1){B(0,.015f,0,1.2f,.025f,1.2f,Blue,false);g.Text("P",P(0,.04f,0),.15f,White,P(90,0,0));}break;}
                case "parkingstop":if(i==0){B(0,.12f,0,1.6f,.24f,.25f,Concrete);foreach(float x in new[]{-.45f,.45f})B(x,.245f,0,.2f,.015f,.2f,Yellow,false);}else if(i==1){C(0,0,0,.09f,.85f,Yellow,8);C(0,.6f,0,.095f,.12f,Black,8);}else{B(0,.07f,0,3,.14f,.45f,Black);for(int k=0;k<5;k++)B(-1.2f+k*.6f,.145f,0,.3f,.015f,.4f,Yellow,false);}break;
                case "parkingentry":if(i==0){Cabinet(.45f,1,.4f,Yellow);using(g.Group("BarrierArm",P(0,.9f,0))){B(1.6f,.9f,0,3.2f,.12f,.1f,White);for(int k=0;k<5;k++)B(.3f+k*.6f,.9f,-.06f,.25f,.12f,.02f,Red,false);}}else if(i<3){Cabinet(.55f,i==1?1.15f:1.6f,.35f,Blue);B(0,i==1?.9f:1.3f,-.19f,.3f,.2f,.025f,Glass,false);B(0,.7f,-.2f,.2f,.03f,.03f,Black,false);}else House(2,2,1,false);break;
                case "traffic":if(i==0){B(0,.025f,0,.4f,.05f,.4f,Black);C(0,.05f,0,.16f,.55f,Red,8,.025f);C(0,.3f,0,.1f,.1f,White,8,.08f);}else if(i==1){B(0,.3f,0,2,.6f,.5f,Red);B(0,.65f,0,1.8f,.12f,.25f,White);}else{Legs(1.7f,.5f,.9f,Paint,.06f);B(0,.8f,0,2,.35f,.08f,White);for(int k=0;k<6;k++)B(-.8f+k*.32f,.8f,-.05f,.13f,.35f,.015f,Red,false,P(0,0,20));}break;
                case "vehicle":Vehicle(i);break;
                case "twowheeler":Bicycle(i==1);break;
                case "parkingsign":Sign(new[]{"P","EXIT >","2.2 M","ONE WAY"}[i],i==0?.65f:1.4f,.7f,false,Blue);break;
                case "parkingutility":if(i==0){Cabinet(.6f,1.4f,.3f,White);B(0,1,-.17f,.35f,.25f,.03f,Glass,false);g.Torus(P(.4f,.6f,0),.25f,.025f,Black,P(90,0,0));}else if(i==1){C(0,0,0,.14f,.65f,Red,8);C(0,.65f,0,.2f,.15f,Red,8,0);E(P(-.3f,.5f,0),P(.3f,.5f,0),.15f,Red);C(0,0,0,.22f,.1f,Red,8);}else{C(0,0,0,.04f,2,Paint);using(g.Transform(P(0,2,0),P(90,0,0))){C(0,0,0,.4f,.04f,Silver,16);g.Annulus(.38f,.44f,360,0,.06f,Red,16);}}break;
                case "supply":if(i==4){B(0,.1f,0,.12f,.2f,.06f,Silver);g.Torus(P(0,.22f,0),.05f,.012f,Steel,P(90,0,0));}else Supply(i!=2,i!=3,i==1);break;
                case "radio":if(i<3){if(i==0){B(0,.06f,0,.8f,.12f,.5f,DarkWood);using(g.Transform(P(0,.12f,0)))Radio();}else if(i==1){Table(1,.65f);using(g.Transform(P(0,.8f,0)))Radio();}else Radio();}else if(i==3){Tripod(1.8f,Silver);E(P(0,1.8f,0),P(0,3.1f,0),.018f,Silver,false);E(P(-.55f,2.5f,0),P(.55f,2.5f,0),.012f,Silver,false);}else{B(0,.2f,0,.5f,.4f,.08f,"PaintedMetal_Olive");B(0,.25f,-.05f,.3f,.12f,.02f,Glass,false);for(int k=0;k<4;k++)S(-.15f+k*.1f,.1f,-.06f,.045f,.045f,.03f,Silver,0,false);}break;
                case "glowstick":if(i==2){C(0,0,0,.15f,.05f,Paint);C(0,.05f,0,.025f,.7f,Paint);}for(int k=0;k<(i==1?4:1);k++){float x=i==1?(k-1.5f)*.045f:0;C(x,i==2?.7f:.03f,0,.018f,.24f,"Emissive_Green",8,-1,false);C(x,i==2?.68f:0,0,.022f,.04f,"Polymer_Ivory",8);C(x,i==2?.94f:.27f,0,.022f,.03f,"Polymer_Ivory",8);}break;
                case "bossgate":Post(-2,0,2.6f);Post(2,0,2.6f);if(i<4)Gate(3.8f,2.4f,i%2==1,i>=2);else{B(0,2.8f,0,4.3f,.3f,.3f,Paint);using(g.Group("LiftDoor",Vector3.zero))using(g.Transform(P(0,i==5?2.6f:0,0)))B(0,1.2f,0,3.8f,2.4f,.15f,Paint);}break;
                case "lockdown":if(i==0){B(0,.35f,0,3,.7f,.6f,Concrete);for(int k=0;k<6;k++)B(-1.2f+k*.48f,.55f,-.31f,.23f,.18f,.02f,Yellow,false);}else if(i==1)Sign("LOCKED",1.3f,.6f,false,Yellow);else if(i==2){C(0,0,0,.15f,.08f,Paint,8);C(0,.08f,0,.12f,.18f,Light,8,-1,false);}else{B(0,.2f,0,1,.4f,.12f,Paint);g.Text("00:00",P(0,.2f,-.075f),.045f,Light);}break;
                case "lootstorage":if(i==0)Crate();else if(i==1)Cabinet(.75f,1.8f,.5f,"PaintedMetal_Olive");else Shelf();break;
                case "water":if(i==0){C(0,-.12f,0,3,.08f,"Soil_Earth",20);C(0,-.03f,0,2.9f,.02f,Glass,20,-1,false);}else if(i==1)g.Annulus(2.5f,3,90,-.12f,0,"Soil_Sand");else if(i==2)for(int k=0;k<8;k++){float a=k*Mathf.PI/14;S(Mathf.Cos(a)*3,.15f,Mathf.Sin(a)*3,.7f,.3f,.6f,"Stone_Rough",k+1);}else{g.Annulus(1.8f,2,360,0,.5f,Concrete,20);C(0,.1f,0,1.8f,.1f,DarkConcrete,20);C(0,.32f,0,1.75f,.02f,Glass,20,-1,false);C(0,.2f,0,.15f,1.2f,"Stone_Sculpture",10);C(0,1.3f,0,.6f,.12f,"Stone_Sculpture",16);C(0,1.42f,0,.55f,.015f,Glass,16,-1,false);}break;
                case "bridge":if(i<2){for(int k=0;k<12;k++){float z=-2.75f+k*.5f,y=.3f+Mathf.Sin((k+.5f)/12*Mathf.PI)*.45f;B(0,y,z,2,.14f,.48f,i==0?Wood:"Masonry_LightBrick");foreach(float x in new[]{-1f,1f}){if(k%2==0)B(x,y+.5f,z,.09f,1,.09f,i==0?Wood:Concrete);if(k>0)E(P(x,.3f+Mathf.Sin((k-.5f)/12*Mathf.PI)*.45f+1,z-.5f),P(x,y+1,z),.08f,i==0?Wood:Concrete);}}}else if(i==2)B(0,.3f,0,2.4f,.6f,.8f,Concrete);else Fence(3,1);break;
                case "gazebo":if(i<2){if(i==0){B(0,.15f,0,3.6f,.3f,3.6f,Wood);Legs(3,3,2.7f,Wood,.16f);using(g.Group("Roof",P(0,2.7f,0)))g.Roof(P(0,2.7f,0),4.1f,4.1f,1.1f,"Masonry_Roof");}else{C(0,0,0,2,.3f,Wood,8);for(int k=0;k<8;k++){float a=k*Mathf.PI/4;C(Mathf.Cos(a)*1.75f,.3f,Mathf.Sin(a)*1.75f,.08f,2.4f,Wood,8);}using(g.Group("Roof",P(0,2.7f,0)))C(0,2.7f,0,2.3f,1.1f,"Masonry_Roof",8,0);}}else C(0,0,0,2.3f,1.1f,"Masonry_Roof",8,0);break;
                case "servicebuilding":House(i==0?5:i==1?3:4,i==0?3:3.5f);g.Text(i==0?"WC":i==1?"KIOSK":"OFFICE",P(0,2.5f,-(i==0?1.5f:1.75f)-.12f),.06f,Paint);if(i==1){B(0,1.1f,-2,.95f,.1f,.65f,Wood);B(0,2.1f,-2,2,.12f,.8f,Blue);}break;
                case "cleaning":if(i==0){B(0,.25f,0,.65f,.1f,1.1f,Paint);C(0,.3f,-.2f,.24f,.6f,Yellow,10);B(0,.65f,.45f,.65f,.8f,.08f,Paint);foreach(float x in new[]{-.3f,.3f})foreach(float z in new[]{-.4f,.4f})Wheel(P(x,.15f,z),.14f,.06f);}else if(i<3){E(P(0,.15f,0),P(0,1.5f,0),.035f,Wood);B(0,.1f,0,i==1?.5f:.25f,.2f,.12f,i==1?"Bark_Brown":Silver);}else{S(0,.35f,0,.8f,.7f,.6f,"Polymer_Black",6);S(.5f,.2f,.1f,.6f,.4f,.5f,"Foliage_Deep",3,false);}break;
                case "camping":if(i==0){g.Roof(Vector3.zero,2.4f,2.8f,1.6f,"Cloth_Navy");E(P(-1.2f,0,-1.42f),P(0,1.6f,-1.42f),.035f,Silver);E(P(1.2f,0,-1.42f),P(0,1.6f,-1.42f),.035f,Silver);B(0,.55f,-1.42f,.5f,1.1f,.02f,"Cloth_Grey",false);}else if(i==1){Chair();}else if(i==2){Crate(.5f,.3f,.35f,Wood);g.Torus(P(0,.4f,0),.18f,.025f,Wood,P(90,0,0),180,10);}else B(0,.01f,0,1.8f,.02f,2,"Cloth_PlaidRedBlack",false);break;
                case "helicopter":if(i<2){S(0,1.25f,0,1.6f,1.6f,2.8f,"PaintedMetal_Olive");S(0,1.45f,-.85f,1.4f,1.15f,1.4f,Glass);E(P(0,1.4f,1),P(0,1.9f,4.2f),.3f,"PaintedMetal_Olive");B(0,2.2f,4,.09f,1.2f,.65f,"PaintedMetal_Olive");B(0,1.8f,3.7f,1.7f,.09f,.45f,"PaintedMetal_Olive");g.Torus(P(.18f,2.15f,4),.5f,.025f,Paint,P(0,0,90));B(.18f,2.15f,4,.05f,.9f,.08f,Paint);B(.18f,2.15f,4,.05f,.08f,.9f,Paint);}if(i==0||i==2)using(g.Group("Rotor",P(0,2.4f,0))){C(0,2,0,.07f,.6f,Steel);B(0,2.6f,0,6,.05f,.16f,Paint);B(0,2.6f,0,.16f,.05f,6,Paint);}if(i==0||i==3)foreach(float x in new[]{-.9f,.9f}){E(P(x,.15f,-1.5f),P(x,.15f,1.5f),.07f,Steel);E(P(x,.15f,-.7f),P(x*.65f,.8f,-.7f),.06f,Steel);E(P(x,.15f,.7f),P(x*.65f,.8f,.7f),.06f,Steel);}break;
                default:return false;
            }
            if(id=="court")CourtDetails(i,i==0?15:i==1?11:20,i==0?28:i==1?24:30);
            return true;
        }
    }
}
