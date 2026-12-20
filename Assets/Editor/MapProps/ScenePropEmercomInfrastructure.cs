using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropEmercom
    {
        static void Entrance(string variant)
        {
            using(g.Group("Posts",Vector3.zero))foreach(float x in new[]{-2.15f,2.15f})
            {
                Box(V(x,.09f,0),V(.6f,.18f,.65f),"Concrete_Dark");
                Box(V(x,1.55f,0),V(.16f,2.92f,.16f),Dark);
                foreach(float z in new[]{-.22f,.22f})Bolt(V(x,.185f,z),Vector3.up,.021f);
                Box(V(x,1.12f,-.086f),V(.17f,.3f,.012f),Yellow,false);
                Rod(V(x,.3f,.03f),V(x,1.3f,.44f),.025f,Silver);
                Box(V(x,.06f,.44f),V(.16f,.12f,.22f),Steel);
            }
            using(g.Group("Header",V(-2.15f,3,0)))
            {
                Box(V(0,3.04f,0),V(4.48f,.2f,.18f),Dark);
                foreach(float x in new[]{-1.9f,1.9f})Box(V(x,3.04f,-.1f),V(.36f,.32f,.035f),Silver,false);
                Badge(V(0,3.05f,-.12f),2.65f,"EMERCOM");
            }
        }
        static void Sign(string variant)
        {
            bool hanging=variant.EndsWith("Hanging");
            string word=variant.Replace("Hanging","").Replace("Standing","").ToUpperInvariant();
            if(word=="CAMP")word="EMERCOM";
            float h=hanging?.24f:1.65f,w=word=="COMMAND"||word=="EMERCOM"?1.45f:1.15f;
            using(g.Group("Panel",V(0,h,0)))
            {
                Badge(V(0,h,0),w,word);
                foreach(float x in new[]{-w/2+.065f,w/2-.065f})
                {Bolt(V(x,h+.115f,-.022f),Vector3.back,.012f);Bolt(V(x,h-.115f,-.022f),Vector3.back,.012f);}
                if(hanging)foreach(float x in new[]{-w*.35f,w*.35f})
                    Pipe(V(x,h+.17f,0),V(x,h+.24f,0),.035f,.012f,Silver,16);
            }
            if(!hanging)
            {
                Rod(V(0,.08f,.06f),V(0,h+.1f,.06f),.033f,Dark,true);
                Box(V(0,.055f,0),V(.62f,.11f,.43f),"Concrete_Dark");
                foreach(float x in new[]{-.19f,.19f})Bolt(V(x,.112f,0),Vector3.up,.02f);
            }
        }
        static void FencePanel(bool screen=false,bool gate=false,bool opened=false,bool skipRightPost=false)
        {
            const float width=2.4f,height=2.05f;
            foreach(float x in new[]{-1.25f,1.25f})
            {
                if(skipRightPost&&x>0)continue;
                Box(V(x,.075f,0),V(.48f,.15f,.55f),"Concrete_Dark");
                Rod(V(x,.15f,0),V(x,height,0),.032f,Silver,true);
                foreach(float y in new[]{.45f,1.75f})Box(V(x,y,0),V(.1f,.1f,.07f),Steel,false);
            }
            Vector3 pivot=V(-width/2,.18f,0);
            using(g.Group(gate?"GateLeaf":"Panel",pivot))
            using(g.Transform(pivot,V(0,opened?-95:0,0)))using(g.Transform(-pivot))
            {
                foreach(float x in new[]{-width/2,width/2})Rod(V(x,.2f,0),V(x,2,0),.023f,Silver);
                foreach(float y in new[]{.2f,2f})Rod(V(-width/2,y,0),V(width/2,y,0),.023f,Silver);
                // Coarse welded wire is 3D geometry; a single simplified sheet blocks traversal.
                for(float x=-1.1f;x<1.2f;x+=.2f)g.Beam(V(x,.22f,0),V(x,1.98f,0),.009f,Silver,false);
                for(float y=.35f;y<1.95f;y+=.2f)g.Beam(V(-1.18f,y,.006f),V(1.18f,y,.006f),.009f,Silver,false);
                if(screen)Fabric(V(-1.17f,.28f,-.018f),V(1.17f,.28f,-.018f),V(1.17f,1.93f,-.018f),V(-1.17f,1.93f,-.018f),Navy,12,8,.035f);
                if(gate){Box(V(1.12f,1.1f,-.045f),V(.13f,.13f,.06f),Steel,false);Handle(V(.99f,1.05f,-.085f),.12f,.1f);}
                g.CollisionBox(V(0,1.1f,0),V(width,1.8f,.065f));
            }
        }
        static void Fence(string variant)
        {
            FencePanel(variant=="Screen",variant.StartsWith("Gate"),variant=="GateOpen");
            if(variant=="Corner")using(g.Transform(V(1.25f,0,1.25f),V(0,90,0)))FencePanel(false,false,false,true);
        }
        static void Bag(Vector3 p,float yaw=0)
        {
            using(g.Transform(p,V(0,yaw,0)))
            {
                g.Sphere(V(0,.115f,0),V(.68f,.23f,.34f),Sand,0,false,8,4);
                // Flattened end seams and tied closure give the filled sack a recognisable construction.
                foreach(float x in new[]{-.28f,.28f})Box(V(x,.115f,0),V(.025f,.06f,.29f),"Webbing_Sand",false);
                g.CollisionBox(V(0,.115f,0),V(.61f,.23f,.31f));
            }
        }
        static void Sandbags(string variant)
        {
            if(variant=="Single"){Bag(Vector3.zero);return;}
            int rows=variant.StartsWith("High")?5:3,count=variant=="End"?2:4;
            for(int j=0;j<rows;j++)for(int k=0;k<count;k++)Bag(V((k-(count-1)*.5f)*.61f+(j%2==0?0:.12f),j*.195f,0),j%2==0?0:3);
            if(variant.EndsWith("Corner"))for(int j=0;j<rows;j++)for(int k=1;k<4;k++)Bag(V(.91f,j*.195f,k*.61f),90+(j%2)*3);
        }
        static void Furniture(string variant)
        {
            if(variant.StartsWith("Chair"))
            {
                bool folded=variant=="ChairFolded";float spread=folded?.07f:.24f;
                foreach(float x in new[]{-.24f,.24f})
                {
                    Rod(V(x,.035f,-spread),V(x,.49f,spread),.017f,Silver);
                    Rod(V(x,.035f,spread),V(x,.86f,-spread),.017f,Silver);
                    foreach(float z in new[]{-spread,spread})Foot(V(x,0,z),.065f,.065f);
                    Bolt(V(x,.25f,0),Vector3.right,.02f);
                }
                Fabric(V(-.23f,.48f,-spread),V(.23f,.48f,-spread),V(.23f,.48f,spread),V(-.23f,.48f,spread),Navy,5,4,-.025f);
                Fabric(V(-.23f,.57f,-spread),V(.23f,.57f,-spread),V(.23f,.85f,-spread),V(-.23f,.85f,-spread),Navy,5,4,.025f);
                Rod(V(-.24f,.86f,-spread),V(.24f,.86f,-spread),.017f,Silver);
                g.CollisionBox(V(0,.47f,0),V(.5f,.09f,2*spread+.04f));
            }
            else
            {
                float w=variant=="LongTable"?1.8f:1.1f;
                Box(V(0,.75f,0),V(w,.055f,.72f),White);
                foreach(float x in new[]{-w*.36f,w*.36f})
                {
                    foreach(float s in new[]{-1f,1f}){Rod(V(x,.04f,s*.28f),V(x,.72f,-s*.24f),.024f,Silver);Foot(V(x,0,s*.28f),.09f,.1f);}
                    Rod(V(x,.71f,-.28f),V(x,.71f,.28f),.025f,Silver);Bolt(V(x,.38f,0),Vector3.right,.026f);
                }
                Rod(V(-w*.36f,.32f,0),V(w*.36f,.32f,0),.02f,Silver);
                foreach(float x in new[]{-w/2+.03f,w/2-.03f})Box(V(x,.75f,0),V(.04f,.065f,.72f),Dark,false);
            }
        }
        static void Board(string variant)
        {
            bool table=variant=="Desktop";float baseY=table?.07f:1.05f,w=table?.85f:1.5f,h=table?.6f:1.05f;
            Box(V(0,baseY+h/2,0),V(w,.0f+h,.045f),White);
            foreach(float x in new[]{-w/2,w/2})Box(V(x,baseY+h/2,0),V(.035f,h+.035f,.065f),Silver,false);
            foreach(float y in new[]{baseY,baseY+h})Box(V(0,y,0),V(w,.035f,.065f),Silver,false);
            if(!table)
            {
                foreach(float x in new[]{-w*.35f,w*.35f})
                {Rod(V(x,.04f,0),V(x,baseY+.08f,0),.026f,Dark);Box(V(x,.03f,0),V(.12f,.06f,.65f),Dark);}
            }
            else foreach(float x in new[]{-w*.38f,w*.38f})Rod(V(x,baseY+h*.6f,0),V(x,.025f,.26f),.018f,Silver);
            g.Text("OPS",V(-w*.22f,baseY+h*.82f,-.033f),table?.028f:.04f,Blue);
            for(int k=0;k<3;k++)
            {
                float y=baseY+h*(.2f+.17f*k);
                g.Beam(V(-w*.35f,y,-.032f),V(w*.05f,y,-.032f),.018f,Blue,false);
                g.Beam(V(w*.05f,y,-.032f),V(w*.19f,y+.08f,-.032f),.018f,Blue,false);
                Box(V(w*.32f,y,-.035f),V(w*.16f,.095f,.015f),Grey,false);
                Bolt(V(w*.32f,y+.034f,-.046f),Vector3.back,.01f);
            }
        }
        static void PalletBase()
        {
            foreach(float x in new[]{-.45f,0,.45f})foreach(float z in new[]{-.36f,.36f})Box(V(x,.085f,z),V(.16f,.13f,.16f),"Wood_Dark");
            foreach(float x in new[]{-.45f,0,.45f})Box(V(x,.02f,0),V(.17f,.04f,1),"Wood_Natural");
            for(int k=0;k<5;k++)Box(V(-.48f+k*.24f,.17f,0),V(.22f,.04f,1),"Wood_Natural");
            foreach(float x in new[]{-.45f,0,.45f})foreach(float z in new[]{-.36f,.36f})Bolt(V(x,.192f,z),Vector3.up,.009f);
        }
        static void CargoBox(Vector3 p,Vector3 size)
        {
            Box(p,size,"Wood_Natural");
            foreach(float x in new[]{-size.x*.4f,size.x*.4f})
            {Box(p+V(x,0,-size.z/2-.015f),V(.055f,size.y,.03f),"Wood_Dark",false);Box(p+V(x,0,size.z/2+.015f),V(.055f,size.y,.03f),"Wood_Dark",false);}
            foreach(float y in new[]{-size.y*.4f,size.y*.4f})Box(p+V(0,y,-size.z/2-.02f),V(size.x,.04f,.03f),"Wood_Dark",false);
            Straps(p,size.x,size.y,size.z);
        }
        static void Pallet(string variant)
        {
            PalletBase();
            if(variant=="Empty")return;
            if(variant=="Crates")
            {
                for(int k=0;k<2;k++)foreach(float x in new[]{-.285f,.285f})CargoBox(V(x,.4f+k*.43f,0),V(.53f,.4f,.84f));
            }
            else
            {
                CargoBox(V(0,.48f,0),V(1.04f,.58f,.84f));
                Fabric(V(-.58f,.85f,-.48f),V(.58f,.85f,-.48f),V(.58f,.85f,.48f),V(-.58f,.85f,.48f),Navy,8,6,.045f);
                foreach(float z in new[]{-.48f,.48f})Fabric(V(-.58f,.3f,z),V(.58f,.3f,z),V(.58f,.85f,z),V(-.58f,.85f,z),Navy,8,4,.035f);
                foreach(float x in new[]{-.58f,.58f})Fabric(V(x,.3f,-.48f),V(x,.3f,.48f),V(x,.85f,.48f),V(x,.85f,-.48f),Navy,6,4,.035f);
                Straps(V(0,.535f,0),1.19f,.66f,1);
            }
        }
    }
}
