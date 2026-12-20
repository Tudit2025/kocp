using Kocp.PlayerControl;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Kocp.Appearance;
using Kocp.MapProps.Editor;
using Kocp.ProceduralAnimation;
using Kocp.SceneReview;
using Kocp.WeaponGameplay;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/ParkPrototype03.unity";
        const string Output = "Assets/Game/ParkVisualReview";
        const string MaterialsRoot = "Assets/Art/PixelMaterials/Materials";
        const string PropRoot = "Assets/Art/MapProps/Prefabs";
        static readonly Vector2 Subway = new Vector2(-11.7f, -1.2f);
        static readonly Vector2 Monument = new Vector2(8.4f, 8.3f);
        static readonly Vector2[] MainPath = Smooth(new[] { new Vector2(-8,-23), new Vector2(-4,-10), new Vector2(-1,-3), new Vector2(5,3), new Vector2(15,7), new Vector2(26,12) });
        static readonly Vector2[] CrossPath = Smooth(new[] { new Vector2(-8,23), new Vector2(-6,12), new Vector2(-3,5), new Vector2(2,0) });
        static Dictionary<string, Material> materials;
        static Transform environment, props, vegetation, actors, markers;
        static readonly List<Transform> billboards = new List<Transform>();
        static readonly List<string> prefabSources = new List<string>();
        static System.Random random;

        [MenuItem("Tools/KOCP/Scene Review/Rebuild Complete Park")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildPlayablePark();
        }

        [MenuItem("Tools/KOCP/Scene Review/Open Park Reference Scene")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        public static void BuildBatch()
        {
            try { BuildPlayablePark(); Debug.Log("PARK_VISUAL_REVIEW_OK"); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        static void BuildPlayablePark()
        {
            Build();
            ParkAiSceneBuilder.Apply();
            ParkPrototype03Builder.Build();
            ApplyGroundSurfaces();
            ApplyLayeredParkGrass();
            ApplyParkDebris();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Kocp.SceneManagement.Editor.DemoSceneCatalog.ConfigureBuildSettings();
        }

        [MenuItem("Tools/KOCP/Scene Review/Apply Dusk Lighting")]
        public static void ApplyDuskFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) UpdateDuskLighting();
        }

        public static void DuskBatch()
        {
            try { UpdateDuskLighting(); Debug.Log("PARK_DUSK_LIGHTING_OK"); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/KOCP/Scene Review/Apply Camera and Player Controls")]
        public static void ApplyCameraFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) UpdateCameraAndControls();
        }

        public static void CameraControlsBatch()
        {
            try { UpdateCameraAndControls(); Debug.Log("PARK_CAMERA_CONTROLS_OK"); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        static void UpdateCameraAndControls()
        {
            var originals = HashInputs();
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            if (!review || !review.View || !review.Markers) throw new InvalidOperationException("Missing park review camera or markers.");
            review.ViewPitch = review.View.transform.eulerAngles.x;
            review.ViewYaw = 30;
            review.ViewSizes[0] = 11.6f;
            review.ViewTargets[0] = new Vector3(.45f, .35f, .78f);
            materials = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<Material>).ToDictionary(m => m.name.Substring(2), m => m);
            markers = review.Markers.transform;
            foreach (string name in new[] { "TacticalGroundMarkers", "PlayerSelectionRing", "PreviewRoute" })
            {
                var previous = markers.Find(name);
                if (previous) Object.DestroyImmediate(previous.gameObject);
            }
            BuildGroundMarkers();
            ConfigurePlayerReview(review);
            review.SetView(0);
            EditorUtility.SetDirty(review);
            AssetDatabase.SaveAssets();
            CapturePreviews(review);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            UpdateReviewReport();
            AssetDatabase.Refresh();
            foreach (var entry in originals)
                if (Hash(entry.Key) != entry.Value) throw new InvalidOperationException("Source asset changed: " + entry.Key);
        }

        static void ConfigurePlayerReview(ParkVisualReview review)
        {
            review.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab");
            review.PlayerPreview = GameObject.Find("Alpha - selected").transform;
            review.SelectionMarker = review.Markers.transform.Find("PlayerSelectionRing");
            review.PlayerActionPoints = review.Markers.transform.Find("ActionPoints_0");
            review.PreviewRoute = review.Markers.transform.Find("PreviewRoute").gameObject;
            var selection = review.PlayerPrefab.GetComponent<CharacterAppearance>().Catalog.presets[2].Copy();
            selection.upper.color = 1; selection.lower.color = 1; selection.head.color = 1;
            selection.additions = new[] { new ItemSelection { id="torso_vest", color=0 }, new ItemSelection { id="torso_pack", color=1 } };
            review.PlayerOutfit = selection;
            review.PlayerYaw = 48;
            review.StartingWeaponId = "hka";
            if (!review.ScenePlayer)
            {
                var player=(GameObject)PrefabUtility.InstantiatePrefab(review.PlayerPrefab);
                player.name="Alpha - Player (WASD)";
                player.transform.SetPositionAndRotation(new Vector3(0,.035f,0),Quaternion.Euler(0,review.PlayerYaw,0));
                review.ScenePlayer=player.GetComponent<WeaponGameInput>();
                Vector3 shift=player.transform.position-review.PlayerPreview.position;
                review.PlayerPreview.position+=shift;
                review.SelectionMarker.position+=shift;
                review.PlayerActionPoints.position+=shift;
                review.PlayerPreview.SetParent(player.transform,true);
            }
            var input=review.ScenePlayer;
            input.Camera=review.View; input.ShowHUD=false; input.ControlsEnabled=true;
            input.Weapons.StartingWeapon=Array.FindIndex(input.Weapons.Catalog.weapons,w=>w.id==review.StartingWeaponId);
            input.GetComponent<CharacterAppearance>().SetInitialSelection(selection);
            input.GetComponent<ProceduralAnimator>().StateSource=input;
            foreach(var skin in input.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled=false;
            review.PreviewRoute.SetActive(false);
            review.ViewTargets[0]=input.transform.position+review.FollowOffset;
            review.FollowPlayer=true;
        }

        static void UpdateDuskLighting()
        {
            var originals = HashInputs();
            foreach (string path in Directory.GetFiles(Output + "/Meshes", "*", SearchOption.AllDirectories)) originals.Add(path, Hash(path));
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var volume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)
                .FirstOrDefault(v => AssetDatabase.GetAssetPath(v.sharedProfile) == Output + "/Settings/ParkAfternoon.asset");
            if (!review || !review.View || !review.Markers || !RenderSettings.sun || !volume)
                throw new InvalidOperationException("The existing review scene is missing its camera, markers, sun or grading volume.");
            ConfigureDusk(RenderSettings.sun, volume);
            AssetDatabase.SaveAssets();
            CapturePreviews(review);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.Refresh();
            foreach (var entry in originals)
                if (Hash(entry.Key) != entry.Value) throw new InvalidOperationException("Source asset changed: " + entry.Key);
            Debug.Log("Dusk lighting updated; " + originals.Count + " source and scene mesh files unchanged.");
        }

        static void CapturePreviews(ParkVisualReview review)
        {
            var camera = review.View;
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float size = camera.orthographicSize, aspect = camera.aspect;
            bool markersVisible = review.Markers.activeSelf;
            bool following=review.FollowPlayer;
            bool animate=review.GrassField && review.GrassField.AnimateInEditor;
            Quaternion[] billboardRotations = review.Billboards.Select(b => b.rotation).ToArray();
            try
            {
                if(review.GrassField) review.GrassField.AnimateInEditor=false;
                if (review.Grass) review.Grass.Tick(1.25f);
                review.Markers.SetActive(true);
                Render(camera, Output + "/Preview/ParkReference_Overview.png");
                review.Markers.SetActive(false);
                Render(camera, Output + "/Preview/ParkReference_Clean.png");
                review.SetView(1); Render(camera, Output + "/Preview/ParkReference_Entrance.png");
                review.SetView(2); Render(camera, Output + "/Preview/ParkReference_Plaza.png");
            }
            finally
            {
                if (review.Grass) review.Grass.ReleaseResources();
                if(review.GrassField) review.GrassField.AnimateInEditor=animate;
                review.FollowPlayer=following;
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.orthographicSize = size; camera.aspect = aspect;
                review.Markers.SetActive(markersVisible);
                for (int i = 0; i < review.Billboards.Length; i++) review.Billboards[i].rotation = billboardRotations[i];
            }
        }

        public static void Build()
        {
            // Existing library assets are read-only inputs; all authored output is scene-specific.
            var originals = HashInputs();
            foreach (string path in new[] { Output, Output + "/Meshes", Output + "/Preview", Output + "/Settings", "Assets/Scenes" }) Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
            materials = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<Material>).ToDictionary(m => m.name.Substring(2), m => m);
            random = new System.Random(12048); prefabSources.Clear(); billboards.Clear();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            environment = Group("01 Ground and paving");
            props = Group("02 Park furniture and landmarks");
            vegetation = Group("03 Trees and planting");
            actors = Group("04 Dressed characters - static review poses");
            markers = Group("05 Tactical markers - toggle M");
            BuildGround();
            BuildEntrance();
            BuildMonument();
            BuildFurniture();
            BuildVegetation();
            BuildActor("Alpha - selected", new Vector3(-.8f,.035f,-2.6f), 48, "hka", 0, .12f);
            BuildActor("Bravo - covering", new Vector3(-6.2f,.035f,-6.2f), 40, "sscm", 1, .35f);
            BuildActor("Patrol 01", new Vector3(9.4f,.035f,3.8f), 225, "hks", 2, .65f);
            BuildActor("Patrol 02", new Vector3(12.6f,.035f,3.2f), 240, "gali", 2, .8f);
            BuildMarkers();
            var camera = BuildLighting();
            var review = new GameObject("06 Review camera controls").AddComponent<ParkVisualReview>();
            review.View = camera; review.Markers = markers.gameObject; review.Billboards = billboards.ToArray();
            review.ViewTargets = new[] { new Vector3(.45f,.35f,.78f), new Vector3(-8.5f,.1f,-2.7f), new Vector3(9,.5f,6.3f) };
            review.ViewSizes = new[] { 11.6f, 6.1f, 6.1f };
            ConfigurePlayerReview(review);
            ConfigurePlayableScene();
            BuildDynamicGrass(review);
            review.SetView(0);
            ValidateScene();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            CapturePreviews(review);
            EditorSceneManager.SaveScene(scene, ScenePath);
            CaptureGrassDetail(review, false);
            AssetDatabase.Refresh();
            foreach (var entry in originals)
                if (Hash(entry.Key) != entry.Value) throw new InvalidOperationException("Source asset changed: " + entry.Key);
            WriteReport(originals.Count);
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
        }

        static Transform Group(string name) => new GameObject(name).transform;
        static Vector3 At(Vector2 p, float y = 0) => new Vector3(p.x, y, p.y);
        static GameObject Put(string category, string name, Vector2 p, float yaw = 0, float y = .03f, Transform parent = null)
        {
            string path = PropRoot + "/" + category + "/P_" + name + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing existing prefab: " + path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent ? parent : props, false);
            instance.transform.SetPositionAndRotation(At(p, y), Quaternion.Euler(0,yaw,0));
            prefabSources.Add(path);
            return instance;
        }

        static GameObject Save(ScenePropGeometry geometry, string name, Transform parent)
        {
            var result = geometry.Save(name, Output + "/Meshes/" + name + ".asset", out _);
            result.transform.SetParent(parent, false);
            return result;
        }

        static Vector2[] Smooth(Vector2[] points)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = points[Math.Max(0,i-1)], b = points[i], c = points[i+1], d = points[Math.Min(points.Length-1,i+2)];
                for (int k = 0; k < 20; k++)
                {
                    float t = k / 20f;
                    result.Add(.5f * ((2*b) + (-a+c)*t + (2*a-5*b+4*c-d)*t*t + (-a+3*b-3*c+d)*t*t*t));
                }
            }
            result.Add(points[points.Length-1]); return result.ToArray();
        }

        static float PathDistance(Vector2 p, Vector2[] path, float halfWidth)
        {
            float distance = float.MaxValue;
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 a = path[i-1], delta = path[i]-a;
                float t = Mathf.Clamp01(Vector2.Dot(p-a,delta)/delta.sqrMagnitude);
                distance = Mathf.Min(distance, (p-a-delta*t).sqrMagnitude);
            }
            return Mathf.Sqrt(distance)-halfWidth;
        }

        static float RectangleDistance(Vector2 p, Vector2 center, Vector2 halfSize)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x-center.x),Mathf.Abs(p.y-center.y))-halfSize;
            return new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude + Mathf.Min(Mathf.Max(q.x,q.y),0);
        }

        static float Road(Vector2 p)
        {
            float distance = Mathf.Min(PathDistance(p,MainPath,2.9f),PathDistance(p,CrossPath,2.1f));
            distance = Mathf.Min(distance,(p-new Vector2(1.7f,1)).magnitude-6.1f);
            distance = Mathf.Min(distance,(p-Monument).magnitude-4.3f);
            distance = Mathf.Min(distance,RectangleDistance(p,new Vector2(-8,-4.4f),new Vector2(4.8f,1.7f)));
            return Mathf.Max(distance,-RectangleDistance(p,Subway,new Vector2(1.62f,2.2f)));
        }

        static bool InHole(Vector2 p, float margin = 0) => RectangleDistance(p,Subway,new Vector2(1.65f+margin,2.25f+margin)) < 0;

        static void Surface(ScenePropGeometry geo, Vector2[] polygon, float y, string material)
        {
            if (polygon.Length < 3) return;
            var vertices = polygon.Select(p => At(p,y)).ToArray();
            var triangles = new List<int>();
            for (int i = 1; i < vertices.Length-1; i++) triangles.AddRange(new[] { 0,i+1,i });
            geo.Raw(vertices,triangles.ToArray(),material,false);
        }

        static Vector2[] ClipRoad(Vector2[] input, float inset = 0)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < input.Length; i++)
            {
                Vector2 a = input[i], b = input[(i+1)%input.Length];
                float da = Road(a)+inset, db = Road(b)+inset;
                if (da <= 0) result.Add(a);
                if ((da < 0) != (db < 0)) result.Add(Vector2.Lerp(a,b,da/(da-db)));
            }
            return result.ToArray();
        }

        static void BuildGround()
        {
            var ground = new ScenePropGeometry(materials);
            // Four surfaces leave an actual opening for the descending stairs.
            float left = Subway.x-1.65f, right = Subway.x+1.65f, front = Subway.y-2.25f, back = Subway.y+2.25f;
            void GroundRect(float x0,float z0,float x1,float z1)
            {
                Surface(ground,new[]{new Vector2(x0,z0),new Vector2(x1,z0),new Vector2(x1,z1),new Vector2(x0,z1)},-.02f,"Grass_Park");
                ground.CollisionBox(new Vector3((x0+x1)/2,-.12f,(z0+z1)/2),new Vector3(x1-x0,.2f,z1-z0));
            }
            GroundRect(-38,-32,left,32); GroundRect(right,-32,38,32);
            GroundRect(left,-32,right,front); GroundRect(left,back,right,32);
            Save(ground,"ParkGround",environment);
            var paving = new ScenePropGeometry(materials);
            var curbs = new ScenePropGeometry(materials);
            const float step = .6f;
            for (float z = -28; z < 29; z += step)
                for (float x = -32; x < 33; x += step)
                {
                    var corners = new[] { new Vector2(x,z),new Vector2(x+step,z),new Vector2(x+step,z+step),new Vector2(x,z+step) };
                    Surface(paving,ClipRoad(corners),.004f,"Concrete_Dark");
                    var crossings = new List<Vector2>();
                    for (int e = 0; e < 4; e++)
                    {
                        Vector2 a=corners[e], b=corners[(e+1)%4]; float da=Road(a), db=Road(b);
                        if ((da<0)!=(db<0)) crossings.Add(Vector2.Lerp(a,b,da/(da-db)));
                    }
                    if (crossings.Count == 2 && !InHole((crossings[0]+crossings[1])*.5f,.25f))
                        curbs.Beam(At(crossings[0],.035f),At(crossings[1],.035f),.17f,"Stone_Sculpture",false,.13f);
                }
            // Running-bond paving uses the existing palette and metre-based UVs.
            for (int row = -72; row < 74; row++)
                for (int column = -56; column < 57; column++)
                {
                    float x=column*.59f+(row%2)*.295f, z=row*.39f;
                    var corners=new[] {new Vector2(x+.012f,z+.012f),new Vector2(x+.574f,z+.012f),new Vector2(x+.574f,z+.374f),new Vector2(x+.012f,z+.374f)};
                    string material = random.NextDouble() < .72 ? "Stone_Rough" : "Concrete_Light";
                    Surface(paving,ClipRoad(corners,.09f),.018f,material);
                }
            Save(paving,"PathPaving",environment); Save(curbs,"StoneCurbs",environment);
        }

        static void BuildEntrance()
        {
            var stair = new ScenePropGeometry(materials);
            using (stair.Transform(At(Subway)))
            {
                for (int k=0;k<10;k++)
                {
                    float top=-.17f*k;
                    stair.Box(new Vector3(0,top-.12f,-2.025f+k*.45f),new Vector3(3.2f,.24f,.45f),"Concrete_Light");
                }
                foreach(float side in new[]{-1f,1f})
                {
                    stair.Box(new Vector3(side*1.83f,-.35f,0),new Vector3(.4f,2.8f,4.9f),"Masonry_LightBrick");
                    stair.Box(new Vector3(side*1.83f,1.08f,0),new Vector3(.53f,.13f,5.05f),"Stone_Sculpture");
                    stair.Beam(new Vector3(side*1.48f,.8f,-2),new Vector3(side*1.48f,-.65f,1.9f),.065f,"Metal_Gunmetal",false);
                }
                stair.Box(new Vector3(0,-.7f,2.4f),new Vector3(3.3f,2,.2f),"Concrete_Dark");
                stair.Box(new Vector3(0,1.24f,1.95f),new Vector3(3.5f,.32f,.5f),"PaintedMetal_Charcoal");
                stair.Box(new Vector3(0,1.05f,1.67f),new Vector3(2.4f,.045f,.06f),"Emissive_WarmWhite",false);
                stair.Text("METRO",new Vector3(-.18f,1.25f,1.67f),.06f,"Court_LineWhite");
            }
            Save(stair,"SubwayStairAssembly",props);
            PointLight("Subway entrance glow",At(Subway+new Vector2(0,1),.6f),new Color(1,.72f,.36f),3,4);
            Put("Park","sign_Map",new Vector2(-5.4f,2.6f),-15);
            Put("Park","bench_Backrest",new Vector2(-6.6f,1.3f),-25);
            Put("Park","bin_Round",new Vector2(-7.9f,1.9f));
            Lamp(new Vector2(-8.9f,-2.4f));
        }

        static void BuildMonument()
        {
            Put("Ground","plaza_Circle",Monument,0,.04f);
            Put("Monument","plinth_Steps",Monument,0,.09f);
            Put("Monument","pedestal_Square",Monument,0,.57f);
            Put("Monument","statue_Person",Monument,160,1.85f);
            for (int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*2/10;
                Vector2 post=Monument+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*3.2f;
                Put("Park","chain_Post",post,0,.08f);
                float middle=a+Mathf.PI/10;
                Vector2 link=Monument+new Vector2(Mathf.Cos(middle),Mathf.Sin(middle))*(3.2f*Mathf.Cos(Mathf.PI/10));
                Put("Park","chain_Sagging",link,90-middle*Mathf.Rad2Deg,.08f);
            }
            for(int i=0;i<14;i++)
            {
                float a=Mathf.PI*.05f+i*Mathf.PI*.9f/13;
                Put("Nature","plants_DenseFlowers",Monument+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*2.65f,i*37,.08f,vegetation);
            }
            Put("Park","entrance_Complete",new Vector2(17.4f,10.3f),-25);
            Put("Park","fence_MetalStraight",new Vector2(14.2f,11.7f),-25);
            Put("Park","fence_MetalStraight",new Vector2(21,8.6f),-25);
        }

        static void Lamp(Vector2 p)
        {
            Put("Park","lamp_Street",p);
            PointLight("Warm park lamp",At(p,2.8f),new Color(1,.76f,.4f),1.5f,3.8f);
        }

        static void PointLight(string name,Vector3 position,Color color,float intensity,float range)
        {
            var light=new GameObject(name).AddComponent<Light>();light.transform.SetParent(props);light.transform.position=position;
            light.type=LightType.Point;light.color=color;light.intensity=intensity;light.range=range;light.shadows=LightShadows.None;
        }

        static void BuildFurniture()
        {
            Put("Gameplay","supply_Closed",new Vector2(5.8f,-3.8f),-18);
            Put("Gameplay","supply_Closed",new Vector2(-3.9f,9.1f),-18);
            Put("Park","bench_Backrest",new Vector2(.3f,-8.4f),-28);
            Put("Park","bin_Round",new Vector2(-1.1f,-9.1f));
            Put("Gameplay","radio_Ground",new Vector2(2,-7.6f),-20);
            Put("Gameplay","glowstick_Stand",new Vector2(2.75f,-7.5f));
            Put("Park","bench_Backrest",new Vector2(-1.9f,12.4f),40);
            Put("Park","bin_Round",new Vector2(-.7f,11.3f));
            Put("Park","bench_Backrest",new Vector2(15,-.9f),-32);
            Lamp(new Vector2(7.4f,-2.9f)); Lamp(new Vector2(14.7f,6.8f));
            // The court remains a partial glimpse at the right edge, as in the reference.
            Put("Sports","court_Tennis",new Vector2(24.4f,-8.5f),0,.02f);
            for(int i=0;i<7;i++)Put("Sports","courtfence_Straight",new Vector2(17.8f,-20.5f+i*4),90);
            for(int i=0;i<4;i++)Put("Sports","courtfence_Straight",new Vector2(19.8f+i*4,4),0);
        }

        static void BuildVegetation()
        {
            var trees=new[] {
                new Vector2(-15,8),new Vector2(-11.5f,10.8f),new Vector2(-8.9f,7.8f),new Vector2(-17.9f,5.8f),
                new Vector2(-18,12.6f),new Vector2(-12.9f,14.7f),new Vector2(-4.1f,17.6f),new Vector2(1,15.3f),
                new Vector2(4.4f,16.1f),new Vector2(11.4f,15.4f),new Vector2(15.2f,15),new Vector2(19.4f,4.5f),
                new Vector2(19.2f,1.9f),new Vector2(-15,-11.6f),new Vector2(-11.4f,-13.1f),new Vector2(-18,-8.3f),
                new Vector2(-16,-15.4f),new Vector2(3.9f,-13.6f),new Vector2(7,-14.8f),new Vector2(10,-12.7f),
                new Vector2(-20,-1),new Vector2(27,12.8f),new Vector2(20,-14.8f)};
            for(int i=0;i<trees.Length;i++)Put("Nature",i%4==0?"tree_LargeRound":"tree_LargeSpreading",trees[i],i*53,0,vegetation);
            // Planting borders frame the entrance; the path surface stays readable.
            foreach(float x in new[]{-14.5f,-9.1f})
                for(int i=0;i<6;i++)
                {
                    Vector2 p=new Vector2(x,-2.3f+i*.95f);
                    Put("Nature",i%2==0?"bush_Low":"plants_DenseFlowers",p,i*47,0,vegetation);
                }
            for(int i=0;i<155;i++)
            {
                Vector2 p=new Vector2(-20+(float)random.NextDouble()*39,-17+(float)random.NextDouble()*35);
                float d=Road(p);
                if(d<.7f || InHole(p,1.5f) || (p-Monument).magnitude<4 || (p.x>16 && p.y<5))continue;
                if(d>5 && random.NextDouble()<.65)continue;
                Put("Nature",i%6==0?"plants_DenseFlowers":i%5==0?"bush_Low":"plants_ShortGrass",p,i*71,0,vegetation);
            }
        }

        static void BuildActor(string name,Vector3 position,float yaw,string weaponId,int outfit,float crouch)
        {
            const string sourcePath="Assets/Game/Appearance03/Player_Appearance.prefab";
            var source=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath));
            try
            {
                source.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
                var appearance=source.GetComponent<CharacterAppearance>();
                var selection=appearance.Catalog.presets[outfit==1?1:2].Copy();
                if(outfit==0)
                {
                    selection.upper.color=1;selection.lower.color=1;selection.head.color=1;
                    selection.additions=new[]{new ItemSelection{id="torso_vest",color=0},new ItemSelection{id="torso_pack",color=1}};
                }
                appearance.Apply(selection);
                var animation=source.GetComponent<ProceduralAnimator>();animation.AutomaticEvaluation=false;animation.StateSource=null;
                var weapons=source.GetComponent<GameWeaponController>();weapons.Initialize();
                weapons.RequestEquip(Array.FindIndex(weapons.Catalog.weapons,w=>w.id==weaponId));
                animation.Initialize(new ReviewGround());
                Vector3 aim=position+source.transform.forward*12+Vector3.up*1.2f;
                var input=new AnimationInput{Grounded=true,Weapon=1,Aim=1,Crouch=crouch,AimPoint=aim};
                for(int i=0;i<90;i++){weapons.SetCommand(false,false,false,aim);weapons.Tick(1f/60);animation.Evaluate(input,1f/60);}
                var frozen=new GameObject(name);frozen.transform.SetParent(actors);frozen.transform.position=position;
                foreach(var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(!skin.enabled||!skin.gameObject.activeInHierarchy)continue;
                    var mesh=new Mesh();skin.BakeMesh(mesh);
                    string safe=name.Replace(" ","_").Replace("-","_");mesh.name=safe+"_PosedBody";
                    var saved=StoreMesh(mesh,Output+"/Meshes/"+mesh.name+".asset");
                    StaticPart(skin.transform,frozen.transform,saved,skin.sharedMaterials,"Dressed body");
                }
                foreach(var renderer in source.GetComponentsInChildren<MeshRenderer>())
                {
                    var filter=renderer.GetComponent<MeshFilter>();
                    if(renderer.enabled&&renderer.gameObject.activeInHierarchy&&filter&&filter.sharedMesh)
                        StaticPart(renderer.transform,frozen.transform,filter.sharedMesh,renderer.sharedMaterials,renderer.gameObject.name);
                }
                prefabSources.Add(sourcePath);prefabSources.Add(AssetDatabase.GetAssetPath(weapons.Catalog.weapons[weapons.CurrentIndex].visualPrefab));
            }
            finally{Object.DestroyImmediate(source);}
        }

        sealed class ReviewGround:IGroundProbe
        {
            public bool Sample(Vector3 point,Vector3 up,float above,float below,out GroundContact hit)
            {hit=new GroundContact(new Vector3(point.x,.025f,point.z),Vector3.up);return true;}
        }

        static Mesh StoreMesh(Mesh mesh,string path)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!existing){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,existing);EditorUtility.SetDirty(existing);Object.DestroyImmediate(mesh);return existing;
        }

        static void StaticPart(Transform source,Transform parent,Mesh mesh,Material[] palette,string name)
        {
            var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);part.transform.SetPositionAndRotation(source.position,source.rotation);part.transform.localScale=source.lossyScale;
            part.GetComponent<MeshFilter>().sharedMesh=mesh;part.GetComponent<MeshRenderer>().sharedMaterials=palette;
        }

        static void BuildGroundMarkers()
        {
            var selection = new ScenePropGeometry(materials);
            Vector3 selectedPosition = GameObject.Find("Alpha - selected").transform.position;
            using (selection.Transform(new Vector3(selectedPosition.x,0,selectedPosition.z)))
                selection.Annulus(.745f,.815f,360,.055f,.068f,"Emissive_Green",48,false);
            Save(selection,"PlayerSelectionRing",markers);
            var overlay=new ScenePropGeometry(materials);
            void Ring(Vector2 center,float radius,string material)
            {using(overlay.Transform(At(center)))overlay.Annulus(radius-.035f,radius+.035f,360,.055f,.068f,material,48,false);}
            Ring(new Vector2(5.8f,-3.8f),1.05f,"Court_LineWhite");
            Save(overlay,"TacticalGroundMarkers",markers);
            overlay = new ScenePropGeometry(materials);
            Vector2 start=new Vector2(.15f,-2.8f),end=new Vector2(4.55f,-3.65f);
            for(int i=0;i<9;i++)
            {
                Vector2 a=Vector2.Lerp(start,end,i/9f),b=Vector2.Lerp(start,end,(i+.55f)/9f);
                overlay.Beam(At(a,.07f),At(b,.07f),.055f,"Court_LineWhite",false);
            }
            Vector2 direction=(end-start).normalized,side=new Vector2(-direction.y,direction.x);
            Surface(overlay,new[]{end+direction*.32f,end-direction*.22f+side*.18f,end-direction*.22f-side*.18f},.08f,"Court_LineWhite");
            Save(overlay,"PreviewRoute",markers);
            foreach(var renderer in markers.GetComponentsInChildren<Renderer>())
            {renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;}
        }

        static void BuildMarkers()
        {
            BuildGroundMarkers();
            int index=0;
            foreach(Transform actor in actors)
            {
                var points=new ScenePropGeometry(materials);
                string color=index<2?"Emissive_Green":"PaintedMetal_Yellow";
                points.Beam(new Vector3(-.48f,0,0),new Vector3(.48f,0,0),.04f,"Rubber_HardBlack",false);
                for(int j=0;j<4;j++)
                    using(points.Transform(new Vector3((j-1.5f)*.32f,0,0)))
                    {
                        points.Cylinder(Vector3.zero,.123f,.012f,"Rubber_HardBlack",16,-1,false);
                        points.Cylinder(new Vector3(0,.014f,0),.096f,.012f,"Court_LineWhite",16,-1,false);
                        points.Cylinder(new Vector3(0,.028f,0),.065f,.012f,color,16,-1,false);
                    }
                var row=Save(points,"ActionPoints_"+index,markers);row.transform.position=actor.position+Vector3.up*2.15f;
                billboards.Add(row.transform);index++;
            }
            foreach(var renderer in markers.GetComponentsInChildren<Renderer>())
            {renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;}
        }

        static Camera BuildLighting()
        {
            var lighting=Group("07 Dusk lighting");
            var sun=new GameObject("Dusk sun").AddComponent<Light>();sun.transform.SetParent(lighting);
            var volume=new GameObject("Scene-only dusk grading").AddComponent<Volume>();volume.transform.SetParent(lighting);
            ConfigureDusk(sun,volume);
            var camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            camera.tag="MainCamera";camera.orthographic=false;camera.nearClipPlane=.2f;camera.farClipPlane=100;
            camera.transform.rotation=Quaternion.Euler(65,30,0);camera.allowHDR=true;camera.backgroundColor=new Color(.16f,.2f,.13f);camera.clearFlags=CameraClearFlags.SolidColor;
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.renderShadows=true;
            data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
            return camera;
        }

        static void ConfigureDusk(Light sun, Volume volume)
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.27f,.324f,.4752f);
            RenderSettings.ambientEquatorColor=new Color(.2128f,.2464f,.3584f);
            RenderSettings.ambientGroundColor=new Color(.10f,.12f,.18f);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Art/PixelMaterials/Preview/StudioReflection.asset");
            RenderSettings.reflectionIntensity=.22f;
            sun.name="Dusk sun";
            sun.type=LightType.Directional;sun.color=new Color(1,.76f,.56f);sun.intensity=1.5f;
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.9f;sun.shadowBias=.025f;sun.shadowNormalBias=.15f;
            sun.transform.rotation=Quaternion.Euler(20,130,0);RenderSettings.sun=sun;
            if(sun.transform.parent && sun.transform.parent.name=="07 Late afternoon lighting") sun.transform.parent.name="07 Dusk lighting";
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(light.type!=LightType.Point)continue;
                if(light.name=="Warm park lamp")
                {light.color=new Color(1,.66f,.32f);light.intensity=5;light.range=5;}
                else if(light.name=="Subway entrance glow")
                {light.color=new Color(1,.73f,.43f);light.intensity=4;light.range=5.5f;}
            }
            string profilePath=Output+"/Settings/ParkAfternoon.asset";
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,profilePath);}
            T Effect<T>() where T:VolumeComponent
            {
                if(profile.TryGet<T>(out var value))return value;
                value=profile.Add<T>(true);AssetDatabase.AddObjectToAsset(value,profile);return value;
            }
            Effect<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            Effect<ColorAdjustments>().contrast.Override(5);
            Effect<ColorAdjustments>().postExposure.Override(.2f);
            Effect<ColorAdjustments>().saturation.Override(-5);
            Effect<WhiteBalance>().temperature.Override(0);
            Effect<WhiteBalance>().tint.Override(0);
            // Soft highlight spill at the park's existing lamp emission and dusk exposure.
            var bloom=Effect<Bloom>();
            bloom.intensity.Override(.65f);bloom.threshold.Override(.7f);
            bloom.scatter.Override(.75f);bloom.highQualityFiltering.Override(true);
            EditorUtility.SetDirty(profile);
            foreach(var component in profile.components)EditorUtility.SetDirty(component);
            volume.name="Scene-only dusk grading";volume.isGlobal=true;volume.priority=10;volume.sharedProfile=profile;
            EditorUtility.SetDirty(sun);EditorUtility.SetDirty(volume);
        }

        static void Render(Camera camera,string path,int width=1920,int height=1080)
        {
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;
            var texture=new Texture2D(width,height,TextureFormat.RGB24,false);bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=target;camera.aspect=width/(float)height;
                for(int i=0;i<3;i++)camera.Render();
                RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally{camera.targetTexture=null;RenderTexture.active=previous;ShaderUtil.allowAsyncCompilation=async;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(texture);}
        }

        static void ValidateScene()
        {
            if(actors.childCount!=3)throw new InvalidOperationException("Expected three posed characters and one scene player.");
            foreach(var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var filter=renderer.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh||renderer.sharedMaterials.Any(m=>!m))throw new InvalidOperationException("Missing mesh/material: "+renderer.name);
                foreach(var material in renderer.sharedMaterials)
                    if(!AssetDatabase.GetAssetPath(material).StartsWith(MaterialsRoot+"/",StringComparison.Ordinal) &&
                       AssetDatabase.GetAssetPath(material) != GrassMaterialPath)
                        throw new InvalidOperationException("Unexpected surface material: "+material.name);
            }
            foreach(var path in prefabSources.Distinct())if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))throw new InvalidOperationException("Missing source: "+path);
        }

        static string Hash(string path)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));}
        static Dictionary<string,string> HashInputs()
        {
            return new[]{"Assets/Art/MapProps","Assets/Art/PixelMaterials","Assets/Game/Appearance03","Assets/Art/Weapons","Assets/Game/Weapons","Assets/Game/Vegetation","Assets/Settings"}
                .SelectMany(p=>Directory.GetFiles(p,"*",SearchOption.AllDirectories)).ToDictionary(p=>p,Hash);
        }

        [Serializable] sealed class Report
        {
            public string scene=ScenePath,status="PASS",purpose="Visual review with a camera-relative controllable player";
            public int controllablePlayers = 1;
            public float cameraYaw = 30;
            public int characterPoses,prefabInstances,uniquePrefabSources,existingFilesUnchanged,renderers,triangles;
            public int dynamicGrassTufts, dynamicGrassTypes, grassDrawBatches;
            public string[] sourcePrefabs,previews,knownDifferences;
        }
        static void WriteReport(int checkedFiles)
        {
            var renderers=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var report=new Report{characterPoses=4,prefabInstances=prefabSources.Count,uniquePrefabSources=prefabSources.Distinct().Count(),existingFilesUnchanged=checkedFiles,
                renderers=renderers.Length,triangles=renderers.Sum(r=>r.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3),sourcePrefabs=prefabSources.Distinct().OrderBy(p=>p).ToArray(),
                previews=new[]{"ParkReference_Overview.png","ParkReference_Clean.png","ParkReference_Entrance.png","ParkReference_Plaza.png","ParkReference_Grass.png"},
                knownDifferences=new[]{"Existing green low-poly tree crowns; no new autumn leaf asset.","Existing olive supply boxes; reference orange/blue palette is not authored.","One controllable player and three static inspection poses; no mission or enemy AI.","Existing stone/concrete palette used for paving; no new cobblestone texture.","Subway stair opening and path surfaces are scene assembly meshes using shared materials."}};
            report.dynamicGrassTufts = CountDynamicGrass();
            AddGrassReport(report);
            File.WriteAllText(Output+"/BuildReport.json",JsonUtility.ToJson(report,true)+"\n",new System.Text.UTF8Encoding(false));
        }

        static void UpdateReviewReport(int checkedFiles = 0)
        {
            string path = Output + "/BuildReport.json";
            var report = JsonUtility.FromJson<Report>(File.ReadAllText(path));
            if (checkedFiles > 0) report.existingFilesUnchanged = checkedFiles;
            report.purpose = "Visual review with a camera-relative controllable player";
            report.cameraYaw = 30; report.controllablePlayers = 1;
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            report.renderers = renderers.Length;
            report.triangles = renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3);
            report.dynamicGrassTufts = CountDynamicGrass();
            AddGrassReport(report);
            report.prefabInstances = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject));
            if (report.dynamicGrassTufts > 0)
            {
                report.sourcePrefabs = report.sourcePrefabs.Concat(new[]{GrassPrefabPath}).Distinct().OrderBy(p => p).ToArray();
                report.previews = report.previews.Concat(new[]{"ParkReference_Grass.png"}).Distinct().ToArray();
            }
            report.uniquePrefabSources = report.sourcePrefabs.Length;
            report.knownDifferences = report.knownDifferences.Select(s => s.StartsWith("Characters and tactical markers",StringComparison.Ordinal)
                ? "One controllable player and three static inspection poses; no mission or enemy AI." : s).ToArray();
            File.WriteAllText(path,JsonUtility.ToJson(report,true)+"\n",new System.Text.UTF8Encoding(false));
        }

        static void AddGrassReport(Report report)
        {
            var review=Object.FindFirstObjectByType<ParkVisualReview>();
            if(!review || !review.GrassField) return;
            report.dynamicGrassTypes=review.GrassField.Patches.Select(p=>p.Mesh).Distinct().Count();
            report.grassDrawBatches=review.GrassField.Patches.Length;
            report.triangles+=review.GrassField.TriangleCount;
            report.purpose="Editor-playable park with a centered scene player and dense instanced grass";
        }
    }
}
