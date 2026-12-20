using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        public static void ApplyLayeredParkGrass()
        {
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            if (!review || !review.GrassField) throw new InvalidOperationException("Existing park grass is required.");
            var field = review.GrassField;
            var planting = GameObject.Find("03 Trees and planting").transform;
            // Replace the park's old rod-shaped grass presentations, retaining the shared prefabs.
            foreach (Transform item in planting)
                if (item.name.StartsWith("P_plants_ShortGrass",StringComparison.Ordinal))
                {
                    if (item.GetComponentsInChildren<Collider>(true).Length != 0)
                        throw new InvalidOperationException("Legacy grass unexpectedly owns collision.");
                    item.gameObject.SetActive(false);
                    if(PrefabUtility.IsPartOfPrefabInstance(item.gameObject))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item.gameObject);
                    var entity=item.GetComponent<Kocp.WorldMap.MapEntity>();
                    if(entity)entity.InvalidatePresentation();
                    EditorUtility.SetDirty(item.gameObject);
                }
            var meshes = new[] {
                MakeGrassVariant("Grass_LowMat",91201,10,2,new Vector2(.055f,.12f),new Vector2(.018f,.028f),new Vector2(.15f,.28f),-.1f,.09f),
                AssetDatabase.LoadAssetAtPath<Mesh>(Output+"/Meshes/Grass_FineLawn.asset"),
                AssetDatabase.LoadAssetAtPath<GameObject>(GrassPrefabPath).GetComponent<MeshFilter>().sharedMesh,
                AssetDatabase.LoadAssetAtPath<Mesh>(Output+"/Meshes/Grass_BroadLeaf.asset"),
                AssetDatabase.LoadAssetAtPath<Mesh>(Output+"/Meshes/Grass_WildTuft.asset"),
                AssetDatabase.LoadAssetAtPath<Mesh>(Output+"/Meshes/Grass_TallEdge.asset"),
                MakeGrassVariant("Grass_ReedClump",91202,9,3,new Vector2(.48f,.78f),new Vector2(.012f,.023f),new Vector2(.09f,.23f),-.12f,.11f),
                MakeGrassVariant("Grass_SeedHeads",91203,7,3,new Vector2(.44f,.68f),new Vector2(.006f,.01f),new Vector2(.05f,.13f),.72f,.09f,true)
            };
            if (meshes.Any(m=>!m)) throw new InvalidOperationException("A source grass specimen is missing.");
            var clearances = meshes.Select(m=>m.vertices.Max(v=>new Vector2(v.x,v.z).magnitude)+.08f).ToArray();
            var trees = planting.Cast<Transform>().Where(t=>t.name.StartsWith("P_tree_",StringComparison.Ordinal))
                .Select(t=>new Vector2(t.position.x,t.position.z)).ToArray();
            var blocked = DressingObstacles();
            foreach (Transform item in planting)
                if (item.gameObject.activeSelf && item != field.transform && !item.name.StartsWith("P_tree_",StringComparison.Ordinal)) AddFootprint(item,blocked);
            var buckets = new Dictionary<Vector3Int,List<(Vector3 position,float yaw)>>();
            var random = new System.Random(1204831);
            const float step=.255f;
            for(float z=-24;z<25;z+=step) for(float x=-26;x<28;x+=step)
            {
                var p=new Vector2(x,z)+new Vector2((float)random.NextDouble()-.5f,(float)random.NextDouble()-.5f)*step*.95f;
                float road=Road(p), tree=trees.Min(t=>Vector2.Distance(t,p));
                float meadow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.7f,Mathf.PerlinNoise(p.x*.22f+42,p.y*.22f+71)));
                float verge=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,2.3f,road));
                float understory=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,3.8f,tree));
                float habitat=Mathf.Max(understory,verge*.88f,meadow*.72f);
                float choice=(float)random.NextDouble();
                int type;
                if(habitat>.6f)
                    type=choice<.14f?0:choice<.30f?1:choice<.39f?2:choice<.53f?3:choice<.74f?4:choice<.87f?5:choice<.95f?6:7;
                else type=choice<.53f?0:choice<.88f?1:choice<.96f?2:3;
                // Seed heads are accents in coherent meadow pockets, never a uniform yellow carpet.
                if(meadow>.72f && habitat>.45f && choice>.86f) type=7;
                float clearance=clearances[type];
                if(road<clearance || tree<.65f+clearance || InHole(p,.8f+clearance) || (p.x>17.15f && p.y<4.4f)) continue;
                if((p-new Vector2(5.8f,-3.8f)).magnitude<1.4f) continue;
                if(blocked.Any(b=>RectangleDistance(p,new Vector2(b.center.x,b.center.z),new Vector2(b.extents.x,b.extents.z))<clearance)) continue;
                float coverage=.36f + meadow*.42f + understory*.12f + verge*.08f;
                if(random.NextDouble()>coverage) continue;
                var key=new Vector3Int(Mathf.FloorToInt(p.x/6),Mathf.FloorToInt(p.y/6),type);
                if(!buckets.TryGetValue(key,out var list)) {list=new List<(Vector3,float)>();buckets.Add(key,list);}
                list.Add((field.transform.InverseTransformPoint(At(p,-.012f)),(float)random.NextDouble()*360));
            }
            field.Patches=buckets.OrderBy(b=>b.Key.x).ThenBy(b=>b.Key.y).ThenBy(b=>b.Key.z).Select(b=>{
                var positions=b.Value.Select(v=>v.position).ToArray();
                var bounds=new Bounds(positions[0],Vector3.zero);
                foreach(var p in positions)bounds.Encapsulate(p);
                bounds.Expand(new Vector3(1.5f,2.2f,1.5f));
                return new ParkGrassField.Patch {Mesh=meshes[b.Key.z],Positions=positions,Yaws=b.Value.Select(v=>v.yaw).ToArray(),Bounds=bounds};
            }).ToArray();
            if(field.TuftCount<6500 || field.TuftCount>24000 || field.Patches.Any(p=>p.Positions.Length>1023))
                throw new InvalidOperationException("Layered grass exceeds its authored density/batch limits.");
            field.enabled=false;field.enabled=true;EditorUtility.SetDirty(field);
            Debug.Log("LAYERED_GRASS tufts="+field.TuftCount+" triangles="+field.TriangleCount+" batches="+field.Patches.Length+
                " species="+string.Join(",",meshes.Select(m=>m.name+":"+field.Patches.Where(p=>p.Mesh==m).Sum(p=>p.Positions.Length))));
        }
    }
}
