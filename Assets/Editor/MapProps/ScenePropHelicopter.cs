using System;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        // UH-60-inspired static art. Metres, nose -Z, ground contact centre at zero.
        const string HeliPaint = "PaintedMetal_Olive";

        static void Helicopter()
        {
            // Cross sections: z, half-width, lower keel, shoulder, roof.
            float[][] hull = {
                new[]{-5.5f,.12f,1.30f,1.52f,1.57f},
                new[]{-5.15f,.66f,1.07f,1.78f,1.86f},
                new[]{-4.35f,1.03f,.88f,1.99f,2.22f},
                new[]{-3.25f,1.18f,.83f,2.02f,2.97f},
                new[]{-2.1f,1.18f,.81f,2.02f,3.06f},
                new[]{.3f,1.18f,.83f,2.02f,3.06f},
                new[]{1.65f,1.08f,1.00f,2.02f,2.95f},
                new[]{2.65f,.79f,1.40f,2.1f,2.85f},
                new[]{3.45f,.48f,1.84f,2.35f,2.82f},
                new[]{5.5f,.32f,2.25f,2.66f,3.03f},
                new[]{7.5f,.20f,2.66f,2.97f,3.23f},
                new[]{9.76f,.09f,3.01f,3.16f,3.30f}
            };
            Vector3[] Section(float[] s) => new[]{
                P(-s[1]*.65f,s[2],s[0]),P(s[1]*.65f,s[2],s[0]),
                P(s[1],s[2]+.24f,s[0]),P(s[1],s[3],s[0]),
                P(s[1]*.78f,s[4],s[0]),P(-s[1]*.78f,s[4],s[0]),
                P(-s[1],s[3],s[0]),P(-s[1],s[2]+.24f,s[0])};
            for(int k=0;k<hull.Length-1;k++)
            {
                var a=Section(hull[k]);var b=Section(hull[k+1]);
                for(int j=0;j<8;j++)
                {
                    // Windshield occupies the sloping roof of the nose, not a decal on solid metal.
                    string m=k==2&&j==4?Glass:HeliPaint;
                    if(k>=2&&k<=4&&(j==3||j==5))HeliGlazedPanel(a[j],b[j],b[(j+1)%8],a[(j+1)%8],k==4);
                    else HeliQuad(a[j],b[j],b[(j+1)%8],a[(j+1)%8],m);
                }
            }
            var nose=Section(hull[0]);var tail=Section(hull[hull.Length-1]);
            for(int j=1;j<7;j++)
            {g.Raw(nose,new[]{0,j+1,j},HeliPaint,false);g.Raw(tail,new[]{0,j,j+1},HeliPaint,false);}
            // Simplified static obstruction. No rigidbody, joints or flight behaviour.
            g.CollisionBox(P(0,1.92f,-.9f),P(2.32f,2.18f,6.5f));
            using(g.Transform(P(0,2.53f,5.6f),P(-8,0,0)))g.CollisionBox(Vector3.zero,P(.65f,.65f,7.9f));

            // Windshield framing and centre divider follow the actual shell edges.
            var front=Section(hull[2]);var back=Section(hull[3]);
            foreach(int j in new[]{4,5})E(front[j],back[j],.055f,HeliPaint,false);
            E(front[4],front[5],.055f,HeliPaint,false);E(back[4],back[5],.065f,HeliPaint,false);
            E(P(0,2.23f,-4.35f),P(0,2.98f,-3.25f),.065f,HeliPaint,false);
            foreach(float side in new[]{-1f,1f})
            {
                using(g.Group(side<0?"CockpitDoorLeft":"CockpitDoorRight",P(side*1.16f,1.9f,-3.2f)))
                {
                    // Inset dark glazing and substantial rubber seals; closed exterior-only cabin.
                    E(P(side*1.185f,1.13f,-2.12f),P(side*1.185f,2.04f,-2.12f),.018f,Black,false);
                    B(side*1.21f,1.83f,-2.45f,.055f,.045f,.25f,Steel,false);
                    foreach(float y in new[]{1.3f,1.85f})B(side*1.18f,y,-3.25f,.07f,.12f,.10f,Steel,false);
                }
                using(g.Group(side<0?"CabinDoorLeft":"CabinDoorRight",P(side*1.18f,1.8f,-.7f)))
                {
                    B(side*1.19f,1.43f,-.75f,.045f,.98f,2.1f,HeliPaint,false);
                    B(side*1.235f,1.75f,.13f,.055f,.06f,.22f,Steel,false);
                    E(P(side*1.23f,.95f,-1.82f),P(side*1.23f,.95f,.32f),.035f,Steel,false);
                }
                E(P(side*1.15f,2.92f,-1.95f),P(side*1.1f,2.92f,1.55f),.055f,Steel,false);
                // Step, braces, fuel panel, landing-light housing and wipers.
                E(P(side*1.12f,.99f,-2.1f),P(side*1.53f,.64f,-2.1f),.055f,Steel,false);
                E(P(side*1.12f,.99f,-.1f),P(side*1.53f,.64f,-.1f),.055f,Steel,false);
                E(P(side*1.53f,.64f,-2.1f),P(side*1.53f,.64f,-.1f),.09f,Steel,false);
                B(side*1.096f,1.92f,1.5f,.05f,.32f,.35f,Paint,false);
                E(P(side*.25f,2.26f,-4.26f),P(side*.68f,2.56f,-3.95f),.022f,Black,false);
                B(side*.48f,1.14f,-4.94f,.23f,.17f,.10f,Paint,false);
                B(side*.48f,1.14f,-5.0f,.16f,.10f,.025f,"Glass_Clear",false);
                // Twin upper engine pods; open intake lips and recessed exhaust throats.
                HeliNacelle(side*.73f);
                using(g.Transform(P(side*.73f,3.30f,-1.67f),P(90,0,0)))
                {
                    g.Annulus(.27f,.36f,360,-.05f,.17f,HeliPaint,16,false);
                    C(0,.18f,0,.27f,.025f,Black,16,-1,false);
                    for(int j=-2;j<=2;j++)B(j*.083f,.14f,0,.018f,.018f,.43f,Steel,false);
                }
                using(g.Transform(P(side*.73f,3.27f,1.82f),P(90,0,0)))
                {g.Annulus(.22f,.30f,360,-.2f,.2f,Steel,16,false);C(0,-.23f,0,.22f,.025f,Black,16,-1,false);}
                for(int j=0;j<8;j++)B(side*.94f,3.52f,-.55f+j*.18f,.32f,.025f,.045f,Paint,false);
            }
            using(g.Group("CabinInterior",P(0,.95f,-1)))
            {
                B(0,1.04f,-.85f,1.98f,.09f,6.4f,Paint,false);
                B(0,1.93f,-3.93f,1.65f,.24f,.4f,Paint,false);
                foreach(float side in new[]{-1f,1f})
                {
                    B(side*.49f,1.44f,-2.97f,.57f,.17f,.63f,Black,false);
                    B(side*.49f,1.92f,-2.65f,.57f,.83f,.13f,Black,false,P(-8,0,0));
                    E(P(side*.49f,1.15f,-3.2f),P(side*.49f,1.7f,-3.35f),.045f,Steel,false);
                    for(int n=0;n<3;n++)
                    {
                        B(side*.71f,1.45f,-1.3f+n*.84f,.51f,.12f,.64f,Black,false);
                        B(side*.92f,1.82f,-1.3f+n*.84f,.12f,.65f,.64f,Black,false);
                        E(P(side*.71f,1.06f,-1.3f+n*.84f),P(side*.71f,1.43f,-1.3f+n*.84f),.045f,Steel,false);
                    }
                }
                B(0,1.43f,-3.15f,.24f,.47f,1.0f,Paint,false);
            }
            g.Sphere(P(0,3.18f,-.75f),P(1.22f,.95f,2.1f),HeliPaint,0,false,12,6);
            using(g.Group("MainRotor",P(0,3.98f,-.95f)))
            {
                C(0,3.45f,-.95f,.14f,.63f,Steel,16,-1,false);
                C(0,3.68f,-.95f,.40f,.13f,Steel,16,-1,false);
                C(0,3.95f,-.95f,.32f,.16f,Paint,16,-1,false);
                for(int i=0;i<4;i++)using(g.Transform(P(0,3.98f,-.95f),P(0,i*90,0)))
                {
                    E(P(.12f,0,0),P(1.0f,0,0),.12f,Steel,false);
                    E(P(.29f,-.24f,-.16f),P(.75f,-.02f,-.16f),.035f,Silver,false);
                    g.Prism(new[]{new Vector2(.72f,-.18f),new Vector2(7.56f,-.24f),new Vector2(8.17f,-.04f),new Vector2(8.17f,.23f),new Vector2(1.05f,.32f)},-.025f,.025f,Paint,false);
                    B(7.84f,.028f,.09f,.16f,.009f,.28f,Yellow,false);
                }
            }
            // Swept vertical pylon and low-mounted horizontal stabilator.
            using(g.Transform(P(0,0,0),P(0,0,90)))
                g.Prism(new[]{new Vector2(2.84f,8.48f),new Vector2(4.88f,8.68f),new Vector2(4.93f,9.29f),new Vector2(3.15f,9.76f)},-.12f,.12f,HeliPaint,false);
            using(g.Group("Stabilator",P(0,2.55f,7.2f)))
                g.Prism(new[]{new Vector2(-2.19f,7.33f),new Vector2(-2.19f,8.1f),new Vector2(0,7.7f),new Vector2(2.19f,8.1f),new Vector2(2.19f,7.33f),new Vector2(0,6.9f)},2.49f,2.57f,HeliPaint,false);
            // Tail rotor canted 20 degrees; pivot local Y follows its shaft.
            using(g.Group("TailRotor",P(-.28f,3.55f,9.0f),P(0,0,70)))
            {
                // Group rotation is applied at export, so author in the unrotated assembly frame.
                using(g.Transform(P(-.28f,3.55f,9.0f)))
                {
                    C(0,-.19f,0,.13f,.38f,Steel,12,-1,false);
                    for(int i=0;i<4;i++)using(g.Transform(Vector3.zero,P(0,i*90+20,0)))
                    {
                        g.Prism(new[]{new Vector2(.13f,-.09f),new Vector2(1.64f,-.13f),new Vector2(1.67f,.12f),new Vector2(.13f,.15f)},-.025f,.025f,Paint,false);
                        B(1.49f,.028f,0,.13f,.01f,.24f,Yellow,false);
                    }
                }
            }
            using(g.Group("LandingGear",Vector3.zero))
            {
                foreach(float side in new[]{-1f,1f})
                {
                    E(P(side*.98f,1.55f,-2.65f),P(side*1.65f,.38f,-2.65f),.12f,Steel,false);
                    E(P(side*1.02f,1.22f,-1.55f),P(side*1.65f,.38f,-2.65f),.085f,Steel,false);
                    HeliWheel(P(side*1.65f,.38f,-2.65f),.38f,.23f);
                }
                    E(P(0,2.53f,6.45f),P(0,.78f,5.95f),.17f,HeliPaint,false);
                    E(P(0,.83f,5.96f),P(0,.28f,5.8f),.09f,Silver,false);
                E(P(0,1.99f,5.38f),P(0,.50f,5.8f),.075f,Steel,false);
                HeliWheel(P(0,.28f,5.8f),.28f,.18f);
            }
            E(P(0,3.1f,2.35f),P(0,3.8f,2.65f),.035f,Paint,false);
            E(P(0,1.0f,-3.8f),P(0,.66f,-3.95f),.035f,Paint,false);
        }

        static void HeliQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,string material)
            =>g.Raw(new[]{a,b,c,d},new[]{0,2,1,0,3,2},material,false);

        static void HeliNacelle(float x)
        {
            // Open-ended shell joins the intake and exhaust lips without a solid sphere plugging them.
            float[] z={-1.67f,-1.30f,-.5f,.65f,1.45f,1.82f};
            float[] w={.36f,.48f,.50f,.47f,.34f,.30f};
            float[] h={.36f,.39f,.39f,.37f,.32f,.30f};
            Vector3 At(int section,int segment)
            {
                float angle=segment*Mathf.PI/16;
                return P(x+w[section]*Mathf.Cos(angle),3.30f+h[section]*Mathf.Sin(angle),z[section]);
            }
            for(int k=0;k<z.Length-1;k++)for(int j=0;j<32;j++)
                HeliQuad(At(k,j),At(k+1,j),At(k+1,j+1),At(k,j+1),HeliPaint);
        }

        static void HeliGlazedPanel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool split)
        {
            // Glass replaces shell faces; metal does not occlude the glazing.
            float[] u=split?new[]{0,.08f,.46f,.54f,.92f,1}:new[]{0,.08f,.92f,1};
            float[] v={0,.1f,.9f,1};
            Vector3 At(float x,float y)=>Vector3.Lerp(Vector3.Lerp(a,b,x),Vector3.Lerp(d,c,x),y);
            for(int i=0;i<u.Length-1;i++)for(int j=0;j<3;j++)
            {
                bool glass=j==1&&(i==1||(split&&i==3));
                var p=new[]{At(u[i],v[j]),At(u[i+1],v[j]),At(u[i+1],v[j+1]),At(u[i],v[j+1])};
                HeliQuad(p[0],p[1],p[2],p[3],glass?Glass:HeliPaint);
                if(glass)for(int n=0;n<4;n++)E(p[n],p[(n+1)%4],.04f,Black,false);
            }
        }

        static void HeliWheel(Vector3 centre,float radius,float width)
        {
            using(g.Transform(centre,P(0,0,90)))
            {
                g.Cylinder(P(0,-width/2,0),radius,width,Black,16,-1,false);
                foreach(float side in new[]{-1f,1f})
                {
                    g.Cylinder(P(0,side*width*.5f-.012f,0),radius*.53f,.024f,Steel,12,-1,false);
                    g.Cylinder(P(0,side*width*.5f-.024f,0),radius*.18f,.048f,Silver,8,-1,false);
                }
            }
        }
    }
}
