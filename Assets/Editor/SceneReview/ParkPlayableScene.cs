using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        [MenuItem("Tools/KOCP/Play Park Scene")]
        public static void PlayPark()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying=true;
        }

        static void ConfigurePlayableScene()
        {
            if (!GameObject.Find("10 World Map") && !GameObject.Find("08 Play area bounds"))
            {
                var root=new GameObject("08 Play area bounds").transform;
                void Wall(string name,Vector3 position,Vector3 size)
                {
                    var wall=new GameObject(name,typeof(BoxCollider)); wall.transform.SetParent(root,false);
                    wall.transform.position=position; wall.GetComponent<BoxCollider>().size=size;
                }
                Wall("West",new Vector3(-37.5f,2,0),new Vector3(1,5,64));
                Wall("East",new Vector3(37.5f,2,0),new Vector3(1,5,64));
                Wall("South",new Vector3(0,2,-31.5f),new Vector3(76,5,1));
                Wall("North",new Vector3(0,2,31.5f),new Vector3(76,5,1));
            }
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}
                .Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
        }
    }
}
