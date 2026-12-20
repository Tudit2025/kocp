using NUnit.Framework;
using UnityEngine;

namespace Kocp.Throwables.Tests
{
    public sealed class ThrowBallisticsTests
    {
        [TestCase(.0001f)] [TestCase(1f)] [TestCase(7.5f)] [TestCase(15f)]
        public void LowArcHasConstantSpeedAndReachesTargetFromHandHeight(float distance)
        {
            var origin = new Vector3(2, 1.6f, -3);
            var target = new Vector3(2, 0, -3 + distance);
            var gravity = Vector3.down * 9.81f;
            Assert.That(ThrowBallistics.TrySolve(origin, target, gravity, 15, out var velocity), Is.True);
            Assert.That(velocity.magnitude, Is.EqualTo(Mathf.Sqrt(9.81f * 15)).Within(.0001f));
            Assert.That(Vector3.Angle(Vector3.up, velocity), Is.GreaterThanOrEqualTo(45 - .001f));
            float time = (target.z - origin.z) / velocity.z;
            Assert.That(Vector3.Distance(origin + velocity * time + gravity * (.5f * time * time), target), Is.LessThan(.0001f));
        }

        [TestCase(4.905f)] [TestCase(9.81f)] [TestCase(19.62f)]
        public void EqualHeightMaximumRangeIsExactlyFortyFiveDegrees(float gravity)
        {
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, Vector3.forward * 15, Vector3.down * gravity, 15, out var velocity), Is.True);
            Assert.That(velocity.y, Is.EqualTo(velocity.z).Within(.0001f));
            Assert.That(velocity.magnitude, Is.EqualTo(Mathf.Sqrt(gravity * 15)).Within(.0001f));
            Assert.That(2 * velocity.y * velocity.z / gravity, Is.EqualTo(15).Within(.0001f));
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, Vector3.forward * 15.01f, Vector3.down * gravity, 15, out _), Is.False);
        }

        [Test]
        public void TargetAtFeetProducesFiniteDownwardThrow()
        {
            Assert.That(ThrowBallistics.TrySolve(Vector3.up * 1.6f, Vector3.zero, Vector3.down * 9.81f, 15, out var velocity), Is.True);
            Assert.That(velocity.x, Is.Zero); Assert.That(velocity.z, Is.Zero);
            Assert.That(velocity.y, Is.EqualTo(-Mathf.Sqrt(9.81f * 15)).Within(.0001f));
        }

        [Test]
        public void UnreachableOrSteeperThanFortyFiveDegreesIsRejected()
        {
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, new Vector3(0, 5, 1), Vector3.down * 9.81f, 15, out _), Is.False);
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, new Vector3(0, 100, 15), Vector3.down * 9.81f, 15, out _), Is.False);
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, Vector3.forward, Vector3.zero, 15, out _), Is.False);
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, Vector3.forward, Vector3.down, float.NaN, out _), Is.False);
            Assert.That(ThrowBallistics.TrySolve(Vector3.zero, Vector3.zero, Vector3.down, 15, out _), Is.False);
        }
    }
}
