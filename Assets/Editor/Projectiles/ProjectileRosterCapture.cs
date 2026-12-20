using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Editor
{
    public static class ProjectileRosterCapture
    {
        public static void Capture(ProjectileCatalog catalog)
        {
            var scene=EditorSceneManager.NewPreviewScene();
            var root=new GameObject("Roster review");SceneManager.MoveGameObjectToScene(root,scene);
            var old=RenderTexture.active;var target=RenderTexture.GetTemporary(640,480,24);var image=new Texture2D(640,480,TextureFormat.RGB24,false);
            try
            {
                var camera=new GameObject("Camera").AddComponent<Camera>();camera.transform.SetParent(root.transform);camera.scene=scene;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.028f,.043f,.062f);camera.orthographic=true;
                camera.nearClipPlane=.005f;camera.farClipPlane=50;camera.targetTexture=target;
                var sun=new GameObject("Key").AddComponent<Light>();sun.transform.SetParent(root.transform);sun.type=LightType.Directional;sun.intensity=2.4f;sun.transform.rotation=Quaternion.Euler(35,-35,0);
                var fill=new GameObject("Rim").AddComponent<Light>();fill.transform.SetParent(root.transform);fill.type=LightType.Directional;fill.color=new Color(.4f,.7f,1);fill.intensity=1.2f;fill.transform.rotation=Quaternion.Euler(-20,155,0);
                void Save(string name){camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,640,480),0,0);image.Apply();File.WriteAllBytes(ProjectileLibraryBuilder.Root+"/Preview/"+name+".png",image.EncodeToPNG());}
                foreach(var entry in catalog.Entries)
                {
                    var p=entry.Profile;var body=Object.Instantiate(p.BodyPrefab,root.transform);
                    camera.orthographicSize=p.Family==ProjectileFamily.Rocket?.48f:p.Family==ProjectileFamily.Bolt||p.Family==ProjectileFamily.Skill?.34f:.27f;
                    camera.transform.position=new Vector3(.65f,.45f,-.85f);camera.transform.LookAt(Vector3.zero);
                    Save("Body-"+entry.Id);Object.DestroyImmediate(body);
                    if(p.HudIcon)File.WriteAllBytes(ProjectileLibraryBuilder.Root+"/Preview/Icon-"+p.Payload.Kind+".png",p.HudIcon.EncodeToPNG());
                }
                var seen=new System.Collections.Generic.HashSet<ProjectileEffectKind>();
                foreach(var entry in catalog.Entries)
                {
                    var p=entry.Profile;if(!p.ExplosionPrefab||!seen.Add(p.Payload.Kind))continue;
                    var fx=Object.Instantiate(p.ExplosionPrefab,root.transform);fx.useAutoRandomSeed=false;fx.randomSeed=18;
                    camera.orthographicSize=5;camera.transform.position=new Vector3(0,9,-9);camera.transform.LookAt(Vector3.up*.5f);
                    float time=p.Payload.Kind==ProjectileEffectKind.Smoke||p.Payload.Kind==ProjectileEffectKind.Poison||p.Payload.Kind==ProjectileEffectKind.Burning?.8f:
                        p.Payload.Kind==ProjectileEffectKind.Concussion?.06f:p.Payload.Kind==ProjectileEffectKind.Revealed?.55f:p.Payload.Kind==ProjectileEffectKind.Healing?.4f:.24f;
                    fx.Simulate(time,true,true,false);Save("Effect-"+p.Payload.Kind);Object.DestroyImmediate(fx.gameObject);
                }
                camera.targetTexture=null;
            }
            finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
