using Kocp.PlayerControl;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.SceneReview.Tests
{
    public sealed class PerspectiveCameraBoomTests
    {
        [Test]
        public void ScrollLogsEachChangeAndAcceptsFractionalInput()
        {
            float length = 15;
            LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 14.000 m");
            Assert.That(PerspectiveCameraBoom.Scroll(ref length, 1, 1, null), Is.True);
            LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 14.500 m");
            Assert.That(PerspectiveCameraBoom.Scroll(ref length, -.5f, 1, null), Is.True);
            Assert.That(length, Is.EqualTo(14.5f));
            Assert.That(PerspectiveCameraBoom.Scroll(ref length, 0, 1, null), Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [TestCase(0f, 10f)]
        [TestCase(-2f, 10f)]
        [TestCase(10000f, 15f)]
        [TestCase(12f, 12f)]
        public void ScrollingAndDirectCameraPoseEnforceTenToFifteenMetres(float requested, float expected)
        {
            var root = new GameObject("Camera boom test", typeof(Camera));
            try
            {
                var camera = root.GetComponent<Camera>(); camera.orthographic = true;
                float length = 15;
                LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = " + expected.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " m");
                PerspectiveCameraBoom.Scroll(ref length, 15 - requested, 1, root);
                var focus = new Vector3(1, 2, 3); var rotation = Quaternion.Euler(55, 30, 0);
                PerspectiveCameraBoom.Apply(camera, focus, rotation, requested);
                Assert.That(length, Is.EqualTo(expected));
                Assert.That(camera.orthographic, Is.False);
                Assert.That(Vector3.Distance(focus, camera.transform.position), Is.EqualTo(expected).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ParkInspectionPreservesIndependentlyTunedLengths()
        {
            var root = new GameObject("Park camera boom test", typeof(Camera), typeof(ParkVisualReview));
            try
            {
                var review = root.GetComponent<ParkVisualReview>(); review.View = root.GetComponent<Camera>();
                review.ViewTargets = new[] { Vector3.zero }; review.ViewSizes = new[] { 10f };
                review.SetView(0);
                LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 13.000 m");
                review.ScrollCamera(2);
                review.SetInspectionView(true);
                LogAssert.Expect(LogType.Log, "[CameraBoom] Arm length = 11.000 m");
                review.ScrollCamera(-1);
                review.RotateCamera(0, 1f / 60);
                Assert.That(review.CurrentArmLength, Is.EqualTo(11));
                Assert.That(review.View.nearClipPlane, Is.LessThan(1), "Inspection must not retain the old 30 metre near plane");
                review.SetInspectionView(false);
                Assert.That(review.CurrentArmLength, Is.EqualTo(13));
                review.SetInspectionView(true);
                Assert.That(review.CurrentArmLength, Is.EqualTo(11));
                Assert.That(review.View.orthographic, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void OrbitAcceleratesAndCoastsToAStop()
        {
            float yaw = 0, velocity = 0;
            PerspectiveCameraBoom.StepOrbit(ref yaw, ref velocity, 1, 90, .15f, 1f / 60);
            Assert.That(velocity, Is.GreaterThan(0).And.LessThan(90));
            Assert.That(yaw, Is.GreaterThan(0).And.LessThan(90f / 60));
            for (int i = 0; i < 60; i++) PerspectiveCameraBoom.StepOrbit(ref yaw, ref velocity, 1, 90, .15f, 1f / 60);
            float beforeRelease = yaw, speedBeforeRelease = velocity;
            PerspectiveCameraBoom.StepOrbit(ref yaw, ref velocity, 0, 90, .15f, 1f / 60);
            Assert.That(yaw, Is.GreaterThan(beforeRelease), "Release should decelerate instead of stopping instantly");
            Assert.That(velocity, Is.GreaterThan(0).And.LessThan(speedBeforeRelease));
            for (int i = 0; i < 180; i++) PerspectiveCameraBoom.StepOrbit(ref yaw, ref velocity, 0, 90, .15f, 1f / 60);
            Assert.That(velocity, Is.Zero);
            float stopped = yaw;
            PerspectiveCameraBoom.StepOrbit(ref yaw, ref velocity, 0, 90, .15f, 1);
            Assert.That(yaw, Is.EqualTo(stopped));
        }

        [Test]
        public void OrbitHandlesBothDirectionsAndDifferentFrameRates()
        {
            float slowYaw = 350, fastYaw = 350, slowSpeed = 0, fastSpeed = 0;
            foreach (float input in new[] { 1f, -1f, 0f })
            {
                for (int i = 0; i < 30; i++) PerspectiveCameraBoom.StepOrbit(ref slowYaw, ref slowSpeed, input, 90, .15f, 1f / 30);
                for (int i = 0; i < 120; i++) PerspectiveCameraBoom.StepOrbit(ref fastYaw, ref fastSpeed, input, 90, .15f, 1f / 120);
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(slowYaw, fastYaw)), Is.LessThan(.01f));
                Assert.That(slowYaw, Is.InRange(0, 360));
            }
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(350, slowYaw)), Is.LessThan(.05f));
        }

        [Test]
        public void ParkOrbitUsesWorldUpAndClampsOldSavedDistancesWithoutScrolling()
        {
            var root = new GameObject("Park orbit test", typeof(Camera), typeof(ParkVisualReview));
            try
            {
                var review = root.GetComponent<ParkVisualReview>(); review.View = root.GetComponent<Camera>();
                review.ViewTargets = new[] { new Vector3(2, 3, 4) }; review.ViewSizes = new[] { 10f };
                review.CameraArmLength = 100; review.InspectionArmLength = -5;
                review.SetView(0);
                Assert.That(review.CameraArmLength, Is.EqualTo(15));
                Assert.That(review.InspectionArmLength, Is.EqualTo(10));
                Vector3 before = review.View.transform.position;
                review.RotateCamera(1, .5f);
                Assert.That(review.ViewYaw, Is.GreaterThan(30));
                Assert.That(review.View.transform.position.y, Is.EqualTo(before.y).Within(.001f));
                Assert.That(Vector3.Distance(review.View.transform.position, review.ViewTargets[0]), Is.EqualTo(15).Within(.001f));
                Assert.That(Mathf.DeltaAngle(review.View.transform.eulerAngles.x, review.ViewPitch), Is.EqualTo(0).Within(.001f));
                Vector3 center = review.View.WorldToViewportPoint(review.ViewTargets[0]);
                Assert.That(Vector2.Distance(center, new Vector2(.5f, .5f)), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
