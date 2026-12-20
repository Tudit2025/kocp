using System;
using System.Linq;
using Kocp.MapPaths.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.MapPaths.Tests
{
    public sealed class PathWallTests
    {
        PathWallProfile profile;
        static Vector3[] L => new[] { Vector3.zero, new Vector3(5, 0, 0), new Vector3(5, 0, 5) };
        static Vector3[] Loop => new[] { Vector3.zero, new Vector3(6, 0, 0), new Vector3(6, 0, 5), new Vector3(0, 0, 5) };
        [SetUp] public void Setup() { profile = ScriptableObject.CreateInstance<PathWallProfile>(); }
        [TearDown] public void Teardown() { Object.DestroyImmediate(profile); }

        [TestCase(PathWallCorner.PivotPier, false)]
        [TestCase(PathWallCorner.PivotPier, true)]
        [TestCase(PathWallCorner.Rounded, false)]
        [TestCase(PathWallCorner.Rounded, true)]
        public void GeometryHasValidFacesNormalsAndMetricUvs(PathWallCorner corner, bool closed)
        {
            profile.corner = corner;
            using (var result = PathWallGeometry.Build(closed ? Loop : L, closed, profile))
            {
                foreach (var part in result.parts)
                {
                    var v = part.mesh.vertices; var uv = part.mesh.uv; var n = part.mesh.normals; var t = part.mesh.triangles;
                    Assert.That(part.mesh.tangents.Length, Is.EqualTo(v.Length));
                    for (int i = 0; i < v.Length; i++)
                    {
                        Assert.That(float.IsNaN(v[i].x) || float.IsInfinity(v[i].x), Is.False);
                        Assert.That(n[i].magnitude, Is.EqualTo(1).Within(.0001f));
                        Vector4 tangent = part.mesh.tangents[i];
                        Assert.That(float.IsNaN(tangent.x) || float.IsInfinity(tangent.x), Is.False);
                    }
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        int a = t[i], b = t[i + 1], c = t[i + 2];
                        Vector3 cross = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                        Assert.That(cross.magnitude, Is.GreaterThan(1e-8f), part.name);
                        Assert.That(Vector3.Dot(cross, n[a] + n[b] + n[c]), Is.GreaterThan(0), part.name);
                        Vector2 u = uv[b] - uv[a], w = uv[c] - uv[a];
                        float area = Mathf.Abs(u.x * w.y - u.y * w.x);
                        Assert.That(area, Is.GreaterThan(1e-8f), part.name);
                        Assert.That(area / cross.magnitude, Is.InRange(.65f, 1.5f), part.name + " UV area density");
                    }
                }
            }
        }

        [TestCase(PathWallCorner.PivotPier)] [TestCase(PathWallCorner.Rounded)]
        public void ClosedCourtyardIsEmptyAndWallsBlockRays(PathWallCorner corner)
        {
            profile.corner = corner; var root = new GameObject("CollisionTest");
            try
            {
                using (var result = PathWallGeometry.Build(Loop, true, profile))
                {
                    foreach (var part in result.parts)
                    {
                        var child = new GameObject(part.name); child.transform.SetParent(root.transform); var collider = child.AddComponent<MeshCollider>(); collider.sharedMesh = part.mesh;
                    }
                    Physics.SyncTransforms();
                    var colliders = root.GetComponentsInChildren<Collider>();
                    Assert.That(colliders.Any(c => c.Raycast(new Ray(new Vector3(3, 5, 2.5f), Vector3.down), out _, 10)), Is.False);
                    Assert.That(colliders.Any(c => c.Raycast(new Ray(new Vector3(3, .8f, -2), Vector3.forward), out _, 4)), Is.True);
                    // Destroy colliders before disposing their meshes.
                    Object.DestroyImmediate(root);
                }
            }
            finally { if (root) Object.DestroyImmediate(root); }
        }
        [Test] public void PivotIsUniqueAndWallEndsEmbedInsideShaft()
        {
            using (var result = PathWallGeometry.Build(L, false, profile))
            {
                Assert.That(result.pivots, Has.Count.EqualTo(1));
                Assert.That(result.pivots[0], Is.EqualTo(L[1]));
                var first = result.parts.First(p => p.name == "Coping_0").mesh.bounds;
                float dx = 5 - first.max.x;
                Assert.That(Mathf.Sqrt(dx * dx + .2f * .2f), Is.LessThan(profile.pierRadius));
            }
        }
        [Test] public void RoundCornerIsCircularAndTangentAtBothEnds()
        {
            profile.corner = PathWallCorner.Rounded;
            using (var result = PathWallGeometry.Build(L, false, profile))
            {
                var arc = result.centerline.Skip(1).Take(result.centerline.Count - 2).ToArray();
                Vector3 center = new Vector3(5 - profile.bendRadius, 0, profile.bendRadius);
                foreach (var frame in arc) Assert.That(Vector3.Distance(frame.position, center), Is.EqualTo(profile.bendRadius).Within(.0001f));
                Assert.That(Vector3.Dot(arc[0].tangent, Vector3.right), Is.GreaterThan(.99999));
                Assert.That(Vector3.Dot(arc.Last().tangent, Vector3.forward), Is.GreaterThan(.99999));
                Assert.That(result.pivots, Is.Empty);
            }
        }
        [Test] public void ShortSpansReduceRadiusAndImpossibleBendsFail()
        {
            profile.corner = PathWallCorner.Rounded;
            using (var result = PathWallGeometry.Build(L.Select(p => p * .3f).ToArray(), false, profile)) Assert.That(result.reducedRadii, Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(L.Select(p => p * .05f).ToArray(), false, profile));
        }
        [TestCase(.5f)] [TestCase(1f)] [TestCase(2f)]
        public void MapScaleChangesPlanButNotHeight(float scale)
        {
            profile.corner = PathWallCorner.Rounded;
            using (var result = PathWallGeometry.Build(L.Select(p => p * scale + Vector3.up * 3).ToArray(), false, profile, 2.3f, scale))
            {
                Assert.That(result.parts.Max(p => p.mesh.bounds.max.y), Is.EqualTo(5.3f).Within(.0001));
                var straight = result.parts.First(p => p.name == "Wall").mesh;
                Assert.That(straight.bounds.min.z, Is.EqualTo(-profile.width * scale / 2).Within(.0001));
            }
        }
        [TestCase(PathWallCorner.PivotPier)] [TestCase(PathWallCorner.Rounded)]
        public void ReversingClosedLoopPreservesBounds(PathWallCorner corner)
        {
            profile.corner = corner;
            using (var a = PathWallGeometry.Build(Loop, true, profile))
            using (var b = PathWallGeometry.Build(Loop.Reverse().ToArray(), true, profile))
            {
                Assert.That(a.parts.Sum(p => p.mesh.vertexCount), Is.EqualTo(b.parts.Sum(p => p.mesh.vertexCount)));
                Assert.That(a.parts.Min(p => p.mesh.bounds.min.x), Is.EqualTo(b.parts.Min(p => p.mesh.bounds.min.x)).Within(.0001));
            }
        }
        [Test] public void InvalidPathsFailBeforeReturningMeshes()
        {
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(new[] { Vector3.zero, Vector3.zero }, false, profile));
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(new[] { Vector3.zero, Vector3.one }, false, profile));
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(new[] { Vector3.zero, Vector3.right, Vector3.zero }, false, profile));
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(new[] { Vector3.zero, new Vector3(5,0,5), new Vector3(0,0,5), new Vector3(5,0,0) }, false, profile));
        }
        [Test] public void AcutePivotNeedsAdequateShaftRadius()
        {
            var path = new[] { Vector3.zero, new Vector3(5, 0, 0), new Vector3(2, 0, 3) };
            Assert.Throws<ArgumentException>(() => PathWallGeometry.Build(path, false, profile));
            profile.pierRadius = .65f;
            using (var result = PathWallGeometry.Build(path, false, profile)) Assert.That(result.pivots.Count, Is.EqualTo(1));
        }
        [TestCase(PathWallCorner.PivotPier)] [TestCase(PathWallCorner.Rounded)]
        public void SeparateRunsKeepGateGapUnblocked(PathWallCorner corner)
        {
            profile.corner = corner;
            var root = new GameObject("GateTest");
            using (var left = PathWallGeometry.Build(new[] { Vector3.zero, new Vector3(3, 0, 0) }, false, profile))
            using (var right = PathWallGeometry.Build(new[] { new Vector3(5, 0, 0), new Vector3(8, 0, 0) }, false, profile))
            {
                try
                {
                    foreach (var part in left.parts.Concat(right.parts))
                    {
                        var child = new GameObject(part.name); child.transform.SetParent(root.transform); child.AddComponent<MeshCollider>().sharedMesh = part.mesh;
                    }
                    Physics.SyncTransforms();
                    Assert.That(root.GetComponentsInChildren<Collider>().Any(c => c.Raycast(new Ray(new Vector3(4, .8f, -2), Vector3.forward), out _, 4)), Is.False);
                }
                finally { Object.DestroyImmediate(root); }
            }
        }
        [Test] public void RebuildPreservesMeshGuidAndSubassetIdentity()
        {
            string path = PathWallAssets.Root + "/Meshes/PivotPier.asset";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathWallAssets.Root + "/Prefabs/P_Wall_PivotPier.prefab");
            Assert.That(prefab, Is.Not.Null, "Build the library before running integration tests.");
            var stored = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name, m => GlobalObjectId.GetGlobalObjectIdSlow(m));
            var instance = Object.Instantiate(prefab);
            try
            {
                PathWallAssets.Bake(instance.GetComponent<PathWallAuthoring>(), path);
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()) Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(mesh), Is.EqualTo(stored[mesh.name]));
            }
            finally { Object.DestroyImmediate(instance); }
        }
        [Test] public void MsfrBakerPreservesElevationAxesAndBothProfiles()
        {
            string output = PathWallAssets.Root + "/Examples/PathWalls_MSFR.prefab";
            PathWallAssets.BakeMsfr(PathWallAssets.SamplePath, output);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(output);
            var walls = prefab.GetComponentsInChildren<PathWallAuthoring>();
            Assert.That(walls.Length, Is.EqualTo(2));
            Assert.That(walls[0].points[0], Is.EqualTo(new Vector3(2, 0, -2)));
            Assert.That(walls.Select(w => w.profile.corner).Distinct().Count(), Is.EqualTo(2));
            Assert.That(prefab.GetComponentsInChildren<MeshCollider>().Length, Is.GreaterThan(0));
        }
        [Test] public void StandalonePivotOwnsGeometryAndConnectionSockets()
        {
            var joint = AssetDatabase.LoadAssetAtPath<GameObject>(PathWallAssets.Root + "/Prefabs/P_Wall_PivotJoint.prefab");
            Assert.That(joint, Is.Not.Null);
            Assert.That(joint.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(3));
            Assert.That(joint.GetComponentsInChildren<MeshCollider>().Length, Is.EqualTo(1));
            Assert.That(joint.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(joint.transform.Find("IncomingSocket").localPosition, Is.EqualTo(Vector3.left * profile.pierRadius));
            Assert.That(joint.transform.Find("OutgoingSocket").localPosition, Is.EqualTo(Vector3.forward * profile.pierRadius));
        }
    }
}
