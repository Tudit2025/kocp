using System.Collections.Generic;
using System.Linq;
using Kocp.PlayerVisualHints.Trajectory;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class ThrowPreviewTests
    {
        const int Layer = 30;
        static readonly Vector3 Offset = new Vector3(3000, 0, 3000);
        readonly List<GameObject> objects = new List<GameObject>();
        sealed class EmptySpace : IThrowPreviewCollision
        {
            public bool CanRelease(PlayerThrowPreviewState launch) => true;
            public bool Sweep(Vector3 a, Vector3 b, float r, out ThrowPreviewHit hit) { hit = default; return false; }
        }
        GameObject Create(string name)
        {
            var obj = new GameObject(name); obj.layer = Layer; objects.Add(obj); return obj;
        }
        BoxCollider Box(Vector3 center, Vector3 size)
        {
            var obj = Create("Preview blocker"); obj.transform.position = Offset + center;
            var box = obj.AddComponent<BoxCollider>(); box.size = size; return box;
        }
        static PlayerThrowPreviewState Launch(Vector3? origin = null, Vector3? velocity = null,
            float radius = .11f, float lifetime = 2.5f, Vector3? gravity = null, Vector3? anchor = null) =>
            new PlayerThrowPreviewState(origin ?? Offset + Vector3.up, velocity ?? new Vector3(0, 4, 10),
                gravity ?? Physics.gravity, radius, lifetime, anchor, 1 << Layer, 1 << Layer);
        [TearDown]
        public void Cleanup()
        {
            foreach (var obj in objects)
                if (obj && obj.TryGetComponent<PlayerThrowPreviewHint>(out var hint)) hint.ReleaseResources();
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void PredictorAndRendererDependOnlyOnVisualAndSpatialContracts()
        {
            var refs = typeof(PlayerThrowPreviewHint).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.That(refs.Any(n => n.StartsWith("Kocp.") && n != "Kocp.PlayerVisualHints" && n != "Kocp.Spatial"), Is.False);
        }
        [Test]
        public void GravityAndInheritedVelocityUseFixedStepBallistics()
        {
            var model = new ThrowPreviewModel();
            model.Predict(Launch(Vector3.zero, new Vector3(2, 3, 8), lifetime: 1, gravity: Vector3.down * 10), new EmptySpace(), .02f);
            Assert.That(Vector3.Distance(model.Points[model.Points.Count - 1], new Vector3(2, -2.1f, 8)), Is.LessThan(.001f));
            Assert.That(model.HasImpact, Is.False); Assert.That(model.FlightTime, Is.EqualTo(1).Within(.0001));
        }
        [Test]
        public void PreviewClipsAtActorRangeEvenWithoutGroundAndDoesNotInventAnImpact()
        {
            var origin = Offset + new Vector3(.3f, 1.6f, .2f);
            var launch = new PlayerThrowPreviewState(origin, new Vector3(0, 6, 10), Physics.gravity, .11f, 2.5f,
                maximumHorizontalRange: 15, rangeOrigin: Offset);
            var model = new ThrowPreviewModel(); model.Predict(launch, new EmptySpace(), .02f);
            Assert.That(model.HasImpact, Is.False);
            foreach (var point in model.Points)
                Assert.That(Vector3.ProjectOnPlane(point - Offset, Vector3.up).magnitude, Is.LessThanOrEqualTo(15.001f));
            Assert.That(Vector3.ProjectOnPlane(model.Points.Last() - Offset, Vector3.up).magnitude, Is.EqualTo(15).Within(.001f));
        }

        [Test]
        public void RangeLimitStillReportsAnObstacleBeforeTheBoundary()
        {
            Box(new Vector3(0, 1, 5), new Vector3(2, 2, .1f));
            var launch = new PlayerThrowPreviewState(Offset + Vector3.up, Vector3.forward * 20, Vector3.zero, .11f, 2.5f,
                collisionMask: 1 << Layer, releaseMask: 1 << Layer, maximumHorizontalRange: 15, rangeOrigin: Offset);
            var model = new ThrowPreviewModel(); model.Predict(launch, new PhysicsThrowPreviewCollision(), .02f);
            Assert.That(model.HasImpact, Is.True);
            Assert.That(model.Impact.Center.z - Offset.z, Is.LessThan(5));
        }

        [Test]
        public void SphereStopsAtGroundAndReportsSurfaceContactNotCenter()
        {
            Box(new Vector3(0, -.5f, 10), new Vector3(30, 1, 40));
            var model = new ThrowPreviewModel(); model.Predict(Launch(), new PhysicsThrowPreviewCollision(), .02f);
            Assert.That(model.HasImpact, Is.True);
            Assert.That(model.Impact.Point.y, Is.EqualTo(0).Within(.002f));
            Assert.That(model.Impact.Center.y, Is.EqualTo(.11f).Within(.003f));
            Assert.That(Vector3.Dot(model.Impact.Normal, Vector3.up), Is.GreaterThan(.99f));
            Assert.That(model.FlightTime, Is.InRange(.9f, 1.1f));
            Assert.That(model.Points[model.Points.Count - 1], Is.EqualTo(model.Impact.Center));
        }
        [Test]
        public void SphereRadiusCatchesWallEdgeThatCenterRayWouldMiss()
        {
            Box(new Vector3(.4f, 1, 2), new Vector3(.4f, 2, .05f));
            var model = new ThrowPreviewModel();
            model.Predict(Launch(velocity: Vector3.forward * 20, radius: .25f, gravity: Vector3.zero), new PhysicsThrowPreviewCollision(), .02f);
            Assert.That(model.HasImpact, Is.True); Assert.That(model.Impact.Center.z - Offset.z, Is.LessThan(2));
        }
        [Test]
        public void FastProjectileCannotSkipThinWallBetweenSamples()
        {
            Box(new Vector3(0, 1, 1), new Vector3(2, 2, .02f));
            var model = new ThrowPreviewModel();
            model.Predict(Launch(velocity: Vector3.forward * 100, gravity: Vector3.zero), new PhysicsThrowPreviewCollision(), .02f);
            Assert.That(model.HasImpact, Is.True); Assert.That(model.Points.Count, Is.EqualTo(2));
        }
        [Test]
        public void OwnCollidersAndTriggersDoNotHideARealBlockerBehindThem()
        {
            var owner = Create("Owner");
            for (int i = 0; i < 25; i++)
            {
                var own = Box(new Vector3(0, 1, .2f + i * .05f), new Vector3(.5f, .5f, .02f));
                own.transform.SetParent(owner.transform, true);
            }
            Box(new Vector3(0, 1, 1.5f), Vector3.one * .3f).isTrigger = true;
            Box(new Vector3(0, 1, 2.5f), new Vector3(2, 2, .1f));
            var model = new ThrowPreviewModel();
            model.Predict(Launch(velocity: Vector3.forward * 200, gravity: Vector3.zero),
                new PhysicsThrowPreviewCollision { IgnoreRoot = owner.transform }, .02f);
            Assert.That(model.HasImpact, Is.True); Assert.That(model.Impact.Center.z - Offset.z, Is.EqualTo(2.34f).Within(.005f));
        }
        [TestCase(false)] [TestCase(true)]
        public void OccupiedOrWallCrossingReleasePointRejectsTheWholePreview(bool crossedWall)
        {
            Box(new Vector3(0, 1, 0), crossedWall ? new Vector3(.05f, 2, 2) : Vector3.one);
            var launch = crossedWall ? Launch(Offset + new Vector3(1, 1, 0), anchor: Offset + new Vector3(-1, 1, 0)) : Launch();
            var model = new ThrowPreviewModel(); model.Predict(launch, new PhysicsThrowPreviewCollision(), .02f);
            Assert.That(model.ReleaseBlocked, Is.True); Assert.That(model.Points, Is.Empty); Assert.That(model.HasImpact, Is.False);
        }
        [Test]
        public void FuseOrSamplingLimitNeverInventsALandingAndInvalidInputClearsOldResult()
        {
            var model = new ThrowPreviewModel();
            model.Predict(Launch(lifetime: .05f), new EmptySpace(), .02f);
            Assert.That(model.FlightTime, Is.EqualTo(.05f).Within(.0001f)); Assert.That(model.HasImpact, Is.False);
            model.Predict(Launch(), new EmptySpace(), .02f, 2);
            Assert.That(model.Points.Count, Is.EqualTo(3)); Assert.That(model.HasImpact, Is.False);
            model.Predict(Launch(velocity: new Vector3(float.NaN, 0, 0)), new EmptySpace(), .02f);
            Assert.That(model.Points, Is.Empty); Assert.That(model.HasImpact, Is.False);
        }
        [Test]
        public void HintOwnsBothRenderersAndAlignsImpactRingToSurface()
        {
            var floor = Box(new Vector3(0, -.5f, 10), new Vector3(30, 1, 40)); floor.transform.rotation = Quaternion.Euler(0, 0, 12);
            var hint = Create("Hints").AddComponent<PlayerThrowPreviewHint>();
            hint.SharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Scene/M_Court_LineWhite.mat");
            Assert.That(hint.SharedMaterial, Is.Not.Null);
            var state = new PlayerVisualState(Offset, throwPreview: Launch()); hint.Present(state);
            Assert.That(hint.IsShowing, Is.True); Assert.That(hint.Landing.enabled, Is.True);
            var curve = hint.Curve; var ring = hint.Landing;
            for (int i = 0; i < ring.positionCount; i++)
                Assert.That(Vector3.Dot(ring.GetPosition(i) - hint.Model.Impact.Point, hint.Model.Impact.Normal), Is.EqualTo(hint.SurfaceOffset).Within(.001f));
            hint.Hide(); Assert.That(curve.enabled, Is.False); Assert.That(ring.enabled, Is.False);
            hint.Present(state); Assert.That(hint.Curve, Is.SameAs(curve)); Assert.That(hint.Landing, Is.SameAs(ring));
            Assert.That(hint.GetComponentsInChildren<LineRenderer>().Length, Is.EqualTo(2));
            hint.Present(new PlayerVisualState(Offset)); Assert.That(hint.IsShowing, Is.False); Assert.That(ring.enabled, Is.False);
            hint.Present(new PlayerVisualState(Offset, false, throwPreview: Launch())); Assert.That(hint.IsShowing, Is.False);
            hint.ReleaseResources(); Assert.That(curve == null, Is.True); Assert.That(ring == null, Is.True);
        }
    }
}
