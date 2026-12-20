using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    // Deterministic metre-scale modelling. Only materials from the supplied library are used.
    public static partial class ScenePropEmercom
    {
        static ScenePropGeometry g;
        const string Navy="Cloth_Navy", Ivory="Cloth_Ivory", Grey="Cloth_Grey", Sand="Tactical_Sand",
            Olive="PaintedMetal_Olive", Silver="Metal_Silver", Steel="Metal_Gunmetal", Dark="PaintedMetal_Charcoal",
            White="Polymer_Ivory", Black="Rubber_HardBlack", Blue="PaintedMetal_Blue", Yellow="PaintedMetal_Yellow";
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static void Box(Vector3 p,Vector3 size,string mat,bool solid=true)=>g.Box(p,size,mat,solid);
        static void Rod(Vector3 a,Vector3 b,float r,string mat,bool solid=false,int sides=12)
        {
            using(g.Transform(a,Quaternion.FromToRotation(Vector3.up,b-a).eulerAngles))
                g.Cylinder(Vector3.zero,r,(b-a).magnitude,mat,sides,-1,solid);
        }
        static void Cable(float radius,string mat,params Vector3[] points)
        {for(int i=1;i<points.Length;i++)Rod(points[i-1],points[i],radius,mat,false,4);}
        static void Bolt(Vector3 p,Vector3 axis,float radius=.014f)
        {Rod(p,p+axis*.012f,radius,Silver,false,4);}
        static void Foot(Vector3 p,float w=.14f,float d=.14f)
        {Box(p+V(0,.025f,0),V(w,.05f,d),Black,false);}
        static void Handle(Vector3 p,float w=.22f,float h=.1f,string mat=Silver)
        {Cable(.014f,mat,p+V(-w/2,0,0),p+V(-w/2,h,0),p+V(w/2,h,0),p+V(w/2,0,0));}
        static void Wheel(Vector3 center,float radius=.065f,float width=.04f)
        {
            Rod(center-V(width/2,0,0),center+V(width/2,0,0),radius,Black,false,12);
            Rod(center-V(width*.6f,0,0),center+V(width*.6f,0,0),radius*.48f,Silver,false,8);
            Box(center+V(0,radius*.85f,0),V(width+.025f,.07f,.06f),Silver,false);
        }
        // A closed, consistently oriented panel; both sides and all cut edges have real thickness.
        // The control grid describes fabric tension, rather than uniformly subdividing flat hard surfaces.
        static void Fabric(Vector3 a,Vector3 b,Vector3 c,Vector3 d,string mat,int nx=6,int ny=3,float sag=.025f,float thickness=.018f)
        {
            var v=new List<Vector3>();var t=new List<int>();
            Vector3 normal=Vector3.Cross(b-a,d-a).normalized;
            int count=(nx+1)*(ny+1);
            for(int side=0;side<2;side++)for(int y=0;y<=ny;y++)for(int x=0;x<=nx;x++)
            {
                float u=x/(float)nx,w=y/(float)ny;
                Vector3 p=Vector3.Lerp(Vector3.Lerp(a,b,u),Vector3.Lerp(d,c,u),w);
                p+=normal*(sag*Mathf.Sin(u*Mathf.PI)*Mathf.Sin(w*Mathf.PI)+(side==0?0:-thickness));v.Add(p);
            }
            for(int y=0;y<ny;y++)for(int x=0;x<nx;x++)
            {int p=y*(nx+1)+x,q=p+1,r=p+nx+2,s=p+nx+1;t.AddRange(new[]{p,q,r,p,r,s,p+count,r+count,q+count,p+count,s+count,r+count});}
            var edge=new List<int>();for(int x=0;x<=nx;x++)edge.Add(x);
            for(int y=1;y<=ny;y++)edge.Add(y*(nx+1)+nx);
            for(int x=nx-1;x>=0;x--)edge.Add(ny*(nx+1)+x);
            for(int y=ny-1;y>0;y--)edge.Add(y*(nx+1));
            for(int k=0;k<edge.Count;k++){int a0=edge[k],b0=edge[(k+1)%edge.Count];t.AddRange(new[]{a0,b0+count,b0,a0,a0+count,b0+count});}
            g.Raw(v.ToArray(),t.ToArray(),mat,false);
        }
        static void Plate(Vector3[] outline,float thickness,string mat)
        {
            Vector3 n=Vector3.Cross(outline[1]-outline[0],outline[2]-outline[0]).normalized;
            var v=new List<Vector3>(outline);foreach(Vector3 p in outline)v.Add(p-n*thickness);
            var t=new List<int>();int m=outline.Length;
            for(int j=1;j<m-1;j++)t.AddRange(new[]{0,j,j+1,m,m+j+1,m+j});
            for(int j=0;j<m;j++){int k=(j+1)%m;t.AddRange(new[]{j,m+k,k,j,m+j,m+k});}
            g.Raw(v.ToArray(),t.ToArray(),mat,false);
        }
        // Open pipe with a physical lip and interior, using a closed radial cross-section.
        static void Pipe(Vector3 a,Vector3 b,float radius,float wall,string mat,int segments=24)
        {
            using(g.Transform(a,Quaternion.FromToRotation(Vector3.up,b-a).eulerAngles))
            {
                float h=(b-a).magnitude;var v=new List<Vector3>();var t=new List<int>();
                foreach(Vector2 p in new[]{new Vector2(radius,0),new Vector2(radius,h),new Vector2(radius-wall,h),new Vector2(radius-wall,0)})
                    for(int k=0;k<segments;k++){float theta=k*2*Mathf.PI/segments;v.Add(V(p.x*Mathf.Cos(theta),p.y,p.x*Mathf.Sin(theta)));}
                for(int row=0;row<4;row++)for(int k=0;k<segments;k++)
                {int a0=row*segments+k,b0=row*segments+(k+1)%segments,c0=((row+1)%4)*segments+k,d0=((row+1)%4)*segments+(k+1)%segments;t.AddRange(new[]{a0,c0,d0,a0,d0,b0});}
                g.Raw(v.ToArray(),t.ToArray(),mat,false);
            }
        }
        static void Tray(Vector3 p,float w,float d,string mat=Silver)
        {
            Box(p,V(w,.035f,d),mat);
            foreach(float x in new[]{-w/2,w/2})Box(p+V(x,.045f,0),V(.025f,.09f,d),mat,false);
            foreach(float z in new[]{-d/2,d/2})Box(p+V(0,.045f,z),V(w,.09f,.025f),mat,false);
        }
        static void Cross(Vector3 p,float size,string mat=Blue)
        {Box(p,V(size,.075f,.014f),mat,false);Box(p,V(.075f,size,.016f),mat,false);}
        static readonly Dictionary<char,string> CampGlyphs=new Dictionary<char,string>
        {
            ['A']="010101111101101",['C']="111100100100111",['D']="110101101101110",['E']="111100110100111",
            ['I']="111010010010111",['L']="100100100100111",['M']="101111111101101",['N']="101111111111101",
            ['O']="111101101101111",['R']="110101110101101",['S']="111100111001111",['T']="111010010010010"
        };
        static void CampText(string text,Vector3 p,float pixel)
        {
            // Small fabric name patches use simple extruded pixel glyphs; no hidden bevel triangles.
            for(int k=0;k<text.Length;k++)for(int y=0;y<5;y++)for(int x=0;x<3;x++)
                if(CampGlyphs[text[k]][y*3+x]=='1')g.SharpBox(p+V((k*4+x-(text.Length*4-2)*.5f)*pixel,(2-y)*pixel,0),V(pixel*.88f,pixel*.88f,.012f),"Court_LineWhite",false);
        }
        static void Badge(Vector3 p,float w,string text,string mat=Blue,bool fabricPatch=false)
        {
            Box(p,V(w,.34f,.035f),mat,false);
            float pixel=Mathf.Min(.047f,w/(text.Length*4+2));
            if(fabricPatch)CampText(text,p+V(0,0,-.026f),pixel);
            else g.Text(text,p+V(0,0,-.026f),pixel,"Court_LineWhite");
        }
        static void Straps(Vector3 p,float width,float height,float depth,string mat="Webbing_Olive")
        {
            foreach(float x in new[]{-width*.28f,width*.28f})
            {
                Box(p+V(x,height/2+.009f,0),V(.035f,.018f,depth+.02f),mat,false);
                foreach(float z in new[]{-depth/2-.009f,depth/2+.009f})Box(p+V(x,0,z),V(.035f,height,.018f),mat,false);
                Box(p+V(x,height*.2f,-depth/2-.022f),V(.06f,.075f,.018f),Silver,false);
            }
        }
        public static void Build(ScenePropGeometry geometry,string id,string variant)
        {
            g=geometry;
            switch(id)
            {
                case "em_medtent":Tent(6,8,3.35f,variant=="Closed","MEDICAL");break;
                case "em_commandtent":Tent(4,6,3.05f,variant=="Closed","COMMAND");break;
                case "em_sleeptent":Tent(4,4,2.85f,variant=="Closed","REST");break;
                case "em_canopy":Canopy(variant);break;
                case "em_corridor":Corridor(variant);break;
                case "em_floor":Floor(variant);break;
                case "em_entry":Entrance(variant);break;
                case "em_sign":Sign(variant);break;
                case "em_fence":Fence(variant);break;
                case "em_sandbag":Sandbags(variant);break;
                case "em_cot":Cot(variant);break;
                case "em_stretcher":Stretcher(variant);break;
                case "em_medcart":MedicalCart(variant);break;
                case "em_medcase":MedicalCase(variant);break;
                case "em_iv":IV(variant);break;
                case "em_screen":Screen(variant);break;
                case "em_oxygen":Oxygen(variant);break;
                case "em_furniture":Furniture(variant);break;
                case "em_board":Board(variant);break;
                case "em_generator":Generator(variant);break;
                case "em_light":LightStand(variant);break;
                case "em_power":Power(variant);break;
                case "em_pallet":Pallet(variant);break;
                case "em_water":Water(variant);break;
                case "em_fuel":Fuel(variant);break;
                case "em_sink":Sink(variant);break;
                case "em_toilet":Toilet(variant);break;
                case "em_litter":Litter(variant);break;
                default:throw new ArgumentException("Unknown Emercom asset: "+id);
            }
        }
    }
}
