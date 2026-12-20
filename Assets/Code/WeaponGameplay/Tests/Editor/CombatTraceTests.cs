using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class CombatTraceTests
    {
        readonly List<Object> cleanup = new List<Object>();
        string directory, path;
        [SetUp] public void SetUp()
        {
            CombatTrace.Stop();
            directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/CombatTraceTests/" + Guid.NewGuid().ToString("N")));
        }
        [TearDown] public void TearDown()
        { CombatTrace.Stop(); foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear(); }
        void StartTrace() { Assert.That(CombatTrace.Start(directory), Is.True); path = CombatTrace.FilePath; }
        string[] Read()
        {
            CombatTrace.Flush();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }
        WeaponDefinition Weapon(int pellets = 1)
        {
            var d = ScriptableObject.CreateInstance<WeaponDefinition>(); cleanup.Add(d);
            d.id = "trace-test"; d.damage = 30; d.pellets = pellets; d.range = 10;
            d.pelletSpacingDegrees = 0; d.penetration = 2; d.bloomPerShotDegrees = 0; d.unaimedHalfAngleDegrees = d.aimedHalfAngleDegrees;
            d.recoilPerShot = 0;
            return d;
        }
        DamageableTarget Target()
        {
            var go = new GameObject("Trace target \"quoted\" 中文"); cleanup.Add(go);
            go.transform.position = Vector3.forward * 5;
            var t = go.AddComponent<DamageableTarget>(); t.MaximumHealth = 40; t.MaximumArmor = 20; t.ArmorGrade = 2;
            foreach (var z in t.Zones) { z.LocalCenter = Vector3.zero; z.InnerRadius = 0; z.OuterRadius = 1; z.DamageMultiplier = 1; }
            t.ResetTarget(); return t;
        }
        GunplayShot Resolve(WeaponDefinition d, DamageableTarget t, uint seed = 42, Func<float> random = null,
            Func<DamageableTarget, int, bool> visible = null, bool blocked = false)
            => GunplayResolver.Resolve(d, Vector3.zero, Vector3.forward * 5, .15f, .8f, new[] { t }, visible, seed,
                blocked: blocked, obstruction: Vector3.forward, random: random);

        [Test] public void TracingPreservesRandomSequenceDamageAndDispersion()
        {
            var d = Weapon(7); var t = Target();
            var without = Resolve(d, t);
            float health = t.Health, armor = t.Armor, suppression = t.Suppression;
            t.ResetTarget(); StartTrace();
            GunplayShot with;
            using (CombatTrace.BeginShot()) with = Resolve(d, t);
            Assert.That(t.Health, Is.EqualTo(health)); Assert.That(t.Armor, Is.EqualTo(armor));
            Assert.That(t.Suppression, Is.EqualTo(suppression));
            for (int i = 0; i < d.pellets; i++)
            {
                Assert.That(with.Pellets[i].Sample, Is.EqualTo(without.Pellets[i].Sample));
                Assert.That(with.Pellets[i].Target, Is.EqualTo(without.Pellets[i].Target));
                Assert.That(with.Pellets[i].Zone, Is.EqualTo(without.Pellets[i].Zone));
                Assert.That(with.Pellets[i].Damage.HealthLost, Is.EqualTo(without.Pellets[i].Damage.HealthLost));
            }
            var records = Read().Select(JsonUtility.FromJson<CombatTraceEvent>).ToArray();
            Assert.That(records.Select(r => r.sequence), Is.Ordered);
            Assert.That(records.Where(r => r.kind == "pellet").Count(), Is.EqualTo(7));
            Assert.That(records.Where(r => r.kind == "pellet").All(r => r.shot == 1), Is.True);
        }

        [Test] public void RecordsActualRollsAndSeparatesProbabilityMissFromBlockedAndFiltered()
        {
            var d = Weapon(); var t = Target(); StartTrace(); int calls = 0;
            using (CombatTrace.BeginShot()) Resolve(d, t, random: () => { calls++; return .999f; });
            using (CombatTrace.BeginShot()) Resolve(d, t, visible: (_, __) => false);
            using (CombatTrace.BeginShot()) Resolve(d, t, blocked: true);
            var lines = Read();
            var rolls = lines.Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "hit_roll").Select(JsonUtility.FromJson<WeaponRollTrace>).ToArray();
            Assert.That(calls, Is.EqualTo(4)); Assert.That(rolls.Length, Is.EqualTo(calls));
            Assert.That(rolls.All(r => r.roll == .999f && !r.passed), Is.True);
            var pellets = lines.Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "pellet").Select(JsonUtility.FromJson<WeaponPelletTrace>).ToArray();
            CollectionAssert.AreEqual(new[] { "probability_miss", "no_candidate", "muzzle_blocked" }, pellets.Select(p => p.outcome));
            Assert.That(pellets.All(p => !p.hasTarget), Is.True);
            Assert.That(lines.Any(l => l.Contains("filtered_or_occluded")), Is.True);
        }

        [Test] public void CandidateTraceReportsDistanceAndRangeWithoutAccuracyOrTargetModifiers()
        {
            var d=Weapon();var t=Target();t.HitMultiplier=.1f;
            t.transform.position=new Vector3(.5f,0,Mathf.Sqrt(225-.25f));StartTrace();
            using(CombatTrace.BeginShot())
                GunplayResolver.Resolve(d,Vector3.zero,Vector3.forward*15,.8f,.3f,new[]{t},null,42,
                    random:()=>.99f,stanceSpreadDegrees:.1f,spreadRandom:()=>0);
            var record=Read().Where(l=>JsonUtility.FromJson<CombatTraceEvent>(l).kind=="candidate").Select(JsonUtility.FromJson<WeaponCandidateTrace>).Single();
            Assert.That(record.hitProbabilityModel,Is.EqualTo("distance_range_v1"));
            Assert.That(record.rangeFactor,Is.EqualTo(.5f).Within(.00001f));
            Assert.That(record.hitMultiplier,Is.EqualTo(.1f));
            foreach(float probability in record.probabilities)Assert.That(probability,Is.EqualTo(.25f).Within(.00001f));
            Assert.That(record.zoneReasons.All(reason=>reason=="eligible"),Is.True);
        }

        [Test] public void DamageTraceCapturesArmorOverkillAndIgnoredLaterPellets()
        {
            var d = Weapon(7); d.damage = 35; var t = Target(); StartTrace();
            using (CombatTrace.BeginShot()) Resolve(d, t, random: () => 0);
            var damage = Read().Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "damage").Select(JsonUtility.FromJson<CombatHealthTrace>).ToArray();
            Assert.That(damage.Sum(r => r.healthLost), Is.EqualTo(40));
            Assert.That(damage.Sum(r => r.armorDamage), Is.EqualTo(20));
            Assert.That(damage.Count(r => r.killed), Is.EqualTo(1));
            Assert.That(damage[0].before.health, Is.EqualTo(40));
            Assert.That(damage.Last().after.health, Is.Zero);
            Assert.That(damage[0].target.name, Is.EqualTo(t.name));
            Assert.That(Read().Count(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "damage_ignored"), Is.EqualTo(5));
        }

        [Test] public void DeferredLossAndRegenerationAreRecordedOncePerAdvance()
        {
            var t = Target(); t.MaximumArmor = 0; t.HealthConfiguration.RegenerationDelay = 0;
            t.HealthConfiguration.RegenerationPerSecond = 5; t.ResetTarget(); StartTrace();
            Assert.That(t.TryActivateDeferral(), Is.True);
            t.ApplyHit(HitZone.UpperChest, 20, 5);
            var direct = Read().Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "damage").Select(JsonUtility.FromJson<CombatHealthTrace>).Single();
            Assert.That(direct.healthLost, Is.Zero); Assert.That(direct.deferredDamage, Is.EqualTo(20));
            float before = t.Health; t.Advance(.5f);
            var tick = Read().Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "health_tick").Select(JsonUtility.FromJson<CombatHealthTrace>).Single();
            Assert.That(tick.healthLost, Is.EqualTo(before - t.Health).Within(.0001f));
            Assert.That(tick.shot, Is.Zero, "Periodic damage must not be attributed to an unrelated current weapon shot.");
            t.Advance(20);
            Assert.That(Read().Any(l => l.Contains("\"restoredHealth\":") && JsonUtility.FromJson<CombatHealthTrace>(l).restoredHealth > 0), Is.True);
        }

        sealed class World : IWeaponShotWorld
        {
            public DamageableTarget Target;
            public GunplayShot Resolve(WeaponFireContext c) => GunplayResolver.Resolve(c.Definition, c.Origin, c.Cursor,
                c.BloomDegrees, c.Suppression, new[] { Target }, (_, z) => z == 1, c.Seed, stanceSpreadDegrees: c.StanceSpreadDegrees,
                spreadRandom: () => 0);
        }
        [Test] public void PeriodicDeathResetKeepsTheDeadLifesSnapshot()
        {
            var target = Target(); target.MaximumHealth = 1; target.MaximumArmor = 0;
            target.HealthConfiguration.RegenerationPerSecond = 0; target.ResetTarget();
            int life = target.DiagnosticLife;
            target.Incapacitated += _ => target.ResetTarget();
            target.ApplyStatus(Kocp.Health.HealthStatus.Bleeding, 100);
            StartTrace(); target.Advance(1);
            var tick = Read().Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "health_tick").Select(JsonUtility.FromJson<CombatHealthTrace>).Single();
            Assert.That(tick.killed, Is.True); Assert.That(tick.target.life, Is.EqualTo(life));
            Assert.That(tick.after.health, Is.Zero); Assert.That(target.DiagnosticLife, Is.EqualTo(life + 1));
            Assert.That(target.Health, Is.EqualTo(1));
        }
        [Test] public void AcceptedShotCorrelatesBeforeAmmoConsumptionAndResultAndStopsCleanly()
        {
            var system = new WeaponSystem(new[] { Weapon() }); var target = Target(); StartTrace();
            system.SetCommand(true, true, false, Vector3.forward * 5, true); system.Tick(.1f);
            Assert.That(system.ProcessFire(new World { Target = target }, Vector3.zero, Vector3.zero), Is.True);
            CombatTrace.Stop("test_complete");
            var lines = Read();
            var begin = lines.Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "shot_begin").Select(JsonUtility.FromJson<WeaponShotTrace>).Single();
            var end = lines.Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "shot_end").Select(JsonUtility.FromJson<WeaponShotTrace>).Single();
            Assert.That(begin.rounds - end.rounds, Is.EqualTo(1)); Assert.That(end.shot, Is.EqualTo(begin.shot));
            Assert.That(end.healthLost, Is.EqualTo(15)); Assert.That(end.armorDamage, Is.EqualTo(15)); Assert.That(end.hitPellets, Is.EqualTo(1));
            Assert.That(begin.spreadModel, Is.EqualTo("angular_ray_v1"));
            Assert.That(begin.spreadHalfAngleDegrees, Is.EqualTo(WeaponSpreadMath.MinimumHalfAngleDegrees));
            Assert.That(end.spreadHalfAngleDegrees, Is.EqualTo(begin.spreadHalfAngleDegrees));
            var pellet = lines.Where(l => JsonUtility.FromJson<CombatTraceEvent>(l).kind == "pellet").Select(JsonUtility.FromJson<WeaponPelletTrace>).Single();
            Assert.That(pellet.nominalDirection, Is.EqualTo(Vector3.forward));
            Assert.That(pellet.direction, Is.EqualTo(Vector3.forward)); Assert.That(pellet.spreadAnglesDegrees, Is.EqualTo(Vector2.zero));
            Assert.That(JsonUtility.FromJson<CombatTraceEvent>(lines.Last()).kind, Is.EqualTo("session_end"));
            Assert.That(CombatTrace.Enabled, Is.False); Assert.That(CombatTrace.CurrentShot, Is.Zero);
        }
    }
}
