using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kocp.WorldMap.Tests
{
    public sealed class MapTopologyTests
    {
        [TestCase(600,400,0,0)]
        [TestCase(-1,-1,599,399)]
        [TestCase(1801,-801,1,399)]
        [TestCase(599.5f,399.5f,599.5f,399.5f)]
        public void WrapPreservesOvershootAndHeight(float x, float z, float expectedX, float expectedZ)
        {
            var topology = new MapTopology(new Vector2Int(3,2));
            Assert.That(topology.Wrap(new Vector3(x,17,z)), Is.EqualTo(new Vector3(expectedX,17,expectedZ)));
        }
        [Test] public void NonzeroOriginAndNegativeTileIndicesWork()
        {
            var topology = new MapTopology(new Vector2Int(3,2), new Vector3(-300,4,-200));
            Assert.That(topology.Wrap(new Vector3(301,9,201)), Is.EqualTo(new Vector3(-299,9,-199)));
            Assert.That(topology.WrapTile(new Vector2Int(-7,5)), Is.EqualTo(new Vector2Int(2,1)));
            Assert.That(topology.TileAt(new Vector3(300,0,200)), Is.EqualTo(Vector2Int.zero));
            Assert.That(topology.TileOrigin(new Vector2Int(1,1)), Is.EqualTo(new Vector3(-100,4,0)));
        }
        [Test] public void NearestImageReturnsNearbyTargetAcrossBothSeams()
        {
            var topology = new MapTopology(new Vector2Int(3,2));
            Assert.That(topology.NearestImage(new Vector3(599,0,399), new Vector3(1,5,1)), Is.EqualTo(new Vector3(601,5,401)));
        }
        [Test] public void ImageWindowIncludesCornerAndMoreThanOneLap()
        {
            var topology = new MapTopology(Vector2Int.one); var images = new List<Vector2Int>();
            topology.ImagesOverlapping(new Bounds(new Vector3(5,0,5),Vector3.one), new Bounds(new Vector3(200,0,200),Vector3.one*30), images);
            Assert.That(images, Does.Contain(Vector2Int.one));
            Assert.That(images, Has.No.Member(Vector2Int.zero));
            topology.ImagesOverlapping(new Bounds(Vector3.zero,Vector3.one), new Bounds(Vector3.zero,Vector3.one*1000), images);
            Assert.That(images, Does.Contain(new Vector2Int(2,-2)));
            Assert.That(images.Count, Is.EqualTo(24));
        }
        [Test] public void InvalidGeometryAndNonfinitePositionsAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MapTopology(Vector2Int.zero));
            var topology = new MapTopology(Vector2Int.one);
            Assert.Throws<ArgumentOutOfRangeException>(() => topology.Wrap(new Vector3(float.NaN,0,0)));
            Assert.Throws<ArgumentOutOfRangeException>(() => topology.ImagesOverlapping(new Bounds(),new Bounds(Vector3.zero,Vector3.one*100000),new List<Vector2Int>()));
        }
        [Test] public void StaggeredColumnsHaveSixReciprocalNeighborsIncludingAcrossBothPeriods()
        {
            var topology = new MapTopology(new Vector2Int(4,4), staggeredColumns: true);
            var neighbors = new List<Vector2Int>(); var reverse = new List<Vector2Int>();
            for (int x=0;x<4;x++) for(int z=0;z<4;z++)
            {
                var tile = new Vector2Int(x,z); topology.Neighbors(tile, neighbors);
                Assert.That(neighbors.Distinct().Count(), Is.EqualTo(6));
                foreach(var other in neighbors) { topology.Neighbors(other,reverse); Assert.That(reverse, Does.Contain(tile)); }
                var center=topology.TileOrigin(tile)+new Vector3(100,0,100);
                foreach(var offset in new[]{Vector3.zero,new Vector3(-800,0,800),new Vector3(800,0,-1600)})
                    Assert.That(topology.TileAt(center+offset), Is.EqualTo(tile));
            }
            Assert.That(topology.TileOrigin(new Vector2Int(1,0)), Is.EqualTo(new Vector3(200,0,100)));
            Assert.That(topology.TileAt(new Vector3(250,0,50)), Is.EqualTo(new Vector2Int(1,3)));
            Assert.That(topology.TileLocalPoint(new Vector3(250,0,50)), Is.EqualTo(new Vector3(50,0,150)));
            Assert.Throws<ArgumentException>(()=>new MapTopology(new Vector2Int(3,4),staggeredColumns:true));
        }

        [Test] public void CoreHasNoGameplayInputOrSampleDependency()
        {
            foreach (var assembly in typeof(MapWorld).Assembly.GetReferencedAssemblies())
                Assert.That((assembly.Name.StartsWith("Kocp.") && assembly.Name != "Kocp.Spatial") || assembly.Name == "Unity.InputSystem", Is.False, assembly.Name);
            foreach (var assembly in typeof(Kocp.Spatial.WorldSpace).Assembly.GetReferencedAssemblies())
                Assert.That(assembly.Name.StartsWith("Kocp.") || assembly.Name == "Unity.InputSystem", Is.False, assembly.Name);
        }
    }
}
