using Kocp.Health;
using Kocp.CharacterMotion;
using Kocp.Combat.CharacterMotion;
using NUnit.Framework;
using UnityEngine;

namespace Kocp.Combat.Tests
{
    public sealed class HealthIntegrationTests
    {
        GameObject actor;
        DamageableTarget target;
        [SetUp] public void SetUp()
        {
            actor = new GameObject("Health integration"); target = actor.AddComponent<DamageableTarget>();
            target.HealthConfiguration = HealthSettings.ForArmor(ArmorClass.Medium); target.ResetTarget();
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(actor);

        [Test] public void ImpactAndFullBodyDamageAreForwardedOnceWithoutAnotherMutablePool()
        {
            int hits = 0; target.Damaged += _ => hits++;
            var impact = new HitImpact(Vector3.forward * 10, Vector3.up);
            var result = target.ApplyHit(HitZone.Head, 100, 2, Vector3.forward, impact);
            Assert.That(target.Health, Is.EqualTo(60)); Assert.That(target.Armor, Is.EqualTo(30));
            Assert.That(hits, Is.EqualTo(1)); Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(result.Impact.Value.Impulse, Is.EqualTo(impact.Impulse));
            target.ApplyHit(HitZone.LowerBody, 40, 0); Assert.That(target.Armor, Is.Zero); Assert.That(target.Health, Is.EqualTo(50));
        }

        [Test] public void DeferredDeathFiresOnceWithoutReplayingTheOriginalBallisticImpulse()
        {
            int deaths = 0; TargetHit fatal = default;
            target.Incapacitated += hit => { deaths++; fatal = hit; };
            target.TryActivateDeferral();
            var first = target.ApplyHit(HitZone.Head, 400, 5, Vector3.forward, new HitImpact(Vector3.forward * 20, Vector3.up));
            Assert.That(first.Killed, Is.False); Assert.That(first.DeferredDamage, Is.GreaterThan(0)); Assert.That(target.Alive, Is.True);
            target.Advance(10); target.Advance(10);
            Assert.That(deaths, Is.EqualTo(1)); Assert.That(fatal.Periodic, Is.True);
            Assert.That(fatal.Impact.Value.Impulse, Is.EqualTo(Vector3.zero)); Assert.That(target.HitCount, Is.EqualTo(1));
            target.ResetTarget(); Assert.That(target.PendingDamage, Is.Zero); Assert.That(target.Health, Is.EqualTo(100));
        }

        [Test] public void StatusDeathUsesSameLifecycleAndNormalDamageCanStillBeRepaired()
        {
            target.ApplyHit(HitZone.UpperChest, 189, 0);
            int deaths = 0; target.Incapacitated += _ => deaths++;
            target.ApplyStatus(HealthStatus.Bleeding, 100); target.Advance(1);
            Assert.That(deaths, Is.EqualTo(1)); Assert.That(target.Heal(100), Is.Zero);
            target.ResetTarget(); target.ApplyHit(HitZone.UpperChest, 20, 0);
            Assert.That(target.RepairArmor(50), Is.EqualTo(20));
        }

        [Test] public void DisableAndEnableDoNotGrantAFreeResetButExplicitResetClearsEffects()
        {
            target.ApplyHit(HitZone.UpperChest, 120, 0); target.AddTemporaryArmor(30);
            target.ApplyStatus(HealthStatus.Poison, 100); float before = target.Health;
            actor.SetActive(false); actor.SetActive(true);
            Assert.That(target.Health, Is.EqualTo(before)); Assert.That(target.TemporaryArmor, Is.EqualTo(30));
            target.ResetTarget(); Assert.That(target.Vitals.Statuses.Poison, Is.Zero);
            Assert.That(target.Armor, Is.EqualTo(90)); Assert.That(target.TemporaryArmor, Is.Zero);
        }

        [Test] public void MovementAdapterRegistersOnceAndNeverEditsAuthoredMotorSpeeds()
        {
            var motor = actor.AddComponent<CharacterMotor>(); float walk = motor.WalkSpeed;
            var adapter = actor.AddComponent<HealthMovementAdapter>(); adapter.Bind(); adapter.Bind();
            target.ApplyStatus(HealthStatus.Concussion, 100);
            Assert.That(motor.Speed(false, false), Is.EqualTo(walk * .6f).Within(.001)); Assert.That(motor.WalkSpeed, Is.EqualTo(walk));
            adapter.enabled = false; Assert.That(motor.Speed(false, false), Is.EqualTo(walk));
            adapter.enabled = true; Assert.That(motor.Speed(false, false), Is.EqualTo(walk * .6f).Within(.001));
            target.ResetTarget(); Assert.That(motor.Speed(false, false), Is.EqualTo(walk));
        }

        [Test] public void HealthDebuffsExposeMultipliersWithoutMutatingAuthoredHitWeight()
        {
            target.HitMultiplier = 2; target.ApplyStatus(HealthStatus.Revealed, 100);
            target.ApplyStatus(HealthStatus.Concussion, 100); target.ApplyStatus(HealthStatus.Poison, 100);
            Assert.That(target.EffectiveHitMultiplier, Is.EqualTo(2.5f)); Assert.That(target.HitMultiplier, Is.EqualTo(2));
            Assert.That(target.AccuracyMultiplier, Is.EqualTo(.65f * .85f).Within(.001));
            target.Cleanse(); Assert.That(target.AccuracyMultiplier, Is.EqualTo(.65f).Within(.001));
        }
    }
}
