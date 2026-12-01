using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.SceneManagement.Editor
{
    public static class PreviewScenes
    {
        // Unity requires a saved base scene before creating an additive editor scene.
        // Use a canonical entry point, never emit a fourth bootstrap .unity asset.
        public static Scene Create()
        {
            if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    throw new OperationCanceledException("Preview cancelled to preserve the unsaved scene.");
                if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                {
                    string path = DemoSceneCatalog.Paths.FirstOrDefault(File.Exists);
                    if (path == null) throw new InvalidOperationException("Build a canonical demo before requesting a resource preview.");
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                }
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            return scene;
        }
    }
}
