using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        [Serializable] class DetailCamera { public Vector3 center,size,position,euler; public float orthographicSize; }
        static readonly string[] DetailSamples={"bench_Backrest","villa_SingleStorey","vehicle_Sedan","tree_MediumSpreading","radio_Unit","supply_Open","lamp_Street","slide_Curved","statue_Person","cabin_Porch","twowheeler_Motorcycle","water_FountainBasin"};

        public static void RefreshPreviewsBatch()
        {
            try
            {
                Scene startup=SceneManager.GetActiveScene();if(string.IsNullOrEmpty(startup.path))EditorSceneManager.SaveScene(startup,"Assets/MapPropBakeBootstrap.unity");
                entries=JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/BuildReport.json")).entries.ToList();
                materials=AssetDatabase.FindAssets("t:Material",new[]{MaterialRoot+"/Materials"}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).ToDictionary(m=>m.name.Substring(2),m=>m);
                foreach(string category in entries.Select(e=>e.category).Distinct())BuildGallery(category,entries.Where(e=>e.category==category).ToArray());
                BuildParkDemo();CaptureDetailPreviews(false);CaptureBroadcastPreview();AssetDatabase.SaveAssets();Debug.Log("MAP_PROPS_PREVIEWS_OK");EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }

        static void CaptureDetailPreviews(bool before)
        {
            string folder=Output+"/Preview/Detail";Directory.CreateDirectory(folder);Directory.CreateDirectory(Output+"/Preview/Meshes");AssetDatabase.Refresh();
            if(materials==null)materials=AssetDatabase.FindAssets("t:Material",new[]{MaterialRoot+"/Materials"}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).ToDictionary(m=>m.name.Substring(2),m=>m);
            var source=before?JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/BuildReport.json")).entries:entries.ToArray();
            foreach(string sample in DetailSamples)
            {
                string path=folder+"/"+sample+(before?"_Before":"_After")+".png",cameraPath=folder+"/"+sample+"_Camera.json";
                if(before&&File.Exists(path)&&File.Exists(cameraPath))continue;
                Entry entry=source.Single(e=>e.id+"_"+e.variant==sample);
                Scene old=SceneManager.GetActiveScene(),scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
                try
                {
                    GameObject prop=Place(entry,Vector3.zero);Bounds bounds=BoundsOf(prop);Camera camera=SetupScene(33);camera.transform.rotation=Quaternion.Euler(33,-30,0);
                    DetailCamera settings;
                    if(File.Exists(cameraPath))settings=JsonUtility.FromJson<DetailCamera>(File.ReadAllText(cameraPath));
                    else{bounds.Expand(Mathf.Max(.4f,bounds.size.magnitude*.2f));Fit(camera,bounds,1.4f);settings=new DetailCamera{center=bounds.center,size=bounds.size,position=camera.transform.position,euler=camera.transform.eulerAngles,orthographicSize=camera.orthographicSize};File.WriteAllText(cameraPath,JsonUtility.ToJson(settings,true));}
                    camera.transform.SetPositionAndRotation(settings.position,Quaternion.Euler(settings.euler));camera.orthographicSize=settings.orthographicSize;
                    float width=Mathf.Max(4,settings.size.magnitude*1.7f);var floor=new ScenePropGeometry(materials);floor.SharpBox(new Vector3(0,-.15f,0),new Vector3(width,.1f,width),"Concrete_Dark");floor.Save(sample+" detail floor",Output+"/Preview/Meshes/Detail_"+sample+".asset",out _);
                    Render(camera,1680,1200,path);
                }
                finally{EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(old);}
            }
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
        }
    }
}
