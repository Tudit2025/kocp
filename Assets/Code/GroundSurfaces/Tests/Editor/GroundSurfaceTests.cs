using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.WorldMap;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.GroundSurfaces.Tests
{
    public sealed class GroundSurfaceTests
    {
        readonly List<Object> cleanup = new List<Object>();
        T Track<T>(T value) where T : Object { cleanup.Add(value); return value; }
        [TearDown] public void TearDown()
        {
            for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i]) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
        }

        [TestCase(76,64,3.2f)] [TestCase(200,200,.85f)] [TestCase(600,400,17)]
        public void EveryNormalScaleClosesAcrossBothMapAxes(float x, float z, float period)
        {
            Vector2 f = GroundSurfaceBinding.PeriodicFrequency(new Vector2(x,z), period);
            Assert.That(f.x * x, Is.EqualTo(Mathf.Round(f.x*x)).Within(.0001));
            Assert.That(f.y * z, Is.EqualTo(Mathf.Round(f.y*z)).Within(.0001));
            Assert.That(f.x, Is.GreaterThan(0)); Assert.That(f.y, Is.GreaterThan(0));
        }

        [Test] public void ReplicaPreservesAuthoredCoordinatesWithoutScriptsOrMaterialInstances()
        {
            var frame = Track(new GameObject("Authored tile"));
            frame.transform.SetPositionAndRotation(new Vector3(17,0,-31), Quaternion.Euler(0,36,0));
            var plane = Track(GameObject.CreatePrimitive(PrimitiveType.Plane));
            plane.transform.SetParent(frame.transform, false); plane.transform.localPosition = new Vector3(4,0,8);
            plane.transform.localScale = new Vector3(2,1,3);
            var renderer = plane.GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock(); block.SetFloat("_UnrelatedOwner", .72f); renderer.SetPropertyBlock(block);
            var binding = plane.AddComponent<GroundSurfaceBinding>(); binding.CoordinateRoot = frame.transform;
            binding.Bounds = new Vector4(0,0,76,64); binding.Apply();
            var entity = plane.AddComponent<MapEntity>(); entity.WrapPosition = false;
            var replica = MapReplica.Create(entity, null, new Vector3(76,0,64)); Track(replica.gameObject);
            var copy = replica.GetComponent<MeshRenderer>(); copy.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_GroundBound"), Is.EqualTo(1));
            Assert.That(block.GetFloat("_UnrelatedOwner"), Is.EqualTo(.72f));
            Vector3 vertex = new Vector3(.3f,0,.7f);
            Vector3 expected = frame.transform.InverseTransformPoint(plane.transform.TransformPoint(vertex));
            Assert.That(Vector3.Distance(block.GetMatrix("_GroundObjectToSurface").MultiplyPoint3x4(vertex), expected), Is.LessThan(.0001));
            Assert.That(copy.sharedMaterial, Is.SameAs(renderer.sharedMaterial));
            Assert.That(replica.GetComponent<GroundSurfaceBinding>(), Is.Null);
            binding.enabled = false; replica.Synchronize(); copy.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_GroundBound"), Is.Zero);
            Assert.That(block.GetFloat("_UnrelatedOwner"), Is.EqualTo(.72f));
        }

        [Test] public void TwoIndependentTilesDoNotOverwriteEachOthersBindings()
        {
            var a = Track(GameObject.CreatePrimitive(PrimitiveType.Plane)).AddComponent<GroundSurfaceBinding>();
            var b = Track(GameObject.CreatePrimitive(PrimitiveType.Plane)).AddComponent<GroundSurfaceBinding>();
            a.Bounds = new Vector4(-38,-32,76,64); a.Apply(); b.Bounds = new Vector4(0,0,200,200); b.Apply();
            var block = new MaterialPropertyBlock(); a.GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.That(block.GetVector("_GroundBounds"), Is.EqualTo(a.Bounds));
            b.GetComponent<Renderer>().GetPropertyBlock(block); Assert.That(block.GetVector("_GroundBounds"), Is.EqualTo(b.Bounds));
        }

        [Test] public void ParkHasBoundGroundAndPavingAndValidHighDensityNormals()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            foreach (var name in new[] { "ParkGround", "PathPaving" })
            {
                var root = GameObject.Find(name); Assert.That(root, Is.Not.Null);
                var renderers = root.GetComponentsInChildren<MeshRenderer>(); Assert.That(renderers.Length, Is.GreaterThan(0));
                foreach (var renderer in renderers)
                {
                    var binding = renderer.GetComponent<GroundSurfaceBinding>(); Assert.That(binding, Is.Not.Null);
                    Assert.That(binding.ControlMap, Is.Not.Null); Assert.That(binding.Bounds, Is.EqualTo(new Vector4(-38,-32,76,64)));
                    foreach (var material in renderer.sharedMaterials)
                    {
                    Assert.That(material.shader.name, Is.EqualTo("KOCP/Ground/Layered"));
                    Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False);
                    Assert.That(material.FindPass("DepthNormals"), Is.GreaterThanOrEqualTo(0));
                    Assert.That(material.FindPass("ShadowCaster"), Is.GreaterThanOrEqualTo(0));
                    var normal = material.GetTexture("_BumpMap"); Assert.That(normal.width, Is.EqualTo(512));
                    var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal));
                    Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.NormalMap));
                    Assert.That(importer.mipmapEnabled, Is.True); Assert.That(importer.sRGBTexture, Is.False);
                    }
                }
            }
        }

        [Test] public void AuthoredControlHasSmoothPeriodicEdgesAndRealVariation()
        {
            var texture = Track(new Texture2D(2,2,TextureFormat.RGB24,false,true));
            texture.LoadImage(File.ReadAllBytes("Assets/Game/ParkVisualReview/Settings/ParkGroundControl.png"));
            float maxEdge = 0, minSoil = 1, maxSoil = 0;
            for (int i = 0; i < texture.width; i++)
            {
                maxEdge = Mathf.Max(maxEdge, Difference(texture.GetPixel(0,i), texture.GetPixel(texture.width-1,i)));
                maxEdge = Mathf.Max(maxEdge, Difference(texture.GetPixel(i,0), texture.GetPixel(i,texture.height-1)));
            }
            foreach (var c in texture.GetPixels()) { minSoil = Mathf.Min(minSoil,c.r); maxSoil = Mathf.Max(maxSoil,c.r); }
            Assert.That(maxEdge, Is.LessThan(.16f), "Control map must not introduce a hard periodic seam.");
            Assert.That(maxSoil-minSoil, Is.GreaterThan(.7f), "Control map must contain authored grass/soil variation.");
        }
        [Test] public void GrassRuntimeReadsItsOwnFieldMaskWithoutChangingTheSharedTemplate()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var field = Object.FindFirstObjectByType<Kocp.SceneReview.ParkGrassField>();
            var expected = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/ParkVisualReview/Settings/ParkGroundControl.png");
            Assert.That(field.SurfaceControl, Is.SameAs(expected));
            field.Controller.Tick(0); field.ApplySurfaceAppearance();
            try
            {
                Assert.That(field.Controller.RuntimeMaterial.GetTexture("_GroundControl"), Is.SameAs(expected));
                Assert.That(field.Controller.RuntimeMaterial.GetVector("_GroundControlRect"), Is.EqualTo(new Vector4(-38,-32,76,64)));
                var template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Vegetation/Materials/M_GrassDynamic.mat");
                Assert.That(template.GetTexture("_GroundControl"), Is.Null);
            }
            finally { field.Controller.ReleaseResources(); }
        }
        static float Difference(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));

        [Test] public void PavingReliefMatchesTheExistingRunningBondAndLooseSurfacesUseDifferentNormals()
        {
            const string root="Assets/Art/GroundSurfaces/Materials/M_Ground_";
            foreach(var name in new[]{"RoughPaving","LightPaving"})
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(root+name+".mat");
                Assert.That(material.GetFloat("_Structure"),Is.EqualTo(1));
                Vector4 pitch=material.GetVector("_TileSize"),margin=material.GetVector("_TileMargins");
                Assert.That(pitch.x,Is.EqualTo(.59f).Within(.0001));Assert.That(pitch.y,Is.EqualTo(.39f).Within(.0001));
                Assert.That(pitch.x-margin.y,Is.EqualTo(.574f).Within(.0001));
                Assert.That(pitch.y-margin.w,Is.EqualTo(.374f).Within(.0001));
                Assert.That(material.GetFloat("_BevelDepth"),Is.InRange(.003f,.015f));
            }
            var textures=new[]{"ParkGrass","Earth","Gravel"}.Select(name=>{
                var material=AssetDatabase.LoadAssetAtPath<Material>(root+name+".mat");
                Assert.That(material,Is.Not.Null);Assert.That(material.GetFloat("_Structure"),Is.Zero);
                return material.GetTexture("_BumpMap");
            }).ToArray();
            Assert.That(textures.Distinct().Count(),Is.EqualTo(3));
        }

        [Test] public void ParkGrassHasLowCoverTallAccentsAndEightRealMeshSpeciesWithinBudget()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var field=Object.FindFirstObjectByType<Kocp.SceneReview.ParkGrassField>();
            var meshes=field.Patches.Select(p=>p.Mesh).Distinct().ToArray();
            Assert.That(meshes.Length,Is.EqualTo(8));
            Assert.That(field.TuftCount,Is.InRange(6500,24000));Assert.That(field.TriangleCount,Is.LessThan(4000000));
            Assert.That(meshes.Single(m=>m.name=="Grass_LowMat").vertices.Max(v=>v.y),Is.LessThan(.14f));
            Assert.That(meshes.Single(m=>m.name=="Grass_ReedClump").vertices.Max(v=>v.y),Is.GreaterThan(.65f));
            int low=field.Patches.Where(p=>p.Mesh.name=="Grass_LowMat" || p.Mesh.name=="Grass_FineLawn").Sum(p=>p.Positions.Length);
            Assert.That(low/(float)field.TuftCount,Is.InRange(.45f,.9f));
            foreach(var patch in field.Patches) Assert.That(patch.Positions.Length,Is.LessThanOrEqualTo(1023));
            var legacy=GameObject.Find("03 Trees and planting").GetComponentsInChildren<Transform>(true)
                .Where(t=>t.name.StartsWith("P_plants_ShortGrass",System.StringComparison.Ordinal)).ToArray();
            Assert.That(legacy.Length,Is.GreaterThan(0));
            Assert.That(legacy.All(t=>!t.gameObject.activeSelf),Is.True);
        }

        [System.Serializable] sealed class DressingReport
        {
            public int count,triangles,batches;
            public Piece[] placements;
        }
        [System.Serializable] sealed class Piece { public string key,prefab; public Vector3 position; public float radius; }
        [Test] public void ExistingDebrisCatalogIsPlacedOnSupportedGroundAndRegisteredOncePerBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var root=GameObject.Find("11 Surface dressing");Assert.That(root,Is.Not.Null);
            var report=JsonUtility.FromJson<DressingReport>(File.ReadAllText("Assets/Game/ParkVisualReview/Dressing/ParkDressing.json"));
            Assert.That(report.count,Is.EqualTo(report.placements.Length).And.InRange(90,350));
            foreach(var family in new[]{"paper","soft","container","wood","metal","residue"})
                Assert.That(report.placements.Any(p=>p.key.StartsWith("debris_"+family+"/")),Is.True,family);
            for(int i=0;i<report.placements.Length;i++)
            {
                var p=report.placements[i];Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(p.prefab),Is.Not.Null);
                Assert.That(Mathf.Min(Mathf.Abs(p.position.y-.02f),Mathf.Abs(p.position.y+.018f)),Is.LessThan(.0001f));
                Assert.That(new Vector2(p.position.x,p.position.z).magnitude,Is.GreaterThan(1.7f+p.radius));
                for(int j=i+1;j<report.placements.Length;j++)
                {
                    var q=report.placements[j];
                    Assert.That(Vector2.Distance(new Vector2(p.position.x,p.position.z),new Vector2(q.position.x,q.position.z)),
                        Is.GreaterThanOrEqualTo(p.radius+q.radius+.024f));
                }
            }
            Assert.That(root.GetComponentsInChildren<Collider>().Length,Is.Zero);
            var entities=root.GetComponentsInChildren<MapEntity>();Assert.That(entities.Length,Is.EqualTo(report.batches));
            var scene=Object.FindFirstObjectByType<MapScene>();
            foreach(var entity in entities)
            {
                Assert.That(scene.StaticContent.Count(e=>e==entity),Is.EqualTo(1));
                Assert.That(entity.World,Is.SameAs(scene.World));Assert.That(entity.DynamicPresentation,Is.False);
            }
            Assert.That(root.GetComponentsInChildren<MeshFilter>().Sum(f=>f.sharedMesh.triangles.Length/3),Is.EqualTo(report.triangles));
        }
    }
}
