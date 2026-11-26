using System.Collections.Generic;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        // Reference 3: dark mast, opposed pale round horns, caged warning beacon.
        // Dimensions are authored for the game, not measured from the photograph.
        static void ParkBroadcast()
        {
            B(0,.06f,0,.5f,.12f,.5f,Concrete);
            B(0,.145f,0,.38f,.05f,.38f,Paint);
            C(0,.17f,0,.13f,.16f,Paint,12,.1f);
            C(0,.31f,0,.09f,4.02f,Paint,16,.077f);
            foreach(float x in new[]{-.14f,.14f})foreach(float z in new[]{-.14f,.14f})Bolt(P(x,.175f,z),.023f);
            // Recessed service cover with perimeter seal, hinge and two fasteners.
            B(0,.79f,-.088f,.12f,.39f,.016f,Black,false);
            B(0,.79f,-.1f,.105f,.36f,.018f,Paint,false);
            foreach(float y in new[]{.64f,.94f})Bolt(P(.028f,y,-.113f),.009f,P(-90,0,0));
            B(-.05f,.79f,-.11f,.014f,.18f,.018f,Steel,false);
            C(0,3.49f,0,.102f,.07f,Paint,12,-1,false);
            C(0,3.77f,0,.1f,.07f,Paint,12,-1,false);
            BroadcastHorn("SpeakerFront",P(0,3.79f,-.13f),P(10,180,0));
            BroadcastHorn("SpeakerRear",P(0,3.55f,.13f),P(10,0,0));
            using(g.Group("Beacon",P(0,4.33f,0)))
            {
                C(0,4.31f,0,.135f,.05f,Paint,10,-1,false);
                C(0,4.36f,0,.112f,.105f,Paint,10,-1,false);
                // No amber material exists: retain supplied yellow and warm-white materials.
                C(0,4.465f,0,.087f,.25f,Yellow,16,.08f,false);
                C(0,4.49f,0,.089f,.018f,Light,12,-1,false);
                C(0,4.64f,0,.084f,.014f,Light,12,-1,false);
                BroadcastLathe(new[]{new Vector2(0,4.76f),new Vector2(.045f,4.753f),new Vector2(.069f,4.734f),new Vector2(.08f,4.709f)},32,Yellow,true);
                foreach(float y in new[]{4.48f,4.61f,4.72f})g.Torus(P(0,y,0),y>4.7f?.091f:.103f,.007f,Paint,default,360,8,false);
                for(int k=0;k<4;k++)
                {
                    float a=k*Mathf.PI/2;
                    Vector3 At(float r,float y)=>P(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
                    Vector3[] cage={At(.108f,4.44f),At(.108f,4.69f),At(.084f,4.75f),At(.04f,4.785f),P(0,4.795f,0)};
                    for(int j=0;j<cage.Length-1;j++)E(cage[j],cage[j+1],.012f,Paint,false);
                }
                // Short external conduit bends into the mast below the beacon.
                Vector3[] wire={P(.104f,4.4f,0),P(.16f,4.36f,0),P(.165f,4.22f,0),P(.13f,4.16f,0),P(.074f,4.16f,0)};
                for(int j=0;j<wire.Length-1;j++)E(wire[j],wire[j+1],.022f,Black,false);
                g.CollisionBox(P(0,4.56f,0),P(.24f,.47f,.24f));
            }
        }

        static void BroadcastHorn(string name,Vector3 pivot,Vector3 euler)
        {
            using(g.Group(name,pivot))using(g.Transform(pivot,euler))
            {
                const string shell="Polymer_Ivory";
                // Closed cross-section of a hollow flare. Axial coordinate is local +Z.
                // The inner throat, curved dish, rolled lip and outer bell are all real surfaces.
                BroadcastLathe(new[]{new Vector2(.075f,.055f),new Vector2(.095f,.12f),new Vector2(.135f,.2f),new Vector2(.205f,.29f),new Vector2(.29f,.365f),new Vector2(.35f,.405f),new Vector2(.358f,.425f),new Vector2(.345f,.44f),new Vector2(.33f,.42f),new Vector2(.275f,.389f),new Vector2(.19f,.318f),new Vector2(.12f,.232f),new Vector2(.073f,.14f),new Vector2(.058f,.075f)},32,shell,false,true);
                using(g.Transform(Vector3.zero,P(90,0,0)))
                {
                    C(0,-.025f,0,.073f,.17f,shell,8,-1,false);
                    C(0,.065f,0,.067f,.19f,shell,8,.044f,false);
                }
                // Bracket bolts run along X; the yoke attaches directly to the pole collar.
                B(0,-.1f,.01f,.23f,.05f,.11f,Steel,false);
                foreach(float x in new[]{-.115f,.115f})
                {
                    B(x,-.025f,.015f,.025f,.15f,.12f,shell,false);
                    using(g.Transform(P(x*.64f,.015f,.03f),P(0,0,x<0?90:-90)))
                    {C(0,0,0,.021f,.06f,Silver,6,-1,false);B(0,.061f,0,.025f,.006f,.006f,Steel,false);}
                }
                Vector3[] cable={P(.048f,-.025f,0),P(.072f,-.1f,-.015f),P(.065f,-.19f,-.055f),P(0,-.21f,-.09f),P(0,-.12f,-.14f)};
                for(int j=0;j<cable.Length-1;j++)E(cable[j],cable[j+1],.017f,Black,false);
                g.CollisionBox(P(0,0,.24f),P(.66f,.66f,.39f));
            }
        }

        // Profile walks along the exterior first, then back along the interior.
        // Horizontal profiles use (radius, y); horn profiles use (radius, z).
        static void BroadcastLathe(Vector2[] profile,int segments,string material,bool vertical,bool close=false)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();
            foreach(Vector2 p in profile)for(int k=0;k<segments;k++)
            {
                float a=k*2*Mathf.PI/segments;
                vertices.Add(vertical?P(p.x*Mathf.Cos(a),p.y,p.x*Mathf.Sin(a)):P(p.x*Mathf.Cos(a),p.x*Mathf.Sin(a),p.y));
            }
            int strips=close?profile.Length:profile.Length-1;
            for(int j=0;j<strips;j++)for(int k=0;k<segments;k++)
            {
                int a=j*segments+k,b=j*segments+(k+1)%segments,c=((j+1)%profile.Length)*segments+k,d=((j+1)%profile.Length)*segments+(k+1)%segments;
                triangles.AddRange(new[]{a,b,d,a,d,c});
            }
            g.Raw(vertices.ToArray(),triangles.ToArray(),material,false);
        }
    }
}
