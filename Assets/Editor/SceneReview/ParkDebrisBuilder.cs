using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.MapProps.Editor;
using Kocp.WorldMap;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        const string DressingRoot = "11 Surface dressing";
        const string DressingAssets = Output + "/Dressing";
        [Serializable] public sealed class ParkDressingReport
        {
            public string catalog = "Assets/Art/MapProps/DebrisScatterCatalog.json";
            public int seed = 612071, count, triangles, batches, submeshes;
            public DebrisSurfaceScatter.Region[] regions;
            public DebrisSurfaceScatter.Placement[] placements;
        }

        static List<Bounds> DressingObstacles()
        {
            var result=new List<Bounds>();
            foreach(Transform t in GameObject.Find("02 Park furniture and landmarks").transform) AddFootprint(t,result);
            var encounter=Object.FindFirstObjectByType<Kocp.AI.ParkDemo.ParkAiEncounter>();
            if(encounter && encounter.transform.Find("Obstacles"))
                foreach(Transform t in encounter.transform.Find("Obstacles")) AddFootprint(t,result);
            return result;
        }

        public static void ApplyParkDebris()
        {
            var setup=Object.FindFirstObjectByType<MapScene>();
            if(!setup || !setup.World)throw new InvalidOperationException("Periodic map composition is required.");
            var catalog=JsonUtility.FromJson<ScenePropLibraryBuilder.DebrisScatterCatalog>(File.ReadAllText("Assets/Art/MapProps/DebrisScatterCatalog.json"));
            var regions=new List<DebrisSurfaceScatter.Region>();
            void Region(string id,string preset,Vector2 center,int count=0,float spread=2)
            {
                regions.Add(new DebrisSurfaceScatter.Region {id=id,preset=preset,center=center,count=count,spread=spread,seed=612071+regions.Count*101});
            }
            var furniture=GameObject.Find("02 Park furniture and landmarks").transform;
            foreach(Transform t in furniture)
            {
                string name=t.name.ToLowerInvariant();
                var bounds=new List<Bounds>();AddFootprint(t,bounds);if(bounds.Count==0)continue;
                Bounds b=bounds[0];
                Vector2 p=new Vector2(b.max.x+.65f,b.center.z);
                if(name.Contains("bench")) Region("bench_"+regions.Count,"SparseStreet",p,9,2.2f);
                else if(name.Contains("bin_")) Region("bin_"+regions.Count,"MixedHeap",p,12,2.1f);
                else if(name.Contains("lamp_")) Region("lamp_"+regions.Count,"SparseStreet",p,4,1.7f);
            }
            Region("storage_wood","WoodenStorage",new Vector2(10.4f,-6.8f),16,2.8f);
            Region("storage_metal","MachineWaste",new Vector2(13.1f,-7.4f),10,2.4f);
            Region("east_wall","WallCorner",new Vector2(6.5f,2),13,2.7f);
            Region("south_wall","WallCorner",new Vector2(3.4f,-6.5f),12,2.6f);
            Region("west_wall","WallCorner",new Vector2(-7.8f,7),12,2.6f);
            Region("north_wall","WallCorner",new Vector2(.6f,9.7f),10,2.4f);
            Region("entrance_paper","SparseStreet",new Vector2(-6.5f,-6.8f),11,2.7f);
            for(int i=10;i<MainPath.Length-6;i+=14)
            {
                Vector2 along=(MainPath[i+1]-MainPath[i-1]).normalized;
                Vector2 side=new Vector2(-along.y,along.x)*((i/14)%2==0?1:-1);
                Region("verge_"+i,"SparseStreet",MainPath[i]+side*3.6f,6,2.1f);
            }
            var blocked=DressingObstacles();
            var planting=GameObject.Find("03 Trees and planting").transform;
            var trees=planting.Cast<Transform>().Where(t=>t.name.StartsWith("P_tree_",StringComparison.Ordinal)).Select(t=>new Vector2(t.position.x,t.position.z)).ToArray();
            for(int i=0;i<trees.Length;i+=3)
                regions.Add(new DebrisSurfaceScatter.Region {id="tree_residue_"+i,preset="SparseStreet",center=trees[i],seed=614000+i,
                    count=4,spread=3,assets=catalog.assets.Where(a=>a.family=="residue").Select(a=>a.key).ToArray()});
            bool Probe(Vector2 p,float radius,out DebrisSurfaceScatter.Support support)
            {
                support=default;
                if(Mathf.Abs(p.x)>36-radius || Mathf.Abs(p.y)>30-radius || InHole(p,.35f+radius) || (p.x>17.1f-radius && p.y<4.5f+radius))return false;
                if(p.magnitude<1.7f+radius || (p-new Vector2(5.8f,-3.8f)).magnitude<1.45f+radius)return false;
                if(trees.Any(t=>(p-t).magnitude<.62f+radius))return false;
                if(blocked.Any(b=>RectangleDistance(p,new Vector2(b.center.x,b.center.z),new Vector2(b.extents.x,b.extents.z))<radius+.06f))return false;
                float road=Road(p);
                bool paved=road<0;
                // Eight support samples reject pieces crossing kerbs, stair openings or unsupported edges.
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI/4;var q=p+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    float d=Road(q);
                    if(InHole(q,.25f) || Mathf.Abs(d)<.15f || (d<0)!=paved)return false;
                }
                support=new DebrisSurfaceScatter.Support {Point=At(p,paved?.018f:-.02f),Normal=Vector3.up};return true;
            }
            var placements=DebrisSurfaceScatter.Generate(catalog,regions,Probe);
            var repeat=DebrisSurfaceScatter.Generate(catalog,regions,Probe);
            if(placements.Count!=repeat.Count || placements.Where((p,i)=>p.key!=repeat[i].key || p.position!=repeat[i].position).Any())
                throw new InvalidOperationException("Debris scatter must reproduce the same seed.");
            if(placements.Count<90 || placements.Count>350)throw new InvalidOperationException("Unexpected park litter count: "+placements.Count);

            var old=GameObject.Find(DressingRoot);
            if(old)
            {
                setup.StaticContent=setup.StaticContent.Where(e=>e && !e.transform.IsChildOf(old.transform)).ToArray();
                Object.DestroyImmediate(old);
            }
            Directory.CreateDirectory(DressingAssets+"/Meshes");AssetDatabase.Refresh();
            var root=new GameObject(DressingRoot);
            var entities=new List<MapEntity>();
            var report=new ParkDressingReport {regions=regions.ToArray(),placements=placements.ToArray(),count=placements.Count};
            foreach(var group in placements.GroupBy(p=>new Vector3Int(Mathf.FloorToInt(p.position.x/6),Mathf.FloorToInt(p.position.z/6),p.key.StartsWith("debris_residue/")?0:1)).OrderBy(g=>g.Key.x).ThenBy(g=>g.Key.y).ThenBy(g=>g.Key.z))
            {
                Vector3 center=new Vector3(group.Key.x*6+3,0,group.Key.y*6+3);
                var combinations=new Dictionary<Material,List<CombineInstance>>();
                foreach(var placement in group)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(placement.prefab);
                    if(!prefab)throw new InvalidOperationException("Missing debris prefab "+placement.prefab);
                    foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>())
                    {
                        var renderer=filter.GetComponent<MeshRenderer>();
                        var transform=Matrix4x4.Translate(-center)*Matrix4x4.TRS(placement.position,placement.rotation,Vector3.one)*
                            prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                        for(int sub=0;sub<filter.sharedMesh.subMeshCount;sub++)
                        {
                            var material=renderer.sharedMaterials[sub];
                            if(!combinations.TryGetValue(material,out var list)) {list=new List<CombineInstance>();combinations.Add(material,list);}
                            list.Add(new CombineInstance {mesh=filter.sharedMesh,subMeshIndex=sub,transform=transform});
                        }
                    }
                }
                var palette=combinations.Keys.OrderBy(m=>m.name,StringComparer.Ordinal).ToArray();
                var parts=new List<Mesh>();
                foreach(var material in palette)
                {
                    var part=new Mesh {indexFormat=IndexFormat.UInt32};part.CombineMeshes(combinations[material].ToArray(),true,true);parts.Add(part);
                }
                string name="Debris_"+group.Key.x+"_"+group.Key.y+"_"+group.Key.z;
                var combined=new Mesh {name=name,indexFormat=IndexFormat.UInt32};
                combined.CombineMeshes(parts.Select(m=>new CombineInstance {mesh=m,transform=Matrix4x4.identity}).ToArray(),false,false);
                foreach(var part in parts)Object.DestroyImmediate(part);
                combined.RecalculateBounds();report.triangles+=combined.triangles.Length/3;
                var mesh=StoreMesh(combined,DressingAssets+"/Meshes/"+name+".asset");
                var chunk=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));chunk.layer=2;
                chunk.transform.SetParent(root.transform,false);chunk.transform.position=center;
                chunk.GetComponent<MeshFilter>().sharedMesh=mesh;
                var view=chunk.GetComponent<MeshRenderer>();view.sharedMaterials=palette;view.receiveShadows=true;
                view.shadowCastingMode=group.Key.z==0?ShadowCastingMode.Off:ShadowCastingMode.On;
                var entity=chunk.AddComponent<MapEntity>();entity.WrapPosition=false;entity.DynamicPresentation=false;entity.Bind(setup.World);entities.Add(entity);
                report.batches++;report.submeshes+=palette.Length;
            }
            setup.StaticContent=setup.StaticContent.Where(e=>e).Concat(entities).Distinct().ToArray();EditorUtility.SetDirty(setup);
            File.WriteAllText(DressingAssets+"/ParkDressing.json",JsonUtility.ToJson(report,true));AssetDatabase.ImportAsset(DressingAssets+"/ParkDressing.json");
            Debug.Log("PARK_DRESSING count="+report.count+" chunks="+report.batches+" submeshes="+report.submeshes+" triangles="+report.triangles);
        }
    }
}
