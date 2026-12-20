using System;
using System.Linq;
using NUnit.Framework;

namespace Kocp.Health.Tests
{
    public sealed class HealthStateTests
    {
        static HealthState State(ArmorClass armor = ArmorClass.None, float regeneration = 0)
        {
            var settings = HealthSettings.ForArmor(armor); settings.RegenerationPerSecond = regeneration;
            return new HealthState(settings);
        }

        [Test] public void CoreHasNoUnityOrGameModuleDependencies()
        {
            Assert.That(typeof(HealthState).Assembly.GetReferencedAssemblies().Any(a =>
                a.Name.StartsWith("Unity") || a.Name.StartsWith("Kocp.")), Is.False);
        }

        [TestCase(2, 2, 100, 50, 50)] [TestCase(2, 2, 20, 80, 20)]
        [TestCase(0, 3, 80, 20, 80)] [TestCase(0, 0, 0, 100, 0)] [TestCase(5, 5, 100, 50, 50)]
        public void ArmorSplitConservesIncomingDamage(int penetration, int grade, float armor, float expectedHealth, float expectedArmor)
        {
            var result = HealthMath.SplitDamage(100, penetration, grade, armor);
            Assert.That(result.Health, Is.EqualTo(expectedHealth).Within(.0001));
            Assert.That(result.Armor, Is.EqualTo(expectedArmor).Within(.0001));
            Assert.That(result.Health + result.Armor, Is.EqualTo(100));
        }

        [TestCase(ArmorClass.Light, 3f)] [TestCase(ArmorClass.Medium, 3.8f)] [TestCase(ArmorClass.Heavy, 4.6f)]
        public void StandardFiftyDpsMatchesClassTtk(ArmorClass armor, float expected)
        {
            var state = State(armor); float elapsed = 0;
            while (state.Alive && elapsed < 10) { state.ApplyDamage(.5f, 2); state.Advance(.01f); elapsed += .01f; }
            Assert.That(elapsed, Is.EqualTo(expected).Within(.02f));
        }

        [TestCase(ArmorClass.Light, 2.8f)] [TestCase(ArmorClass.Medium, 3.2f)] [TestCase(ArmorClass.Heavy, 3.6f)]
        public void PenetrationCanKillBeforeArmorRunsOut(ArmorClass armor, float expected)
        {
            var state = State(armor); float elapsed = 0;
            while (state.Alive && elapsed < 10) { state.ApplyDamage(.5f, 5); elapsed += .01f; }
            Assert.That(elapsed, Is.EqualTo(expected).Within(.02f)); Assert.That(state.Armor, Is.GreaterThan(0));
        }

        [Test] public void OverkillReportsAllocatedDamageSeparatelyFromActualHealthLost()
        {
            var state = State(ArmorClass.Light); var hit = state.ApplyDamage(300, 0);
            Assert.That(hit.ArmorDamage, Is.EqualTo(50)); Assert.That(hit.HealthDamageAmount, Is.EqualTo(250));
            Assert.That(hit.HealthLost, Is.EqualTo(100)); Assert.That(hit.Killed, Is.True); Assert.That(hit.ArmorBroken, Is.True);
        }

        [Test] public void RegenerationOnlyUsesTimeAfterThreeSecondBoundary()
        {
            var large = State(regeneration: 15); var small = State(regeneration: 15);
            large.ApplyDamage(80); small.ApplyDamage(80); large.Advance(5);
            for (int i = 0; i < 500; i++) small.Advance(.01f);
            Assert.That(large.Health, Is.EqualTo(50).Within(.001)); Assert.That(small.Health, Is.EqualTo(large.Health).Within(.001));
            large.Advance(20); Assert.That(large.Health, Is.EqualTo(100));
        }

        [Test] public void ArmorHitRestartsRegenerationButDebuffsDoNot()
        {
            var state = State(ArmorClass.Medium, 15); state.ApplyDamage(50, bypassArmor: true);
            state.Advance(2); state.ApplyDamage(1, 0); state.Advance(2.9f); Assert.That(state.Health, Is.EqualTo(50));
            state.ApplyStatus(HealthStatus.Revealed, 100); state.ApplyStatus(HealthStatus.Concussion, 100);
            state.Advance(1.1f); Assert.That(state.Health, Is.EqualTo(65).Within(.002));
        }

        [Test] public void ArmorNeverRegeneratesAndHealingNeverRepairsIt()
        {
            var state = State(ArmorClass.Heavy, 15); state.ApplyDamage(160, 0); state.Heal(100); state.Advance(20);
            Assert.That(state.Health, Is.EqualTo(100)); Assert.That(state.Armor, Is.Zero);
            Assert.That(state.RepairArmor(200), Is.EqualTo(130)); Assert.That(state.RepairArmor(200), Is.Zero);
        }

