using Kocp.Operations.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Operations.Editor
{
    public static class PresetWorkshopScene
    {
        [MenuItem("Tools/KOCP/Loadouts/Open Temporary Preset Workshop")]
        public static void Open()
        {
            if(EditorApplication.isPlaying) {Debug.LogWarning("Exit Play mode before opening the workshop.");return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera=new GameObject("Workshop camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,2,-6);camera.transform.LookAt(Vector3.up);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.06f,.08f,.1f);
            new GameObject("Preset workshop").AddComponent<PresetWorkshop>();
            var body=GameObject.CreatePrimitive(PrimitiveType.Capsule);body.name="Placeholder character";body.transform.position=Vector3.up;
            var light=new GameObject("Workshop light").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(45,-30,0);
            Debug.Log("Temporary, unsaved out-of-match workshop. Enter Play mode to edit and save presets.");
        }
    }
}
