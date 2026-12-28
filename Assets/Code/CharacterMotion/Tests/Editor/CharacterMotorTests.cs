using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.CharacterMotion.Tests
{
    public sealed class CharacterMotorTests
    {
        CharacterMotor motor;
        Vector3 Horizontal => Vector3.ProjectOnPlane(motor.Velocity, Vector3.up);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = Vector3.down * .5f;
            floor.transform.localScale = new Vector3(200, 1, 200);
            var actor = new GameObject("Motor test actor");
            actor.transform.position = Vector3.up * .03f;
            var capsule = actor.AddComponent<CharacterController>();
            capsule.radius = .25f;
            capsule.skinWidth = .02f;
            capsule.minMoveDistance = 0;
            motor = actor.AddComponent<CharacterMotor>();
            Physics.SyncTransforms();
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator SprintBuildsSpeedAndCoastsToACompleteStopAtDifferentFrameRates()
        {
            foreach (int fps in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / fps;
                motor.Stop();
                motor.SetCommand(Vector3.forward, Vector3.forward, true, false);
                yield return Frames(fps / 10);
                Assert.That(Horizontal.z, Is.GreaterThan(.1f).And.LessThan(motor.RunSpeed * .5f), "Starting must accelerate gradually");
                yield return Frames(fps);
                Assert.That(Horizontal.magnitude, Is.EqualTo(motor.RunSpeed).Within(.04f));
                Assert.That(Horizontal.magnitude, Is.GreaterThan(2.8f), "Sprint must exceed the previous top speed");
                Vector3 releasePosition = motor.transform.position;
                motor.SetCommand(Vector3.zero, Vector3.forward, false, false);
                yield return Frames(fps / 10);
                Assert.That(Horizontal.z, Is.GreaterThan(motor.RunSpeed * .5f).And.LessThan(motor.RunSpeed), "Releasing input retains forward momentum");
                yield return Frames(fps);
                Assert.That(Horizontal.magnitude, Is.LessThan(.01f), "Braking must eventually stop completely");
                Assert.That(motor.transform.position.z - releasePosition.z, Is.InRange(.8f, 1.5f), "Braking distance stays useful and consistent across frame rates");
            }
        }

        [UnityTest]
        public IEnumerator CorneringAndReversingRetainMomentumWithoutIncreasingTopSpeed()
        {
            motor.SetCommand(Vector3.forward, Vector3.forward, true, false);
            yield return Frames(60);
            motor.SetCommand(Vector3.right, Vector3.right, true, false);
            yield return Frames(6);
            Assert.That(Horizontal.x, Is.GreaterThan(.1f));
            Assert.That(Horizontal.z, Is.GreaterThan(1), "A corner must retain some of the original direction");
            Assert.That(Horizontal.magnitude, Is.LessThanOrEqualTo(motor.RunSpeed + .04f));
            yield return Frames(60);
            Assert.That(Horizontal.x, Is.EqualTo(motor.RunSpeed).Within(.04f));
            motor.SetCommand(Vector3.left, Vector3.left, true, false);
            yield return Frames(6);
            Assert.That(Horizontal.x, Is.GreaterThan(1), "Reversing first brakes the existing momentum");
            yield return Frames(90);
            Assert.That(Horizontal.x, Is.EqualTo(-motor.RunSpeed).Within(.04f));
        }

        [UnityTest]
        public IEnumerator WallCollisionsAndLifecycleResetsDoNotRetainHiddenMomentum()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0, 1, 2);
            wall.transform.localScale = new Vector3(10, 3, .5f);
            Physics.SyncTransforms();
            motor.SetCommand(Vector3.forward, Vector3.forward, true, false);
            yield return Frames(90);
            Assert.That(motor.transform.position.z, Is.LessThan(1.55f), "Fast movement must still collide with walls");
            Assert.That(Horizontal.magnitude, Is.LessThan(.04f), "Reported velocity is actual displacement");
            wall.SetActive(false);
            motor.SetCommand(Vector3.zero, Vector3.forward, false, false);
            Vector3 stoppedPosition = motor.transform.position;
            yield return Frames(12);
            Assert.That(Vector3.ProjectOnPlane(motor.transform.position - stoppedPosition, Vector3.up).magnitude, Is.LessThan(.02f));
            motor.SetCommand(Vector3.forward, Vector3.forward, true, false);
            yield return Frames(60);
            motor.enabled = false;
            motor.enabled = true;
            yield return Frames(6);
            Assert.That(Horizontal.magnitude, Is.LessThan(.01f), "Re-enabling must not resume previous momentum or input");
            motor.SetCommand(Vector3.forward, Vector3.forward, true, false);
            yield return Frames(60);
            motor.Stop();
            yield return Frames(6);
            Assert.That(Horizontal.magnitude, Is.LessThan(.01f), "Explicit reset clears movement immediately");
        }

        [UnityTest]
        public IEnumerator DiagonalWalkingAndCrouchingRespectTheirSpeedLimits()
        {
            motor.SetCommand(Vector3.forward + Vector3.right, Vector3.forward, false, false);
            yield return Frames(60);
            Assert.That(Horizontal.magnitude, Is.EqualTo(motor.WalkSpeed).Within(.04f));
            motor.SetCommand(Vector3.forward + Vector3.right, Vector3.forward, true, false);
            yield return Frames(60);
            Assert.That(Horizontal.magnitude, Is.EqualTo(motor.RunSpeed).Within(.04f));
            motor.SetCommand(Vector3.forward + Vector3.right, Vector3.forward, true, true);
            yield return Frames(60);
            Assert.That(motor.Crouch, Is.EqualTo(1));
            Assert.That(Horizontal.magnitude, Is.EqualTo(motor.CrouchSpeed).Within(.04f));
        }

        [UnityTest]
        public IEnumerator ExternalTicksDoNotDoubleSimulateAndRestoredStateReplays()
        {
            motor.AutomaticSimulation = false;
            motor.SetCommand(Vector3.forward, Vector3.forward, true, true);
            Vector3 initial = motor.transform.position;
            yield return Frames(6);
            Assert.That(motor.transform.position, Is.EqualTo(initial));
            for (int i = 0; i < 18; i++) motor.Simulate(1f / 60);
            var checkpoint = motor.CaptureState();
            for (int i = 0; i < 12; i++) motor.Simulate(1f / 60);
            var expected = motor.CaptureState();
            motor.Stop(); motor.RestoreState(checkpoint);
            Physics.SyncTransforms();
            Assert.That(motor.GetComponent<CharacterController>().height,
                Is.EqualTo(Mathf.Lerp(motor.StandingHeight, motor.CrouchedHeight, checkpoint.Crouch)).Within(.001f));
            for (int i = 0; i < 12; i++) motor.Simulate(1f / 60);
            Assert.That(Vector3.Distance(motor.transform.position, expected.Position), Is.LessThan(.01f));
            Assert.That(Vector3.Distance(motor.Velocity, expected.Velocity), Is.LessThan(.02f));
        }

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0;
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
