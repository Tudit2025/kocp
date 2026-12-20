using System;
using System.Collections.Generic;
using UnityEngine;
using Kocp.Appearance;

namespace Kocp.Appearance.Editor
{
    // Authoring only. Runtime never infers regions from animated coordinates.
    internal sealed class AppearanceGeometry
    {
        readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<int>[] groups;
        readonly Matrix4x4[] bindposes;
        public int CurrentGroup { get; set; }

        public AppearanceGeometry(Matrix4x4[] bindposes, int groupCount = 1)
        {
            this.bindposes = bindposes; groups = new List<int>[groupCount];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<int>();
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, BoneWeight wa, BoneWeight wb, BoneWeight wc,
            int group = -1, Vector3? na = null, Vector3? nb = null, Vector3? nc = null, bool arm = false)
        {
            if (group < 0) group = CurrentGroup;
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (cross.magnitude < 1e-10f) throw new InvalidOperationException("Degenerate appearance triangle.");
            Vector3 n = cross / cross.magnitude;
            Vector3 reference = arm ? Vector3.right : Vector3.up;
            if (Mathf.Abs(Vector3.Dot(reference, n)) > .95f) reference = Vector3.forward;
            Vector3 u = Vector3.Cross(reference, n).normalized, v = Vector3.Cross(n, u);
            Add(a, na ?? n, wa); Add(b, nb ?? n, wb); Add(c, nc ?? n, wc);
            void Add(Vector3 p, Vector3 normal, BoneWeight w)
            {
                groups[group].Add(positions.Count); positions.Add(p); normals.Add(normal);
                uvs.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v))); weights.Add(w);
            }
        }

        public void Box(Vector3 center, Vector3 size, int bone)
        {
            Vector3 h = size * .5f;
            var p = new[] { center + new Vector3(-h.x,-h.y,-h.z), center + new Vector3(h.x,-h.y,-h.z),
                center + new Vector3(h.x,h.y,-h.z), center + new Vector3(-h.x,h.y,-h.z),
                center + new Vector3(-h.x,-h.y,h.z), center + new Vector3(h.x,-h.y,h.z),
                center + new Vector3(h.x,h.y,h.z), center + new Vector3(-h.x,h.y,h.z) };
            int[] faces = { 0,3,2,1, 4,5,6,7, 0,4,7,3, 1,2,6,5, 3,7,6,2, 0,1,5,4 };
            var w = new BoneWeight { boneIndex0 = bone, weight0 = 1 };
            for (int i = 0; i < faces.Length; i += 4)
            {
                Triangle(p[faces[i]], p[faces[i+1]], p[faces[i+2]], w, w, w);
                Triangle(p[faces[i]], p[faces[i+2]], p[faces[i+3]], w, w, w);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Func<Vector3,BoneWeight> skin, Vector3? outward = null)
        {
            if (outward.HasValue && Vector3.Dot(Vector3.Cross(b-a,c-a),outward.Value) < 0)
            { var swap=b; b=d; d=swap; }
            Triangle(a,b,c,skin(a),skin(b),skin(c));
            Triangle(a,c,d,skin(a),skin(c),skin(d));
        }

        // Six inset faces, twelve bevel strips and eight corner triangles: 44 triangles.
        public void BeveledBox(Vector3 center, Vector3 size, float bevel, Func<Vector3,BoneWeight> skin)
        {
            var half=size*.5f; bevel=Mathf.Min(bevel,Mathf.Min(half.x,Mathf.Min(half.y,half.z))*.8f);
            var axes=new[]{Vector3.right,Vector3.up,Vector3.forward};
            for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2)
            {
                int u=(axis+1)%3,v=(axis+2)%3;
                Vector3 c=center+axes[axis]*half[axis]*sign;
                Vector3 du=axes[u]*(half[u]-bevel),dv=axes[v]*(half[v]-bevel);
                Quad(c-du-dv,c+du-dv,c+du+dv,c-du+dv,skin,axes[axis]*sign);
            }
            for(int a=0;a<3;a++)for(int b=a+1;b<3;b++)for(int sa=-1;sa<=1;sa+=2)for(int sb=-1;sb<=1;sb+=2)
            {
                int c=3-a-b;
                Vector3 p=center+axes[a]*half[a]*sa+axes[b]*(half[b]-bevel)*sb;
                Vector3 q=center+axes[a]*(half[a]-bevel)*sa+axes[b]*half[b]*sb;
                Vector3 edge=axes[c]*(half[c]-bevel);
                Quad(p-edge,q-edge,q+edge,p+edge,skin,axes[a]*sa+axes[b]*sb);
            }
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                var sign=new Vector3(x,y,z);Vector3 c=center+Vector3.Scale(half-Vector3.one*bevel,sign);
                Vector3 a=c+Vector3.right*x*bevel,b=c+Vector3.up*y*bevel,d=c+Vector3.forward*z*bevel;
                if(Vector3.Dot(Vector3.Cross(b-a,d-a),sign)<0){var swap=b;b=d;d=swap;}
                Triangle(a,b,d,skin(a),skin(b),skin(d));
            }
        }

        public void CapShell(int bone, bool helmet)
        {
            // Keep the established crown; the detail builder supplies the new brim and rim.
            Cap(bone,helmet,false);
        }

        public void Cap(int bone, bool helmet, bool includeBrim = true)
        {
            int sides = 12; float bottom = helmet ? 1.675f : 1.724f;
            Vector3[][] rings = new Vector3[3][];
            float[] heights = { bottom, 1.78f, helmet ? 1.835f : 1.822f };
            float[] widths = helmet ? new[] { .108f, .099f, .055f } : new[] { .101f, .089f, .049f };
            float[] depths = helmet ? new[] { .121f, .110f, .065f } : new[] { .115f, .096f, .055f };
            var w = new BoneWeight { boneIndex0 = bone, weight0 = 1 };
            for (int row = 0; row < 3; row++)
            {
                rings[row] = new Vector3[sides];
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2 / sides;
                    rings[row][j] = new Vector3(Mathf.Sin(a) * widths[row], heights[row], Mathf.Cos(a) * depths[row] - .008f);
                }
            }
            for (int row = 0; row < 2; row++) for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Triangle(rings[row][j], rings[row][k], rings[row+1][k], w,w,w);
                Triangle(rings[row][j], rings[row+1][k], rings[row+1][j], w,w,w);
            }
            var top = new Vector3(0, heights[2] + .008f, -.008f);
            for (int j = 0; j < sides; j++) Triangle(rings[2][j], rings[2][(j+1)%sides], top, w,w,w);
            if (!helmet && includeBrim) Box(new Vector3(0, bottom + .004f, .131f), new Vector3(.174f, .012f, .091f), bone);
        }

        public Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindposes; mesh.subMeshCount = groups.Length;
            for (int i = 0; i < groups.Length; i++) mesh.SetTriangles(groups[i], i, false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            ValidateMetricUV(mesh);
            return mesh;
        }

        public static Mesh Body(Mesh source)
        {
            var output = new AppearanceGeometry(source.bindposes, Enum.GetValues(typeof(SurfaceRegion)).Length);
            var p = source.vertices; var n = source.normals; var w = source.boneWeights; var t = source.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = t[i], b = t[i+1], c = t[i+2];
                Vector3 center = (p[a] + p[b] + p[c]) / 3;
                var region = Region(center);
                output.Triangle(p[a],p[b],p[c],w[a],w[b],w[c],(int)region,n[a],n[b],n[c],
                    region == SurfaceRegion.ShortSleeve || region == SurfaceRegion.LongSleeve);
            }
            var body = output.Finish("Body_MetricRegions");
            AppearanceBlendShapes.Copy(source, body, t);
            return body;
        }

        static SurfaceRegion Region(Vector3 p)
        {
            float x = Mathf.Abs(p.x);
            if (p.y > 1.34f && x > .19f)
            {
                if (x > .74f) return SurfaceRegion.Skin;
                return x < .36f ? SurfaceRegion.ShortSleeve : SurfaceRegion.LongSleeve;
            }
            if (p.y > 1.72f) return SurfaceRegion.Hair;
            if (p.y >= 1.50f) return SurfaceRegion.Skin;
            if (p.y >= 1.035f) return SurfaceRegion.Torso;
            if (p.y > .85f) return SurfaceRegion.Waist;
            if (p.y > .58f) return SurfaceRegion.Thigh;
            if (p.y > .23f) return SurfaceRegion.Calf;
            if (p.y > .125f) return SurfaceRegion.Ankle;
            return SurfaceRegion.Foot;
        }

        public static void ValidateMetricUV(Mesh mesh)
        {
            var p = mesh.vertices; var uv = mesh.uv; var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3) for (int j = 0; j < 3; j++)
            {
                int a = indices[i+j], b = indices[i+(j+1)%3];
                if (Mathf.Abs(Vector3.Distance(p[a],p[b]) - Vector2.Distance(uv[a],uv[b])) > .0001f)
                    throw new InvalidOperationException("Appearance UV density is not one UV unit per metre: " + mesh.name);
            }
        }
    }
}
