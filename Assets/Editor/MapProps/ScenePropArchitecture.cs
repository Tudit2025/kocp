using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        static void Barrel(float r=.32f,float h=.9f,string m=Wood)
        { C(0,0,0,r,h,m,12);foreach(float y in new[]{.12f,h-.12f})g.Annulus(r,r+.025f,360,y,y+.06f,Steel,12);C(0,h,0,r*.9f,.025f,m,12);g.Annulus(r*.88f,r,360,h-.02f,h+.035f,m,16,false);C(r*.35f,h+.027f,0,r*.12f,.018f,DarkWood,8,-1,false);for(int k=0;k<12;k++){float a=k*Mathf.PI/6;E(P(Mathf.Cos(a)*r,.1f,Mathf.Sin(a)*r),P(Mathf.Cos(a)*r,h-.1f,Mathf.Sin(a)*r),.012f,m==Wood?DarkWood:Steel,false);} }
        static void Window(float w=1.2f,float h=1.1f)
        {
            B(0,0,0,w,h,.04f,Glass);B(0,-h/2,0,w+.12f,.08f,.15f,White);B(0,h/2,0,w+.12f,.08f,.12f,White);
            foreach(float x in new[]{-w/2,0,w/2})B(x,0,0,.06f,h,.1f,White);
            B(0,0,-.025f,w,.035f,.07f,White);Frame(P(0,0,-.065f),w+.12f,h+.12f,.045f,White);
            B(0,-h/2-.07f,-.055f,w+.25f,.075f,.25f,Concrete);B(w*.22f,-.1f,-.085f,.11f,.025f,.035f,Silver,false);
        }
        static void Door(float w=1,float h=2.1f,string m=DarkWood)
        {
            B(0,h/2,0,w,h,.1f,m);B(w*.32f,1,-.075f,.06f,.18f,.04f,Silver);
            foreach(float y in new[]{h*.25f,h*.69f}){B(0,y,-.055f,w*.72f,h*.31f,.022f,m==DarkWood?Wood:m,false);Frame(P(0,y,-.078f),w*.72f,h*.31f,.035f,m);}
            E(P(w*.32f,1,-.09f),P(w*.32f,1,-.15f),.025f,Silver,false);E(P(w*.32f,1,-.15f),P(w*.32f-.14f,1,-.15f),.028f,Silver,false);
            foreach(float y in new[]{h*.17f,h*.79f}){B(-w/2+.035f,y,-.065f,.065f,.13f,.04f,Steel,false);C(-w/2,y-.07f,-.04f,.018f,.14f,Silver,8,-1,false);}
            B(0,.04f,-.061f,w-.06f,.06f,.03f,m==Paint?Silver:m,false);
        }
        static void Wall(string opening="Solid",float w=3,float h=2.8f,string m="Masonry_LightBrick")
        {
            if(opening=="Solid"){B(0,h/2,0,w,h,.2f,m);return;}
            float ow=opening=="Doorway"?1.1f:1.4f,oh=opening=="Doorway"?2.15f:1.2f,bottom=opening=="Doorway"?0:.9f;
            foreach(float x in new[]{-1f,1f})B(x*(w+ow)/4,h/2,0,(w-ow)/2,h,.2f,m);
            B(0,(h+bottom+oh)/2,0,ow,h-bottom-oh,.2f,m);
            if(bottom>0){B(0,bottom/2,0,ow,bottom,.2f,m);using(g.Transform(P(0,bottom+oh/2,0)))Window(ow,oh);}
            string trim=m==Wood?DarkWood:Concrete;
            foreach(float x in new[]{-ow/2-.045f,ow/2+.045f})B(x,bottom+oh/2,-.115f,.09f,oh+.09f,.09f,trim,false);
            B(0,bottom+oh+.06f,-.13f,ow+.25f,.12f,.15f,trim,false);
        }
        static void House(float w=6,float d=5,int floors=1,bool timber=false,bool porch=false,bool roof=true)
        {
            string wall=timber?Wood:"Masonry_LightBrick";float h=floors*2.8f;
            B(0,.05f,0,w,.1f,d,timber?DarkWood:Concrete);
            for(int f=0;f<floors;f++)
            {
                float y=f*2.8f;
                if(w>=4.5f)for(int k=-1;k<=1;k++)using(g.Transform(P(k*w/3,y,-d/2)))Wall(k==0&&f==0?"Doorway":"Window",w/3,2.8f,wall);
                else using(g.Transform(P(0,y,-d/2)))Wall(f==0?"Doorway":"Window",w,2.8f,wall);
                using(g.Transform(P(0,y,d/2)))Wall("Window",w,2.8f,wall);
                foreach(float x in new[]{-w/2,w/2})using(g.Transform(P(x,y,0),P(0,90,0)))Wall("Window",d,2.8f,wall);
                if(f>0)B(.6f,y,0,w-1.2f,.14f,d,Wood);
            }
            using(g.Transform(P(-.54f,0,-d/2-.02f)))using(g.Group("FrontDoor",Vector3.zero)){using(g.Transform(P(.54f,0,0)))Door(1.04f);}
            if(floors>1)using(g.Transform(P(-w/2+.55f,0,0)))Steps(1,3.5f,2.8f,Wood,14);
            foreach(float z in new[]{-d/2,d/2})B(0,.14f,z,w+.12f,.26f,.24f,timber?DarkWood:Concrete);
            foreach(float x in new[]{-w/2,w/2}){B(x,.14f,0,.24f,.26f,d+.12f,timber?DarkWood:Concrete);foreach(float z in new[]{-d/2,d/2}){B(x,h/2,z,.16f,h,.16f,timber?DarkWood:Concrete);if(!timber)for(float y=.35f;y<h;y+=.5f)B(x,y,z,.27f,.22f,.27f,Concrete,false);}}
            if(roof)using(g.Group("Roof",P(0,h,0)))
            {
                g.Roof(P(0,h,0),w+.7f,d+.7f,1.5f,"Masonry_Roof");B(0,h-.05f,0,w+.8f,.14f,d+.8f,Wood);B(w*.28f,h+.8f,.7f,.65f,2,.65f,"Masonry_RedBrick");
                foreach(float side in new[]{-1f,1f})
                {
                    B(w*.28f+side*.33f,h+1.82f,.7f,.16f,.14f,.82f,Concrete);
                    B(w*.28f,h+1.82f,.7f+side*.33f,.50f,.14f,.16f,Concrete);
                }
                B(w*.28f,h+1.805f,.7f,.50f,.008f,.50f,Black,false);
                foreach(float side in new[]{-1f,1f})
                {
                    float z=side*(d/2+.358f);
                    g.Raw(new[]{P(-(w+.7f)/2,h,z),P((w+.7f)/2,h,z),P(0,h+1.5f,z)},
                        side<0?new[]{0,2,1}:new[]{0,1,2},wall,false);
                }
                foreach(float x in new[]{-w/2-.32f,w/2+.32f}){B(x,h-.12f,0,.16f,.12f,d+.8f,White);using(g.Transform(P(x,h-.17f,0),P(90,0,0)))g.Annulus(.065f,.085f,180,-d/2-.4f,d/2+.4f,Silver,12,false);}
                for(float z=-d/2;z<=d/2;z+=.7f)foreach(float x in new[]{-w/2-.15f,w/2+.15f})B(x,h-.14f,z,.38f,.12f,.1f,DarkWood,false);
                foreach(float z in new[]{-d/2-.38f,d/2+.38f}){B(0,h+.42f,z,.65f,.5f,.05f,DarkWood,false);for(int k=0;k<5;k++)B(0,h+.24f+k*.085f,z+(z<0?-.035f:.035f),.56f,.035f,.06f,White,false);}
            }
            foreach(float x in new[]{-w/2-.12f,w/2+.12f}){C(x,.05f,d/2+.13f,.045f,h-.05f,Silver,8);E(P(x,.12f,d/2+.13f),P(x,.06f,d/2+.35f),.07f,Silver);}
            if(porch)using(g.Transform(P(0,0,-d/2-1))) {SlatFloor(w,2,.25f);Legs(w-.3f,1.7f,2.5f,Wood,.14f);B(0,2.5f,0,w+.3f,.16f,2.4f,Wood);using(g.Transform(P(0,0,-1.6f)))Steps(1.3f,1,.3f,Wood,2);}
        }
        static void Shelter(float w=3,float d=2.5f,bool walls=false)
        {Legs(w-.2f,d-.2f,2,Wood,.15f);using(g.Group("Roof",P(0,2,0)))g.Roof(P(0,2,0),w+.4f,d+.4f,.75f,DarkWood);if(walls){B(0,.7f,d/2,w,1.4f,.12f,Wood);B(-w/2,.7f,0,.12f,1.4f,d,Wood);}}
        static void Cave(float r=1.7f,float d=2)
        {Arch(r,.6f,d,.6f,"Stone_Rough");S(-r-.25f,.6f,0,1.1f,1.2f,d,"Stone_Rough",4);S(r+.25f,.7f,0,1.1f,1.4f,d,"Stone_Rough",8);}
        static void Shelf(float w=1.6f,float h=1.8f,float d=.5f)
        {Legs(w-.06f,d-.06f,h,Paint,.06f);for(int k=0;k<4;k++)B(0,.12f+k*(h-.2f)/3,0,w,.06f,d,Paint);}
        static void Statue(int type)
        {
            string m="Stone_Sculpture";
            if(type==0){E(P(-.18f,0,0),P(-.13f,.9f,0),.22f,m);E(P(.18f,0,0),P(.1f,.9f,0),.22f,m);S(0,1.25f,0,.7f,.9f,.4f,m);S(0,1.94f,0,.38f,.48f,.4f,m);E(P(-.3f,1.5f,0),P(-.65f,1.1f,-.1f),.17f,m);E(P(.3f,1.5f,0),P(.55f,2,-.1f),.17f,m);}
            else if(type==1){S(0,.9f,0,1.3f,.7f,.55f,m);foreach(float x in new[]{-.45f,.45f})foreach(float z in new[]{-.18f,.18f})E(P(x,.05f,z),P(x,.8f,z),.13f,m);S(-.6f,1.3f,0,.5f,.6f,.4f,m);S(-.87f,1.25f,-.02f,.4f,.25f,.3f,m);E(P(.5f,1,0),P(.9f,1.3f,.2f),.09f,m);}
            else{g.Torus(P(0,1.2f,0),.8f,.14f,m,P(90,0,20),280,14);B(0,.35f,0,.4f,.7f,.4f,m,true,P(0,25,0));S(.3f,1.9f,0,.4f,.4f,.4f,m);}
        }
        static bool BuildArchitecture(string id,string v,int i)
        {
            switch(id)
            {
                case "tunnelentry":if(i==2)g.Wedge(Vector3.zero,.35f,4,2.8f,DarkConcrete);else if(i==3)B(0,.25f,0,4,.5f,.6f,Concrete);else{using(g.Transform(P(0,0,1.7f)))Arch(1.6f,.35f,.8f,1.2f);if(i==0){Steps(3,4,1.6f,Concrete,8);B(-1.7f,1.4f,0,.35f,2.8f,4.5f,DarkConcrete);B(1.7f,1.4f,0,.35f,2.8f,4.5f,DarkConcrete);}else Tile(3.2f,4,Concrete);}break;
                case "tunnel":{Tile(4,4,DarkConcrete);if(i==0||i==3){B(-2,1.4f,0,.3f,2.8f,4,DarkConcrete);B(2,1.4f,0,.3f,2.8f,4,DarkConcrete);}if(i==1){B(-2,1.4f,0,.3f,2.8f,4,DarkConcrete);B(0,1.4f,2,4,2.8f,.3f,DarkConcrete);}if(i==2||i==3)B(0,1.4f,2,4,2.8f,.3f,DarkConcrete);using(g.Group("Ceiling",P(0,2.8f,0)))B(0,2.9f,0,4.3f,.2f,4.3f,DarkConcrete);break;}
                case "tunnelsection":if(v.EndsWith("Floor"))Tile(3.2f,4,DarkConcrete);else if(v=="ArchCeiling")using(g.Transform(Vector3.zero,P(-90,0,0)))g.Annulus(1.6f,1.9f,180,-2,2,DarkConcrete,12);else B(0,v.EndsWith("Wall")?.85f:.1f,0,v.EndsWith("Wall")?.3f:3.8f,v.EndsWith("Wall")?1.7f:.2f,4,DarkConcrete);break;
                case "support":if(i==2)Arch();else if(i==3)B(0,.15f,0,4,.3f,.35f,Concrete);else{B(0,1.5f,0,i==0?.5f:.6f,3,i==0?.5f:.25f,Concrete);B(0,.1f,0,.7f,.2f,.7f,Concrete);}break;
                case "maintenance":if(i==0){B(0,.1f,.5f,2,.2f,1,Concrete);B(-1,1.2f,.5f,.2f,2.4f,1,Concrete);B(1,1.2f,.5f,.2f,2.4f,1,Concrete);B(0,1.2f,1,2,2.4f,.2f,Concrete);B(0,2.4f,.5f,2,.2f,1,Concrete);}else if(i==1)Door(1,2.1f,Paint);else Gate(1.4f,2.2f,false,false);break;
                case "pipe":if(i==0){C(0,0,0,.12f,2,Silver,8);g.Annulus(.12f,.17f,360,.1f,.18f,Silver,8);}else if(i==1)g.Torus(Vector3.zero,.4f,.12f,Silver,default,90,8);else if(i==2){E(P(-1,0,0),P(1,0,0),.24f,Silver);E(Vector3.zero,P(0,0,1),.24f,Silver);}else if(i==3){C(0,0,0,.16f,.6f,Silver);E(P(0,.3f,0),P(.4f,.3f,0),.05f,Silver);g.Torus(P(.4f,.3f,0),.22f,.035f,Red,P(0,0,90));for(int k=0;k<3;k++){float a=k*Mathf.PI/1.5f;E(P(.4f,.3f,0),P(.4f,.3f+Mathf.Cos(a)*.22f,Mathf.Sin(a)*.22f),.025f,Red);}}else if(i==4){B(0,.05f,0,.5f,.1f,.3f,Paint);g.Torus(P(0,.2f,0),.15f,.025f,Paint,P(90,0,0));}else{B(-.25f,.1f,0,.04f,.2f,2,Paint);B(.25f,.1f,0,.04f,.2f,2,Paint);for(int k=0;k<12;k++)B(0,0,-.9f+k*.16f,.5f,.04f,.04f,Paint);}break;
                case "vent":if(i==1){B(-.4f,.4f,0,.06f,.8f,2,Silver);B(.4f,.4f,0,.06f,.8f,2,Silver);B(0,.03f,0,.8f,.06f,2,Silver);B(0,.77f,0,.8f,.06f,2,Silver);}else{B(0,.5f,.06f,1,1,.1f,Paint);if(i==0)for(int k=0;k<8;k++)B(0,.12f+k*.11f,-.04f,.85f,.05f,.08f,Silver,false,P(20,0,0));else{using(g.Transform(P(0,.5f,-.04f),P(90,0,0)))g.Annulus(.37f,.44f,360,0,.06f,Silver);for(int k=0;k<4;k++)B(0,.5f,-.08f,.12f,.65f,.04f,Silver,false,P(0,0,k*90+25));C(0,0,0,.05f,.1f,Silver);}}break;
                case "tunnellight":B(0,.06f,0,i==2?3:.65f,.12f,.22f,Paint);B(0,.135f,0,i==2?2.9f:.55f,.03f,.15f,Light,false);break;
                case "tunnelsign":Sign(new[]{"TUNNEL","EXIT","EXIT >","SERVICE"}[i],1.5f,.5f,false,i==3?Yellow:"PaintedMetal_Olive");break;
                case "zooentry":if(i==0){House(2,2,1,false,false);using(g.Transform(P(0,2.4f,-1.15f)))g.Text("TICKETS",Vector3.zero,.06f,White);}else if(i==1){B(0,.55f,0,.35f,1.1f,.6f,Silver);for(int k=0;k<3;k++){float a=k*Mathf.PI*2/3;E(P(0,.8f,0),P(Mathf.Cos(a)*.6f,.8f,Mathf.Sin(a)*.6f),.04f,Silver);}}else{B(0,.3f,0,5,.6f,.3f,Wood);g.Text("ZOO",P(0,.3f,-.17f),.09f,White);}break;
                case "enclosure":if(i<2)Fence(4,i==0?3:2.5f,"Wire");else if(i==2){Post(-2,0,2,Steel);Post(2,0,2,Steel);B(0,1,0,4,2,.1f,Glass);}else B(0,.5f,0,4,1,.4f,Concrete);break;
                case "servicegate":if(i==2){B(-1.6f,1.3f,0,.15f,2.6f,.2f,Steel);B(1.6f,1.3f,0,.15f,2.6f,.2f,Steel);B(0,2.6f,0,3.35f,.15f,.2f,Steel);}else Gate(i==0?1.2f:3,2.4f,false,i==1);break;
                case "shelter":if(i==1)Cave();else Shelter(3,2.5f,i==0);break;
                case "habitat":if(i==0){S(0,.7f,0,2.6f,1.4f,2,"Stone_Rough",4);S(1,1,0,1.6f,2,1.5f,"Stone_Rough",7);}else if(i==1)Cave();else if(i==2){E(P(-1.5f,.3f,0),P(1.5f,1.4f,0),.4f,"Bark_Brown");E(P(0,0,.7f),P(0,1,0),.2f,Wood);}else if(i==3){C(0,0,0,.1f,2,Wood);E(P(-1,2,0),P(1,2,0),.12f,Wood);}else{Legs(2,1.5f,1.1f,Wood,.15f);SlatFloor(2.3f,1.8f,1.1f);}break;
                case "feeding":if(i<2){B(0,.08f,0,1.5f,.16f,.6f,Concrete);B(0,.3f,-.3f,1.5f,.45f,.1f,Concrete);B(0,.3f,.3f,1.5f,.45f,.1f,Concrete);B(-.7f,.3f,0,.1f,.45f,.6f,Concrete);B(.7f,.3f,0,.1f,.45f,.6f,Concrete);B(0,.22f,0,1.3f,.02f,.5f,i==0?"Soil_Earth":Glass,false);}else if(i==2)Barrel(.35f,.9f,"PaintedMetal_Olive");else Crate();break;
                case "observation":if(i==2){B(-1.4f,1.2f,0,.2f,2.4f,.3f,Concrete);B(1.4f,1.2f,0,.2f,2.4f,.3f,Concrete);B(0,2.4f,0,3,.2f,.3f,Concrete);B(0,1.2f,0,2.6f,2.4f,.08f,Glass);}else{Legs(3,2,i==0?.8f:1.5f,Wood,.18f);SlatFloor(3.4f,2.4f,i==0?.8f:1.5f);using(g.Transform(P(0,0,-2)))Steps(1.2f,1.6f,i==0?.8f:1.5f,Wood);}break;
                case "zoosign":Sign(new[]{"ANIMALS","01","NO FOOD"}[i],i==1?.6f:1.4f,.7f);break;
                case "villa":if(i<3)House(6,5,i==1?2:1,false,false,i!=2);else if(i==3)g.Roof(Vector3.zero,6.7f,5.7f,1.5f,"Masonry_Roof");else if(i==4)B(0,.07f,0,6.8f,.14f,.35f,White);else{B(0,1,0,.65f,2,.65f,"Masonry_RedBrick");B(0,2,0,.8f,.15f,.8f,Concrete);}break;
                case "wall":if(i<3)Wall(v);else{Wall();using(g.Transform(P(i==3?-1.4f:1.4f,0,1.4f),P(0,90,0)))Wall();}break;
                case "windowdoor":if(i<2)Door(i==0?1.1f:.9f,2.1f);else if(i<4)using(g.Transform(P(0,.65f,0)))Window(i==2?1:1.8f,1.2f);else if(i==4)B(0,.05f,0,1.4f,.1f,.35f,Concrete);else{B(0,.6f,0,.6f,1.2f,.08f,Wood);for(int k=0;k<8;k++)B(0,.1f+k*.14f,-.05f,.55f,.055f,.06f,DarkWood,false,P(15,0,0));}break;
                case "porch":if(i==0){B(0,.2f,0,3,.4f,2,Concrete);using(g.Transform(P(0,0,-1.4f)))Steps(1.3f,.8f,.4f,Concrete,2);}else if(i==1){C(0,0,0,.15f,2.6f,White,8);C(0,0,0,.23f,.15f,Concrete,8);}else if(i==2)g.Roof(Vector3.zero,3.3f,2.4f,.7f,"Masonry_Roof");else Fence(3,.9f);break;
                case "yardentry":if(i==0)Gate(2,1.3f);else if(i==1){B(0,.9f,0,.45f,1.8f,.45f,"Masonry_RedBrick");B(0,1.8f,0,.55f,.12f,.55f,Concrete);}else if(i==2)Lamp(1.8f);else{B(0,.6f,0,.1f,1.2f,.1f,Wood);B(0,1.2f,0,.45f,.3f,.6f,Paint);g.Roof(P(0,1.35f,0),.5f,.65f,.15f,Paint);}break;
                case "yardprop":if(i==0){Table();foreach(float x in new[]{-.9f,.9f})using(g.Transform(P(x,0,0),P(0,x<0?90:-90,0)))Chair();}else if(i==1){C(0,0,0,.045f,2.4f,Wood);C(0,2.1f,0,1.5f,.5f,"Cloth_Ivory",8,0,false);C(0,0,0,.35f,.08f,Concrete);}else if(i==2){Legs(.7f,.45f,.7f,Steel,.06f);B(0,.8f,0,.9f,.25f,.6f,Paint);for(int k=0;k<8;k++)B(-.35f+k*.1f,.94f,0,.025f,.025f,.5f,Silver);}else Planter(.65f,.65f,.55f,true);break;
                case "annex":if(i==0){B(0,1.15f,0,3,2.3f,.12f,White);for(int k=0;k<8;k++)B(0,.15f+k*.28f,-.07f,2.9f,.015f,.025f,Silver,false);}else if(i==1)House(2.5f,2.5f,1,true);else{Legs(2.6f,2,2.5f,Wood,.12f);for(int k=0;k<8;k++)B(-1.4f+k*.4f,2.5f,0,.09f,.14f,2.5f,Wood);if(i==2)for(int k=0;k<6;k++)E(P(-1.3f,.2f+k*.4f,1),P(1.3f,.2f+k*.4f,1),.04f,Wood);}break;
                case "exterior":if(i==0){Cabinet(.9f,.6f,.35f,White);using(g.Transform(P(0,.3f,-.19f),P(90,0,0)))g.Annulus(.2f,.25f,360,0,.04f,Silver);for(int k=0;k<5;k++)B(0,.14f+k*.08f,-.23f,.45f,.018f,.02f,Paint,false);}else if(i==1){C(0,0,0,.05f,3,Silver,8);E(P(0,.1f,0),P(0,0,-.25f),.1f,Silver);}else if(i==2){E(P(0,0,0),P(0,.2f,0),.055f,Silver);E(P(0,.2f,0),P(0,.2f,-.2f),.055f,Silver);B(0,.28f,0,.25f,.03f,.03f,Silver);}else{Legs(.5f,.4f,.55f,Paint,.05f);for(int k=0;k<5;k++)g.Torus(P(-.12f+k*.06f,.45f,0),.25f,.035f,"Rubber_SoftGrey",P(0,0,90));}break;
                case "interior":if(i==0){B(0,.35f,0,1.8f,.5f,.75f,"Cloth_Grey");B(0,.75f,.32f,1.8f,.65f,.2f,"Cloth_Grey");B(-.85f,.6f,0,.2f,.5f,.8f,"Cloth_Grey");B(.85f,.6f,0,.2f,.5f,.8f,"Cloth_Grey");}else if(i==1){Table();using(g.Transform(P(0,0,.9f)))Chair();using(g.Transform(P(0,0,-.9f),P(0,180,0)))Chair();}else if(i==2){Legs(1.2f,1.8f,.4f,Wood,.1f);B(0,.4f,0,1.4f,.25f,2,Wood);B(0,.58f,0,1.35f,.15f,1.95f,"Cloth_Ivory");B(0,.7f,.65f,.9f,.13f,.4f,"Cloth_Grey");}else if(i==3)Cabinet(1.2f,1.9f,.55f,Wood);else{Cabinet(1.5f,.85f,.6f,Wood);B(0,.9f,0,1.6f,.1f,.7f,Concrete);}break;
                case "cabin":House(4,3.5f,1,true,i==1);break;
                case "woodmodule":if(i<3)Wall(i==0?"Solid":i==1?"Doorway":"Window",2,2.5f,Wood);else if(i==3){Wall("Solid",2,2.5f,Wood);using(g.Transform(P(.9f,0,.9f),P(0,90,0)))Wall("Solid",2,2.5f,Wood);}else if(i==4)g.Roof(Vector3.zero,4.5f,4,1.2f,"Masonry_Roof");else g.Roof(Vector3.zero,.4f,4,.2f,"Masonry_Roof");break;
                case "cabinopening":if(i==0)Door(.95f,2,Wood);else if(i==1){B(-.55f,1.05f,0,.12f,2.1f,.18f,DarkWood);B(.55f,1.05f,0,.12f,2.1f,.18f,DarkWood);B(0,2.1f,0,1.2f,.15f,.18f,DarkWood);}else{using(g.Transform(P(0,.6f,0)))Window(1,1);for(int k=0;k<(i==2?3:6);k++)B(0,.16f+k*(i==2?.4f:.17f),-.1f,1.2f,.13f,.06f,Wood,true,P(0,0,i==2?(k-1)*12:0));}break;
                case "cabindeck":if(i==0){Legs(2.7f,1.7f,.35f,Wood,.14f);SlatFloor(3,2,.35f);}else if(i==1)Steps(1.2f,1.2f,.6f,Wood,3);else if(i==2)B(0,1.3f,0,.16f,2.6f,.16f,Wood);else{Legs(2,0,1,Wood,.08f);B(0,1,0,2.2f,.1f,.1f,Wood);for(int k=0;k<8;k++)B(-.9f+k*.25f,.5f,0,.05f,.9f,.05f,Wood);}break;
                case "storage":if(i==0)Crate();else if(i==1)Barrel();else if(i==2){Shelf();for(int k=0;k<3;k++)E(P(-.5f+k*.5f,.4f,-.1f),P(-.5f+k*.5f,1.7f,-.1f),.04f,Wood);}else for(int r=0;r<3;r++)for(int k=0;k<4-r;k++)using(g.Transform(P((k-(3-r)/2f)*.25f,.15f+r*.22f,0),P(90,0,0)))C(0,-.45f,0,.12f,.9f,"Bark_Brown",7);break;
                case "workshop":if(i==0){Table(1.8f,.75f,.9f);B(0,1.15f,.35f,1.8f,.5f,.08f,Wood);B(.5f,1,-.3f,.3f,.2f,.25f,Steel);}else if(i==1){C(0,0,0,.45f,.5f,"Bark_Brown",8);C(0,.5f,0,.4f,.02f,Wood,8);}else{foreach(float x in new[]{-.6f,.6f}){E(P(x,0,-.4f),P(x,.8f,0),.09f,Wood);E(P(x,0,.4f),P(x,.8f,0),.09f,Wood);}B(0,.8f,0,1.5f,.12f,.12f,Wood);}break;
                case "cabinextra":if(i==0){B(0,.9f,0,.6f,1.8f,.6f,"Masonry_RedBrick");B(0,1.85f,0,.75f,.1f,.75f,Concrete);}else if(i==1){C(0,0,0,.1f,2,Steel);C(0,2,0,.2f,.15f,Steel,8,0);}else if(i==2)Lamp(.5f,true);else{Shelter(2,1,true);for(int k=0;k<5;k++)using(g.Transform(P(-.7f+k*.35f,.18f,0),P(90,0,0)))C(0,-.4f,0,.15f,.8f,"Bark_Brown",7);}break;
                case "statue":Statue(i);break;
                case "pedestal":if(i==1){C(0,0,0,.8f,.18f,Concrete,12);C(0,.18f,0,.6f,1.2f,"Stone_Sculpture",12);C(0,1.38f,0,.8f,.15f,Concrete,12);}else{float h=i==2?2:i==3?.5f:1.2f;B(0,.08f,0,1.7f,.16f,1.7f,Concrete);B(0,h/2,0,1.3f,h,1.3f,"Stone_Sculpture");B(0,h,0,1.6f,.15f,1.6f,Concrete);}break;
                case "memorial":if(i==0){B(0,.15f,0,1.4f,.3f,1.4f,Concrete);C(0,.3f,0,.6f,3,"Stone_Sculpture",4,.25f);C(0,3.3f,0,.25f,.45f,"Stone_Sculpture",4,0);}else if(i==1){B(0,.1f,0,1.5f,.2f,.65f,Concrete);B(0,.9f,0,1.2f,1.6f,.3f,"Stone_Sculpture");g.Text("MEMORY",P(0,1,-.17f),.037f,Paint);}else{B(0,.25f,0,.75f,.5f,.05f,"Metal_Bronze");g.Text("PARK",P(0,.25f,-.035f),.03f,White);}break;
                case "plinth":if(i==0){B(0,.08f,0,3,.16f,3,Concrete);B(0,.24f,0,2.6f,.16f,2.6f,Concrete);B(0,.4f,0,2.2f,.16f,2.2f,Concrete);}else if(i==1)g.Annulus(1.5f,1.7f,360,0,.2f,Concrete);else B(0,.1f,0,1,.2f,1,Concrete);break;
                case "plazadecor":if(i<2){if(i==0){C(0,0,0,.3f,.15f,Concrete);C(0,.15f,0,.045f,5,Silver);}B(.65f,4.4f,0,1.3f,.75f,.03f,"Cloth_Ivory",false);}else if(i==2){C(0,0,0,.35f,2.4f,"Stone_Sculpture",10);C(0,0,0,.5f,.2f,Concrete,10);C(0,2.4f,0,.5f,.2f,Concrete,10);}else{C(0,0,0,.18f,.12f,Paint,8);C(0,.12f,0,.14f,.02f,Light,8,-1,false);}break;
                default:return false;
            }
            return true;
        }
    }
}
