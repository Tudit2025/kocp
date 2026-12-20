using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kocp.Throwables.Tests
{
    public sealed class ThrowSessionTests
    {
        [Test]
        public void RuntimeHasNoInputGameplayOrSampleDependencies()
        {
            var references = typeof(ThrowableLauncher).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.That(references.Any(n => (n.StartsWith("Kocp.") && n != "Kocp.Spatial" && n != "Kocp.Projectiles") || n == "Unity.InputSystem"), Is.False);
        }
        [Test]
        public void ImmediateThrowCommitsOnceAndCooldownBlocksNextThrow()
        {
            var state = new ThrowSession(2, .5f);
            Assert.That(state.CanThrow, Is.True);
            Assert.That(state.TryThrow(() => true), Is.True);
            Assert.That(state.Remaining, Is.EqualTo(1)); Assert.That(state.CanThrow, Is.False);
            Assert.That(state.TryThrow(() => throw new Exception("Duplicate spawn")), Is.False);
            state.Tick(.5f); Assert.That(state.CanThrow, Is.True);
            Assert.That(state.TryThrow(() => true), Is.True); Assert.That(state.Remaining, Is.Zero);
        }
        [Test]
        public void FailureAndExceptionNeverConsumeOrStartCooldown()
        {
            var state = new ThrowSession(3, 1);
            Assert.That(state.TryThrow(() => false), Is.False);
            Assert.Throws<InvalidOperationException>(() => state.TryThrow(() => throw new InvalidOperationException()));
            Assert.That(state.Remaining, Is.EqualTo(3)); Assert.That(state.CooldownRemaining, Is.Zero);
            Assert.That(state.CanThrow, Is.True); Assert.That(state.TryThrow(() => true), Is.True);
        }
        [Test]
        public void ReentrantSpawnCannotDoubleSpend()
        {
            var state = new ThrowSession(1, 0);
            state.TryThrow(() => { Assert.That(state.CanThrow, Is.False); Assert.That(state.TryThrow(() => true), Is.False); return true; });
            Assert.That(state.Remaining, Is.Zero); Assert.That(state.CanThrow, Is.False);
            Assert.That(state.TryThrow(() => throw new Exception("Empty stock")), Is.False);
            state.Refill(1); Assert.That(state.CanThrow, Is.True);
        }
        [Test]
        public void IdleTimeDoesNotQueueThrowsAndOwnersKeepIndependentStock()
        {
            var first = new ThrowSession(1, 0); var second = new ThrowSession(1, 0);
            first.Tick(100); Assert.That(first.Remaining, Is.EqualTo(1));
            Assert.That(first.TryThrow(() => true), Is.True);
            Assert.That(first.Remaining, Is.Zero); Assert.That(second.Remaining, Is.EqualTo(1));
        }
        [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)] [TestCase(-1f)]
        public void RejectsInvalidTime(float time)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ThrowSession(1, time));
            var state = new ThrowSession(1, 1); Assert.Throws<ArgumentOutOfRangeException>(() => state.Tick(time));
        }
        [Test]
        public void LaunchVelocityUsesConfiguredSpeedAndInheritedVelocity()
        {
            var definition = ScriptableObject.CreateInstance<ThrowableDefinition>();
            try
            {
                definition.ThrowSpeed = 8; definition.UpwardSpeed = 3; definition.InheritedVelocity = .5f;
                var initial = definition.LaunchVelocity(Vector3.forward, Vector3.right * 4);
                Assert.That(initial, Is.EqualTo(new Vector3(2, 3, 8)));
                Assert.That(definition.LaunchVelocity(Vector3.forward * 5, Vector3.right * 4), Is.EqualTo(initial));
                definition.ThrowSpeed = float.NaN; Assert.Throws<InvalidOperationException>(definition.Validate);
            }
            finally { UnityEngine.Object.DestroyImmediate(definition); }
        }
    }
}
