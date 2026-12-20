using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.WorldMap.Tests
{
    public sealed class MapBoundaryTests
    {
        [TestCase(true, 76f)]
        [TestCase(false, 64f)]
        public void CurtainMeetsGroundAndRepeatsWithoutCornerGaps(bool alongX, float length)
        {
            var mesh = MapBoundaryVisual.CreateStrip(length, alongX, .55f, .17f, .07f, .22f, 7319);
            try
            {
                var vertices = mesh.vertices;
                var end = alongX ? Vector3.right * length : Vector3.forward * length;
                Assert.That(vertices[0], Is.EqualTo(Vector3.zero));
                Assert.That(vertices[1], Is.EqualTo(Vector3.up * .55f));
                Assert.That(Vector3.Distance(vertices[vertices.Length - 2], end), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(vertices[vertices.Length - 1], end + vertices[1]), Is.LessThan(.0001f));
                for (int i = 0; i < vertices.Length; i += 2)
                {
                    Assert.That(vertices[i].y, Is.Zero);
                    Assert.That(vertices[i + 1].y, Is.InRange(.38f, .72f));
                    Assert.That(alongX ? vertices[i].z : vertices[i].x, Is.Zero);
                }
                Assert.That(vertices.Max(v => v.y) - vertices.Where((v, i) => i % 2 == 1).Min(v => v.y), Is.GreaterThan(.15f));
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                    Assert.That(Vector3.Cross(vertices[indices[i + 1]] - vertices[indices[i]],
                        vertices[indices[i + 2]] - vertices[indices[i]]).sqrMagnitude, Is.GreaterThan(.000001f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }
        [Test] public void WavesAreStableForTheSeedAndVaryBetweenSeeds()
        {
            var a = MapBoundaryVisual.CreateStrip(12, true, .55f, .17f, .07f, .22f, 7319);
            var b = MapBoundaryVisual.CreateStrip(12, true, .55f, .17f, .07f, .22f, 7319);
            var c = MapBoundaryVisual.CreateStrip(12, true, .55f, .17f, .07f, .22f, 7320);
            try { CollectionAssert.AreEqual(a.vertices, b.vertices); CollectionAssert.AreNotEqual(a.vertices, c.vertices); }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); Object.DestroyImmediate(c); }
        }
        [Test] public void SavedParkBoundaryIsVisualOnlyAndUsesAnimatedFractureMaterial()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            var boundary = Object.FindFirstObjectByType<MapBoundaryVisual>();
            Assert.That(boundary, Is.Not.Null);
            Assert.That(boundary.World.SceneSize, Is.EqualTo(new Vector2(76, 64)));
            Assert.That(boundary.Height, Is.EqualTo(.55f));
            Assert.That(boundary.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(boundary.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
            Assert.That(boundary.GetComponentsInChildren<MapEntity>(true), Is.Empty);
            Assert.That(boundary.Material.GetFloat("_Cull"), Is.Zero);
            Assert.That(boundary.Material.GetVector("_PatternFlow").sqrMagnitude, Is.GreaterThan(0));
            Assert.That(boundary.Material.GetFloat("_PulseStrength"), Is.GreaterThan(0));
            Assert.That(boundary.Material.GetTexture("_WorldShardMap"), Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(boundary.Material.shader), Is.False);
        }
    }
}
