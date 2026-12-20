using System;
using System.IO;
using System.Linq;
using Kocp.MapPaths.Editor;
using Kocp.MapProps.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.MapPaths.Build
{
    public static class PathWallBuildEntry
    {
        [MenuItem("Tools/KOCP/Map Paths/Build Two Wall Families and Gallery")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }
        public static void Build()
        {
            string[] ids = PathWallBatch.ReadCatalog().families.SelectMany(f => new[] { f.body, f.trim }).Concat(new[] { "Masonry_RedBrick", "Concrete_Light" }).Distinct().ToArray();
            string[] missing = ids.Where(id => !File.Exists("Assets/Art/MapSurfaces/Materials/M_" + id + ".mat")).ToArray();
            if (missing.Length > 0)
            {
                string[] args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-mapPathSources");
                string sources = index >= 0 ? args[index + 1] : "Tools/PixelMaterials";
                MapSurfaceLibrary.Build(sources, missing);
            }
            PathWallAssets.BuildLibrary(); PathWallAssets.BuildScene(); PathWallBatch.Build(); AssetDatabase.SaveAssets();
            Debug.Log("MAP_PATH_WALLS_OK");
        }
    }
}
