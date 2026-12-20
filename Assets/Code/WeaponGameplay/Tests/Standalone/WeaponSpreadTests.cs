using System;
using System.Collections.Generic;
using Kocp.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponSpreadTests
    {
        readonly List<Object> cleanup = new List<Object>();
        WeaponDefinition Definition(int pellets = 1)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>(); cleanup.Add(weapon);
            weapon.pellets = pellets; return weapon;
        }
        [TearDown] public void Cleanup() { foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear(); }
        static GunplayShot Sample(WeaponDefinition weapon, uint seed, float bloom = 0, float suppression = 1) =>
            GunplayResolver.Resolve(weapon, Vector3.zero, new Vector3(2, 3, 10), bloom, suppression,
                Array.Empty<DamageableTarget>(), null, seed);

        [Test]
        public void DoubledHalfAngleAppliesToTheSameRandomSampleAtEveryStability()
        {
            var weapon = Definition();
            foreach (float stability in new[] { 1f, .8f, .5f, 0f })
            foreach (float oldBloom in new[] { 0f, .135f, .4f, .96f })
            {
                float oldLoss = 1 - Mathf.Clamp01(1 - oldBloom / .96f) * stability;
                float oldAngle = Mathf.Lerp(.44f, 3.08f, oldLoss);
                var shot = Sample(weapon, 943, oldBloom * 5.28f / .96f, stability);
                Assert.That(shot.SpreadHalfAngleDegrees, Is.EqualTo(2 * oldAngle).Within(.00001f));
                var rng = new ShotRandom(943u ^ 0x51633e2du);
                var oldOffset = WeaponSpreadMath.SampleAngularOffset(rng.Next, oldAngle);
                Assert.That(Vector2.Distance(shot.Pellets[0].AngularOffsetDegrees, 2 * oldOffset), Is.LessThan(.00001f));
            }
        }

        [Test]
        public void DispersionIsRepeatableBoundedAndWidensWithBloomOrSuppression()
        {
            var weapon = Definition(7);
            var accurate = Sample(weapon, 943); var repeat = Sample(weapon, 943); var next = Sample(weapon, 944);
            var blooming = Sample(weapon, 943, weapon.SpreadSpanDegrees * .5f);
            var suppressed = Sample(weapon, 943, weapon.SpreadSpanDegrees * .5f, .3f);
            Assert.That(accurate.SpreadHalfAngleDegrees, Is.EqualTo(WeaponSpreadMath.MinimumHalfAngleDegrees));
            Assert.That(suppressed.SpreadHalfAngleDegrees, Is.GreaterThan(blooming.SpreadHalfAngleDegrees));
            for (int i = 0; i < weapon.pellets; i++)
            {
                var a = accurate.Pellets[i]; var b = blooming.Pellets[i]; var c = suppressed.Pellets[i];
                Assert.That(a.Sample, Is.EqualTo(repeat.Pellets[i].Sample).And.Not.EqualTo(next.Pellets[i].Sample));
                Assert.That(a.Sample, Is.Not.EqualTo(a.NominalSample), "Even rested aim has a small finite aperture");
                Assert.That(b.NominalSample, Is.EqualTo(a.NominalSample));
                Assert.That(b.AngularOffsetDegrees.magnitude, Is.GreaterThan(a.AngularOffsetDegrees.magnitude));
                Assert.That(c.AngularOffsetDegrees.magnitude, Is.GreaterThan(b.AngularOffsetDegrees.magnitude).And.LessThanOrEqualTo(suppressed.SpreadHalfAngleDegrees));
                Assert.That(Vector2.Distance(a.AngularOffsetDegrees / accurate.SpreadHalfAngleDegrees, c.AngularOffsetDegrees / suppressed.SpreadHalfAngleDegrees), Is.LessThan(.00001f));
                Assert.That(Vector3.Cross(a.End.normalized, a.Sample.normalized).magnitude, Is.LessThan(.00001f));
                if (i > 0) Assert.That(a.AngularOffsetDegrees, Is.Not.EqualTo(accurate.Pellets[i - 1].AngularOffsetDegrees));
                Assert.That(Vector3.Angle(c.NominalDirection, c.Direction), Is.EqualTo(c.AngularOffsetDegrees.magnitude).Within(.01f));
            }
        }

        [Test]
        public void AngularSamplingIsSymmetricWithoutSquareCornersOrRadialBias()
        {
            var random = new ShotRandom(43124); Vector2 mean = Vector2.zero; float radiusSquared = 0;
            const int count = 8192;
            for (int i = 0; i < count; i++)
            {
                Vector2 point = WeaponSpreadMath.SampleAngularOffset(random.Next, WeaponSpreadMath.MaximumHalfAngleDegrees) / WeaponSpreadMath.MaximumHalfAngleDegrees;
                Assert.That(point.sqrMagnitude, Is.LessThanOrEqualTo(1.000001f));
                mean += point; radiusSquared += point.sqrMagnitude;
            }
            Assert.That((mean / count).magnitude, Is.LessThan(.025f));
            Assert.That(radiusSquared / count, Is.EqualTo(.5f).Within(.02f));
        }

        [TestCase(0, 0, 1)][TestCase(0, 1, 0)][TestCase(0, -1, 0)][TestCase(1, 2, 3)]
        public void ShotRotationIsIndependentOfAimDistanceAndWorksVertically(float x, float y, float z)
        {
            var weapon = Definition(); Vector3 nominal = new Vector3(x, y, z).normalized;
            Vector3? previous = null;
            foreach (float distance in new[] { 1f, 10f, 100f })
            {
                var shot = GunplayResolver.Resolve(weapon, Vector3.zero, nominal * distance, .4f, .8f,
                    Array.Empty<DamageableTarget>(), null, 943);
                var pellet = shot.Pellets[0];
                Assert.That(pellet.Direction.magnitude, Is.EqualTo(1).Within(.00001f));
                Assert.That(Vector3.Angle(nominal, pellet.Direction), Is.EqualTo(pellet.AngularOffsetDegrees.magnitude).Within(.01f));
                if (previous.HasValue) Assert.That(Vector3.Distance(previous.Value, pellet.Direction), Is.LessThan(.00001f));
                previous = pellet.Direction;
            }
        }

        [Test]
        public void CoverDistanceOnlyClipsEndpointWithoutChangingRotation()
        {
            var weapon = Definition();
            var near = GunplayResolver.Resolve(weapon, Vector3.zero, Vector3.forward * 5, .2f, 1,
                Array.Empty<DamageableTarget>(), null, 150, unobstructedDistance: _ => 2);
            var far = GunplayResolver.Resolve(weapon, Vector3.zero, Vector3.forward * 5, .2f, 1,
                Array.Empty<DamageableTarget>(), null, 150, unobstructedDistance: _ => 100);
            Assert.That(near.Pellets[0].Direction, Is.EqualTo(far.Pellets[0].Direction));
            Assert.That(near.Pellets[0].End.magnitude, Is.EqualTo(2).Within(.0001f));
            Assert.That(far.Pellets[0].End.magnitude, Is.EqualTo(100).Within(.0001f));
        }

        [Test]
        public void CoverBlockingEveryBodySampleDoesNotRejectAClearActualRay()
        {
            var weapon=Definition();
            Vector3 origin=new Vector3(2000,3,2000);
            var actor=new GameObject("Covered centre beside clear ray");cleanup.Add(actor);
            actor.transform.position=origin+new Vector3(.2f,0,5);
            var target=actor.AddComponent<DamageableTarget>();
            foreach(var zone in target.Zones){zone.LocalCenter=Vector3.zero;zone.SphereRadius=.01f;zone.InnerRadius=.25f;zone.OuterRadius=1.25f;}
            target.ResetTarget();
            var wall=new GameObject("Cover on centre rays");cleanup.Add(wall);wall.layer=31;
            wall.transform.position=origin+new Vector3(.1f,0,2.5f);
            var collider=wall.AddComponent<BoxCollider>();collider.size=Vector3.one*.05f;
            Physics.SyncTransforms();
            foreach(var offset in new[]{Vector3.zero,Vector3.up*.0075f,-Vector3.up*.0075f,Vector3.right*.0075f,-Vector3.right*.0075f})
                Assert.That(collider.Raycast(new Ray(origin,(actor.transform.position+offset-origin).normalized),out _,10),Is.True);
            Assert.That(collider.Raycast(new Ray(origin,Vector3.forward),out _,10),Is.False);
            var world=new PhysicsWeaponShotWorld{Targets=new[]{target},HitMask=1<<31};
            var context=new WeaponFireContext(weapon,origin,origin,origin+Vector3.forward*10,.4f,.3f,42,spreadRandom:()=>0);
            var shot=world.Resolve(context);
            Assert.That(shot.Hits,Is.EqualTo(1),"Only cover on the actual ray may reject this hit");
            Assert.That(shot.Pellets[0].Candidates[0].Probabilities[0],Is.EqualTo(1));
            target.ResetTarget();float health=target.Health;
            wall.transform.position=origin+Vector3.forward*2.5f;Physics.SyncTransforms();
            Assert.That(collider.Raycast(new Ray(origin,Vector3.forward),out var contact,10),Is.True);
            shot=world.Resolve(context);
            Assert.That(shot.Hits,Is.Zero);Assert.That(shot.Threats,Is.Empty);Assert.That(target.Health,Is.EqualTo(health));
            Assert.That(Vector3.Distance(shot.Pellets[0].End,contact.point),Is.LessThan(.001f));
        }

        [Test]
        public void DamageAndImpactFollowTheDispersedRayAndSmallCoverBlocksIt()
        {
            var weapon = Definition();
            Vector3 origin = new Vector3(2000, 3, 2000), cursor = origin + Vector3.forward * 10;
            var preview = GunplayResolver.Resolve(weapon, origin, cursor, 9, 1, Array.Empty<DamageableTarget>(), null, 943);
            Vector3 direction = (preview.Pellets[0].Sample - origin).normalized;
            var actor = new GameObject("Dispersed hit target"); cleanup.Add(actor); actor.transform.position = origin + direction * 10;
            var target = actor.AddComponent<DamageableTarget>();
            foreach (var zone in target.Zones) { zone.LocalCenter = Vector3.zero; zone.InnerRadius = .005f; zone.OuterRadius = .01f; }
            target.ResetTarget();
            var world = new PhysicsWeaponShotWorld { Targets = new[] { target }, HitMask = 1 << 31 };
            var context = new WeaponFireContext(weapon, origin, origin, cursor, 9, 1, 943);
            Assert.That(GunplayMath.RayDistance(origin, cursor - origin, actor.transform.position), Is.GreaterThan(.01f));
            var shot = world.Resolve(context);
            Assert.That(shot.Hits, Is.EqualTo(1), "A small target on the dispersed ray is actually damaged");
            Assert.That(Vector3.Distance(shot.Pellets[0].Damage.Direction, direction), Is.LessThan(.0001f));
            Assert.That(Vector3.Cross(shot.Pellets[0].End - origin, direction).magnitude, Is.LessThan(.001f));

            // The silhouette remains partly visible, but this specific ray is now blocked.
            foreach (var zone in target.Zones) { zone.InnerRadius = .5f; zone.OuterRadius = 1; }
            target.ResetTarget(); float health = target.Health;
            var cover = new GameObject("Small cover on dispersed ray"); cleanup.Add(cover); cover.layer = 31;
            cover.transform.position = origin + direction * 5;
            var collider = cover.AddComponent<BoxCollider>(); collider.size = Vector3.one * .05f;
            Physics.SyncTransforms();
            Assert.That(collider.Raycast(new Ray(origin, cursor - origin), out _, 20), Is.False, "Nominal aim misses this cover");
            Assert.That(collider.Raycast(new Ray(origin, direction), out var contact, 20), Is.True);
            shot = world.Resolve(context);
            Assert.That(shot.Hits, Is.Zero); Assert.That(shot.Threats, Is.Empty); Assert.That(target.Health, Is.EqualTo(health));
            Assert.That(Vector3.Distance(shot.Pellets[0].End, contact.point), Is.LessThan(.001f));
        }
    }
}
