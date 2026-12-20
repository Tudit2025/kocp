using System;
using System.IO;
using System.Linq;
using Kocp.Diagnostics;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ParkGameplayBuild
{
    public static void Run()
    {
        try
        {
            if(!Application.dataPath.Replace('\\','/').Contains("/Temp/ParkGameplayPerformance/"))throw new InvalidOperationException("Disposable project only.");
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var probe=new GameObject("Disposable gameplay performance probe").AddComponent<ParkGameplayProbe>();
            Material Material(string id)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_"+id+".mat");
            probe.GrassFallback=Material("Grass_Park");probe.RoughFallback=Material("Stone_Rough");
            probe.LightFallback=Material("Concrete_Light");probe.JointFallback=Material("Concrete_Dark");
            if(!probe.GrassFallback||!probe.RoughFallback||!probe.LightFallback||!probe.JointFallback)throw new Exception("Missing original ground material.");
            EditorSceneManager.SaveScene(scene);
            PlayerSettings.enableFrameTimingStats=true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground=true;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth=1920;PlayerSettings.defaultScreenHeight=1080;
            QualitySettings.SetQualityLevel(1,true);QualitySettings.vSyncCount=0;
            bool release=Environment.GetCommandLineArgs().Contains("-parkRelease");
            string folder=release?"Build/GameplayPerformanceRelease":"Build/GameplayPerformance";
            Directory.CreateDirectory(folder);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{scene.path},target=BuildTarget.StandaloneWindows64,
                locationPathName=folder+"/ParkPerformance.exe",options=(release?BuildOptions.None:BuildOptions.Development)|BuildOptions.CompressWithLz4});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Standalone build failed: "+report.summary.result);
            Debug.Log("PARK_GAMEPLAY_BUILD_OK bytes="+report.summary.totalSize);EditorApplication.Exit(0);
        }
        catch(Exception error){Debug.LogException(error);EditorApplication.Exit(1);}
    }
}
