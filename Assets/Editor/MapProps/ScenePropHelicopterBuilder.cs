using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropLibraryBuilder
    {
        [MenuItem("Tools/KOCP/Map Props/Rebuild Static Helicopter")]
        public static void BuildHelicopter()
        {
            var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root,"catalog.json")));
            var existing=JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/BuildReport.json"));
            entries=existing.entries.ToList();
            string[] palette={"PaintedMetal_Olive","PaintedMetal_Charcoal","Metal_Gunmetal","Metal_Silver","Rubber_HardBlack","Glass_BlueGrey","Glass_Clear","PaintedMetal_Yellow"};
            var missing=palette.Where(id=>!AssetDatabase.LoadAssetAtPath<Material>(MapSurfaceLibrary.Root+"/Materials/M_"+id+".mat")).ToArray();
            if(missing.Length>0)MapSurfaceLibrary.Build(Path.GetFullPath(Path.Combine(Root,"../PixelMaterials")),missing);
            materials=MapSurfaceLibrary.Load();
            var item=catalog.items.Single(i=>i.id=="uh60");
            string name="uh60_Parked",mesh=Output+"/Meshes/SM_"+name+".asset",prefab=Output+"/Prefabs/Urban/P_"+name+".prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(prefab));AssetDatabase.Refresh();
            var geometry=new ScenePropGeometry(materials);ScenePropRecipes.Build(geometry,item.id,"Parked",0);
            GameObject root=geometry.Save("P_"+name,mesh,out int triangles);
            try
            {
                Entry entry=Validate(root),old=entries.SingleOrDefault(e=>e.id==item.id);
                ValidateHelicopter(root);
                entry.index=old?.index??entries.Max(e=>e.index)+1;entry.id=item.id;entry.variant="Parked";
                entry.category=item.category;entry.source=item.source;entry.prefab=prefab;entry.mesh=mesh;entry.triangles=triangles;
                if(old!=null)entries.Remove(old);entries.Add(entry);entries=entries.OrderBy(e=>e.index).ToList();
                ApplyDetailStandards(catalog);PrefabUtility.SaveAsPrefabAsset(root,prefab);AssetDatabase.SaveAssets();
                Debug.Log("HELICOPTER_ASSET triangles="+triangles+" size="+entry.size.ToString("F3"));
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
            WriteReport(catalog,existing.previewScenes.ToList());AssetDatabase.Refresh();AssetDatabase.SaveAssets();
        }

        static void ValidateHelicopter(GameObject root)
        {
            if(root.transform.localRotation!=Quaternion.identity||root.transform.localScale!=Vector3.one)
                throw new InvalidOperationException("Helicopter root must be identity.");
            if(root.GetComponentsInChildren<Rigidbody>().Length!=0||root.GetComponentsInChildren<MonoBehaviour>().Length!=0||root.GetComponentsInChildren<Animator>().Length!=0)
                throw new InvalidOperationException("Helicopter must be static art.");
            foreach(string part in new[]{"MainRotor","TailRotor","Stabilator","LandingGear","CockpitDoorLeft","CockpitDoorRight","CabinDoorLeft","CabinDoorRight"})
                if(!root.transform.Find(part))throw new InvalidOperationException("Missing component: "+part);
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())
                foreach(var material in renderer.sharedMaterials)
                    if(!AssetDatabase.GetAssetPath(material).StartsWith(MapSurfaceLibrary.Root+"/",StringComparison.Ordinal))
                        throw new InvalidOperationException("Helicopter requires shared MapSurfaces: "+material.name);
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var v=filter.sharedMesh.vertices;var t=filter.sharedMesh.triangles;
                for(int i=0;i<t.Length;i+=3)
                    if(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]).sqrMagnitude<1e-18f)
                        throw new InvalidOperationException("Degenerate helicopter triangle.");
            }
            var bounds=BoundsOf(root);
            if(Mathf.Abs(bounds.min.y)>.005f||Mathf.Abs(bounds.size.x-16.34f)>.1f||bounds.size.y<4.8f||bounds.size.y>5.4f)
                throw new InvalidOperationException("Unexpected helicopter dimensions: "+bounds);
            if(root.GetComponentsInChildren<MeshCollider>().Any(c=>c.convex))throw new InvalidOperationException("Static collision only.");
        }

        public static void BuildHelicopterBatch()
        {
            try
            {
                if(!Environment.GetCommandLineArgs().Contains("-helicopterIsolated"))throw new InvalidOperationException("Use the isolated helicopter build workflow.");
                Directory.CreateDirectory("Assets/HelicopterStage");AssetDatabase.Refresh();
                var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/HelicopterStage/Renderer.asset");
                if(!data){data=ScriptableObject.CreateInstance<UniversalRendererData>();AssetDatabase.CreateAsset(data,"Assets/HelicopterStage/Renderer.asset");}
                var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/HelicopterStage/Pipeline.asset");
                if(!pipeline){pipeline=UniversalRenderPipelineAsset.Create(data);AssetDatabase.CreateAsset(pipeline,"Assets/HelicopterStage/Pipeline.asset");}
                GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
                BuildHelicopter();CaptureHelicopter();Debug.Log("HELICOPTER_OK");EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }

        static void CaptureHelicopter()
        {
            string output="output/HelicopterReview";Directory.CreateDirectory(output);
            // Batch-only disposable scene: no dependency on a gameplay demo or scene inventory.
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            try
            {
                var prop=Place(entries.Single(e=>e.id=="uh60"),Vector3.zero);var camera=SetupScene();
                var bounds=BoundsOf(prop);
                foreach(var view in new[]{("Front",new Vector3(18,35,0)),("Rear",new Vector3(18,215,0)),("Side",new Vector3(0,90,0)),("Top",new Vector3(90,0,0)),("Gameplay",new Vector3(75,0,0))})
                {camera.transform.rotation=Quaternion.Euler(view.Item2);Fit(camera,bounds,1.5f);Render(camera,1800,1200,output+"/"+view.Item1+".png");}
                camera.transform.rotation=Quaternion.Euler(14,30,0);Fit(camera,new Bounds(new Vector3(0,2,-3.075f),new Vector3(4.3f,4.1f,8.4f)),1.5f);
                Render(camera,1800,1200,output+"/Cabin.png");
            }
            finally{EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
    }
}
