using System;
using System.Linq;
using Kocp.Combat;
using Kocp.Health;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class HealthTtkTests
    {
        // Controlled, aimed body fire. Wait until spread is within 10% of its minimum over the configured range before the next burst/shot.
        // Real AA, bloom, spread, recoil and discrete fire intervals; no target retaliation.
        // Empty magazines count as an unsuccessful kill, rather than silently adding free ammunition.
        static float Simulate(WeaponDefinition weapon, ArmorClass armor, int trial)
        {
            var obj = new GameObject("TTK target");
            try
            {
                obj.transform.position = Vector3.forward * (weapon.pellets > 1 ? 1.5f : 10);
                var target = obj.AddComponent<DamageableTarget>(); target.HealthConfiguration = HealthSettings.ForArmor(armor);
                target.HealthConfiguration.RegenerationPerSecond = 0; target.ResetTarget();
                var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab").GetComponent<DamageableTarget>();
                for (int i = 0; i < 4; i++)
                {
                    var zone = source.Zones[i]; target.Zones[i] = new HitZoneSettings {
                        LocalCenter = source.transform.InverseTransformPoint(source.ZoneCenter(i)), SphereRadius = zone.SphereRadius,
                        InnerRadius = zone.InnerRadius, OuterRadius = zone.OuterRadius, DamageMultiplier = zone.DamageMultiplier };
                }
                var state = new WeaponState(weapon); state.SetAccuracyState(WeaponAccuracyState.Aimed); state.RecoverGunplay(10);
                var origin = new Vector3(0, target.ZoneCenter(1).y, 0); var targets = new[] { target };
                float dt = 1f / 120, firstHit = -1, cycleReady = 0;
                for (int frame = 0; frame < 1800; frame++)
                {
                    float now = frame * dt;
                    state.RecoverGunplay(dt);
                    if (state.NeedsCycle && now >= cycleReady) state.CompleteCycle();
                    if (!state.CanFire(now, true) || weapon.SpreadFraction(state.SpreadHalfAngleDegrees) > .1f) continue;
                    uint seed = unchecked((uint)trial * 104729u + (uint)(state.ShotCount + 1) * 747796405u);
                    Vector3 cursor = target.ZoneCenter(1) + state.RecoilOffset;
                    var shot = GunplayResolver.Resolve(weapon, origin, cursor, state.BloomDegrees, 1, targets, null, seed, stanceSpreadDegrees: state.StanceSpreadDegrees);
                    if (shot.Hits > 0 && firstHit < 0) firstHit = now;
                    if (!target.Alive) return now - Math.Max(0, firstHit);
                    state.TryFire(now, true); cycleReady = now + weapon.cycleSeconds;
                    Vector3 direction = (cursor - origin).normalized, up = GunplayMath.ShotUp(direction);
                    state.AddGunplayImpulse(up, seed, 1, Vector3.Cross(up, direction));
                }
                return 15;
            }
            finally { Object.DestroyImmediate(obj); }
        }

        [Test] public void ReleasedPrimaryWeaponTtkAcrossArmorClasses()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");
            // Compare the doubled firearm damage with the previous balance using identical trials.
            // Explosive delivery cannot use this hitscan harness.
            foreach (var weapon in catalog.weapons.Where(weapon=>weapon.slot==WeaponSlot.Primary))
            {
                var previous = Object.Instantiate(weapon);
                try
                {
                    previous.damage *= .5f;
                    var medians = new float[3]; var previousMedians = new float[3]; var failures = new int[3];
                    for (int c = 0; c < 3; c++)
                    {
                        var values = Enumerable.Range(1, 24).Select(seed => Simulate(weapon, (ArmorClass)(c + 1), seed)).ToArray();
                        var baseline = Enumerable.Range(1, 24).Select(seed => Simulate(previous, (ArmorClass)(c + 1), seed)).ToArray();
                        for (int i = 0; i < values.Length; i++)
                            Assert.That(values[i], Is.LessThanOrEqualTo(baseline[i] + .0001f), weapon.id + " armor=" + c + " trial=" + (i + 1));
                        Array.Sort(values); Array.Sort(baseline);
                        medians[c] = (values[11] + values[12]) * .5f; failures[c] = values.Count(v => v >= 15);
                        previousMedians[c] = (baseline[11] + baseline[12]) * .5f;
                        Assert.That(medians[c], Is.LessThan(previousMedians[c]), weapon.id + " armor=" + c + " doubled damage should shorten median TTK");
                    }
                    Debug.Log($"HEALTH_TTK {weapon.id} damage={weapon.damage:F3} median={medians[0]:F3},{medians[1]:F3},{medians[2]:F3} previous={previousMedians[0]:F3},{previousMedians[1]:F3},{previousMedians[2]:F3} empty={failures[0]},{failures[1]},{failures[2]}");
                    Assert.That(medians.All(value => value >= 0 && value <= 5f), Is.True, weapon.id + " armor-class medians");
                }
                finally { Object.DestroyImmediate(previous); }
            }
        }

    }
}