        [Test] public void TemporaryArmorIsCappedConsumedFirstAndDecaysWithoutHurtingBasePools()
        {
            var state = State(ArmorClass.Light); state.AddTemporaryArmor(30); state.AddTemporaryArmor(30);
            Assert.That(state.TemporaryArmor, Is.EqualTo(30));
            state.ApplyDamage(20, 0); Assert.That(state.Armor, Is.EqualTo(50)); Assert.That(state.TemporaryArmor, Is.EqualTo(10));
            state.Advance(2); Assert.That(state.TemporaryArmor, Is.Zero.Within(.001));
            Assert.That(state.Health, Is.EqualTo(100)); Assert.That(state.Armor, Is.EqualTo(50));
        }

        [Test] public void DeferralRecordsOverlapExpireIndependentlyAndConserveAllDamage()
        {
            var settings = HealthSettings.ForArmor(ArmorClass.None); settings.MaximumHealth = 200; settings.RegenerationPerSecond = 0;
            var state = new HealthState(settings); Assert.That(state.TryActivateDeferral(), Is.True);
            var first = state.ApplyDamage(60); Assert.That(first.HealthLost, Is.Zero); Assert.That(first.DeferredDamage, Is.EqualTo(60));
            state.Advance(2); Assert.That(state.Health, Is.EqualTo(176).Within(.001)); state.ApplyDamage(40);
            state.Advance(3); Assert.That(state.Health, Is.EqualTo(116).Within(.001)); Assert.That(state.PendingDamage, Is.EqualTo(16).Within(.001));
            state.Advance(2); Assert.That(state.Health, Is.EqualTo(100).Within(.001)); Assert.That(state.PendingDamage, Is.Zero);
        }

        [Test] public void DeferralNeverDelaysArmorOrReDefersDebtAndNewDamageIsImmediateAfterExpiry()
        {
            var state = State(ArmorClass.Medium); state.TryActivateDeferral();
            var hit = state.ApplyDamage(50, 2); Assert.That(state.Armor, Is.EqualTo(60));
            Assert.That(state.Health, Is.EqualTo(100)); Assert.That(hit.DeferredDamage, Is.EqualTo(20));
            state.Advance(3); float before = state.Health; var next = state.ApplyDamage(10, 2);
            Assert.That(next.DeferredDamage, Is.Zero); Assert.That(state.Health, Is.EqualTo(before - 4).Within(.001));
            state.Advance(2); Assert.That(state.PendingDamage, Is.Zero); Assert.That(state.Health, Is.EqualTo(76).Within(.001));
        }

        [Test] public void HealingAndCleansingDoNotEraseDebtOrPreStoreHealth()
        {
            var state = State(); state.TryActivateDeferral(); state.ApplyDamage(80);
            Assert.That(state.Heal(100), Is.Zero); state.Cleanse(); Assert.That(state.PendingDamage, Is.EqualTo(80));
            state.Advance(1); Assert.That(state.Heal(100), Is.EqualTo(16).Within(.001));
            state.Advance(4); Assert.That(state.Health, Is.EqualTo(36).Within(.001));
        }

        [Test] public void DeferredTicksRestartRegenerationWaitingPeriod()
        {
            var state = State(regeneration: 15); state.TryActivateDeferral(); state.ApplyDamage(50); state.Advance(8);
            Assert.That(state.Health, Is.EqualTo(50).Within(.002)); state.Advance(1);
            Assert.That(state.Health, Is.EqualTo(65).Within(.002));
        }

        [Test] public void RepeatedDeferralCannotRefreshOrBypassRecipientCooldown()
        {
            var state = State(); Assert.That(state.TryActivateDeferral(), Is.True);
            state.Advance(3); Assert.That(state.TryActivateDeferral(), Is.False);
            state.Advance(7); Assert.That(state.TryActivateDeferral(), Is.True);
        }

        [Test] public void DeathIsEmittedOnceAndCannotBeReversedByHealing()
        {
            var state = State(); int deaths = 0; state.Damaged += hit => { if (hit.Killed) deaths++; };
            state.TryActivateDeferral(); state.ApplyDamage(200); state.Advance(10); state.ApplyDamage(100);
            Assert.That(deaths, Is.EqualTo(1)); Assert.That(state.Health, Is.Zero); Assert.That(state.PendingDamage, Is.Zero);
            Assert.That(state.Heal(100), Is.Zero); Assert.That(state.RepairArmor(100), Is.Zero); Assert.That(state.AddTemporaryArmor(100), Is.Zero);
            Assert.That(state.TryActivateDeferral(), Is.False); Assert.That(state.SetRestoration(1, 10, 10, 10), Is.False);
        }

