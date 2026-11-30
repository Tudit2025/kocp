using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.Appearance.Samples;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Object=UnityEngine.Object;

namespace Kocp.Appearance.Tests
{
    public sealed class CharacterRenderingTests
    {
        Camera camera;RenderTexture target;bool async;
        [SetUp] public void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            async=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
            camera=new GameObject("Render test camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=1.1f;
            camera.nearClipPlane=.05f;camera.farClipPlane=30;camera.allowHDR=false;camera.allowMSAA=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.07f,.09f,.10f);
            target=new RenderTexture(384,512,24,RenderTextureFormat.ARGB32);target.Create();camera.targetTexture=target;
            RenderSettings.fog=false;
        }
        [TearDown] public void Cleanup()
        {
            if(camera)camera.targetTexture=null;if(target){target.Release();Object.DestroyImmediate(target);}
            ShaderUtil.allowAsyncCompilation=async;RenderSettings.fog=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
        Color32[] Render()
        {
            camera.Render();camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
            try{image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();return image.GetPixels32();}
            finally{RenderTexture.active=old;Object.DestroyImmediate(image);}
        }
        static int Difference(Color32 a,Color32 b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Max(Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b)));
        sealed class Ground:IGroundProbe
        {public bool Sample(Vector3 p,Vector3 up,float above,float below,out GroundContact contact){contact=new GroundContact(new Vector3(p.x,0,p.z),Vector3.up);return true;}}
        [Test] public void SkinPixelsIgnoreSurfaceNormalsLightingAndFog()
        {
            var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);sphere.transform.localScale=Vector3.one*1.5f;
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat");
            Assert.That(material.shader.name,Is.EqualTo("KOCP/Character Flat Skin"));Assert.That(ShaderUtil.ShaderHasError(material.shader),Is.False);
            sphere.GetComponent<Renderer>().sharedMaterial=material;
            camera.transform.position=new Vector3(0,0,4);camera.transform.LookAt(Vector3.zero);
            RenderSettings.ambientLight=Color.black;var dark=Render();
            var sun=new GameObject("Strong colored light").AddComponent<Light>();sun.type=LightType.Directional;sun.color=Color.blue;sun.intensity=8;
            sun.transform.rotation=Quaternion.Euler(70,40,0);RenderSettings.ambientLight=Color.white;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=Color.green;RenderSettings.fogStartDistance=.2f;RenderSettings.fogEndDistance=1;
            sphere.transform.rotation=Quaternion.Euler(30,65,15);var bright=Render();
            Color32 reference=dark[256*384+192];Assert.That(reference.r,Is.GreaterThan(80),"Skin must not become black without lighting.");
            for(int y=200;y<312;y+=4)for(int x=145;x<239;x+=4)
            {
                Assert.That(Difference(dark[y*384+x],reference),Is.LessThanOrEqualTo(2));
                Assert.That(Difference(bright[y*384+x],reference),Is.LessThanOrEqualTo(2));
            }
        }
        [Test] public void OutlineIsOptionalAndDoesNotRevealOccludedCharacters()
        {
            var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance/Player_Appearance.prefab"));
            var appearance=actor.GetComponent<CharacterAppearance>();appearance.Apply(appearance.Catalog.presets[2]);
            var animation=actor.GetComponent<ProceduralAnimator>();var weapons=actor.GetComponent<GameWeaponController>();
            animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize(new Ground());weapons.Initialize();weapons.ToggleHolster();
            for(int i=0;i<120;i++){weapons.Tick(1f/60);animation.Evaluate(new AnimationInput{Grounded=true,Weapon=0,AimPoint=new Vector3(0,1.3f,10)},1f/60);}
            var outline=actor.GetComponent<CharacterOutline>();Assert.That(outline,Is.Not.Null);
            camera.orthographicSize=1.16f;camera.transform.position=new Vector3(.65f,1.15f,4);camera.transform.LookAt(Vector3.up*.95f);
            var light=new GameObject("Test light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(35,-30,0);
            outline.OutlineEnabled=false;var off=Render();outline.OutlineEnabled=true;var on=Render();
            int changed=off.Zip(on,(a,b)=>Difference(a,b)>3?1:0).Sum();
            Assert.That(changed,Is.GreaterThan(100),"Enabling the outline must produce a visible silhouette.");
            Assert.That(changed,Is.LessThan(15000),"Outline must remain a thin perimeter.");
            SaveComparison(off,on);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=new Vector3(0,1,2);wall.transform.localScale=new Vector3(4,4,.15f);
            wall.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_Concrete_Dark.mat");
            var blockedOn=Render();outline.OutlineEnabled=false;var blockedOff=Render();
            Assert.That(blockedOn.Zip(blockedOff,(a,b)=>Difference(a,b)>2?1:0).Sum(),Is.Zero,"Walls must hide the outline together with the character.");
            Object.DestroyImmediate(actor);
        }
        static void SaveComparison(Color32[] off,Color32[] on)
        {
            var image=new Texture2D(768,512,TextureFormat.RGBA32,false);
            try
            {
                for(int y=0;y<512;y++)for(int x=0;x<384;x++){image.SetPixel(x,y,off[y*384+x]);image.SetPixel(x+384,y,on[y*384+x]);}
                image.Apply();const string path="Assets/Game/Appearance/Preview/CharacterRender_OffOn.png";
                File.WriteAllBytes(path,image.EncodeToPNG());AssetDatabase.ImportAsset(path);
            }
            finally{Object.DestroyImmediate(image);}
        }
        [Test] public void UnifiedSceneContainsOnlyDressedActorsAndOneActiveCharacterDemo()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            var controls=Object.FindFirstObjectByType<CharacterDemoControls>();Assert.That(controls,Is.Not.Null);
            Assert.That(controls.Wardrobe.enabled,Is.False);Assert.That(controls.Demo.Stations.Length,Is.EqualTo(4));
            var actors=Object.FindObjectsByType<ProceduralAnimator>(FindObjectsSortMode.None);Assert.That(actors.Length,Is.EqualTo(6));
            foreach(var actor in actors)
            {
                var appearance=actor.GetComponent<CharacterAppearance>();Assert.That(appearance,Is.Not.Null,actor.name);
                appearance.Catalog.CheckSelection(appearance.Selection);
                Assert.That(AssetDatabase.GetAssetPath(appearance.Target.sharedMesh),Does.StartWith("Assets/Art/Characters/Appearance/"));
                Assert.That(actor.GetComponent<CharacterOutline>(),Is.Not.Null);
            }
            Assert.That(EditorBuildSettings.scenes.Count(s=>s.enabled&&s.path=="Assets/Scenes/CharacterDemo.unity"),Is.EqualTo(1));
            foreach(var scene in EditorBuildSettings.scenes.Where(s=>s.path=="Assets/Scenes/AppearanceWardrobe.unity"||s.path=="Assets/Scenes/WeaponsGameplay.unity"||s.path=="Assets/Scenes/WeaponInteractionDemo.unity"))
                Assert.That(scene.enabled,Is.False);
        }
    }
}
