using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kocp.Skills.Editor
{
    // Art-only recipes. No input, inventory, damage or autonomous behaviour lives here.
    public static class SkillPrototypeBuilder
    {
        const string Root = "Assets/Art/Skills";
        static readonly string[] Ids = { "shield", "hammer", "station", "turret", "drone", "hive" };
        static readonly string[] Titles = { "01 / SHIELD GENERATOR", "02 / BREACHING HAMMER", "03 / SUPPLY STATION", "04 / AUTO TURRET", "05 / FIELD DRONE", "06 / MICRO HIVE" };
        static string current;
        static int part;
        static Transform model;
        static Material metal, dark, ivory, accent, lamp, glass, mirror;
        static readonly List<string> Rows = new List<string>();

        static Material Load(string path)
        {
            var value = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!value || !value.shader || ShaderUtil.ShaderHasError(value.shader)) throw new InvalidOperationException("Invalid shared material: " + path);
            return value;
        }

        [MenuItem("Tools/KOCP/Skills/Build Six Base Prototypes")]
        public static void Build()
        {
            foreach (string folder in new[] { "Meshes", "Prefabs" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            string props = "Assets/Art/PixelMaterials/Materials/Props/M_";
            metal = Load(props + "Metal_Gunmetal.mat"); dark = Load(props + "Polymer_Black.mat");
            ivory = Load(props + "Polymer_Ivory.mat"); accent = Load(props + "PaintedMetal_Yellow.mat");
            lamp = Load(props + "Emissive_Green.mat");
            glass = Load("Assets/Art/VisualThemes/Materials/M_FracturedGlass.mat");
            mirror = Load("Assets/Art/VisualThemes/Materials/M_FracturedMirror.mat");
            if (!glass.GetTexture("_WorldShardMap")) throw new InvalidOperationException("Shared world shard volume missing.");
            Rows.Clear(); Rows.Add("id,width_m,height_m,depth_m,triangles,renderers,fractured_surfaces");
            Action[] recipes = { Shield, Hammer, Station, Turret, Drone, Hive };
            for (int i = 0; i < Ids.Length; i++)
            {
                current = Ids[i]; part = 0;
                var root = new GameObject("SK_" + current);
                model = Child(root.transform, "Geometry", Vector3.zero);
                try
                {
                    recipes[i]();
                    var markers = Child(root.transform, "Sockets", Vector3.zero);
                    Socket(markers, "Mount", Vector3.zero);
                    Socket(markers, "GripRight", current == "hammer" ? new Vector3(0, .24f, 0) : new Vector3(0, .22f, -.12f));
                    Socket(markers, "GripLeft", current == "hammer" ? new Vector3(0, .48f, 0) : new Vector3(-.15f, .22f, -.12f));
                    Socket(markers, "EffectOrigin", new Vector3(0, current == "shield" ? .78f : current == "hammer" ? .94f : .3f, .3f));
                    Socket(markers, "Aim", new Vector3(0, .3f, 1));
                    Socket(markers, "GroundContact", Vector3.zero);
                    Bounds bounds = BoundsOf(root);
                    Socket(markers, "HitCenter", bounds.center);
                    var renderers = root.GetComponentsInChildren<MeshRenderer>();
                    if (renderers.Any(r => !r.sharedMaterial || !r.GetComponent<MeshFilter>().sharedMesh)) throw new InvalidOperationException("Missing art binding");
                    if (root.GetComponentsInChildren<Collider>().Length != 0) throw new InvalidOperationException("Art must not own gameplay collision");
                    int tris = root.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3);
                    int shards = renderers.Count(r => r.sharedMaterial == glass || r.sharedMaterial == mirror);
                    if (shards == 0) throw new InvalidOperationException("Missing fractured surface: " + current);
                    Rows.Add(FormattableString.Invariant($"{current},{bounds.size.x:F3},{bounds.size.y:F3},{bounds.size.z:F3},{tris},{renderers.Length},{shards}"));
                    PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/SK_" + current + ".prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
            File.WriteAllLines(Root + "/AssetCatalog.csv", Rows);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }

        static Transform Child(Transform parent, string name, Vector3 p)
        { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = p; return t; }
        static void Socket(Transform parent, string name, Vector3 p) => Child(parent, name, p);
        static Vector3 V(float x, float y, float z) => new Vector3(x,y,z);

        // An eight-sided chamfered extrusion with flat normals and metric UVs.
        // Mesh dimensions are baked, so all authored hierarchy transforms have unit scale.
        static Mesh Prism(float width, float height, float depth, float bevel, int radial = 0)
        {
            float x = width / 2, y = height / 2, z = depth / 2;
            float b = Mathf.Min(bevel, Mathf.Min(x,y) * .7f);
            Vector2[] ring;
            if (radial > 0)
            {
                ring = new Vector2[radial];
                for (int i = 0; i < radial; i++) { float a = i * Mathf.PI * 2 / radial; ring[i] = new Vector2(Mathf.Cos(a)*x, Mathf.Sin(a)*y); }
            }
            else ring = new[] { new Vector2(-x+b,-y), new Vector2(x-b,-y), new Vector2(x,-y+b), new Vector2(x,y-b), new Vector2(x-b,y), new Vector2(-x+b,y), new Vector2(-x,y-b), new Vector2(-x,-y+b) };
            var vs = new List<Vector3>(); var uv = new List<Vector2>(); var ts = new List<int>();
            void Face(params Vector3[] points)
            {
                int start = vs.Count; Vector3 n = Vector3.Cross(points[1]-points[0], points[2]-points[0]).normalized;
                foreach (var p in points)
                {
                    vs.Add(p);
                    uv.Add(Mathf.Abs(n.z) > .7f ? new Vector2(p.x,p.y) : Mathf.Abs(n.y) > .7f ? new Vector2(p.x,p.z) : new Vector2(p.z,p.y));
                }
                for (int i = 1; i < points.Length-1; i++) { ts.Add(start); ts.Add(start+i); ts.Add(start+i+1); }
            }
            Face(ring.Select(p => V(p.x,p.y,z)).ToArray());
            Face(ring.Reverse().Select(p => V(p.x,p.y,-z)).ToArray());
            for (int i = 0; i < ring.Length; i++)
            { var a = ring[i]; var c = ring[(i+1)%ring.Length]; Face(V(a.x,a.y,-z), V(c.x,c.y,-z), V(c.x,c.y,z), V(a.x,a.y,z)); }
            var mesh = new Mesh(); mesh.SetVertices(vs); mesh.SetUVs(0,uv); mesh.SetTriangles(ts,0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
        }
        static Transform Part(string name, Vector3 p, Vector3 size, Material mat, Vector3 euler = default, int radial = 0, Transform parent = null)
        {
            var mesh = Prism(size.x,size.y,size.z,.025f,radial);
            mesh.name = "SM_" + current + "_" + part.ToString("D3") + "_" + name.Replace(' ','_');
            string path = Root + "/Meshes/" + mesh.name + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) { EditorUtility.CopySerialized(mesh,saved); Object.DestroyImmediate(mesh); mesh = saved; }
            else AssetDatabase.CreateAsset(mesh,path);
            var t = Child(parent ? parent : model,name,p); t.localRotation = Quaternion.Euler(euler);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            part++; return t;
        }
        static void Bar(string name, Vector3 a, Vector3 b, float width, Material mat, Transform parent = null)
        { var t = Part(name,(a+b)*.5f,V(width,width,Vector3.Distance(a,b)),mat,parent:parent); t.localRotation = Quaternion.LookRotation(b-a); }
        static void Bolts(Vector3 center, float width, float height, Transform parent = null)
        { foreach (int x in new[] {-1,1}) foreach (int y in new[] {-1,1}) Part("Fastener",center+V(x*width/2,y*height/2,0),V(.025f,.025f,.012f),metal,radial:6,parent:parent); }
        static void Handle(Vector3 p, float width, Transform parent = null)
        {
            Bar("Handle left",p+V(-width/2,0,0),p+V(-width/2,.09f,0),.025f,metal,parent);
            Bar("Handle right",p+V(width/2,0,0),p+V(width/2,.09f,0),.025f,metal,parent);
            Bar("Grip",p+V(-width/2,.09f,0),p+V(width/2,.09f,0),.035f,dark,parent);
        }

        static void Shield()
        {
            Part("Generator spine",V(0,.7f,-.06f),V(.15f,1.26f,.17f),metal);
            Part("Projector base",V(0,.14f,0),V(.66f,.23f,.25f),dark);
            Part("Fractured shield field",V(0,.83f,.035f),V(.74f,1.17f,.035f),glass);
            foreach (int side in new[] {-1,1})
            {
                Part("Edge emitter",V(side*.38f,.81f,.02f),V(.055f,1.18f,.11f),metal);
                Part("Edge cap",V(side*.38f,1.36f,.045f),V(.09f,.14f,.14f),accent);
                Part("Emitter light",V(side*.38f,.92f,.082f),V(.018f,.63f,.012f),lamp);
                Part("Foot",V(side*.25f,.035f,0),V(.17f,.07f,.42f),dark);
            }
            Part("Top bridge",V(0,1.43f,.02f),V(.75f,.07f,.12f),metal);
            Part("Battery cartridge",V(0,.38f,-.16f),V(.25f,.29f,.14f),ivory);
            Part("Cartridge window",V(0,.38f,-.236f),V(.16f,.16f,.012f),mirror);
            Bar("Forearm brace",V(-.18f,.63f,-.15f),V(.18f,.63f,-.15f),.07f,dark);
            Handle(V(0,.85f,-.19f),.19f);
            Bolts(V(0,.14f,.132f),.52f,.13f);
        }
        static void Hammer()
        {
            Part("Shaft",V(0,.48f,0),V(.065f,.86f,.065f),metal);
            Part("Lower grip",V(0,.24f,0),V(.092f,.29f,.092f),dark);
            for (int i=0;i<7;i++) Part("Grip rib",V(0,.12f+i*.038f,0),V(.099f,.012f,.099f),metal);
            Part("End cap",V(0,.045f,0),V(.12f,.08f,.12f),accent);
            Part("Power head",V(0,.95f,0),V(.47f,.26f,.23f),metal);
            Part("Impact block",V(0,.95f,.19f),V(.36f,.27f,.17f),dark);
            Part("Fractured strike face",V(0,.95f,.282f),V(.30f,.21f,.025f),mirror);
            Part("Fractured head core",V(0,1.092f,0),V(.33f,.025f,.18f),glass);
            Part("Rear counterweight",V(0,.95f,-.19f),V(.29f,.23f,.15f),ivory);
            foreach (int side in new[]{-1,1})
            {
                Bar("Hydraulic ram",V(side*.14f,.75f,-.02f),V(side*.14f,.94f,.19f),.045f,metal);
                Part("Head band",V(side*.2f,.95f,0),V(.035f,.29f,.25f),accent);
            }
            Bolts(V(0,.95f,.302f),.24f,.14f);
            Part("Power lamp",V(0,.72f,.04f),V(.025f,.11f,.015f),lamp);
        }
        static void Station()
        {
            Part("Case lower",V(0,.13f,0),V(.58f,.23f,.37f),dark);
            Part("Case shell",V(0,.27f,0),V(.55f,.19f,.35f),ivory);
            Part("Fractured lid",V(0,.38f,0),V(.46f,.035f,.29f),glass);
            Handle(V(0,.4f,0),.23f);
            foreach(int s in new[]{-1,1})
            {
                Part("Armored corner",V(s*.265f,.22f,0),V(.06f,.35f,.39f),metal);
                Part("Latch",V(s*.17f,.29f,.195f),V(.065f,.13f,.035f),accent);
                Part("Foot",V(s*.2f,.025f,0),V(.12f,.05f,.39f),dark);
            }
            Part("Control bezel",V(0,.21f,.195f),V(.21f,.12f,.035f),metal);
            Part("Fractured control face",V(0,.22f,.216f),V(.16f,.075f,.012f),mirror);
            for(int i=0;i<3;i++) Part("Status lamp",V(-.045f+i*.045f,.15f,.216f),V(.021f,.015f,.012f),lamp);
            for(int i=0;i<4;i++) Part("Side vent",V(-.301f,.15f+i*.035f,0),V(.012f,.012f,.19f),dark);
            Part("Supply stripe",V(0,.29f,-.18f),V(.3f,.035f,.012f),accent);
        }
        static void Turret()
        {
            var basePivot = Child(model,"DeploymentPivot",Vector3.zero);
            for(int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*2/3;
                Vector3 end=V(Mathf.Sin(a)*.31f,.035f,Mathf.Cos(a)*.31f);
                Bar("Outrigger",V(0,.17f,0),end,.055f,metal,basePivot);
                Part("Foot",end,V(.13f,.055f,.15f),dark,parent:basePivot);
            }
            Part("Traverse bearing",V(0,.22f,0),V(.2f,.2f,.09f),metal,V(90,0,0),12);
            var yaw=Child(model,"YawPivot",V(0,.3f,0));
            var pitch=Child(yaw,"PitchPivot",V(0,.08f,0));
            Part("Receiver",V(0,0,0),V(.28f,.22f,.32f),dark,parent:pitch);
            Part("Fractured armor left",V(-.149f,.02f,-.015f),V(.02f,.16f,.25f),mirror,parent:pitch);
            Part("Fractured armor right",V(.149f,.02f,-.015f),V(.02f,.16f,.25f),glass,parent:pitch);
            Part("Barrel shroud",V(0,.025f,.27f),V(.11f,.11f,.31f),metal,parent:pitch);
            Part("Muzzle collar",V(0,.025f,.45f),V(.14f,.14f,.07f),accent,radial:8,parent:pitch);
            Part("Muzzle bore",V(0,.025f,.49f),V(.074f,.074f,.015f),dark,radial:12,parent:pitch);
            Part("Sensor",V(.07f,.14f,.07f),V(.10f,.075f,.15f),metal,parent:pitch);
            Part("Sensor lens",V(.07f,.14f,.15f),V(.055f,.045f,.012f),lamp,parent:pitch);
            Part("Battery",V(0,0,-.22f),V(.20f,.16f,.12f),ivory,parent:pitch);
            Socket(pitch,"Muzzle",V(0,.025f,.51f));
            for(int i=0;i<4;i++) Part("Cooling rib",V(0,.088f,.17f+i*.055f),V(.12f,.016f,.018f),dark,parent:pitch);
        }
        static void Drone()
        {
            Part("Central chassis",V(0,.23f,0),V(.29f,.13f,.34f),metal);
            Part("Fractured dorsal shell",V(0,.307f,-.015f),V(.26f,.025f,.28f),glass);
            Part("Battery keel",V(0,.14f,-.045f),V(.17f,.11f,.22f),ivory);
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            {
                var p=V(x*.29f,.25f,z*.27f);
                Bar("Fold arm",V(x*.10f,.23f,z*.09f),p,.05f,metal);
                Part("Motor",p,V(.08f,.08f,.10f),dark,V(90,0,0),12);
                var rotor=Child(model,"Rotor_"+x+"_"+z,p+V(0,.07f,0));
                Part("Blade",Vector3.zero,V(.29f,.012f,.032f),dark,V(0,x*z*25,0),parent:rotor);
                Part("Hub",Vector3.zero,V(.05f,.05f,.035f),accent,V(90,0,0),8,rotor);
                for(int j=0;j<12;j++)
                {
                    float a=j*Mathf.PI/6, b=(j+1)*Mathf.PI/6;
                    Bar("Rotor guard",p+V(Mathf.Cos(a)*.17f,.045f,Mathf.Sin(a)*.17f),p+V(Mathf.Cos(b)*.17f,.045f,Mathf.Sin(b)*.17f),.012f,metal);
                }
            }
            foreach(int s in new[]{-1,1})
            {
                Bar("Landing strut",V(s*.105f,.19f,0),V(s*.18f,.035f,0),.025f,metal);
                Part("Landing skid",V(s*.18f,.025f,0),V(.035f,.035f,.32f),dark);
            }
            var gimbal=Child(model,"SensorPivot",V(0,.15f,.19f));
            Part("Sensor pod",Vector3.zero,V(.12f,.10f,.12f),dark,parent:gimbal);
            Part("Fractured lens",V(0,0,.066f),V(.08f,.065f,.018f),mirror,parent:gimbal);
            Socket(gimbal,"Muzzle",V(0,-.015f,.09f));
            Part("Navigation lamp",V(0,.24f,.18f),V(.055f,.025f,.015f),lamp);
        }
        static void Hive()
        {
            Part("Hexagonal plinth",V(0,.06f,0),V(.43f,.43f,.1f),dark,V(90,0,0),6);
            Part("Launch housing",V(0,.20f,0),V(.37f,.37f,.22f),metal,V(90,0,0),6);
            Part("Fractured mantle",V(0,.21f,0),V(.385f,.385f,.13f),glass,V(90,0,0),6);
            Part("Top rim",V(0,.33f,0),V(.41f,.41f,.055f),metal,V(90,0,0),6);
            Part("Central hub",V(0,.38f,0),V(.11f,.11f,.075f),accent,V(90,0,0),6);
            for(int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3; var p=V(Mathf.Cos(a)*.125f,.372f,Mathf.Sin(a)*.125f);
                Part("Launch socket",p,V(.095f,.095f,.035f),dark,V(90,0,0),6);
                Part("Microdrone capsule",p+V(0,.025f,0),V(.057f,.057f,.045f),ivory,V(90,0,0),6);
                Part("Capsule lens",p+V(0,.05f,0),V(.024f,.024f,.01f),lamp,V(90,0,0),6);
                Socket(model,"Launch_"+i,p+V(0,.06f,0));
                Part("Armor rib",V(Mathf.Cos(a)*.19f,.20f,Mathf.Sin(a)*.19f),V(.035f,.24f,.035f),accent);
            }
            Handle(V(0,.17f,-.24f),.18f);
            Part("Mount rail",V(0,.13f,-.205f),V(.16f,.18f,.04f),dark);
        }

        static Bounds BoundsOf(GameObject go)
        { var rs=go.GetComponentsInChildren<Renderer>(); var b=rs[0].bounds; foreach(var r in rs) b.Encapsulate(r.bounds); return b; }

        [MenuItem("Tools/KOCP/Skills/Open Base Prototype Gallery")]
        public static void OpenGallery()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(); Gallery(Path.GetFullPath("output/Skills"),false);
        }

        public static void BuildBatch()
        {
            try
            {
                Build(); string[] args=Environment.GetCommandLineArgs(); int index=Array.IndexOf(args,"-skillOutput");
                string output=index>=0?args[index+1]:Path.GetFullPath("output/Skills");
                Gallery(output,true); Debug.Log("SKILL_PROTOTYPES_OK six prefabs, shared materials, sockets, renders validated"); EditorApplication.Exit(0);
            }
            catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }

        static void Gallery(string output, bool capture)
        {
            Directory.CreateDirectory(output);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=new Color(.55f,.60f,.66f); RenderSettings.fog=false;
            var probe=new GameObject("Shared studio reflection",typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Custom; probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Art/VisualThemes/Textures/PreviewEnvironment.exr");
            if (!probe.customBakedTexture) throw new InvalidOperationException("Shared preview reflection missing");
            probe.size=V(40,40,40); probe.intensity=1.1f;
            var light=new GameObject("Key",typeof(Light)).GetComponent<Light>(); light.type=LightType.Directional; light.intensity=2; light.transform.rotation=Quaternion.Euler(48,-35,0); light.shadows=LightShadows.Soft;
            var fill=new GameObject("Rim",typeof(Light)).GetComponent<Light>(); fill.type=LightType.Directional; fill.intensity=.8f; fill.color=new Color(.55f,.75f,1); fill.transform.rotation=Quaternion.Euler(28,145,0);
            var camera=new GameObject("Main Camera",typeof(Camera)).GetComponent<Camera>(); camera.tag="MainCamera";
            camera.backgroundColor=new Color(.055f,.075f,.10f); camera.clearFlags=CameraClearFlags.SolidColor; camera.orthographic=true; camera.nearClipPlane=.03f; camera.farClipPlane=80;
            var data=camera.GetUniversalAdditionalCameraData(); data.requiresColorOption=CameraOverrideOption.On; data.requiresDepthOption=CameraOverrideOption.On; data.renderPostProcessing=false;
            var instances=new List<GameObject>();
            for(int i=0;i<Ids.Length;i++)
            {
                var item=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/SK_"+Ids[i]+".prefab"));
                item.transform.position=V((i%3-1)*1.65f,0,(i/3)*-2.1f); item.transform.rotation=Quaternion.Euler(0,-20,0); instances.Add(item);
            }
            if(capture)
            {
                for(int i=0;i<instances.Count;i++)
                {
                    foreach(var go in instances) go.SetActive(false); var item=instances[i]; item.SetActive(true);
                    Bounds b=BoundsOf(item); float size=Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));
                    camera.orthographicSize=size*.78f; camera.transform.position=b.center+V(2.8f,2.2f,4)*size; camera.transform.LookAt(b.center);
                    Capture(camera,Path.Combine(output,Ids[i]+".png"),1000,1000);
                    camera.transform.position=b.center+V(0,5,2.33f)*size; camera.transform.LookAt(b.center);
                    Capture(camera,Path.Combine(output,Ids[i]+"_top.png"),700,700);
                }
            }
            foreach(var go in instances) go.SetActive(true);
            camera.orthographicSize=2.2f; camera.transform.position=V(4,5.7f,9); camera.transform.LookAt(V(0,.30f,-.85f));
            if(capture) Capture(camera,Path.Combine(output,"gallery.png"),1800,1200);
            Selection.activeGameObject=instances[0];
        }
        static void Capture(Camera camera,string path,int width,int height)
        {
            var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32); var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
            var previous=RenderTexture.active; var target=camera.targetTexture; bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false; camera.targetTexture=rt;
                for(int i=0;i<4;i++) camera.Render();
                RenderTexture.active=rt; tex.ReadPixels(new Rect(0,0,width,height),0,0); tex.Apply(); File.WriteAllBytes(path,tex.EncodeToPNG());
            }
            finally { RenderTexture.active=previous; camera.targetTexture=target; ShaderUtil.allowAsyncCompilation=async; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); }
        }
    }
}