        [Test] public void ResetClearsEveryOldLifeEffectAndCopiesConfiguration()
        {
            var settings = HealthSettings.ForArmor(ArmorClass.Heavy); var state = new HealthState(settings);
            settings.MaximumHealth = 900; settings.Statuses.BurningDamagePerSecond = 900;
            Assert.That(state.MaximumHealth, Is.EqualTo(100));
            state.TryActivateDeferral(); state.ApplyDamage(90, bypassArmor: true); state.ApplyStatus(HealthStatus.Burning, 100);
            state.AddTemporaryArmor(30); state.SetRestoration(1, 8, 8, 100); state.Cleanse();
            state.Reset(HealthSettings.ForArmor(ArmorClass.Light)); state.ApplyDamage(80, 0); state.Advance(1);
            Assert.That(state.Health, Is.EqualTo(70)); Assert.That(state.Armor, Is.Zero);
            Assert.That(state.PendingDamage, Is.Zero); Assert.That(state.TemporaryArmor, Is.Zero);
            Assert.That(state.Statuses.Burning, Is.Zero); Assert.That(state.Statuses.BleedingImmunity, Is.Zero);
            Assert.That(state.TryActivateDeferral(), Is.True);
        }

        [Test] public void DeathObserverCanResetWithoutApplyingRemainingOldTickToNewLife()
        {
            var state = State(); state.Damaged += hit => { if (hit.Killed) state.Reset(HealthSettings.ForArmor(ArmorClass.Light)); };
            state.TryActivateDeferral(); state.ApplyDamage(1000); state.Advance(20);
            Assert.That(state.Health, Is.EqualTo(100)); Assert.That(state.Armor, Is.EqualTo(50)); Assert.That(state.Time, Is.Zero);
        }

        [TestCase(false, 12f)] [TestCase(true, 20f)]
        public void BleedingIntegratesItsDecayingIntensityAndMovementCost(bool moving, float expected)
        {
            var state = State(ArmorClass.Heavy); state.ApplyStatus(HealthStatus.Bleeding, 100); state.Advance(10, moving);
            Assert.That(state.Health, Is.EqualTo(100 - expected).Within(.001)); Assert.That(state.Armor, Is.EqualTo(130));
            Assert.That(state.Statuses.Bleeding, Is.Zero);
        }

        [TestCase(false, 24f)] [TestCase(true, 12f)]
        public void BurningUsesArmorAndMovingReducesTotalDamage(bool moving, float expected)
        {
            var state = State(ArmorClass.Heavy); state.ApplyStatus(HealthStatus.Burning, 100); state.Advance(10, moving);
            Assert.That(100 - state.Health + 130 - state.Armor, Is.EqualTo(expected).Within(.002));
            Assert.That(state.Armor, Is.LessThan(130)); Assert.That(state.Statuses.Burning, Is.Zero);
        }

        [Test] public void BurningGradeBoundariesAndStatusTicksAreIndependentOfCallerFrameSize()
        {
            var a = State(ArmorClass.Heavy); var b = State(ArmorClass.Heavy);
            a.ApplyStatus(HealthStatus.Burning, 34); b.ApplyStatus(HealthStatus.Burning, 34);
            a.Advance(2); for (int i = 0; i < 200; i++) b.Advance(.01f);
            Assert.That(a.Health, Is.EqualTo(b.Health).Within(.002)); Assert.That(a.Armor, Is.EqualTo(b.Armor).Within(.002));
        }

        [Test] public void CleanseOnlyRemovesBleedingAndPoisonAndRefreshesRatherThanStacksImmunity()
        {
            var state = State(); foreach (HealthStatus status in Enum.GetValues(typeof(HealthStatus))) state.ApplyStatus(status, 100);
            state.Cleanse(); state.Advance(1); state.Cleanse();
            Assert.That(state.Statuses.Bleeding, Is.Zero); Assert.That(state.Statuses.Poison, Is.Zero);
            Assert.That(state.Statuses.Burning, Is.GreaterThan(0)); Assert.That(state.Statuses.Concussion, Is.GreaterThan(0));
            Assert.That(state.Statuses.Revealed, Is.GreaterThan(0)); Assert.That(state.Statuses.BleedingImmunity, Is.EqualTo(3));
            Assert.That(state.ApplyStatus(HealthStatus.Poison, 100), Is.False);
            state.Advance(3); Assert.That(state.ApplyStatus(HealthStatus.Poison, 100), Is.True);
            Assert.That(state.ApplyStatus(HealthStatus.Bleeding, 100), Is.True);
        }

