using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Editor
{
    public static class CharacterSurfaceReview
    {
        public static void Capture(AppearanceCatalog catalog)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.35f,.39f,.46f);RenderSettings.fog=false;
            var sun=new GameObject("Review light").AddComponent<Light>();sun.type=LightType.Directional;
            sun.intensity=1.3f;sun.transform.rotation=Quaternion.Euler(35,155,0);
            var camera=new GameObject("Pixel material review").AddComponent<Camera>();camera.orthographic=true;
            camera.allowHDR=false;camera.allowMSAA=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.10f,.13f,.16f);
            var target=new RenderTexture(512,768,24);target.Create();camera.targetTexture=target;
            var image=new Texture2D(512,768,TextureFormat.RGB24,false);var sheet=new Texture2D(1536,1536,TextureFormat.RGB24,false);
            var previous=RenderTexture.active; Directory.CreateDirectory("output/appearance05");
            try
            {
                for(int i=0;i<6;i++)
                {
                    sun.transform.rotation=Quaternion.Euler(35,i==1?-25:155,0);
                    bool bare=i<3;
                    var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(bare?"Assets/Art/Characters/Body05/Body05.prefab":Body05AppearanceBuilder.ActorPath));
                    try
                    {
                        var renderer=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                        if(!bare)
                        {
                            var choice=catalog.defaults.Copy();choice.upper.surface=new[]{"Canvas","Denim","Tactical"}[i-3];choice.upper.color=0;
                            actor.GetComponent<CharacterAppearance>().Apply(choice);
                        }
                        var focus=Vector3.up*(i==2?1.66f:bare?.91f:1.39f);
                        camera.orthographicSize=i==2?.21f:bare?1.02f:.48f;
                        camera.transform.position=focus+new Vector3(i==2?.25f:bare?.25f:.65f,.05f,i==1?-4:4);camera.transform.LookAt(focus);
                        camera.Render();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,512,768),0,0);image.Apply();
                        File.WriteAllBytes("output/appearance05/PixelSurface_"+new[]{"BodyFront","BodyBack","Face","Canvas","Denim","Tactical"}[i]+".png",image.EncodeToPNG());
                        sheet.SetPixels(i%3*512,(1-i/3)*768,512,768,image.GetPixels());
                    }
                    finally{Object.DestroyImmediate(actor);}
                }
                sheet.Apply();File.WriteAllBytes("output/appearance05/PixelSurface_Review.png",sheet.EncodeToPNG());
                // Close views expose toe volume and sole flare that full-body shots hide.
                var feet=new Texture2D(1536,1536,TextureFormat.RGB24,false);
                try
                {
                    for(int kind=0;kind<3;kind++)for(int view=0;view<2;view++)
                    {
                        var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(kind==0?"Assets/Art/Characters/Body05/Body05.prefab":Body05AppearanceBuilder.ActorPath));
                        try
                        {
                            if(kind>0){var choice=catalog.defaults.Copy();choice.lower.id=kind==1?"lower_shorts":"lower_cargo";choice.lower.footwearColor=1;actor.GetComponent<CharacterAppearance>().Apply(choice);}
                            var source=actor.GetComponentInChildren<SkinnedMeshRenderer>();var baked=new Mesh();source.BakeMesh(baked);
                            var visible=new GameObject("Foot capture",typeof(MeshFilter),typeof(MeshRenderer));
                            visible.GetComponent<MeshFilter>().sharedMesh=baked;visible.GetComponent<MeshRenderer>().sharedMaterials=source.sharedMaterials;source.enabled=false;
                            try
                            {
                            var focus=new Vector3(.113f,.11f,.065f);camera.orthographicSize=.235f;
                            var offset=view==0?new Vector3(3,.65f,2):new Vector3(3,.1f,0);
                            camera.transform.position=focus+offset;camera.transform.LookAt(focus);
                            sun.transform.rotation=Quaternion.Euler(35,225,0);
                            camera.Render();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,512,768),0,0);image.Apply();
                            feet.SetPixels(kind*512,(1-view)*768,512,768,image.GetPixels());
                            File.WriteAllBytes("output/appearance05/Foot05_"+kind+"_"+view+".png",image.EncodeToPNG());
                            }
                            finally{Object.DestroyImmediate(visible);Object.DestroyImmediate(baked);}
                        }
                        finally{Object.DestroyImmediate(actor);}
                    }
                    feet.Apply();File.WriteAllBytes("output/appearance05/Foot05_Unity.png",feet.EncodeToPNG());
                }
                finally{Object.DestroyImmediate(feet);}
            }
            finally{RenderTexture.active=previous;camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(sheet);}
        }
    }
}
