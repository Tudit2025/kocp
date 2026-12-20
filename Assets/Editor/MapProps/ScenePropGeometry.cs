using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Kocp.PixelMaterials.Editor;

namespace Kocp.MapProps.Editor
{
    // All dimensions and UV coordinates are in metres. This authoring class never creates a material.
    public sealed class ScenePropGeometry
    {
        sealed class Bucket { public string group, material; public readonly List<Vector3> vertices = new List<Vector3>(); public readonly List<int> indices = new List<int>(); }
        sealed class PartGroup { public Vector3 pivot; public Quaternion rotation = Quaternion.identity; }
        readonly Dictionary<string, Bucket> visual = new Dictionary<string, Bucket>();
        readonly Dictionary<string, Bucket> collision = new Dictionary<string, Bucket>();
        readonly Dictionary<string, PartGroup> groups = new Dictionary<string, PartGroup>();
        readonly Dictionary<string, Material> materials;
        Matrix4x4 transform = Matrix4x4.identity;
        string group = "Body";
        public ScenePropGeometry(Dictionary<string, Material> materials) { this.materials = materials; groups.Add(group, new PartGroup()); }
        sealed class Scope : IDisposable { Action action; public Scope(Action action) { this.action = action; } public void Dispose() { action?.Invoke(); action = null; } }
        public IDisposable Transform(Vector3 position, Vector3 euler = default, Vector3 scale = default)
        {
            Matrix4x4 previous = transform;
            transform *= Matrix4x4.TRS(position, Quaternion.Euler(euler), scale == default ? Vector3.one : scale);
            return new Scope(() => transform = previous);
        }
        public IDisposable Group(string name, Vector3 pivot, Vector3 euler = default)
        {
            string previous = group;
            group = name;
            if (!groups.ContainsKey(name)) groups.Add(name, new PartGroup { pivot = transform.MultiplyPoint3x4(pivot), rotation = Quaternion.Euler(euler) });
            return new Scope(() => group = previous);
        }
        Bucket Get(Dictionary<string, Bucket> dict, string material)
        {
            string key = group + "/" + material;
            if (!dict.TryGetValue(key, out Bucket bucket)) dict.Add(key, bucket = new Bucket { group = group, material = material });
            return bucket;
        }
        public void Raw(Vector3[] vertices, int[] triangles, string material, bool solid = true)
        {
            if (!materials.ContainsKey(material)) throw new InvalidOperationException("Material outside the supplied library: " + material);
            Vector3[] points = vertices.Select(v => transform.MultiplyPoint3x4(v) - groups[group].pivot).ToArray();
            Append(Get(visual, material), points, triangles);
            if (solid) Append(Get(collision, "Collider"), points, triangles);
        }
        static void Append(Bucket bucket, Vector3[] vertices, int[] triangles)
        {
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-18f) continue;
                int start = bucket.vertices.Count;
                bucket.vertices.Add(a); bucket.vertices.Add(b); bucket.vertices.Add(c);
                bucket.indices.Add(start); bucket.indices.Add(start + 1); bucket.indices.Add(start + 2);
            }
        }
        static readonly int[] CubeTriangles = { 0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5 };
        public void CollisionBox(Vector3 center, Vector3 size)
        {
            Vector3[] v={new Vector3(-1,-1,-1),new Vector3(1,-1,-1),new Vector3(1,1,-1),new Vector3(-1,1,-1),new Vector3(-1,-1,1),new Vector3(1,-1,1),new Vector3(1,1,1),new Vector3(-1,1,1)};
            Append(Get(collision,"Collider"),v.Select(p=>transform.MultiplyPoint3x4(center+Vector3.Scale(p,size*.5f))-groups[group].pivot).ToArray(),CubeTriangles);
        }
        public void Box(Vector3 center, Vector3 size, string material, bool solid = true, Vector3 euler = default)
        {
            // 6 inset faces, 12 edge bevels and 8 corner facets; bounds stay unchanged.
            float bevel=Mathf.Min(.055f,Mathf.Min(size.x,Mathf.Min(size.y,size.z))*.18f);
            Vector3 half=size*.5f, inset=half-Vector3.one*bevel;
            var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int corner=0;corner<8;corner++)for(int axis=0;axis<3;axis++)
            {Vector3 p=inset;p[axis]=half[axis];for(int j=0;j<3;j++)p[j]*=(corner&(1<<j))==0?-1:1;vertices.Add(p);}
            void Face(int[] indices,Vector3 normal)
            {
                if(Vector3.Dot(Vector3.Cross(vertices[indices[1]]-vertices[indices[0]],vertices[indices[2]]-vertices[indices[0]]),normal)<0)Array.Reverse(indices);
                for(int j=1;j<indices.Length-1;j++)triangles.AddRange(new[]{indices[0],indices[j],indices[j+1]});
            }
            for(int axis=0;axis<3;axis++)for(int side=0;side<2;side++)
            {int u=(axis+1)%3,v=(axis+2)%3,c=side<<axis;Vector3 n=Vector3.zero;n[axis]=side==0?-1:1;Face(new[]{c*3+axis,(c|(1<<u))*3+axis,(c|(1<<u)|(1<<v))*3+axis,(c|(1<<v))*3+axis},n);}
            for(int axis=0;axis<3;axis++)for(int a=0;a<2;a++)for(int b=0;b<2;b++)
            {int u=(axis+1)%3,v=(axis+2)%3,c=(a<<u)|(b<<v),d=c|(1<<axis);Vector3 n=Vector3.zero;n[u]=a==0?-1:1;n[v]=b==0?-1:1;Face(new[]{c*3+u,d*3+u,d*3+v,c*3+v},n);}
            for(int corner=0;corner<8;corner++)Face(new[]{corner*3,corner*3+1,corner*3+2},vertices[corner*3]);
            using(Transform(center,euler)){Raw(vertices.ToArray(),triangles.ToArray(),material,false);if(solid)CollisionBox(Vector3.zero,size);}
        }
        public void SharpBox(Vector3 center, Vector3 size, string material, bool solid = true, Vector3 euler = default)
        {
            var v = new[] { new Vector3(-1,-1,-1),new Vector3(1,-1,-1),new Vector3(1,1,-1),new Vector3(-1,1,-1),new Vector3(-1,-1,1),new Vector3(1,-1,1),new Vector3(1,1,1),new Vector3(-1,1,1) };
            Matrix4x4 m = Matrix4x4.TRS(center, Quaternion.Euler(euler), size * .5f);
            Raw(v.Select(m.MultiplyPoint3x4).ToArray(), CubeTriangles, material, solid);
        }
        public void Beam(Vector3 a, Vector3 b, float width, string material, bool solid = true, float depth = -1)
        {
            if ((b - a).sqrMagnitude < .000001f) return;
            Box((a + b) * .5f, new Vector3(width, (b - a).magnitude, depth < 0 ? width : depth), material, solid, Quaternion.FromToRotation(Vector3.up, b - a).eulerAngles);
        }
        public void Cylinder(Vector3 bottom, float radius, float height, string material, int segments = 10, float topRadius = -1, bool solid = true)
        {
            if (topRadius < 0) topRadius = radius;
            int colliderSegments=segments;segments*=2;
            float bevel=Mathf.Min(height*.18f,Mathf.Min(radius,topRadius)*.12f);
            float[] ys={0,bevel,height-bevel,height};
            float[] rs={radius-bevel,radius,topRadius,Mathf.Max(0,topRadius-bevel)};
            var v = new List<Vector3> { bottom, bottom + Vector3.up * height };
            var t = new List<int>();
            for(int ring=0;ring<4;ring++)for (int i = 0; i < segments; i++)
            {
                float a = i * 2 * Mathf.PI / segments;
                Vector3 direction = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(bottom+Vector3.up*ys[ring]+direction*rs[ring]);
            }
            for (int i = 0; i < segments; i++)
            {
                int a=2+i,b=2+(i+1)%segments;t.AddRange(new[]{0,a,b,1,b+3*segments,a+3*segments});
                for(int ring=0;ring<3;ring++){int k=ring*segments;t.AddRange(new[]{a+k,a+k+segments,b+k+segments,a+k,b+k+segments,b+k});}
            }
            Raw(v.ToArray(), t.ToArray(), material, false);
            if(solid)
            {
                var cv=new List<Vector3>{bottom,bottom+Vector3.up*height};var ct=new List<int>();
                for(int j=0;j<colliderSegments;j++){float a=j*2*Mathf.PI/colliderSegments;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));cv.Add(bottom+d*radius);cv.Add(bottom+Vector3.up*height+d*topRadius);}
                for(int j=0;j<colliderSegments;j++){int a=2+2*j,b=2+2*((j+1)%colliderSegments);ct.AddRange(new[]{0,a,b,1,b+1,a+1,a,a+1,b+1,a,b+1,b});}
                AddCollision(cv.ToArray(),ct.ToArray());
            }
        }
        void AddCollision(Vector3[] vertices,int[] triangles)=>Append(Get(collision,"Collider"),vertices.Select(p=>transform.MultiplyPoint3x4(p)-groups[group].pivot).ToArray(),triangles);
        public void Sphere(Vector3 center, Vector3 size, string material, int seed = 0, bool solid = true, int segments = 10, int rings = 5)
        {
            segments*=2;rings*=2;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= segments; x++)
            {
                float theta = y * Mathf.PI / rings, phi = x * 2 * Mathf.PI / segments;
                Vector3 p = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                float irregular = seed == 0 ? 1 : 1 + .13f * Mathf.Sin(p.x * 5 + p.y * 3 + p.z * 7 + seed);
                v.Add(center + Vector3.Scale(p * irregular * .5f, size));
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < segments; x++)
            {
                int a = y * (segments + 1) + x, b = a + segments + 1;
                if (y > 0) t.AddRange(new[] { a,a+1,b });
                if (y < rings - 1) t.AddRange(new[] { a+1,b+1,b });
            }
            Raw(v.ToArray(), t.ToArray(), material, solid);
        }
        public void Torus(Vector3 center, float radius, float tube, string material, Vector3 euler = default, float arc = 360, int segments = 16, bool solid = true)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Quaternion rotation = Quaternion.Euler(euler);
            segments*=2;const int sides = 6;
            for (int i = 0; i <= segments; i++) for (int j = 0; j < sides; j++)
            {
                float a = arc * Mathf.Deg2Rad * i / segments, b = j * 2 * Mathf.PI / sides;
                v.Add(center + rotation * new Vector3((radius + tube * Mathf.Cos(b)) * Mathf.Cos(a), tube * Mathf.Sin(b), (radius + tube * Mathf.Cos(b)) * Mathf.Sin(a)));
            }
            for (int i = 0; i < segments; i++) for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides;
                t.AddRange(new[] { a,b,b+sides,a,b+sides,a+sides });
            }
            Raw(v.ToArray(), t.ToArray(), material, solid);
        }
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) => Cross(b-a,p-a) >= -1e-6f && Cross(c-b,p-b) >= -1e-6f && Cross(a-c,p-c) >= -1e-6f;
        public void Prism(Vector2[] outline, float bottom, float top, string material, bool solid = true)
        {
            var p = outline.ToList();
            float area = 0; for (int i = 0; i < p.Count; i++) area += Cross(p[i], p[(i+1)%p.Count]);
            if (area < 0) p.Reverse();
            var remaining = Enumerable.Range(0, p.Count).ToList(); var cap = new List<int>();
            int guard = p.Count * p.Count;
            while (remaining.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int a = remaining[(i+remaining.Count-1)%remaining.Count], b = remaining[i], c = remaining[(i+1)%remaining.Count];
                    if (Cross(p[b]-p[a],p[c]-p[b]) <= 1e-7f) continue;
                    if (remaining.Any(k => k != a && k != b && k != c && Inside(p[k],p[a],p[b],p[c]))) continue;
                    cap.AddRange(new[] { a,b,c }); remaining.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) throw new InvalidOperationException("Cannot triangulate prop outline.");
            }
            if (remaining.Count == 3) cap.AddRange(remaining);
            var v = new List<Vector3>(); var t = new List<int>(); int n = p.Count;
            float bevel=Mathf.Min(.018f,(top-bottom)*.2f);var inset=new List<Vector2>();
            for(int i=0;i<n;i++)
            {Vector2 a=(p[i]-p[(i+n-1)%n]).normalized,b=(p[(i+1)%n]-p[i]).normalized;Vector2 na=new Vector2(-a.y,a.x),nb=new Vector2(-b.y,b.x),m=(na+nb).normalized;inset.Add(p[i]+m*(bevel/Mathf.Max(.25f,Vector2.Dot(m,na))));}
            v.AddRange(inset.Select(q=>new Vector3(q.x,bottom,q.y)));v.AddRange(p.Select(q=>new Vector3(q.x,bottom+bevel,q.y)));v.AddRange(p.Select(q=>new Vector3(q.x,top-bevel,q.y)));v.AddRange(inset.Select(q=>new Vector3(q.x,top,q.y)));
            for (int i = 0; i < cap.Count; i += 3) t.AddRange(new[] { cap[i],cap[i+1],cap[i+2],cap[i+2]+3*n,cap[i+1]+3*n,cap[i]+3*n });
            for(int ring=0;ring<3;ring++)for (int i = 0; i < n; i++) { int j = (i+1)%n,a=i+ring*n,b=j+ring*n; t.AddRange(new[] { a,a+n,b+n,a,b+n,b }); }
            Raw(v.ToArray(), t.ToArray(), material, solid);
        }
        public void Disc(Vector3 center, float radius, float height, string material, int segments = 16, bool solid = true)
        {
            Cylinder(center, radius, height, material, segments, radius, solid);
        }
        public void Annulus(float inner, float outer, float angle, float bottom, float top, string material, int segments = 12, bool solid = true)
        {
            segments=segments*2+1;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = angle * Mathf.Deg2Rad * i / segments;
                foreach (float y in new[] {bottom,top}) foreach (float r in new[] {inner,outer}) v.Add(new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r));
            }
            for (int i = 0; i < segments; i++)
            {
                int a=i*4,b=a+4;
                t.AddRange(new[]{a+2,b+2,b+3,a+2,b+3,a+3,a,a+1,b+1,a,b+1,b,a+1,a+3,b+3,a+1,b+3,b+1,a,b,b+2,a,b+2,a+2});
            }
            int e = segments * 4;
            t.AddRange(new[]{0,2,3,0,3,1,e,e+1,e+3,e,e+3,e+2});
            Raw(v.ToArray(), t.ToArray(), material, solid);
        }
        public void Wedge(Vector3 origin, float width, float depth, float rise, string material)
        {
            var v = new[] {new Vector3(-width/2,0,-depth/2),new Vector3(width/2,0,-depth/2),new Vector3(width/2,0,depth/2),new Vector3(-width/2,0,depth/2),new Vector3(-width/2,rise,depth/2),new Vector3(width/2,rise,depth/2)};
            Raw(v.Select(p=>p+origin).ToArray(), new[]{0,1,2,0,2,3,0,5,1,0,4,5,3,5,4,3,2,5,0,3,4,1,5,2}, material);
            foreach(float x in new[]{-width/2+.025f,width/2-.025f})Beam(origin+new Vector3(x,.025f,-depth/2),origin+new Vector3(x,rise+.025f,depth/2),.05f,material,false);
            int grooves=Mathf.Max(2,Mathf.CeilToInt(depth/.65f));
            for(int j=1;j<grooves;j++){float t=j/(float)grooves;Box(origin+new Vector3(0,rise*t+.008f,depth*(t-.5f)),new Vector3(Mathf.Max(.01f,width-.1f),.016f,.035f),material,false,new Vector3(-Mathf.Atan2(rise,depth)*Mathf.Rad2Deg,0,0));}
        }
        public void Roof(Vector3 origin, float width, float depth, float rise, string material)
        {
            var v = new[] {new Vector3(-width/2,0,-depth/2),new Vector3(width/2,0,-depth/2),new Vector3(0,rise,-depth/2),new Vector3(-width/2,0,depth/2),new Vector3(width/2,0,depth/2),new Vector3(0,rise,depth/2)};
            Raw(v.Select(p=>p+origin).ToArray(),new[]{0,2,1,3,4,5,0,1,4,0,4,3,0,3,5,0,5,2,1,2,5,1,5,4},material);
            float trim=Mathf.Min(.1f,width*.025f);
            Beam(origin+new Vector3(0,rise,-depth/2),origin+new Vector3(0,rise,depth/2),trim,material,false);
            foreach(float z in new[]{-depth/2,depth/2})foreach(float x in new[]{-width/2,width/2})Beam(origin+new Vector3(x,0,z),origin+new Vector3(0,rise,z),trim,material,false);
            foreach(float x in new[]{-width/2,width/2})Box(origin+new Vector3(x,-trim*.35f,0),new Vector3(trim,trim,depth+.06f),material,false);
            if (material == "Masonry_Roof")
            {
                // Real overlapping slate courses read in silhouette and cast short contact shadows.
                float slope = Mathf.Atan2(rise, width * .5f), length = Mathf.Sqrt(width * width * .25f + rise * rise);
                int courses = Mathf.Max(2, Mathf.CeilToInt(length / .34f));
                float pitch = length / courses;
                int columns = Mathf.Max(2, Mathf.CeilToInt(depth / .28f));
                float tileWidth = depth / columns;
                for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < courses; row++)
                for (int col = 0; col <= columns; col++)
                {
                    float stagger = row % 2 == 0 ? .5f : 0;
                    float start = Mathf.Max(-depth * .5f, -depth * .5f + (col - stagger) * tileWidth);
                    float end = Mathf.Min(depth * .5f, -depth * .5f + (col + 1 - stagger) * tileWidth);
                    if (end - start < .02f) continue;
                    float distance = (row + .5f) * pitch;
                    Vector3 center = origin + new Vector3(side * distance * Mathf.Cos(slope), rise - distance * Mathf.Sin(slope) + .032f, (start + end) * .5f);
                    SharpBox(center, new Vector3(pitch + .025f, .018f, end - start - .008f), material, false,
                        new Vector3(0, 0, -side * (slope * Mathf.Rad2Deg + 2.8f)));
                }
                for (int col = 0; col < columns; col++)
                    Box(origin + new Vector3(0, rise + .047f, -depth * .5f + (col + .5f) * tileWidth),
                        new Vector3(.17f, .055f, tileWidth - .008f), material, false);
            }
        }
        static readonly Dictionary<char,string> Glyphs = new Dictionary<char,string>
        {
            ['>']="100010001010100",['.']="000000000000010",
            ['0']="111101101101111",['1']="010110010010111",['2']="111001111100111",['3']="111001111001111",['4']="101101111001001",['5']="111100111001111",['6']="111100111101111",['7']="111001010010010",['8']="111101111101111",['9']="111101111001111",
            ['A']="010101111101101",['B']="110101110101110",['C']="111100100100111",['D']="110101101101110",['E']="111100110100111",['F']="111100110100100",['G']="111100101101111",['H']="101101111101101",['I']="111010010010111",['J']="001001001101111",['K']="101101110101101",['L']="100100100100111",['M']="101111111101101",['N']="101111111111101",['O']="111101101101111",['P']="111101111100100",['Q']="111101101111001",['R']="110101110101101",['S']="111100111001111",['T']="111010010010010",['U']="101101101101111",['V']="101101101101010",['W']="101101111111101",['X']="101101010101101",['Y']="101101010010010",['Z']="111001010100111",['-']="000000111000000",[':']="000010000010000",['/']="001001010100100"
        };
        public void Text(string text, Vector3 center, float pixel, string material = "Court_LineWhite", Vector3 euler = default)
        {
            using (Transform(center,euler))
                for(int i=0;i<text.Length;i++) if(Glyphs.TryGetValue(char.ToUpperInvariant(text[i]),out string glyph))
                    for(int y=0;y<5;y++) for(int x=0;x<3;x++) if(glyph[y*3+x]=='1')
                        Box(new Vector3((i*4+x-(text.Length*4-2)*.5f)*pixel,(2-y)*pixel,0),new Vector3(pixel*.88f,pixel*.88f,.012f),material,false);
        }
        static Mesh BuildMesh(Bucket bucket, bool metric)
        {
            Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(bucket.vertices); mesh.SetTriangles(bucket.indices,0); mesh.RecalculateBounds();
            var normals=new Vector3[bucket.vertices.Count];
            for(int k=0;k<bucket.indices.Count;k+=3){int a=bucket.indices[k],b=bucket.indices[k+1],c=bucket.indices[k+2];Vector3 n=Vector3.Cross(bucket.vertices[b]-bucket.vertices[a],bucket.vertices[c]-bucket.vertices[a]);n/=n.magnitude;normals[a]=normals[b]=normals[c]=n;}
            if (metric && (bucket.material.Contains("Metal") || bucket.material.StartsWith("Polymer") || bucket.material.StartsWith("Bark")))
            {
                // Area-weighted corner normals preserve broad panels and continuous rounded highlights.
                var adjacent = new Dictionary<Vector3, List<int>>();
                var area = new Vector3[bucket.vertices.Count];
                for (int k = 0; k < bucket.indices.Count; k += 3)
                {
                    int a = bucket.indices[k], b = bucket.indices[k+1], c = bucket.indices[k+2];
                    Vector3 cross = Vector3.Cross(bucket.vertices[b]-bucket.vertices[a], bucket.vertices[c]-bucket.vertices[a]);
                    area[a] = area[b] = area[c] = cross;
                }
                for (int i = 0; i < bucket.vertices.Count; i++)
                {
                    if (!adjacent.TryGetValue(bucket.vertices[i], out var connected))
                        adjacent.Add(bucket.vertices[i], connected = new List<int>());
                    connected.Add(i);
                }
                var smooth = new Vector3[normals.Length];
                for (int i = 0; i < smooth.Length; i++)
                {
                    Vector3 sum = Vector3.zero;
                    foreach (int j in adjacent[bucket.vertices[i]]) if (Vector3.Dot(normals[i], normals[j]) > .4f) sum += area[j];
                    smooth[i] = sum.magnitude > 1e-12f ? sum / sum.magnitude : normals[i];
                }
                normals = smooth;
            }
            mesh.normals=normals;
            if (!metric) return mesh;
            Mesh mapped = PixelMaterialMetricUV.Create(mesh,Matrix4x4.identity,true);
            UnityEngine.Object.DestroyImmediate(mesh); return mapped;
        }
        public GameObject Save(string id, string meshPath, out int triangles)
        {
            GameObject root = new GameObject(id);
            var parents = new Dictionary<string, Transform>();
            foreach(var pair in groups)
            {
                GameObject child = new GameObject(pair.Key); child.transform.SetParent(root.transform,false);
                child.transform.localPosition = pair.Value.pivot; child.transform.localRotation = pair.Value.rotation;
                parents[pair.Key] = child.transform;
            }
            var existing = AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().ToDictionary(m=>m.name,m=>m);
            bool hasFile = existing.Count > 0;
            int triangleTotal = 0;
            Mesh Store(Mesh mesh, string name)
            {
                mesh.name = name;
                if(existing.TryGetValue(name,out Mesh stored)) { stored.Clear(); EditorUtility.CopySerialized(mesh,stored); stored.UploadMeshData(false); EditorUtility.SetDirty(stored); UnityEngine.Object.DestroyImmediate(mesh); return stored; }
                if(!hasFile) { AssetDatabase.CreateAsset(mesh,meshPath); hasFile=true; }
                else AssetDatabase.AddObjectToAsset(mesh,meshPath);
                return mesh;
            }
            foreach(var pair in visual)
            {
                Bucket bucket=pair.Value; if(bucket.indices.Count==0)continue;
                Mesh mesh = Store(BuildMesh(bucket,true),pair.Key.Replace('/','_'));
                GameObject child = new GameObject(bucket.material,typeof(MeshFilter),typeof(MeshRenderer)); child.transform.SetParent(parents[bucket.group],false);
                child.GetComponent<MeshFilter>().sharedMesh=mesh; child.GetComponent<MeshRenderer>().sharedMaterial=materials[bucket.material];
                triangleTotal += mesh.triangles.Length/3;
            }
            foreach(var pair in collision)
            {
                Bucket bucket=pair.Value; if(bucket.indices.Count==0)continue;
                Mesh mesh=Store(BuildMesh(bucket,false),pair.Key.Replace('/','_'));
                GameObject child=new GameObject("StaticCollision",typeof(MeshCollider)); child.transform.SetParent(parents[bucket.group],false);
                child.GetComponent<MeshCollider>().sharedMesh=mesh;
            }
            triangles=triangleTotal;
            return root;
        }
    }
}