        [Test] public void StatusesAddToCapAndMultiplyAccuracyWithoutDirectHealthDamage()
        {
            var state = State(); state.ApplyStatus(HealthStatus.Concussion, 70); state.ApplyStatus(HealthStatus.Concussion, 60);
            state.ApplyStatus(HealthStatus.Poison, 100); state.ApplyStatus(HealthStatus.Revealed, 100);
            Assert.That(state.Health, Is.EqualTo(100)); Assert.That(state.Statuses.Concussion, Is.EqualTo(100));
            Assert.That(state.Statuses.AccuracyMultiplier, Is.EqualTo(.65f * .85f).Within(.0001));
            Assert.That(state.Statuses.MovementMultiplier, Is.EqualTo(.6f).Within(.0001));
            Assert.That(state.Statuses.HitMultiplier, Is.EqualTo(1.25f));
        }

        [Test] public void IdenticalRestorationSourcesRefreshAndDifferentSourcesTakeStrongestRate()
        {
            var state = State(); state.ApplyDamage(80);
            state.SetRestoration(1, 8, 0, 2); state.SetRestoration(1, 8, 0, 2); state.SetRestoration(2, 6, 0, 2);
            state.Advance(1); Assert.That(state.Health, Is.EqualTo(28).Within(.001));
            state.RemoveRestoration(1); state.Advance(1); Assert.That(state.Health, Is.EqualTo(34).Within(.001));
            state.Advance(1); Assert.That(state.Health, Is.EqualTo(34).Within(.001));
        }

        [Test] public void CombatRestorationCapsCombinedActualHealthAndArmorAndDoesNotChargeForFullPools()
        {
            var state = State(ArmorClass.Heavy); state.ApplyDamage(150, 2);
            float before = state.Health + state.Armor; state.SetRestoration(1, 20, 20, 1); state.Advance(1);
            Assert.That(state.Health + state.Armor - before, Is.EqualTo(12).Within(.002));
            state = State(ArmorClass.Heavy); state.ApplyDamage(50, 0); state.SetRestoration(1, 100, 8, 1); state.Advance(1);
            Assert.That(state.Armor, Is.EqualTo(88).Within(.002));
        }

        [Test] public void InvalidCommandsCannotPoisonStateOrPartiallyApplyConfiguration()
        {
            var state = State(ArmorClass.Light);
            Assert.Throws<ArgumentOutOfRangeException>(() => state.ApplyDamage(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => state.ApplyDamage(1, 6));
            Assert.Throws<ArgumentOutOfRangeException>(() => state.Heal(float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => state.Advance(-1));
            var bad = HealthSettings.ForArmor(ArmorClass.Heavy); bad.MaximumArmor = -1;
            Assert.Throws<ArgumentOutOfRangeException>(() => state.Reset(bad));
            Assert.That(state.Health, Is.EqualTo(100)); Assert.That(state.Armor, Is.EqualTo(50));
        }

        [Test] public void RestorationReportsOnlyActualEffectiveSourceAmountsForExternalResourceAccounting()
        {
            var state = State(ArmorClass.Heavy); state.ApplyDamage(150, 2);
            float hp = 0, ap = 0; int ignored = 0;
            state.Restored += result => {
                if (result.SourceId == 11) hp += result.Health;
                else if (result.SourceId == 12) ap += result.Armor;
                else ignored++;
                Assert.That(result.Kind, Is.EqualTo(RestorationKind.Effect));
            };
            state.SetRestoration(11, 20, 0, 1); state.SetRestoration(12, 0, 20, 1);
            state.SetRestoration(13, 5, 5, 1); state.Advance(1);
            Assert.That(hp, Is.EqualTo(6).Within(.001)); Assert.That(ap, Is.EqualTo(6).Within(.001)); Assert.That(ignored, Is.Zero);
        }

        [Test] public void LethalBypassDamageDoesNotReportTemporaryArmorAsBroken()
        {
            var state = State(); state.AddTemporaryArmor(30);
            var hit = state.ApplyDamage(100, bypassArmor: true);
            Assert.That(hit.Killed, Is.True); Assert.That(hit.ArmorDamage, Is.Zero); Assert.That(hit.ArmorBroken, Is.False);
        }
    }
}
