using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        // Small fittings remain visual-only; the placement collision stays simple.
        static void Bolt(Vector3 point,float radius=.018f,Vector3 euler=default,string material=Silver)
        {using(g.Transform(point,euler)){C(0,0,0,radius,.012f,material,6,-1,false);B(0,.014f,0,radius*1.15f,.006f,.006f,Steel,false);}}

        static void Frame(Vector3 center,float width,float height,float trim,string material)
        {B(center.x-width/2,center.y,center.z,trim,height+trim,trim,material,false);B(center.x+width/2,center.y,center.z,trim,height+trim,trim,material,false);B(center.x,center.y-height/2,center.z,width,trim,trim,material,false);B(center.x,center.y+height/2,center.z,width,trim,trim,material,false);}

        static void Handrail(Vector3 a,Vector3 b,float height=.8f,string material=Steel)
        {E(a,a+Vector3.up*height,.045f,material);E(b,b+Vector3.up*height,.045f,material);E(a+Vector3.up*height,b+Vector3.up*height,.045f,material);E(a+Vector3.up*height*.45f,b+Vector3.up*height*.45f,.025f,material,false);}

        static void DetailExtras(string id,string variant,int index)
        {
            switch(id)
            {
                case "statue":
                    if(index==0){C(0,1.65f,0,.1f,.2f,"Stone_Sculpture",8);S(0,1.96f,-.2f,.11f,.13f,.14f,"Stone_Sculpture",0,false);S(-.18f,1.94f,0,.09f,.17f,.1f,"Stone_Sculpture",0,false);S(.18f,1.94f,0,.09f,.17f,.1f,"Stone_Sculpture",0,false);foreach(float x in new[]{-.18f,.18f})S(x,.08f,-.07f,.26f,.16f,.43f,"Stone_Sculpture");S(.56f,2.04f,-.1f,.22f,.25f,.18f,"Stone_Sculpture",0,false);S(-.65f,1.1f,-.1f,.2f,.23f,.18f,"Stone_Sculpture",0,false);}
                    else if(index==1){S(-.72f,1.65f,-.13f,.14f,.3f,.13f,"Stone_Sculpture",0,false);S(-.72f,1.65f,.13f,.14f,.3f,.13f,"Stone_Sculpture",0,false);foreach(float x in new[]{-.45f,.45f})foreach(float z in new[]{-.18f,.18f})B(x,.06f,z,.17f,.12f,.21f,"Stone_Sculpture");}
                    break;
                case "swing":
                    if(index<3)foreach(float x in new[]{index==0?-.9f:-1.6f,index==0?.9f:1.6f})foreach(float z in new[]{-.8f,.8f}){B(x,.025f,z,.25f,.05f,.25f,Paint);Bolt(P(x,.052f,z));}
                    if(index<2||index==3)for(int k=0;k<(index==0?1:2);k++)foreach(float side in new[]{-.24f,.24f}){float x=(k-((index==0?1:2)-1)/2f)*1.3f+side;g.Torus(P(x,2.45f,0),.045f,.012f,Silver,P(90,0,0),360,8,false);}
                    break;
                case "climbing":if(index==0){foreach(float x in new[]{-1f,1f})foreach(float z in new[]{-1f,1f}){B(x,.03f,z,.23f,.06f,.23f,Paint);Bolt(P(x,.065f,z));}}break;
                case "pipe":if(index==0)foreach(float y in new[]{.12f,1.88f}){g.Annulus(.12f,.18f,360,y,y+.05f,Steel,12,false);for(int k=0;k<6;k++){float a=k*Mathf.PI/3;Bolt(P(Mathf.Cos(a)*.15f,y+.053f,Mathf.Sin(a)*.15f),.013f);}}break;
                case "support":if(index<2){B(0,.18f,0,.64f,.06f,index==0?.64f:.3f,Concrete);B(0,2.85f,0,.68f,.12f,index==0?.68f:.35f,Concrete);}break;
                case "water":if(index==3){g.Annulus(1.78f,2.04f,360,.48f,.57f,"Stone_Sculpture",24);g.Annulus(1.92f,2.06f,360,.02f,.12f,Concrete,24);for(int k=0;k<8;k++){float a=k*Mathf.PI/4;S(Mathf.Cos(a)*1.9f,.3f,Mathf.Sin(a)*1.9f,.17f,.23f,.17f,"Stone_Sculpture",0,false);}}break;
                case "bridge":if(index<2){foreach(float x in new[]{-.8f,.8f})E(P(x,.12f,-2.8f),P(x,.12f,2.8f),.17f,index==0?DarkWood:Concrete);for(int k=0;k<6;k++)foreach(float x in new[]{-1f,1f}){float z=-2.75f+k;Bolt(P(x,.3f+Mathf.Sin((k*2+.5f)/12*Mathf.PI)*.45f+1,z),.018f);}}break;
                case "pedestal":if(index!=1){float h=index==2?2:index==3?.5f:1.2f;B(0,.2f,0,1.42f,.1f,1.42f,"Stone_Sculpture");B(0,h-.08f,0,1.44f,.09f,1.44f,"Stone_Sculpture");B(0,h*.55f,-.662f,.5f,.24f,.025f,"Metal_Bronze",false);}break;
                case "goal":if(index<2)foreach(float x in new[]{index==0?-2.5f:-1.25f,index==0?2.5f:1.25f}){B(x,.025f,0,.24f,.05f,.24f,Silver);Bolt(P(x,.06f,0));}break;
                case "helicopter":if(index<2){foreach(float x in new[]{-.75f,.75f}){B(x,1.1f,.3f,.025f,.55f,.9f,Paint,false);B(x,1.2f,.2f,.045f,.04f,.18f,Silver,false);E(P(x,.5f,-.6f),P(x,.5f,.5f),.06f,Steel);}foreach(float x in new[]{-.34f,.34f})C(x,1.8f,.55f,.12f,.32f,Steel,10,.1f,false);B(0,1.1f,-1.44f,.35f,.13f,.08f,Light,false);}break;
                case "golfcart":B(0,1.25f,-.95f,1.1f,.65f,.025f,Glass,false);Frame(P(0,1.25f,-.97f),1.1f,.65f,.025f,Paint);foreach(float x in new[]{-.43f,.43f})B(x,.75f,-1.045f,.2f,.12f,.035f,Light,false);break;
                case "bay":if(index==1){g.Torus(P(0,.045f,.13f),.32f,.025f,White,default,280,16,false);B(0,.045f,-.25f,.05f,.015f,.4f,White,false);}break;
            }
        }
    }
}
