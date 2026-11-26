using System;
using System.Collections.Generic;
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
        [MenuItem("Tools/KOCP/Map Props/Rebuild Modern Broadcast Pole")]
        public static void BuildBroadcast()
        {
            var hashes=HashLibrary();
            Catalog catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root,"catalog.json")));
            Report existing=JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/BuildReport.json"));
            entries=existing.entries.ToList();
            materials=AssetDatabase.FindAssets("t:Material",new[]{MaterialRoot+"/Materials"}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).ToDictionary(m=>m.name.Substring(2),m=>m);
            if(materials.Count!=73)throw new InvalidOperationException("Expected the supplied material library");
            Item item=catalog.items.Single(i=>i.id=="broadcast");
            string variant=item.variants.Single(),name=item.id+"_"+variant;
            string mesh=Output+"/Meshes/SM_"+name+".asset",prefab=Output+"/Prefabs/"+item.category+"/P_"+name+".prefab";
            var geometry=new ScenePropGeometry(materials);ScenePropRecipes.Build(geometry,item.id,variant,0);
            GameObject root=geometry.Save("P_"+name,mesh,out int triangles);
            try
            {
                Entry e=Validate(root);Entry previous=entries.SingleOrDefault(x=>x.id==item.id&&x.variant==variant);
                e.index=previous?.index??entries.Max(x=>x.index)+1;e.category=item.category;e.id=item.id;e.source=item.source;e.variant=variant;e.prefab=prefab;e.mesh=mesh;e.triangles=triangles;
                if(previous!=null)entries.Remove(previous);entries.Add(e);entries=entries.OrderBy(x=>x.index).ToList();
                ApplyDetailStandards(catalog);PrefabUtility.SaveAsPrefabAsset(root,prefab);
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
            AssetDatabase.SaveAssets();
            BuildGallery("Park",entries.Where(e=>e.category=="Park").ToArray());BuildParkDemo();CaptureBroadcastPreview();
            var after=HashLibrary();foreach(var pair in hashes)if(!after.TryGetValue(pair.Key,out string value)||value!=pair.Value)throw new InvalidOperationException("Material library changed: "+pair.Key);
            if(Directory.GetFiles(Output,"*.mat",SearchOption.AllDirectories).Length!=0)throw new InvalidOperationException("New materials are forbidden");
            var scenes=existing.previewScenes.ToList();scenes.Add(Output+"/Preview/BroadcastModernTwin.unity");WriteReport(catalog,scenes);
            Debug.Log("BROADCAST_OK triangles="+triangles+" prefab="+prefab);
        }

        public static void BuildBroadcastBatch()
        {
            try
            {
                Scene s=SceneManager.GetActiveScene();if(string.IsNullOrEmpty(s.path))EditorSceneManager.SaveScene(s,"Assets/MapPropBakeBootstrap.unity");
                BuildBroadcast();EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }

        static void CaptureBroadcastPreview()
        {
            Entry entry=entries.SingleOrDefault(e=>e.id=="broadcast");if(entry==null)return;
            Scene old=SceneManager.GetActiveScene(),scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            try
            {
                GameObject prop=Place(entry,Vector3.zero);
                var floor=new ScenePropGeometry(materials);floor.SharpBox(new Vector3(0,-.12f,0),new Vector3(5,.2f,5),"Concrete_Dark");floor.Save("Broadcast preview ground",Output+"/Preview/Meshes/BroadcastDisplay.asset",out _);
                Camera camera=SetupScene(10);camera.transform.rotation=Quaternion.Euler(10,32,0);Fit(camera,BoundsOf(prop),.8f);camera.orthographicSize*=1.06f;
                AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,Output+"/Preview/BroadcastModernTwin.unity");Render(camera,1200,1500,Output+"/Preview/BroadcastModernTwin.png");
                camera.transform.rotation=Quaternion.Euler(12,32,0);Fit(camera,new Bounds(new Vector3(0,4.07f,0),new Vector3(1.15f,1.62f,1.55f)),1.25f);Render(camera,1500,1200,Output+"/Preview/Detail/broadcast_ModernTwin_Head.png");
                camera.transform.rotation=Quaternion.Euler(12,212,0);Fit(camera,new Bounds(new Vector3(0,4.07f,0),new Vector3(1.15f,1.62f,1.55f)),1.25f);Render(camera,1500,1200,Output+"/Preview/Detail/broadcast_ModernTwin_Rear.png");
                camera.transform.rotation=Quaternion.Euler(25,32,0);Fit(camera,new Bounds(new Vector3(0,.52f,0),new Vector3(.65f,1.1f,.65f)),1.25f);Render(camera,1500,1200,Output+"/Preview/Detail/broadcast_ModernTwin_Base.png");
            }
            finally{EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(old);}
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();
        }
    }
}
