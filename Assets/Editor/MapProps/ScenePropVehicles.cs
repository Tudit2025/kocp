using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        static void Vehicle(int type)
        {
            float w = type == 4 ? 1.5f : 1.8f, d = type == 0 ? 4.1f : type == 1 ? 4.5f : type < 4 ? 4.8f : 3.2f;
            float h = type == 2 ? 2 : type == 1 ? 1.8f : 1.45f;
            string paint = type == 4 ? "PaintedMetal_Olive" : type == 1 ? Paint : type == 2 ? "Polymer_Ivory" : type == 3 ? Blue : Red;
            const float axleY = .37f, archRadius = .405f;
            float axleZ = d * .32f;
            float Deck(float z) => .83f - .14f * Mathf.Pow(Mathf.Abs(z) / (d * .5f), 3);
            float Lower(float z)
            {
                float delta = Mathf.Min(Mathf.Abs(z - axleZ), Mathf.Abs(z + axleZ));
                return delta < archRadius ? axleY + Mathf.Sqrt(archRadius * archRadius - delta * delta) : .31f;
            }
            const int slices = 84;
            for (int i = 0; i < slices; i++)
            {
                float z0 = -d * .5f + d * i / slices, z1 = -d * .5f + d * (i + 1) / slices;
                float y0 = Deck(z0), y1 = Deck(z1), low0 = Mathf.Min(y0 - .012f, Lower(z0)), low1 = Mathf.Min(y1 - .012f, Lower(z1));
                float breadth0 = w * (.47f - .035f * Mathf.Pow(Mathf.Abs(z0) / (d * .5f), 4));
                float breadth1 = w * (.47f - .035f * Mathf.Pow(Mathf.Abs(z1) / (d * .5f), 4));
                // The body side is cut around each wheel. No solid slab crosses the wheel well.
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3[] p = {
                        P(side*breadth0,y0,z0), P(side*breadth1,y1,z1),
                        P(side*(breadth1+.035f),Mathf.Lerp(low1,y1,.65f),z1), P(side*(breadth0+.035f),Mathf.Lerp(low0,y0,.65f),z0),
                        P(side*(breadth0-.018f),low0,z0), P(side*(breadth1-.018f),low1,z1)
                    };
                    int[] triangles = side > 0 ? new[] {0,1,2,0,2,3,3,2,5,3,5,4} : new[] {2,1,0,3,2,0,5,2,3,4,5,3};
                    g.Raw(p, triangles, paint, false);
                }
                g.Raw(new[] {P(-breadth0,y0,z0),P(breadth0,y0,z0),P(breadth1,y1,z1),P(-breadth1,y1,z1)},new[] {0,2,1,0,3,2},paint,false);
            }
            g.CollisionBox(P(0,.57f,0),P(w,.52f,d));
            B(0,.32f,0,w*.80f,.13f,d*.88f,Black,false);
            foreach (float end in new[] {-1f,1f})
            {
                float z = end*d*.5f;
                B(0,.5f,z,w*.86f,.35f,.06f,paint,false);
                B(0,.37f,z+end*.05f,w*.91f,.12f,.12f,Paint,false);
                B(0,.53f,z+end*.041f,.43f,.115f,.025f,White,false);
            }

            float cabinZ = type >= 3 ? -.40f : .05f, cabinD = type >= 3 ? 1.25f : d*.51f;
            float front = cabinZ-cabinD*.5f, rear = cabinZ+cabinD*.5f;
            float roofFront = front+.43f, roofRear = rear-.35f;
            float sideX = w*.43f, roofX = w*.35f;
            Vector3[] windows = {P(-sideX,.84f,front),P(sideX,.84f,front),P(roofX,h-.045f,roofFront),P(-roofX,h-.045f,roofFront),
                P(-sideX,.84f,rear),P(sideX,.84f,rear),P(roofX,h-.045f,roofRear),P(-roofX,h-.045f,roofRear)};
            g.Raw(windows,new[] {0,2,1,0,3,2,4,5,6,4,6,7,0,4,7,0,7,3,1,2,6,1,6,5},Glass,false);
            g.CollisionBox(P(0,(h+.83f)*.5f,cabinZ),P(w*.75f,h-.83f,cabinD*.72f));
            // Slightly crowned sheet-metal roof, with perimeter thickness and rain gutters.
            for(int x=0;x<8;x++) for(int z=0;z<5;z++)
            {
                Vector3 At(int ix,int iz)
                {
                    float u=ix/8f,v=iz/5f;
                    return P(Mathf.Lerp(-roofX,roofX,u),h+.035f*Mathf.Sin(u*Mathf.PI)+.015f*Mathf.Sin(v*Mathf.PI),Mathf.Lerp(roofFront-.04f,roofRear+.04f,v));
                }
                g.Raw(new[]{At(x,z),At(x+1,z),At(x+1,z+1),At(x,z+1)},new[]{0,2,1,0,3,2},paint,false);
            }
            foreach(float side in new[]{-1f,1f})
            {
                E(P(side*sideX,.84f,front),P(side*roofX,h,roofFront),.055f,paint,false);
                E(P(side*sideX,.84f,rear),P(side*roofX,h,roofRear),.065f,paint,false);
                E(P(side*roofX,h,roofFront-.035f),P(side*roofX,h,roofRear+.035f),.038f,paint,false);
                E(P(side*sideX,.84f,front),P(side*sideX,.84f,rear),.025f,Black,false);
                float split = Mathf.Lerp(front,rear,.55f);
                E(P(side*sideX,.84f,split),P(side*roofX,h,split),.065f,Black,false);
                E(P(side*w*.475f,.42f,-axleZ+.44f),P(side*w*.475f,.42f,axleZ-.44f),.055f,Paint,false);
                foreach(float z in type>=3?new[]{split}:new[]{split,rear})
                {
                    E(P(side*w*.48f,.43f,z),P(side*w*.49f,.76f,z),.008f,Black,false);
                    B(side*w*.495f,.75f,z-.18f,.03f,.033f,.17f,Silver,false);
                }
                E(P(side*sideX,.94f,front+.12f),P(side*w*.55f,.99f,front+.08f),.035f,Paint,false);
                B(side*w*.56f,1.01f,front+.08f,.15f,.10f,.19f,paint,false);
                B(side*w*.56f,1.01f,front+.18f,.13f,.075f,.012f,Silver,false);
            }
            E(windows[0],windows[1],.025f,Black,false);
            E(windows[2],windows[3],.03f,Black,false);
            E(windows[4],windows[5],.025f,Black,false);
            E(windows[6],windows[7],.03f,Black,false);
            // Interior volume remains visible through the glass instead of an empty shell.
            B(0,.86f,front+.13f,w*.78f,.12f,.24f,Black,false);
            foreach(float x in new[]{-w*.22f,w*.22f})
            {
                B(x,.88f,cabinZ-.13f,w*.34f,.12f,.47f,"Polymer_Black",false);
                B(x,1.07f,cabinZ+.13f,w*.33f,.43f,.12f,"Polymer_Black",false,P(-10,0,0));
                B(x,1.32f,cabinZ+.15f,w*.20f,.17f,.13f,"Polymer_Black",false);
            }
            using(g.Transform(P(-w*.22f,1.04f,front+.27f),P(62,0,0)))g.Torus(Vector3.zero,.135f,.018f,Black,default,360,12,false);
            foreach(float x in new[]{-w/2,w/2})foreach(float z in new[]{-axleZ,axleZ})Wheel(P(x,axleY,z),.355f,.21f);
            foreach(float side in new[]{-1f,1f}) foreach(float z in new[]{-axleZ,axleZ})
                using(g.Transform(P(side*w*.48f,axleY,z),P(0,0,90)))using(g.Transform(Vector3.zero,P(0,90,0)))
                    g.Annulus(.40f,.43f,180,-.028f,.028f,paint,22,false);
            foreach(float x in new[]{-w*.33f,w*.33f})
            {
                B(x,.64f,-d/2-.045f,.34f,.15f,.055f,Black,false);
                B(x,.64f,-d/2-.077f,.30f,.11f,.012f,"Glass_Clear",false);
                B(x,.60f,-d/2-.088f,.28f,.012f,.014f,Light,false);
                B(x,.65f,d/2+.045f,.29f,.13f,.04f,Red,false);
                B(x,.64f,d/2+.07f,.25f,.025f,.012f,White,false);
            }
            B(0,.48f,-d/2-.065f,.70f,.15f,.04f,Black,false);
            for(int k=0;k<4;k++)B(0,.43f+k*.032f,-d/2-.088f,.65f,.012f,.012f,Steel,false);
            foreach(float x in new[]{-.32f,.32f})E(P(x,.865f,front),P(x+.12f,.96f,front+.07f),.012f,Black,false);
            if(type>=3)
            {
                float bedFront=rear+.05f,bedRear=d*.5f-.07f,bedLength=bedRear-bedFront;
                B(0,.85f,(bedFront+bedRear)*.5f,w*.85f,.05f,bedLength,Black,false);
                foreach(float side in new[]{-1f,1f})B(side*w*.45f,1.0f,(bedFront+bedRear)*.5f,.10f,.35f,bedLength,paint);
                B(0,1.0f,bedRear,w*.9f,.35f,.10f,paint);
            }
            if(type==2)
            {
                B(0,1.34f,.8f,w*.91f,1.25f,d*.52f,paint);
                B(0,1.3f,d*.5f+.045f,.015f,1.13f,.014f,Black,false);
            }
        }
    }
}
