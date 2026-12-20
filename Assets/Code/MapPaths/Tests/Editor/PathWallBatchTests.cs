using System;
using System.IO;
using System.Linq;
using Kocp.MapPaths.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.MapPaths.Tests
{
    public sealed class PathWallBatchTests
    {
        [TestCase(PathWallCorner.PivotPier)] [TestCase(PathWallCorner.Rounded)]
        public void AllSixFamiliesHaveValidPersistentGeometryAndSharedMaterials(PathWallCorner corner)
        {
            var catalog = PathWallBatch.ReadCatalog(); Assert.That(catalog.families.Length, Is.EqualTo(6));
            foreach (var family in catalog.families)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathWallBatch.PrefabPath(family.id, corner)); Assert.That(prefab, Is.Not.Null, family.id);
                Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one));
                var profile = prefab.GetComponent<PathWallAuthoring>().profile; Assert.That(profile.corner, Is.EqualTo(corner));
                Assert.That(profile.height, Is.EqualTo(family.height)); Assert.That(profile.bodyMaterial.name, Is.EqualTo("M_" + family.body));
                var meshes = prefab.GetComponentsInChildren<MeshFilter>(); int triangles = 0;
                foreach (var filter in meshes)
                {
                    var mesh = filter.sharedMesh; Assert.That(mesh, Is.Not.Null); Assert.That(EditorUtility.IsPersistent(mesh), Is.True);
                    string path = AssetDatabase.GetAssetPath(filter.GetComponent<Renderer>().sharedMaterial); Assert.That(path, Does.StartWith("Assets/Art/MapSurfaces/Materials/"));
                    triangles += mesh.triangles.Length / 3; ValidateMesh(mesh);
                }
                Assert.That(triangles, Is.InRange(family.minTriangles, family.maxTriangles), family.id);
                Assert.That(prefab.GetComponentsInChildren<Camera>(), Is.Empty); Assert.That(prefab.GetComponentsInChildren<Light>(), Is.Empty);
                Assert.That(meshes.Length, Is.EqualTo(corner == PathWallCorner.Rounded ? 2 : 12), "Merge body and all trim per component/material.");
            }
        }
        static void ValidateMesh(Mesh mesh)
        {
            var v = mesh.vertices; var uv = mesh.uv; var n = mesh.normals; var t = mesh.triangles;
            Assert.That(mesh.tangents.Length, Is.EqualTo(v.Length));
            for (int i = 0; i < v.Length; i++)
            {
                Assert.That(float.IsNaN(v[i].x) || float.IsInfinity(v[i].x), Is.False);
                Assert.That(n[i].magnitude, Is.EqualTo(1).Within(.0002));
            }
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2]; var cross = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                Assert.That(cross.magnitude, Is.GreaterThan(1e-8)); Assert.That(Vector3.Dot(cross, n[a] + n[b] + n[c]), Is.GreaterThan(0));
                Vector2 u = uv[b] - uv[a], w = uv[c] - uv[a]; float area = Mathf.Abs(u.x * w.y - u.y * w.x);
                Assert.That(area, Is.GreaterThan(1e-8)); Assert.That(area / cross.magnitude, Is.InRange(.60f, 1.6f));
            }
        }
        [TestCase(PathWallCorner.PivotPier)] [TestCase(PathWallCorner.Rounded)]
        public void LayeredClosedWallsHaveValidGeometry(PathWallCorner corner)
        {
            foreach (var family in PathWallBatch.ReadCatalog().families)
            {
                var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(PathWallBatch.ProfilePath(family.id, corner));
                using (var result = PathWallGeometry.Build(new[] { Vector3.zero, new Vector3(6,0,0), new Vector3(6,0,5), new Vector3(0,0,5) }, true, profile))
                    foreach (var part in result.parts) ValidateMesh(part.mesh);
            }
        }
        [Test] public void HeightOverrideCannotCollapseArchitecturalBands()
        {
            var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(PathWallBatch.ProfilePath("VillaLightBrick", PathWallCorner.Rounded));
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(PathWallBatch.Points, false, profile, .8f));
        }
        [Test] public void DatabaseRoundTripBindsAllTwelveProfiles()
        {
            var db = Msfr.Document.ReadDatabase(File.ReadAllText(PathWallBatch.Root + "/Examples/path_wall_catalog.mdb"));
            var map = Msfr.Document.ReadMap(File.ReadAllText(PathWallBatch.Root + "/Examples/path_wall_catalog.msfr1"), db);
            Assert.That(map.elements.Count, Is.EqualTo(12));
            foreach (var element in map.elements)
            {
                var profile = AssetDatabase.LoadAssetAtPath<PathWallProfile>(element.asset.meta["kocp.pathProfile"]);
                Assert.That(profile, Is.Not.Null); Assert.That(element.height, Is.EqualTo(profile.height)); Assert.That(element.asset.lineWidth, Is.EqualTo(profile.width));
            }
        }
    }
}
