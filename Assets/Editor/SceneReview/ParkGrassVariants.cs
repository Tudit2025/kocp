using System;
using System.Collections.Generic;
using Kocp.MapProps.Editor;
using Kocp.PixelMaterials.Editor;
using UnityEngine;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        static Mesh MakeGrassVariant(string name, int seed, int count, int sections, Vector2 heights, Vector2 widths, Vector2 bends)
        {
            var rng=new System.Random(seed);
            float Next(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            var vertices=new List<Vector3>(); var normals=new List<Vector3>(); var triangles=new List<int>();
            var blades=new List<Vector4>(); var roots=new List<Vector4>();
            for(int leaf=0;leaf<count;leaf++)
            {
                float yaw=leaf*137.50776f+Next(-30,30), radius=Next(.01f,.065f);
                var blade=new ScenePropWeeds.Blade { height=Next(heights.x,heights.y), width=Next(widths.x,widths.y),
                    thickness=.0024f, bend=Next(bends.x,bends.y), droop=Next(.04f,.2f), twistDegrees=Next(-28,28),
                    sections=sections, yawDegrees=yaw, root=new Vector3(Mathf.Sin(yaw*Mathf.Deg2Rad)*radius,-.008f,Mathf.Cos(yaw*Mathf.Deg2Rad)*radius) };
                ScenePropWeeds.CreateBlade(blade,out var points,out var indices);
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 normal=Vector3.Cross(points[indices[i+1]]-points[indices[i]],points[indices[i+2]]-points[indices[i]]).normalized;
                    for(int j=0;j<3;j++)
                    {
                        int index=indices[i+j]; float t=index==points.Length-1 ? 1 : .84f*(index/3)/(sections-1);
                        triangles.Add(vertices.Count); vertices.Add(points[index]); normals.Add(normal);
                        blades.Add(new Vector4(t,.9f,leaf*2.39996f,blade.height)); roots.Add(new Vector4(blade.root.x,blade.root.y,blade.root.z,0));
                    }
                }
            }
            var source=new Mesh(); source.SetVertices(vertices); source.SetNormals(normals); source.SetTriangles(triangles,0);
            source.SetUVs(2,blades); source.SetUVs(3,roots);
            var mesh=PixelMaterialMetricUV.Create(source,Matrix4x4.identity,true); UnityEngine.Object.DestroyImmediate(source);
            mesh.name=name; var bounds=mesh.bounds; bounds.Expand(1); mesh.bounds=bounds;
            return StoreMesh(mesh,Output+"/Meshes/"+name+".asset");
        }
    }
}
