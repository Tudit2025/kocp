using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Editor
{
    public static partial class ProjectileRosterBuilder
    {
        static Material Surface(string name, Color color, bool emissive = false)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetColor("_BaseColor", color); material.SetFloat("_Metallic", .55f); material.SetFloat("_Smoothness", .42f);
            if (emissive) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * 1.2f); }
            EditorUtility.SetDirty(material); return material;
        }
        static GameObject Body(string id, ProjectileFamily family, ProjectileEffectKind kind)
        {
            var root = new GameObject("Body_" + id);
            var dark = Surface("Graphite", new Color(.075f,.095f,.12f));
            var steel = Surface("Steel", new Color(.38f,.43f,.49f));
            var accent = Surface("Casing_" + kind, ColorFor(kind) * .72f);
            var light = Surface("Signal_" + kind, ColorFor(kind), true);
            void Part(string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material mat, Vector3 rotation = default)
            {
                var part = GameObject.CreatePrimitive(primitive); part.name = name; part.transform.SetParent(root.transform, false);
                part.transform.localPosition = position; part.transform.localScale = scale; part.transform.localRotation = Quaternion.Euler(rotation);
                Object.DestroyImmediate(part.GetComponent<Collider>()); part.GetComponent<Renderer>().sharedMaterial = mat;
            }
            void Ring(float y, float diameter, Material mat)
            { Part("Identification band", PrimitiveType.Cylinder, new Vector3(0,y,0), new Vector3(diameter,.009f,diameter),mat); }
            void Can(float width, float height)
            { Part("Canister", PrimitiveType.Cylinder,Vector3.zero,new Vector3(width,height/2,width),dark); Ring(height/2,width*1.07f,steel); Ring(-height/2,width*1.07f,steel); }
            bool dart = family == ProjectileFamily.Bolt || family == ProjectileFamily.Fragment || id == "skill_trapdart";
            if (dart)
            {
                float length = family == ProjectileFamily.Fragment ? .075f : .44f;
                Part("Shaft", PrimitiveType.Cylinder,Vector3.zero,new Vector3(.012f,length/2,.012f),steel,new Vector3(90,0,0));
                Part("Payload tip", PrimitiveType.Capsule,new Vector3(0,0,length*.48f),new Vector3(.03f,.04f,.03f),accent,new Vector3(90,0,0));
                if (family != ProjectileFamily.Fragment)
                {
                    for(int i=0;i<3;i++) Part("Fletching",PrimitiveType.Cube,new Vector3(0,0,-length*.35f),new Vector3(.09f,.004f,.075f),accent,new Vector3(0,0,i*120));
                    if(kind==ProjectileEffectKind.Direct)
                        for(int i=0;i<3;i++)Part("Broadhead blade",PrimitiveType.Cube,new Vector3(0,0,.19f),new Vector3(.075f,.004f,.075f),steel,new Vector3(0,25,i*120));
                    if(kind==ProjectileEffectKind.Blast)Part("Explosive bulb",PrimitiveType.Sphere,new Vector3(0,0,.19f),new Vector3(.072f,.072f,.095f),accent);
                    if(kind==ProjectileEffectKind.Revealed)
                    {
                        Part("Sensor hub",PrimitiveType.Cylinder,new Vector3(0,0,.17f),new Vector3(.065f,.025f,.065f),dark,new Vector3(90,0,0));
                        for(int i=0;i<3;i++)Part("Sensor whisker",PrimitiveType.Cube,new Vector3(0,0,.17f),new Vector3(.16f,.006f,.01f),light,new Vector3(0,0,i*120));
                    }
                    if(kind==ProjectileEffectKind.Poison)
                        for(int i=-1;i<=1;i+=2)Part("Gas ampoule",PrimitiveType.Capsule,new Vector3(i*.025f,0,.16f),new Vector3(.04f,.06f,.04f),i<0?accent:dark,new Vector3(90,0,0));
                    if(kind==ProjectileEffectKind.Burning)
                        for(int i=0;i<4;i++)Part("Thermite collar",PrimitiveType.Cylinder,new Vector3(0,0,.1f+i*.025f),new Vector3(.065f,.007f,.065f),light,new Vector3(90,0,0));
                }
            }
            else if (family == ProjectileFamily.Rocket)
            {
                Part("Motor",PrimitiveType.Cylinder,new Vector3(0,0,-.07f),new Vector3(.095f,.24f,.095f),dark,new Vector3(90,0,0));
                Part("Warhead",PrimitiveType.Capsule,new Vector3(0,0,.22f),new Vector3(.13f,.13f,.13f),accent,new Vector3(90,0,0));
                for(int i=0;i<4;i++) Part("Stabilizer",PrimitiveType.Cube,new Vector3(0,0,-.25f),new Vector3(.24f,.008f,.12f),steel,new Vector3(0,0,i*90));
                if (kind == ProjectileEffectKind.Cluster)
                    for(int i=0;i<4;i++){ float a=i*Mathf.PI/2; Part("Separable pod",PrimitiveType.Capsule,new Vector3(Mathf.Cos(a)*.075f,Mathf.Sin(a)*.075f,.12f),new Vector3(.055f,.14f,.055f),accent,new Vector3(90,0,0)); }
                for(int i=0;i<(kind==ProjectileEffectKind.Emp?5:2);i++)
                    Part("Warhead stripe",PrimitiveType.Cylinder,new Vector3(0,0,.08f+i*.035f),new Vector3(.145f,.009f,.145f),light,new Vector3(90,0,0));
            }
            else if (family == ProjectileFamily.LauncherRound || family == ProjectileFamily.Submunition || family == ProjectileFamily.Skill)
            {
                Part("Cartridge",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.13f,.11f,.13f),dark,new Vector3(90,0,0));
                Part("Driving band",PrimitiveType.Cylinder,new Vector3(0,0,-.09f),new Vector3(.15f,.014f,.15f),steel,new Vector3(90,0,0));
                Part("Payload nose",kind==ProjectileEffectKind.Fragmentation?PrimitiveType.Cube:PrimitiveType.Sphere,new Vector3(0,0,.1f),new Vector3(.135f,.135f,.135f),accent);
                Part("Identification band",PrimitiveType.Cylinder,new Vector3(0,0,.02f),new Vector3(.143f,.019f,.143f),light,new Vector3(90,0,0));
                if(kind==ProjectileEffectKind.Smoke)
                {
                    Part("Screen canister cap",PrimitiveType.Cylinder,new Vector3(0,0,.13f),new Vector3(.15f,.055f,.15f),steel,new Vector3(90,0,0));
                    for(int i=0;i<6;i++){float a=i*Mathf.PI/3;Part("Vent port",PrimitiveType.Sphere,new Vector3(Mathf.Cos(a)*.045f,Mathf.Sin(a)*.045f,.188f),new Vector3(.025f,.025f,.008f),dark);}
                }
                if(kind==ProjectileEffectKind.Concussion)
                    for(int i=0;i<6;i++){float a=i*Mathf.PI/3;Part("Pressure cage",PrimitiveType.Cube,new Vector3(Mathf.Cos(a)*.07f,Mathf.Sin(a)*.07f,.11f),new Vector3(.024f,.024f,.16f),steel,new Vector3(0,0,i*60));}
                if(kind==ProjectileEffectKind.Healing)
                {
                    Part("Soft delivery cap",PrimitiveType.Cube,new Vector3(0,0,.12f),new Vector3(.12f,.12f,.09f),steel);
                    Part("Medical cross",PrimitiveType.Cube,new Vector3(0,0,.17f),new Vector3(.08f,.024f,.008f),light); Part("Medical cross",PrimitiveType.Cube,new Vector3(0,0,.17f),new Vector3(.024f,.08f,.008f),light);
                    Part("Medical cross",PrimitiveType.Cube,new Vector3(0,.072f,0),new Vector3(.07f,.008f,.022f),light); Part("Medical cross",PrimitiveType.Cube,new Vector3(0,.072f,0),new Vector3(.022f,.008f,.07f),light);
                }
            }
            else
            {
                switch(kind)
                {
                    case ProjectileEffectKind.Blast:
                        Part("Smooth HE shell",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.19f,dark); Ring(0,.2f,accent); break;
                    case ProjectileEffectKind.Fragmentation:
                        Part("Segmented core",PrimitiveType.Sphere,Vector3.zero,new Vector3(.19f,.23f,.19f),dark);
                        for(int row=0;row<4;row++) for(int i=0;i<8;i++)
                        { float a=i*Mathf.PI/4; float radius=row==0||row==3?.067f:.092f; Part("Cast segment",PrimitiveType.Cube,new Vector3(Mathf.Sin(a)*radius,(row-1.5f)*.05f,Mathf.Cos(a)*radius),new Vector3(.058f,.041f,.03f),accent,new Vector3(0,i*45,0)); } break;
                    case ProjectileEffectKind.Burning:
                        Can(.16f,.24f); Ring(-.045f,.169f,accent); Ring(.045f,.169f,accent);
                        for(int i=0;i<6;i++){float a=i*Mathf.PI/3; Part("Heat vent",PrimitiveType.Cube,new Vector3(Mathf.Sin(a)*.081f,0,Mathf.Cos(a)*.081f),new Vector3(.022f,.075f,.006f),light,new Vector3(0,i*60,0));} break;
                    case ProjectileEffectKind.Smoke:
                        Can(.135f,.3f); Ring(0,.14f,accent); Ring(.03f,.14f,accent); Ring(-.03f,.14f,accent);
                        for(int i=0;i<4;i++) Part("Vent",PrimitiveType.Sphere,new Vector3((i%2-.5f)*.06f,.158f,(i/2-.5f)*.06f),new Vector3(.028f,.006f,.028f),dark); break;
                    case ProjectileEffectKind.Concussion:
                        Can(.13f,.25f);
                        for(int i=0;i<6;i++){float a=i*Mathf.PI/3; Part("Slotted cage",PrimitiveType.Cube,new Vector3(Mathf.Sin(a)*.08f,0,Mathf.Cos(a)*.08f),new Vector3(.027f,.25f,.024f),accent,new Vector3(0,i*60,0));} break;
                    case ProjectileEffectKind.Poison:
                        Part("Twin cell A",PrimitiveType.Capsule,new Vector3(-.05f,0,0),new Vector3(.09f,.14f,.12f),accent);
                        Part("Twin cell B",PrimitiveType.Capsule,new Vector3(.05f,0,0),new Vector3(.09f,.14f,.12f),dark);
                        Part("Valve bridge",PrimitiveType.Cube,new Vector3(0,.1f,0),new Vector3(.19f,.035f,.08f),steel); Ring(-.05f,.2f,light); break;
                    case ProjectileEffectKind.Emp:
                        Can(.1f,.23f); for(int i=0;i<4;i++) Ring((i-1.5f)*.052f,.19f,light);
                        for(int i=0;i<4;i++){float a=i*Mathf.PI/2;Part("Insulated brace",PrimitiveType.Cube,new Vector3(Mathf.Cos(a)*.085f,0,Mathf.Sin(a)*.085f),new Vector3(.025f,.26f,.025f),dark);} break;
                    case ProjectileEffectKind.Revealed:
                        Can(.19f,.07f); Ring(.03f,.2f,light);
                        for(int i=0;i<3;i++){float a=i*Mathf.PI*2/3;Part("Sensor lobe",PrimitiveType.Sphere,new Vector3(Mathf.Sin(a)*.085f,.035f,Mathf.Cos(a)*.085f),new Vector3(.095f,.055f,.095f),accent);Part("Antenna",PrimitiveType.Cylinder,new Vector3(Mathf.Sin(a)*.085f,.09f,Mathf.Cos(a)*.085f),new Vector3(.009f,.055f,.009f),steel);} break;
                }
                if(kind!=ProjectileEffectKind.Revealed)
                { Part("Fuse neck",PrimitiveType.Cylinder,new Vector3(0,.15f,0),new Vector3(.065f,.025f,.065f),steel); Part("Safety lever",PrimitiveType.Cube,new Vector3(.04f,.13f,0),new Vector3(.025f,.14f,.085f),steel,new Vector3(0,0,18)); }
            }
            try { return PrefabUtility.SaveAsPrefabAsset(root, Root+"/Prefabs/Body_"+id+".prefab"); } finally { Object.DestroyImmediate(root); }
        }
        static ParticleSystem Effect(ProjectileEffectKind kind, Material smoke, Material dust, Material fire, Material spark, Material flash, ParticleSystem blast)
        {
            if (kind == ProjectileEffectKind.Blast) return blast;
            var root = new GameObject("FX_"+kind); ProjectileLibraryBuilder.RootSystem(root,false);
            var color = ColorFor(kind);
            ParticleSystem E(string name, Material mat, float life, float size, float speed, int count, Color tint)
                => ProjectileLibraryBuilder.System(root,name,mat,false,life,size,speed,count,tint);
            void Ring(string name,float delay,float life,float size,Color tint)
            {
                var ps=E(name,ProjectileLibraryBuilder.Material("WaveRing","circle_03",true),life,size,0,1,tint);
                var main=ps.main; main.startDelay=delay; main.startLifetime=life; main.startSize=size; main.startRotation=0;
                var renderer=ps.GetComponent<ParticleSystemRenderer>(); renderer.renderMode=ParticleSystemRenderMode.HorizontalBillboard;
                var grow=ps.sizeOverLifetime; grow.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.08f,1,1));
                ps.transform.localPosition=Vector3.up*.06f;
            }
            switch(kind)
            {
                case ProjectileEffectKind.Fragmentation: case ProjectileEffectKind.Cluster:
                    E("Separation flash",flash,.09f,1.1f,0,1,new Color(1,.7f,.3f));
                    E("Brief dust",dust,.65f,.55f,2,10,new Color(.42f,.37f,.3f,.5f));
                    var shards=E("Radial metal streaks",spark,.35f,.06f,13,kind==ProjectileEffectKind.Cluster?10:32,color);
                    var sr=shards.GetComponent<ParticleSystemRenderer>();sr.renderMode=ParticleSystemRenderMode.Stretch;sr.lengthScale=4;sr.velocityScale=.04f; break;
                case ProjectileEffectKind.Smoke: case ProjectileEffectKind.Poison:
                    var cloud=E(kind==ProjectileEffectKind.Smoke?"Dense rolling screen":"Low toxic cloud",smoke,kind==ProjectileEffectKind.Smoke?8:6,2.8f,.12f,kind==ProjectileEffectKind.Smoke?65:35,
                        kind==ProjectileEffectKind.Smoke?new Color(.58f,.64f,.68f,.88f):new Color(.37f,.52f,.10f,.65f));
                    var shape=cloud.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=2.5f;shape.scale=new Vector3(1,.48f,1);
                    cloud.transform.localPosition=Vector3.up*.8f;
                    var cm=cloud.main;cm.startLifetime=kind==ProjectileEffectKind.Smoke?8:6;cm.startSize=new ParticleSystem.MinMaxCurve(2.5f,3.5f);
                    var grow=cloud.sizeOverLifetime;grow.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.12f,1),new Keyframe(1,1.1f)));
                    var fade=cloud.colorOverLifetime;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.04f),new GradientAlphaKey(1,.88f),new GradientAlphaKey(0,1)});fade.color=g;
                    if(kind==ProjectileEffectKind.Poison) E("Toxic suspended motes",flash,4,.08f,.6f,22,color); break;
                case ProjectileEffectKind.Burning:
                    Ring("Ignition front",0,.45f,7,color);
                    var flames=E("Ground flame tongues",ProjectileLibraryBuilder.Material("FlameTongue","flame_01",true),1.1f,1.6f,.1f,30,new Color(1,.28f,.025f));
                    var fm=flames.main;fm.duration=5;fm.startRotation=new ParticleSystem.MinMaxCurve(-.2f,.2f);fm.maxParticles=160;
                    fm.startSize3D=true;fm.startSizeX=new ParticleSystem.MinMaxCurve(.8f,1.3f);fm.startSizeY=new ParticleSystem.MinMaxCurve(1.4f,2.3f);fm.startSizeZ=1;
                    flames.GetComponent<ParticleSystemRenderer>().renderMode=ParticleSystemRenderMode.VerticalBillboard;
                    var fe=flames.emission;fe.rateOverTime=65;
                    var fs=flames.shape;fs.shapeType=ParticleSystemShapeType.Circle;fs.rotation=new Vector3(90,0,0);fs.radius=2.8f;
                    var fv=flames.velocityOverLifetime;fv.enabled=true;fv.space=ParticleSystemSimulationSpace.World;fv.y=.8f;
                    var soot=E("Rising soot",smoke,1.2f,1.1f,.3f,12,new Color(.16f,.18f,.2f,.45f));var sm=soot.main;sm.duration=4.5f;var se=soot.emission;se.rateOverTime=8;break;
                case ProjectileEffectKind.Emp:
                    Ring("Electric shockwave",0,.55f,10,color); Ring("Secondary ion front",.12f,.6f,8,color);
                    var arcs=E("Electric spokes",spark,.3f,.16f,10,28,color);var ar=arcs.GetComponent<ParticleSystemRenderer>();ar.renderMode=ParticleSystemRenderMode.Stretch;ar.lengthScale=5;ar.velocityScale=.05f;
                    E("Ion flash",flash,.08f,2,0,1,color);break;
                case ProjectileEffectKind.Revealed:
                    for(int i=0;i<3;i++)Ring("Scanning wave "+i,i*.26f,.8f,10,color);
                    E("Sensor beacon",flash,1.2f,.25f,.8f,6,color);break;
                case ProjectileEffectKind.Concussion:
                    E("White pressure flash",flash,.08f,3.8f,0,1,new Color(1,.95f,.72f));
                    Ring("Pressure shell",0,.25f,9,color);E("Pressure dust",dust,.45f,.65f,7,22,new Color(.8f,.75f,.55f,.35f));break;
                case ProjectileEffectKind.Healing:
                    Ring("Recovery zone",0,1.3f,8,color);Ring("Recovery echo",.2f,1.2f,7,color);
                    string crossPath=Root+"/Materials/RecoverySymbols.mat";
                    var crossMaterial=AssetDatabase.LoadAssetAtPath<Material>(crossPath);
                    if(!crossMaterial){crossMaterial=new Material(spark);AssetDatabase.CreateAsset(crossMaterial,crossPath);}
                    crossMaterial.SetTexture("_BaseMap",Icon(ProjectileEffectKind.Healing));crossMaterial.SetColor("_BaseColor",Color.white);EditorUtility.SetDirty(crossMaterial);
                    var crosses=E("Recovery crosses",crossMaterial,1.2f,.4f,.1f,12,color);var xm=crosses.main;xm.startRotation=0;
                    var xs=crosses.shape;xs.shapeType=ParticleSystemShapeType.Circle;xs.radius=2.4f;xs.rotation=new Vector3(90,0,0);
                    var xv=crosses.velocityOverLifetime;xv.enabled=true;xv.y=1;
                    var motes=E("Rising recovery motes",flash,1,.12f,.4f,28,color);var mv=motes.velocityOverLifetime;mv.enabled=true;mv.y=1.5f;
                    var ms=motes.shape;ms.shapeType=ParticleSystemShapeType.Circle;ms.rotation=new Vector3(90,0,0);ms.radius=2;break;
                case ProjectileEffectKind.Direct:
                    E("Metal hit",spark,.15f,.045f,3,5,new Color(1,.8f,.4f));break;
            }
            return ProjectileLibraryBuilder.Save(root,"FX_"+kind);
        }
    }
}
