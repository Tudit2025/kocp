using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kocp.Appearance.Editor
{
    // All surface projection and weight transfer happen during authoring, never per frame.
    internal sealed class AppearanceDetails
    {
        readonly Mesh body;
        readonly Vector3[] vertices,normals;
        readonly BoneWeight[] weights;
        readonly int[] indices;
        readonly string[] boneNames;
        float surfaceClearance;
        readonly Vector2[] torsoSection = {
            new Vector2(0,1),new Vector2(.64f,1),new Vector2(1,.60f),new Vector2(1,0),new Vector2(1,-.60f),new Vector2(.64f,-1),
            new Vector2(0,-1),new Vector2(-.64f,-1),new Vector2(-1,-.60f),new Vector2(-1,0),new Vector2(-1,.60f),new Vector2(-.64f,1) };
        struct Surface { public Vector3 position,normal; public BoneWeight skin; }

        public AppearanceDetails(Mesh source,string[] bones)
        {body=source;vertices=source.vertices;normals=source.normals;weights=source.boneWeights;indices=source.triangles;boneNames=bones;}
        int Bone(string name)=>Array.IndexOf(boneNames,name);
        Func<Vector3,BoneWeight> Rigid(string name)
        {var w=new BoneWeight{boneIndex0=Bone(name),weight0=1};return _=>w;}
        // Stable authoring slots: selected fabric, woven trim, hard fittings.
        AppearanceGeometry Geometry(float clearance=0)
        {surfaceClearance=clearance;return new AppearanceGeometry(body.bindposes,3);}

        public Mesh Upper(int sleeves)
        {
            var g=Geometry(.006f);
            g.CurrentGroup=1;
            SurfaceRim(g,TorsoRing(1.509f,.085f,.068f),Vector3.up,.018f,.007f);
            SurfaceRim(g,TorsoRing(1.062f,.167f,.112f),Vector3.up,.018f,.005f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float x=sleeves==0?.235f:sleeves==1?.356f:.727f;
                float ry=sleeves==0?.067f:sleeves==1?.062f:.031f;
                float rz=sleeves==0?.066f:sleeves==1?.056f:.035f;
                var ring=Ring(new Vector3(sign*x,1.445f,0),Vector3.up,Vector3.forward,ry,rz,8);
                SurfaceRim(g,ring,Vector3.right,.014f,.006f);
            }
            g.CurrentGroup=0;
            Panel(g,new Vector3(.090f,1.375f,.125f),Vector3.right,Vector3.up,.055f,.065f,.006f);
            if(sleeves==2)
                Ribbon(g,new[]{new Vector3(0,1.26f,.12f),new Vector3(0,1.36f,.13f),new Vector3(0,1.47f,.10f)},Vector3.right,.012f,.006f);
            return g.Finish(sleeves==0?"UpperVestDetails":sleeves==1?"UpperShortDetails":"UpperLongDetails");
        }

        public Mesh Lower(int style)
        {
            var g=Geometry(.010f);
            g.CurrentGroup=1;
            SurfaceRim(g,TorsoRing(1.025f,.170f,.114f,-.008f),Vector3.up,.024f,.006f);
            g.CurrentGroup=0;
            Ribbon(g,new[]{new Vector3(0,.939f,.118f),new Vector3(0,1.017f,.119f)},Vector3.right,.013f,.006f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Panel(g,new Vector3(sign*.085f,.958f,-.117f),Vector3.right,Vector3.up,.074f,.078f,.008f);
                g.CurrentGroup=1;
                Ribbon(g,new[]{new Vector3(sign*.062f,1.005f,.117f),new Vector3(sign*.145f,.944f,.096f)},Vector3.up,.012f,.006f);
                for(int front=-1;front<=1;front+=2)
                    Ribbon(g,new[]{new Vector3(sign*.095f,1.008f,front*.116f),new Vector3(sign*.095f,1.043f,front*.116f)},Vector3.right,.012f,.008f);
                float y=style==1?.585f:style==2?.25f:.137f;
                float rx=style==1?.066f:style==2?.049f:.038f,rz=style==1?.075f:style==2?.055f:.048f;
                SurfaceRim(g,Ring(new Vector3(sign*.112f,y,style==1?.014f:0),Vector3.right,Vector3.forward,rx,rz,8),Vector3.up,.020f,.006f);
                if(style==2)
                {
                    g.CurrentGroup=0;
                    Vector3 c=new Vector3(sign*.193f,.752f,.008f);
                    g.BeveledBox(c,new Vector3(.048f,.13f,.13f),.008f,p=>Sample(p).skin);
                    FloatingPanel(g,c+new Vector3(sign*.026f,.045f,0),Vector3.forward,Vector3.up,.125f,.035f,.008f,Rigid(sign>0?"UpperLeg_L":"UpperLeg_R"),Vector3.right*sign);
                    g.CurrentGroup=2;
                    Panel(g,new Vector3(sign*.11f,.536f,.09f),Vector3.right,Vector3.up,.078f,.085f,.019f);
                }
                g.CurrentGroup=0;
            }
            return g.Finish(style==0?"JeansDetails":style==1?"ShortsDetails":"CargoPockets");
        }

        public Mesh Footwear(bool boots)
        {
            var g=Geometry();
            for(int sign=-1;sign<=1;sign+=2)
            {
                int foot=Bone(sign>0?"Foot_L":"Foot_R"),toe=Bone(sign>0?"Toes_L":"Toes_R");
                BoneWeight Skin(Vector3 p)
                {float t=Mathf.Clamp01((p.z-.09f)/.09f);return new BoneWeight{boneIndex0=foot,weight0=1-t,boneIndex1=toe,weight1=t};}
                // Sole profile gives the shoe a readable heel and toe without changing the foot rig.
                var rings=new Vector3[3][];
                for(int row=0;row<3;row++)
                {
                    float y=row==0?.003f:row==1?.018f:.032f;
                    float scale=row==1?1.03f:1;
                    rings[row]=Ring(new Vector3(sign*.112f,y,.055f),Vector3.right,Vector3.forward,.058f*scale,.132f*scale,8);
                }
                for(int row=0;row<2;row++)for(int i=0;i<8;i++)
                {int j=(i+1)%8;g.Quad(rings[row][i],rings[row][j],rings[row+1][j],rings[row+1][i],Skin,(rings[row][i]-new Vector3(sign*.112f,rings[row][i].y,.055f)).normalized);}
                Panel(g,new Vector3(sign*.112f,.072f,.12f),Vector3.right,Vector3.forward,.075f,.065f,.008f);
                Panel(g,new Vector3(sign*.112f,.065f,-.077f),Vector3.right,Vector3.up,.065f,.045f,.007f);
                float cuffY=boots?.217f:.119f;
                SurfaceRim(g,Ring(new Vector3(sign*.112f,cuffY,0),Vector3.right,Vector3.forward,boots?.046f:.037f,boots?.052f:.048f,8),Vector3.up,.016f,.008f);
                for(int lace=0;lace<3;lace++)
                {
                    float z=.07f+lace*.017f;
                    Ribbon(g,new[]{new Vector3(sign*.112f-.026f,.105f,z),new Vector3(sign*.112f+.026f,.105f,z)},Vector3.forward,.006f,.007f);
                }
                if(boots)Panel(g,new Vector3(sign*.112f,.175f,.055f),Vector3.right,Vector3.up,.052f,.071f,.008f);
            }
            return g.Finish(boots?"BootDetails":"ShoeDetails");
        }

        public Mesh Headwear(bool helmet)
        {
            var g=Geometry();var skin=Rigid("Head");g.CapShell(Bone("Head"),helmet);
            float bottom=helmet?1.675f:1.724f;
            var band=Ring(new Vector3(0,bottom+.006f,-.008f),Vector3.right,Vector3.forward,helmet?.108f:.101f,helmet?.121f:.115f,12);
            g.CurrentGroup=1;
            FloatingRim(g,band,Vector3.up,.014f,.004f,skin);
            if(helmet)
            {
                g.CurrentGroup=2;
                FloatingPanel(g,new Vector3(0,1.73f,.107f),Vector3.right,Vector3.up,.042f,.042f,.008f,skin,Vector3.forward);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    g.CurrentGroup=2;
                    g.Box(new Vector3(sign*.108f,1.714f,-.025f),new Vector3(.010f,.025f,.083f),Bone("Head"));
                    g.CurrentGroup=1;
                    Ribbon(g,new[]{new Vector3(sign*.110f,1.675f,.008f),new Vector3(sign*.098f,1.610f,.055f),new Vector3(sign*.045f,1.555f,.082f)},Vector3.forward,.010f,.004f,false,skin,Vector3.right*sign);
                }
                Ribbon(g,new[]{new Vector3(-.045f,1.555f,.082f),new Vector3(.045f,1.555f,.082f)},Vector3.up,.010f,.004f,false,skin,Vector3.forward);
                FloatingPanel(g,new Vector3(0,1.713f,-.13f),Vector3.right,Vector3.up,.092f,.037f,.006f,skin,Vector3.back);
            }
            else
            {
                g.CurrentGroup=0;
                var outline=new[]{new Vector2(-.077f,.065f),new Vector2(-.087f,.142f),new Vector2(-.062f,.198f),new Vector2(.062f,.198f),new Vector2(.087f,.142f),new Vector2(.077f,.065f)};
                Vector3 Point(int i,float dy)=>new Vector3(outline[i].x,bottom+.009f-(outline[i].y-.10f)*.10f+dy,outline[i].y);
                for(int i=1;i<outline.Length-1;i++)
                {
                    Vector3 a=Point(0,0),b=Point(i,0),c=Point(i+1,0);
                    if(Vector3.Cross(b-a,c-a).y<0){var tmp=b;b=c;c=tmp;}
                    g.Triangle(a,b,c,skin(a),skin(b),skin(c));
                    a=Point(0,-.009f);b=Point(i+1,-.009f);c=Point(i,-.009f);
                    if(Vector3.Cross(b-a,c-a).y>0){var tmp=b;b=c;c=tmp;}
                    g.Triangle(a,b,c,skin(a),skin(b),skin(c));
                }
                for(int i=0;i<outline.Length;i++)
                {int j=(i+1)%outline.Length;g.Quad(Point(i,-.009f),Point(j,-.009f),Point(j,0),Point(i,0),skin,Point(i,0)-new Vector3(0,bottom,.12f));}
                g.CurrentGroup=1;
                for(int sign=-1;sign<=1;sign+=2)
                    Ribbon(g,new[]{new Vector3(sign*.060f,1.731f,.09f),new Vector3(sign*.046f,1.785f,.078f),new Vector3(sign*.027f,1.820f,.04f)},Vector3.right,.006f,.002f,false,skin,Vector3.up);
                FloatingPanel(g,new Vector3(0,1.746f,-.123f),Vector3.right,Vector3.up,.065f,.020f,.004f,skin,Vector3.back);
            }
            var mesh=g.Finish(helmet?"Helmet":"BaseballCap");
            // Scale about the wearing plane so the rim stays at the same height.
            // UV distances grow with the mesh to retain the existing metres/pixel standard.
            const float scale=1.25f;
            Vector3 pivot=new Vector3(0,bottom,-.008f);
            var p=mesh.vertices;var uv=mesh.uv;
            for(int i=0;i<p.Length;i++){p[i]=pivot+(p[i]-pivot)*scale;uv[i]*=scale;}
            mesh.vertices=p;mesh.uv=uv;mesh.RecalculateBounds();
            AppearanceGeometry.ValidateMetricUV(mesh);
            return mesh;
        }

        public Mesh Vest()
        {
            var g=Geometry();
            ArmorShell(g,1.10f,1.16f);
            var skin=Rigid("Chest");
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector3 c=new Vector3(sign*.077f,1.285f,.162f);
                g.CurrentGroup=0;
                g.BeveledBox(c,new Vector3(.067f,.109f,.044f),.007f,skin);
                g.CurrentGroup=1;
                FloatingPanel(g,c+new Vector3(0,.039f,.024f),Vector3.right,Vector3.up,.065f,.025f,.005f,skin,Vector3.forward);
                Ribbon(g,new[]{new Vector3(sign*.13f,1.38f,.13f),new Vector3(sign*.13f,1.465f,.09f)},Vector3.right,.028f,.026f);
            }
            FloatingPanel(g,new Vector3(0,1.405f,.153f),Vector3.right,Vector3.up,.085f,.040f,.008f,skin,Vector3.forward);
            for(int row=0;row<3;row++)
                Ribbon(g,new[]{new Vector3(-.12f,1.18f+row*.025f,.143f),new Vector3(.12f,1.18f+row*.025f,.143f)},Vector3.up,.009f,.004f,false,skin,Vector3.forward);
            return g.Finish("VestShell");
        }

        public Mesh LightArmor()
        {
            var g=Geometry();var skin=Rigid("Chest");
            FloatingPanel(g,new Vector3(0,1.35f,.141f),Vector3.right,Vector3.up,.228f,.225f,.017f,skin,Vector3.forward);
            FloatingPanel(g,new Vector3(0,1.35f,-.132f),Vector3.right,Vector3.up,.218f,.22f,.014f,skin,Vector3.back);
            g.CurrentGroup=1;
            for(int sign=-1;sign<=1;sign+=2)
            {
                Ribbon(g,new[]{new Vector3(sign*.098f,1.435f,.16f),new Vector3(sign*.128f,1.483f,.125f),new Vector3(sign*.132f,1.506f,.052f),new Vector3(sign*.132f,1.506f,-.052f),new Vector3(sign*.098f,1.435f,-.15f)},Vector3.right,.022f,.004f,false,skin,Vector3.up);
                Ribbon(g,new[]{new Vector3(sign*.10f,1.26f,.13f),new Vector3(sign*.18f,1.26f,0),new Vector3(sign*.10f,1.26f,-.12f)},Vector3.up,.028f,.016f);
            }
            FloatingPanel(g,new Vector3(0,1.39f,.159f),Vector3.right,Vector3.up,.072f,.028f,.004f,skin,Vector3.forward);
            return g.Finish("ArmorLight");
        }

        public Mesh HeavyArmor()
        {
            var g=Geometry();var skin=Rigid("Chest");
            ArmorShell(g,1.15f,1.23f);
            g.CurrentGroup=2;
            FloatingPanel(g,new Vector3(0,1.365f,.164f),Vector3.right,Vector3.up,.30f,.17f,.025f,skin,Vector3.forward);
            FloatingPanel(g,new Vector3(0,1.35f,-.150f),Vector3.right,Vector3.up,.27f,.21f,.018f,skin,Vector3.back);
            // Separate abdominal plates follow the lower torso instead of extending a rigid chest block.
            for(int row=0;row<2;row++)
                FloatingPanel(g,new Vector3(0,1.205f-row*.085f,.151f-row*.016f),Vector3.right,Vector3.up,.27f-row*.03f,.072f,.022f,p=>Sample(p).skin,Vector3.forward);
            g.CurrentGroup=1;
            FloatingRim(g,Ring(new Vector3(0,1.515f,-.008f),Vector3.right,Vector3.forward,.099f,.078f,12),Vector3.up,.045f,.010f,skin);
            g.CurrentGroup=2;
            for(int sign=-1;sign<=1;sign+=2)
            {
                FloatingPanel(g,new Vector3(sign*.199f,1.27f,0),Vector3.forward,Vector3.up,.15f,.14f,.018f,p=>Sample(p).skin,Vector3.right*sign);
                var rows=new Vector3[3][];
                for(int row=0;row<3;row++)
                {
                    rows[row]=new Vector3[5];float radius=row==1?.102f:.086f;
                    for(int arc=0;arc<5;arc++)
                    {float angle=arc*Mathf.PI/4;rows[row][arc]=new Vector3(sign*(.201f+row*.052f),1.445f+Mathf.Sin(angle)*radius,Mathf.Cos(angle)*radius);}
                }
                BoneWeight ShoulderSkin(Vector3 p)=>Sample(p).skin;
                for(int row=0;row<2;row++)for(int arc=0;arc<4;arc++)
                {
                    Vector3 outward=rows[row][arc]-new Vector3(rows[row][arc].x,1.445f,0);
                    g.Quad(rows[row][arc],rows[row+1][arc],rows[row+1][arc+1],rows[row][arc+1],ShoulderSkin,outward);
                }
                for(int end=0;end<3;end+=2)
                {
                    Vector3 c=new Vector3(rows[end][0].x,1.445f,0),outward=Vector3.right*sign*(end==0?-1:1);
                    for(int arc=0;arc<4;arc++)
                    {
                        Vector3 a=rows[end][arc],b=rows[end][arc+1];
                        if(Vector3.Dot(Vector3.Cross(a-c,b-c),outward)<0){var swap=a;a=b;b=swap;}
                        g.Triangle(c,a,b,ShoulderSkin(c),ShoulderSkin(a),ShoulderSkin(b));
                    }
                }
            }
            return g.Finish("ArmorHeavy");
        }

        void ArmorShell(AppearanceGeometry g,float widthScale,float depthScale)
        {
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];Vector3 center=(vertices[a]+vertices[b]+vertices[c])/3;
                if(center.y<1.16f||center.y>1.49f||Mathf.Abs(center.x)>.182f)continue;
                Vector3 Expand(Vector3 p)=>new Vector3(p.x*widthScale,p.y,p.z*depthScale);
                g.Triangle(Expand(vertices[a]),Expand(vertices[b]),Expand(vertices[c]),weights[a],weights[b],weights[c]);
            }
        }

        public Mesh Backpack()
        {
            var g=Geometry();var skin=Rigid("Chest");
            g.BeveledBox(new Vector3(0,1.325f,-.215f),new Vector3(.255f,.32f,.17f),.023f,skin);
            g.BeveledBox(new Vector3(0,1.265f,-.313f),new Vector3(.183f,.15f,.047f),.012f,skin);
            g.BeveledBox(new Vector3(0,1.473f,-.215f),new Vector3(.265f,.044f,.17f),.008f,skin);
            g.CurrentGroup=1;
            Ribbon(g,new[]{new Vector3(-.045f,1.49f,-.22f),new Vector3(-.045f,1.519f,-.22f),new Vector3(.045f,1.519f,-.22f),new Vector3(.045f,1.49f,-.22f)},Vector3.forward,.014f,.005f,false,skin,Vector3.back);
            for(int sign=-1;sign<=1;sign+=2)
            {
                g.CurrentGroup=0;
                g.BeveledBox(new Vector3(sign*.15f,1.25f,-.22f),new Vector3(.047f,.11f,.11f),.009f,skin);
                g.CurrentGroup=1;
                FloatingPanel(g,new Vector3(sign*.176f,1.27f,-.22f),Vector3.forward,Vector3.up,.075f,.027f,.006f,skin,Vector3.right*sign);
                Ribbon(g,new[]{new Vector3(sign*.13f,1.32f,.13f),new Vector3(sign*.13f,1.43f,.13f),new Vector3(sign*.13f,1.49f,.04f),new Vector3(sign*.13f,1.475f,-.08f),new Vector3(sign*.13f,1.37f,-.13f)},Vector3.right,.026f,.034f);
                g.CurrentGroup=2;
                Panel(g,new Vector3(sign*.13f,1.35f,.13f),Vector3.right,Vector3.up,.032f,.035f,.041f);
            }
            g.CurrentGroup=1;
            Ribbon(g,new[]{new Vector3(-.075f,1.357f,-.305f),new Vector3(.075f,1.357f,-.305f)},Vector3.up,.008f,.004f,false,skin,Vector3.back);
            return g.Finish("Backpack");
        }

        Vector3[] TorsoRing(float y,float width,float depth,float z=0)=>torsoSection.Select(p=>new Vector3(p.x*width,y,z+p.y*depth)).ToArray();
        static Vector3[] Ring(Vector3 center,Vector3 u,Vector3 v,float rx,float ry,int count)
        {var p=new Vector3[count];for(int i=0;i<count;i++){float a=i*Mathf.PI*2/count;p[i]=center+u*Mathf.Cos(a)*rx+v*Mathf.Sin(a)*ry;}return p;}

        void SurfaceRim(AppearanceGeometry g,Vector3[] ring,Vector3 across,float width,float height)
        {var closed=ring.Concat(new[]{ring[0]}).ToArray();Ribbon(g,closed,across,width,height);}
        void FloatingRim(AppearanceGeometry g,Vector3[] ring,Vector3 across,float width,float height,Func<Vector3,BoneWeight> skin)
        {
            Vector3 center=ring.Aggregate(Vector3.zero,(sum,p)=>sum+p)/ring.Length;
            var rows=new Vector3[3][];
            for(int row=0;row<3;row++){rows[row]=new Vector3[ring.Length];for(int i=0;i<ring.Length;i++)rows[row][i]=ring[i]+across*((row-1)*width*.5f)+(ring[i]-center).normalized*(row==1?height:0);}
            for(int row=0;row<2;row++)for(int i=0;i<ring.Length;i++)
            {int j=(i+1)%ring.Length;g.Quad(rows[row][i],rows[row][j],rows[row+1][j],rows[row+1][i],skin,ring[i]-center);}
        }

        void Ribbon(AppearanceGeometry g,Vector3[] path,Vector3 across,float width,float height,bool conform=true,Func<Vector3,BoneWeight> rigid=null,Vector3? normal=null)
        {
            var rows=new Surface[3][];
            for(int row=0;row<3;row++)
            {
                rows[row]=new Surface[path.Length];
                for(int i=0;i<path.Length;i++)
                {
                    Vector3 p=path[i]+across*((row-1)*width*.5f);
                    var surface=conform?Sample(p):new Surface{position=p,normal=normal??Vector3.forward,skin=rigid(p)};
                    // The source projection is the bare body; trim must clear the fitted shell.
                    surface.position+=surface.normal*((conform?surfaceClearance:0)+(row==1?height:Mathf.Max(.002f,height*.55f)));rows[row][i]=surface;
                }
            }
            for(int row=0;row<2;row++)for(int i=0;i<path.Length-1;i++)
                SurfaceQuad(g,rows[row][i],rows[row][i+1],rows[row+1][i+1],rows[row+1][i]);
        }

        void Panel(AppearanceGeometry g,Vector3 center,Vector3 u,Vector3 v,float width,float height,float depth)
        {Patch(g,center,u,v,width,height,depth,true,null,Vector3.zero);}
        void FloatingPanel(AppearanceGeometry g,Vector3 center,Vector3 u,Vector3 v,float width,float height,float depth,Func<Vector3,BoneWeight> skin,Vector3 normal)
        {Patch(g,center,u,v,width,height,depth,false,skin,normal);}
        void Patch(AppearanceGeometry g,Vector3 center,Vector3 u,Vector3 v,float width,float height,float depth,bool conform,Func<Vector3,BoneWeight> skin,Vector3 normal)
        {
            var rings=new Surface[2][];
            Vector2[] corners={new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)};
            for(int row=0;row<2;row++)
            {
                rings[row]=new Surface[4];float scale=row==0?1:.8f;
                for(int i=0;i<4;i++)
                {
                    Vector3 p=center+u*(corners[i].x*width*.5f*scale)+v*(corners[i].y*height*.5f*scale);
                    var s=conform?Sample(p):new Surface{position=p,normal=normal,skin=skin(p)};
                    s.position+=s.normal*((conform?surfaceClearance:0)+(row==0?.003f:depth));rings[row][i]=s;
                }
            }
            for(int i=0;i<4;i++){int j=(i+1)%4;SurfaceQuad(g,rings[0][i],rings[0][j],rings[1][j],rings[1][i]);}
            SurfaceQuad(g,rings[1][0],rings[1][1],rings[1][2],rings[1][3]);
        }

        static void SurfaceQuad(AppearanceGeometry g,Surface a,Surface b,Surface c,Surface d)
        {
            if(Vector3.Dot(Vector3.Cross(b.position-a.position,c.position-a.position),a.normal+b.normal+c.normal+d.normal)<0)
            {var swap=b;b=d;d=swap;}
            g.Triangle(a.position,b.position,c.position,a.skin,b.skin,c.skin);
            g.Triangle(a.position,c.position,d.position,a.skin,c.skin,d.skin);
        }

        Surface Sample(Vector3 query)
        {
            float best=float.PositiveInfinity;int triangle=0;Vector3 closest=default,bary=default;
            for(int i=0;i<indices.Length;i+=3)
            {
                Vector3 p=Closest(query,vertices[indices[i]],vertices[indices[i+1]],vertices[indices[i+2]],out var b);
                float d=(query-p).sqrMagnitude;if(d>=best)continue;best=d;triangle=i;closest=p;bary=b;
            }
            int a=indices[triangle],bb=indices[triangle+1],c=indices[triangle+2];
            var map=new Dictionary<int,float>();
            void Add(BoneWeight w,float factor)
            {AddBone(w.boneIndex0,w.weight0*factor);AddBone(w.boneIndex1,w.weight1*factor);AddBone(w.boneIndex2,w.weight2*factor);}
            void AddBone(int bone,float value){if(value>1e-7f)map[bone]=(map.TryGetValue(bone,out float previous)?previous:0)+value;}
            Add(weights[a],bary.x);Add(weights[bb],bary.y);Add(weights[c],bary.z);
            var selected=map.OrderByDescending(p=>p.Value).ThenBy(p=>p.Key).Take(3).ToArray();float total=selected.Sum(p=>p.Value);
            var skin=new BoneWeight{boneIndex0=selected[0].Key,weight0=selected[0].Value/total};
            if(selected.Length>1){skin.boneIndex1=selected[1].Key;skin.weight1=selected[1].Value/total;}
            if(selected.Length>2){skin.boneIndex2=selected[2].Key;skin.weight2=selected[2].Value/total;}
            return new Surface{position=closest,normal=(normals[a]*bary.x+normals[bb]*bary.y+normals[c]*bary.z).normalized,skin=skin};
        }

        static Vector3 Closest(Vector3 p,Vector3 a,Vector3 b,Vector3 c,out Vector3 bary)
        {
            Vector3 ab=b-a,ac=c-a,ap=p-a;float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
            if(d1<=0&&d2<=0){bary=new Vector3(1,0,0);return a;}
            Vector3 bp=p-b;float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);
            if(d3>=0&&d4<=d3){bary=new Vector3(0,1,0);return b;}
            float vc=d1*d4-d3*d2;
            if(vc<=0&&d1>=0&&d3<=0){float v=d1/(d1-d3);bary=new Vector3(1-v,v,0);return a+v*ab;}
            Vector3 cp=p-c;float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);
            if(d6>=0&&d5<=d6){bary=new Vector3(0,0,1);return c;}
            float vb=d5*d2-d1*d6;
            if(vb<=0&&d2>=0&&d6<=0){float w=d2/(d2-d6);bary=new Vector3(1-w,0,w);return a+w*ac;}
            float va=d3*d6-d5*d4;
            if(va<=0&&(d4-d3)>=0&&(d5-d6)>=0){float w=(d4-d3)/((d4-d3)+(d5-d6));bary=new Vector3(0,1-w,w);return b+w*(c-b);}
            float inverse=1/(va+vb+vc);float vv=vb*inverse,ww=vc*inverse;bary=new Vector3(1-vv-ww,vv,ww);return a+ab*vv+ac*ww;
        }
    }
}
