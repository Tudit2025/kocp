using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        static ScenePropGeometry g;
        const string Wood="Wood_Natural", DarkWood="Wood_Dark", Steel="Metal_Gunmetal", Silver="Metal_Silver", Concrete="Concrete_Light", DarkConcrete="Concrete_Dark", White="Court_LineWhite", Black="Rubber_HardBlack", Red="PaintedMetal_Red", Yellow="PaintedMetal_Yellow", Blue="PaintedMetal_Blue", Paint="PaintedMetal_Charcoal", Glass="Glass_BlueGrey", Light="Emissive_WarmWhite", Leaf="Foliage_Green";
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        static void B(float x,float y,float z,float w,float h,float d,string m,bool solid=true,Vector3 e=default)=>g.Box(P(x,y,z),P(w,h,d),m,solid,e);
        static void C(float x,float y,float z,float r,float h,string m,int n=10,float top=-1,bool solid=true)=>g.Cylinder(P(x,y,z),r,h,m,n,top,solid);
        static void S(float x,float y,float z,float w,float h,float d,string m,int seed=0,bool solid=true)=>g.Sphere(P(x,y,z),P(w,h,d),m,seed,solid);
        static void E(Vector3 a,Vector3 b,float w,string m,bool solid=true)=>g.Beam(a,b,w,m,solid);
        static void Tile(float w,float d,string material)=>B(0,-.06f,0,w,.12f,d,material);
        static void SlatFloor(float width,float depth,float y,string material=Wood)
        { for(float z=-depth/2+.09f;z<depth/2;z+=.2f) B(0,y,z,width,.12f,.18f,material); }
        static void Legs(float width,float depth,float height,string material=Steel,float thickness=.09f)
        { foreach(float x in new[]{-width/2,width/2})foreach(float z in new[]{-depth/2,depth/2}) B(x,height/2,z,thickness,height,thickness,material); }
        static void Ring(float radius,float width,float y,string m,float arc=360)=>g.Annulus(radius-width/2,radius+width/2,arc,y,y+.08f,m);
        static void Steps(float width=2,float depth=2,float height=1,string m=Concrete,int count=5)
        { for(int k=0;k<count;k++)B(0,height*(k+1)/count/2,-depth/2+depth*(k+.5f)/count,width,height*(k+1)/count,depth/count,m); }
        static void Post(float x,float z,float height=1.2f,string m=Paint)
        { C(x,0,z,.09f,height,m,8);C(x,0,z,.14f,.12f,m,8);S(x,height,z,.22f,.2f,.22f,m,0,false); }
        static void Fence(float width=4,float height=1.5f,string style="Metal",bool gate=false)
        {
            string m=style=="Brick"?"Masonry_RedBrick":Paint;
            if(style=="Brick")
            { if(!gate)B(0,height/2,0,width,height,.3f,m);else{B(-width*.38f,height/2,0,width*.24f,height,.3f,m);B(width*.38f,height/2,0,width*.24f,height,.3f,m);} B(0,height+.05f,0,width+.1f,.1f,.4f,Concrete);return; }
            Post(-width/2,0,height,m);Post(width/2,0,height,m);
            if(gate) { Gate(width-.2f,height, false,false);return; }
            B(0,.2f,0,width,.06f,.06f,m);B(0,height-.12f,0,width,.06f,.06f,m);
            if(style=="Wire")
            {
                for(float x=-width/2+.15f;x<width/2;x+=.28f)E(P(x,.22f,0),P(x,height-.15f,0),.018f,Silver,false);
                for(float y=.22f;y<height-.1f;y+=.28f)E(P(-width/2,y,0),P(width/2,y,0),.018f,Silver,false);
                // A simple open mesh collider is retained on the main frame; the fine wire is decorative.
                g.CollisionBox(P(0,height/2,0),P(width,height,.04f));
            }
            else for(float x=-width/2+.22f;x<width/2;x+=.22f)B(x,height/2,0,.045f,height-.25f,.045f,m);
        }
        static void Gate(float width=2,float height=2,bool open=false,bool doubleLeaf=true)
        {
            int leaves=doubleLeaf?2:1;float leafWidth=width/leaves;
            for(int n=0;n<leaves;n++)
            {
                float hinge=n==0?-width/2:width/2,side=n==0?1:-1;
                using(g.Group("DoorLeaf_"+n,P(hinge,0,0),P(0,open?(n==0?-85:85):0,0)))
                {
                    float cx=hinge+side*leafWidth/2;
                    B(cx,.15f,0,leafWidth,.09f,.08f,Paint);B(cx,height-.1f,0,leafWidth,.09f,.08f,Paint);
                    for(int j=0;j<=Mathf.CeilToInt(leafWidth/.18f);j++)B(hinge+side*j*leafWidth/Mathf.CeilToInt(leafWidth/.18f),height/2,0,.045f,height,.045f,Paint);
                    B(cx,.8f,-.07f,.13f,.12f,.07f,Silver);
                }
            }
        }
        static void Bench(bool back=true,bool seat=true,bool legs=true,float length=1.8f)
        {
            if(legs){Legs(length-.35f,.44f,.48f,Steel,.09f);E(P(-length/2+.14f,.2f,0),P(length/2-.14f,.2f,0),.07f,Steel);}
            if(seat)for(int i=0;i<4;i++)B(0,.48f,-.24f+i*.16f,length,.07f,.135f,Wood);
            if(back){for(int i=0;i<3;i++)B(0,.72f+i*.16f,.34f,length,.13f,.06f,Wood); E(P(-length*.39f,.35f,.3f),P(-length*.39f,1.1f,.38f),.06f,Steel);E(P(length*.39f,.35f,.3f),P(length*.39f,1.1f,.38f),.06f,Steel);}
            if(legs)foreach(float x in new[]{-length/2+.175f,length/2-.175f})
            {foreach(float z in new[]{-.22f,.22f}){B(x,.025f,z,.17f,.05f,.16f,Steel);Bolt(P(x,.057f,z),.017f);}E(P(x,.18f,-.22f),P(x,.43f,.22f),.045f,Steel);}
            if(seat)foreach(float x in new[]{-length*.39f,length*.39f})for(int k=0;k<4;k++)Bolt(P(x,.52f,-.24f+k*.16f),.012f);
            if(back)foreach(float x in new[]{-length*.46f,length*.46f})
            {E(P(x,.47f,-.2f),P(x,.74f,-.15f),.045f,Steel);E(P(x,.74f,-.15f),P(x,.76f,.28f),.065f,DarkWood);for(int k=0;k<3;k++)Bolt(P(x*.85f,.72f+k*.16f,.298f),.014f,P(90,0,0));}
        }
        static void Table(float w=1.5f,float d=.85f,float h=.75f,string m=Wood)
        {
            Legs(w-.2f,d-.2f,h-.05f,Steel,.07f);
            int count=Mathf.Max(3,Mathf.RoundToInt(d/.17f));for(int k=0;k<count;k++)B(0,h,-d/2+d*(k+.5f)/count,w,.1f,d/count-.008f,m);
            foreach(float z in new[]{-d/2+.1f,d/2-.1f})B(0,h-.13f,z,w-.14f,.15f,.06f,m);
            foreach(float x in new[]{-w/2+.1f,w/2-.1f}){B(x,h-.13f,0,.06f,.15f,d-.14f,m);foreach(float z in new[]{-d/2+.1f,d/2-.1f})Bolt(P(x,h+.055f,z),.015f);}
            E(P(-w/2+.1f,.2f,0),P(w/2-.1f,.2f,0),.045f,Steel);
        }
        static void Chair()
        { Legs(.4f,.4f,.42f,Wood,.06f);for(int k=0;k<4;k++)B(0,.46f,-.19f+k*.127f,.5f,.08f,.12f,Wood);foreach(float x in new[]{-.2f,.2f}){E(P(x,.2f,-.2f),P(x,.2f,.2f),.035f,DarkWood);B(x,.72f,.22f,.055f,.65f,.055f,Wood);}for(int k=0;k<3;k++)B(0,.65f+k*.12f,.23f,.5f,.09f,.06f,Wood); }
        static void Crate(float w=1,float h=.8f,float d=.8f,string m=Wood,bool open=false)
        {
            string brace=m==Wood||m==DarkWood?DarkWood:Steel;
            B(0,.05f,0,w,.1f,d,m);B(0,h/2,-d/2,w,h,.07f,m);B(0,h/2,d/2,w,h,.07f,m);B(-w/2,h/2,0,.07f,h,d,m);B(w/2,h/2,0,.07f,h,d,m);
            if(!open)B(0,h,0,w,.08f,d,m);
            foreach(float x in new[]{-w*.38f,w*.38f}) { B(x,h/2,-d/2-.04f,.07f,h,.04f,brace);B(x,h/2,d/2+.04f,.07f,h,.04f,brace); }
            E(P(-w*.4f,.1f,-d/2-.07f),P(w*.4f,h-.1f,-d/2-.07f),.08f,brace);
            foreach(float x in new[]{-w*.38f,w*.38f})foreach(float y in new[]{.1f,h-.1f})foreach(float z in new[]{-d/2-.065f,d/2+.065f})Bolt(P(x,y,z),.018f,P(90,0,0),brace==Steel?Silver:Steel);
            foreach(float x in new[]{-w/2,w/2}){B(x,h/2,0,.09f,.13f,d*.42f,brace,false);B(x*1.015f,h/2,0,.09f,.065f,d*.26f,Black,false);}
            if(m==Wood||m==DarkWood)for(float y=.2f;y<h-.05f;y+=.19f)foreach(float z in new[]{-d/2-.036f,d/2+.036f})B(0,y,z,w,.012f,.006f,DarkWood,false);
        }
        static void Lamp(float height=3.2f,bool wall=false)
        {
            if(!wall){C(0,0,0,.13f,.28f,Paint);C(0,.25f,0,.065f,height-.4f,Paint);}
            else E(P(0,height-.3f,.2f),P(0,height-.3f,-.2f),.07f,Paint);
            C(0,height-.4f,0,.2f,.08f,Paint,8);C(0,height-.32f,0,.14f,.28f,Light,8,-1,false);C(0,height-.04f,0,.22f,.18f,Paint,8,0);
            for(int i=0;i<4;i++){float a=i*Mathf.PI/2;E(P(Mathf.Cos(a)*.15f,height-.35f,Mathf.Sin(a)*.15f),P(Mathf.Cos(a)*.15f,height-.02f,Mathf.Sin(a)*.15f),.025f,Paint,false);}
            C(0,height-.46f,0,.12f,.05f,Paint,12);C(0,height+.14f,0,.045f,.09f,Paint,10,.015f,false);
            if(!wall){C(0,.04f,0,.2f,.07f,Paint,12);C(0,.28f,0,.09f,.08f,Paint,12);foreach(float x in new[]{-.12f,.12f})foreach(float z in new[]{-.12f,.12f})Bolt(P(x,.035f,z),.018f);}
        }
        static void Sign(string text="PARK",float w=1.4f,float h=.8f,bool twoPosts=false,string m="PaintedMetal_Olive")
        {
            if(twoPosts){B(-w*.4f,.9f,0,.07f,1.8f,.07f,Paint);B(w*.4f,.9f,0,.07f,1.8f,.07f,Paint);}else B(0,.9f,0,.07f,1.8f,.07f,Paint);
            B(0,1.65f,0,w,h,.08f,m);B(0,1.65f,.045f,w+.07f,h+.07f,.03f,Paint);
            g.Text(text,P(0,1.65f,-.055f),Mathf.Min(h/7,w/(text.Length*4+2)),White);
            Frame(P(0,1.65f,-.055f),w,h,.035f,Paint);
            foreach(float x in new[]{-w*.44f,w*.44f})foreach(float y in new[]{1.65f-h*.38f,1.65f+h*.38f})Bolt(P(x,y,-.075f),.018f,P(90,0,0));
            B(0,1.45f,.08f,twoPosts?w*.8f:.18f,.08f,.08f,Steel,false);B(0,1.82f,.08f,twoPosts?w*.8f:.18f,.08f,.08f,Steel,false);
        }
        static void Planter(float w=2,float d=.8f,float h=.6f,bool round=false)
        {
            if(round){g.Annulus(w/2-.12f,w/2,360,0,h,Concrete);C(0,h-.12f,0,w/2-.1f,.04f,"Soil_Earth",16);}
            else {B(0,.04f,0,w,.08f,d,Concrete);B(-w/2+.06f,h/2,0,.12f,h,d,Concrete);B(w/2-.06f,h/2,0,.12f,h,d,Concrete);B(0,h/2,-d/2+.06f,w,h,.12f,Concrete);B(0,h/2,d/2-.06f,w,h,.12f,Concrete);B(0,h-.12f,0,w-.2f,.06f,d-.2f,"Soil_Earth");}
            for(int i=0;i<3;i++)S((i-1)*w*.22f,h+.13f,0,w*.38f,.5f,d*.65f,i==1?"Foliage_YellowGreen":Leaf,i+1,false);
        }
        static void Cabinet(float w=.9f,float h=1.4f,float d=.5f,string material=Paint)
        {
            B(0,h/2,0,w,h,d,material);B(0,h/2,-d/2-.015f,w-.07f,h-.08f,.03f,material);
            B(w*.32f,h*.55f,-d/2-.045f,.04f,.18f,.035f,Silver);
            for(int i=0;i<5;i++)B(0,.18f+i*.07f,-d/2-.035f,w*.6f,.018f,.025f,Black,false);
            Frame(P(0,h/2,-d/2-.038f),w-.06f,h-.07f,.025f,material);
            foreach(float y in new[]{h*.23f,h*.78f})B(-w*.45f,y,-d/2-.055f,.055f,.15f,.045f,Silver,false);
            B(0,h+.025f,0,w+.035f,.05f,d+.035f,material);B(0,.04f,0,w-.05f,.08f,d-.05f,Steel);
            foreach(float x in new[]{-w*.4f,w*.4f})Bolt(P(x,h-.06f,-d/2-.045f),.016f,P(90,0,0));
        }
        static void Tree(float h=4,float width=2.6f,bool tall=false,bool spreading=false)
        {
            C(0,0,0,h*.055f,h*.62f,"Bark_Brown",8,h*.025f);
            E(P(0,h*.35f,0),P(width*.3f,h*.7f,0),h*.035f,"Bark_Brown");
            E(P(0,h*.45f,0),P(-width*.28f,h*.77f,.15f),h*.025f,"Bark_Brown");
            if(tall){C(0,h*.35f,0,width*.5f,h*.65f,"Foliage_Deep",7,.08f,false);C(0,h*.57f,0,width*.4f,h*.5f,Leaf,7,0,false);}
            else{S(0,h*.76f,0,width,h*.55f,width,Leaf,3,false); if(spreading){S(-width*.4f,h*.65f,0,width*.8f,h*.4f,width*.8f,"Foliage_Deep",5,false);S(width*.4f,h*.72f,.15f,width*.8f,h*.38f,width*.8f,"Foliage_YellowGreen",7,false);}}
            for(int k=0;k<5;k++)
            {float a=k*Mathf.PI*2/5+.3f;Vector3 radial=P(Mathf.Cos(a),0,Mathf.Sin(a));E(radial*(h*.035f)+P(0,h*.13f,0),radial*(h*.18f)+P(0,.035f,0),h*.035f,"Bark_Brown");
                E(P(0,h*.43f,0),radial*width*.28f+P(0,h*(.62f+k*.025f),0),h*.025f,"Bark_Brown");
                if(!tall)S(radial.x*width*.28f,h*(.68f+k*.035f),radial.z*width*.28f,width*.57f,h*.32f,width*.57f,k%2==0?Leaf:"Foliage_Deep",k+11,false);}
        }
        static void Net(float w,float h,float spacing=.3f,string material=Steel)
        { for(float x=-w/2;x<=w/2+.01f;x+=spacing)E(P(x,0,0),P(x,h,0),.018f,material,false);for(float y=0;y<=h+.01f;y+=spacing)E(P(-w/2,y,0),P(w/2,y,0),.018f,material,false); }
        static void Arch(float inner=1.6f,float thickness=.3f,float depth=.4f,float baseHeight=1.7f,string m=Concrete)
        {
            B(-inner-thickness/2,baseHeight/2,0,thickness,baseHeight,depth,m);B(inner+thickness/2,baseHeight/2,0,thickness,baseHeight,depth,m);
            using(g.Transform(P(0,baseHeight,0),P(-90,0,0)))g.Annulus(inner,inner+thickness,180,-depth/2,depth/2,m,12);
        }
        public static void Build(ScenePropGeometry geometry,string id,string v,int i)
        {
            g=geometry;
            switch(id)
            {
                case "weedblade": ScenePropWeeds.AddSingle(g); break;
                case "weedshort": ScenePropWeeds.AddShort(g); break;
                case "ground": Tile(4,4,new[]{"Grass_Park","Soil_Earth","Soil_Gravel","Soil_Sand","Asphalt_Dark","Masonry_LightBrick"}[i]);break;
                case "path":
                    if(v=="Straight"||v=="End")Tile(2,4,"Asphalt_Light");
                    else if(v=="Corner")g.Annulus(1,3,90,-.12f,0,"Asphalt_Light",10);
                    else if(v=="TJunction")g.Prism(new[]{new Vector2(-2,-1),new Vector2(-1,-1),new Vector2(-1,-2),new Vector2(1,-2),new Vector2(1,-1),new Vector2(2,-1),new Vector2(2,1),new Vector2(-2,1)},-.12f,0,"Asphalt_Light");
                    else g.Prism(new[]{new Vector2(-2,-1),new Vector2(-1,-1),new Vector2(-1,-2),new Vector2(1,-2),new Vector2(1,-1),new Vector2(2,-1),new Vector2(2,1),new Vector2(1,1),new Vector2(1,2),new Vector2(-1,2),new Vector2(-1,1),new Vector2(-2,1)},-.12f,0,"Asphalt_Light");
                    if(v=="End")using(g.Transform(P(0,0,2)))g.Annulus(0,1,180,-.12f,0,"Asphalt_Light",10);break;
                case "connector":g.Prism(new[]{new Vector2(-1,-2),new Vector2(1,-2),new Vector2(i==2?3:2,2),new Vector2(i==2?-3:-2,2)},-.12f,0,i==2?"Asphalt_Dark":"Masonry_LightBrick");break;
                case "plaza":if(i==0)Tile(6,6,"Masonry_LightBrick");else if(i==1)C(0,-.12f,0,3,.12f,"Masonry_LightBrick",24);else if(i==2)g.Annulus(0,3,90,-.12f,0,"Masonry_LightBrick");else g.Annulus(2.6f,3,90,-.12f,0,Concrete);break;
                case "curb":if(i==1||i==2)g.Annulus(i==1?1:2.8f,i==1?1.2f:3,90,0,.18f,Concrete);else B(0,i==4?.025f:.09f,0,i==3?.4f:4,i==4?.05f:.18f,.2f,Concrete);break;
                case "ramp":g.Wedge(Vector3.zero,2,i==0?4:i==1?2:1,i==0?1:i==1?.8f:.25f,Concrete);break;
                case "stairs":if(i<2)Steps(i==0?1.2f:3);else if(i==2)B(0,.5f,0,2,1,2,Concrete);else g.Wedge(Vector3.zero,.2f,2,1.2f,Concrete);break;
                case "retaining":if(i==2){B(0,.75f,0,4,1.5f,.35f,DarkConcrete);B(-1.825f,.75f,1.825f,.35f,1.5f,4,DarkConcrete);}else B(0,i==4?.06f:i==0?.4f:.75f,0,i==3?.4f:4,i==4?.12f:i==0?.8f:1.5f,i==4?.45f:.35f,i==4?Concrete:DarkConcrete);break;
                case "drain":if(i==3){C(0,-.06f,0,.38f,.08f,Steel,16);for(int k=-2;k<=2;k++)B(k*.1f,.025f,0,.025f,.015f,.5f,Black,false);}else if(i==0){B(-.24f,-.1f,0,.08f,.2f,2,Concrete);B(.24f,-.1f,0,.08f,.2f,2,Concrete);B(0,-.19f,0,.5f,.04f,2,Concrete);}else if(i==1)B(0,0,0,.5f,.08f,2,Concrete);else{for(int k=0;k<12;k++)B(0,.01f,-.9f+k*.16f,.5f,.04f,.045f,Steel);B(-.23f,0,0,.05f,.06f,2,Steel);B(.23f,0,0,.05f,.06f,2,Steel);}break;
                case "marking":if(i==0)B(0,.008f,0,.12f,.016f,4,White,false);else if(i==1)for(int k=0;k<4;k++)B(0,.008f,-1.5f+k,.12f,.016f,.55f,White,false);else if(i==2)g.Prism(new[]{new Vector2(-.15f,-1),new Vector2(.15f,-1),new Vector2(.15f,.3f),new Vector2(.6f,.3f),new Vector2(0,1),new Vector2(-.6f,.3f),new Vector2(-.15f,.3f)},.001f,.015f,White,false);else if(i==3)for(int k=0;k<6;k++)B(0,.008f,-1.5f+k*.6f,3,.016f,.3f,White,false);else for(int k=0;k<6;k++)B(-1.2f+k*.5f,.008f,0,.13f,.016f,2,Yellow,false,P(0,35,0));break;
                case "entrance":if(i==1){B(0,1.4f,0,.5f,2.8f,.6f,"Masonry_LightBrick");B(0,2.85f,0,.65f,.12f,.75f,Concrete);}else if(i==2){B(0,0,0,4,.55f,.3f,Paint);g.Text("PARK",P(0,0,-.17f),.085f,White);}else if(i>2)Gate(i==3?1.4f:3,2,false,i==4);else{B(-2,1.5f,0,.5f,3,.6f,"Masonry_LightBrick");B(2,1.5f,0,.5f,3,.6f,"Masonry_LightBrick");B(0,2.9f,0,4,.5f,.3f,Paint);g.Text("PARK",P(0,2.9f,-.17f),.085f,White);}break;
                case "fence":{string style=v.StartsWith("Brick")?"Brick":v.StartsWith("Wire")?"Wire":"Metal";Fence(4,style=="Wire"?2:1.5f,style,v.EndsWith("Gate"));if(v.EndsWith("Corner"))using(g.Transform(P(2,0,2),P(0,90,0)))Fence(4,style=="Wire"?2:1.5f,style);break;}
                case "chain":if(i==1||i==4)Post(0,0,.9f);else {if(i==0){Post(-1,0,.9f);Post(1,0,.9f);}for(int k=0;k<12;k++){float x=-1+k/6f;float y=i==2?.75f:.75f-.28f*Mathf.Sin((k+.5f)/12*Mathf.PI);g.Torus(P(x,y,0),.07f,.012f,Steel,P(90,k%2*90,0),360,8,false);}}break;
                case "bench":Bench(i==0,i!=2,i!=3);break;
                case "picnic":if(i==2)Bench(false);else{Table(1.8f,.8f);if(i==0)foreach(float z in new[]{-.8f,.8f})using(g.Transform(P(0,0,z)))Bench(false);}break;
                case "bin":if(i==2){Cabinet(1.5f,1.1f,.9f,"PaintedMetal_Olive");B(0,1.15f,0,1.6f,.09f,1,Black);foreach(float x in new[]{-.6f,.6f})foreach(float z in new[]{-.35f,.35f})S(x,.1f,z,.15f,.2f,.15f,Black);}else if(i==1){foreach(float x in new[]{-.45f,0,.45f}){C(x,0,0,.2f,.8f,x<0?Blue:x>0?Yellow:Red,8);C(x,.8f,0,.21f,.06f,Black,8);}}else{g.Annulus(.23f,.29f,360,0,.8f,Paint);C(0,.08f,0,.23f,.04f,Black,10);for(int k=0;k<10;k++){float a=k*Mathf.PI/5;B(Mathf.Cos(a)*.295f,.4f,Mathf.Sin(a)*.295f,.035f,.68f,.035f,Silver,false);}}break;
                case "lamp":Lamp(i==0?3.2f:i==1?1:.7f,i==2);break;
                case "sign":Sign(i==0?"MAP":i==1?"EXIT":i==2?"GARDEN":"CAUTION",i==0?1.8f:1.4f,i==0?1.3f:.7f,i==0);if(i==0){for(int k=0;k<4;k++){B(-.5f+k*.32f,1.4f,-.06f,.25f,.025f,.02f,k%2==0?Blue:Yellow,false);S(-.5f+k*.32f,1.4f,-.07f,.07f,.07f,.02f,White,0,false);}}break;
                case "planter":Planter(i==3?.65f:2,i==3?.65f:.8f,i==3?.5f:.6f,i>=2);if(i==1)using(g.Transform(P(-.6f,0,.6f),P(0,90,0)))Planter(2,.8f,.6f);break;
                case "fountain":if(i==0)C(0,0,0,.18f,.85f,Concrete);else B(0,.65f,.1f,.5f,.15f,.45f,Steel);C(0,.8f,0,.3f,.08f,Silver,12);E(P(.15f,.87f,.05f),P(.15f,1.02f,-.05f),.045f,Silver);break;
                case "bikerack":for(int k=0;k<(i==0?1:5);k++){float x=(k-(i==0?0:2))*.55f;E(P(x-.2f,0,0),P(x-.2f,.6f,0),.06f,Silver);E(P(x+.2f,0,0),P(x+.2f,.6f,0),.06f,Silver);using(g.Transform(P(x,.6f,0),P(-90,0,0)))g.Torus(Vector3.zero,.2f,.03f,Silver,default,180,8);}break;
                case "utility":Cabinet(i==2?1.1f:.65f,i==3?.65f:1.3f,.4f,i==1?Concrete:Paint);break;
                case "tree":Tree(v.StartsWith("Large")?5:v.StartsWith("Medium")?3.8f:2.5f,v.StartsWith("Large")?3.3f:v.StartsWith("Medium")?2.5f:1.7f,v.EndsWith("Tall"),v.EndsWith("Spreading"));break;
                case "treepart":if(i<2){C(0,0,0,.25f,3,"Bark_Brown",8,.12f);if(i==1){E(P(0,1.2f,0),P(1.2f,2.8f,.2f),.2f,"Bark_Brown");E(P(0,1.6f,0),P(-.8f,3.1f,0),.15f,"Bark_Brown");}}else S(0,1,0,i==2?2.1f:3,2,i==2?2.1f:3,Leaf,i==2?2:4,false);break;
                case "bush":S(0,i==1?.8f:.4f,0,i==3?1.7f:1.2f,i==1?1.6f:.8f,1.1f,Leaf,i==2?0:3,false);if(i==3)S(.6f,.3f,.3f,1,.6f,1,"Foliage_Deep",4,false);break;
                case "hedge":{float h=v.StartsWith("Low")?.8f:1.7f;if(v=="Entrance"){B(-1.5f,.85f,0,1,1.7f,.7f,Leaf);B(1.5f,.85f,0,1,1.7f,.7f,Leaf);}else{B(0,h/2,0,v=="End"?.7f:4,h,.7f,Leaf);if(v.EndsWith("Corner"))B(-1.65f,h/2,1.65f,.7f,h,4,Leaf);}break;}
                case "plants":for(int k=0;k<(i==3?14:i==2?5:10);k++){float a=k*2.4f,x=Mathf.Cos(a)*(.15f+.04f*k),z=Mathf.Sin(a)*(.15f+.04f*k),h=i==1?.7f:.3f;E(P(x,0,z),P(x+.06f,h,z),.035f,Leaf,false);if(i>=2){S(x,h,z,.15f,.09f,.15f,k%2==0?"Court_Red":"Court_LineWhite",k+1,false);C(x,h, z,.035f,.045f,"Foliage_YellowGreen",6,-1,false);}}break;
                case "litter":if(i==0){for(int k=0;k<13;k++)S(Mathf.Sin(k*2)*.45f,.04f,Mathf.Cos(k*3)*.45f,.2f,.07f,.12f,"Foliage_YellowGreen",k+1,false);}else if(i==3){C(0,0,0,.35f,.45f,"Bark_Brown",8,.3f);C(0,.45f,0,.28f,.015f,Wood,8);}else for(int k=0;k<5;k++)E(P(0,i==2?.15f:0,0),P(Mathf.Cos(k)*.75f,.03f,Mathf.Sin(k)*.75f),i==2?.12f:.05f,"Bark_Brown",i==2);break;
                case "log":using(g.Transform(P(0,.25f,0),P(0,0,90))){C(0,-(i==2?.6f:1.5f),0,.25f,i==2?1.2f:3,"Bark_Brown",9,i==1?.1f:.23f);C(0,-(i==2?.605f:1.505f),0,.22f,.01f,Wood,9);}break;
                case "rock":S(0,i==0?.2f:i==2?.18f:.65f,0,i==0?.6f:i==2?2:1.9f,i==0?.4f:i==2?.36f:1.3f,i==2?1.5f:1.4f,"Stone_Rough",7);if(i==3){S(1,.3f,.4f,1.2f,.6f,.8f,"Stone_Rough",3);S(-.8f,.4f,-.5f,1,.8f,1,"Stone_Rough",9);}break;
                case "broadcast":ParkBroadcast();break;
                default:if(!BuildArchitecture(id,v,i)&&!BuildActivities(id,v,i))throw new InvalidOperationException("Unimplemented prop row: "+id);break;
            }
            DetailExtras(id,v,i);
        }
    }
}
