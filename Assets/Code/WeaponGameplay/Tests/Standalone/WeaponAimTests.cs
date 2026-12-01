using System.Collections.Generic;
using Kocp.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponAimTests
    {
        readonly List<Object> cleanup = new List<Object>();
        const int Mask = 1 << 31;
        GameObject Box(Vector3 position, Vector3 size, Transform parent = null)
        {
            var box = new GameObject("Aim surface"); cleanup.Add(box); box.layer = 31;
            box.transform.SetParent(parent); box.transform.position = position;
            box.AddComponent<BoxCollider>().size = size;
            return box;
        }
        [TearDown] public void Cleanup()
        { foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear(); }

        [TestCase(false)][TestCase(true)]
        public void CameraRaySelectsNearestCharacterOrObjectAndIgnoresSelfAndTriggers(bool orthographic)
        {
            var cameraObject = new GameObject("Aim camera"); cleanup.Add(cameraObject);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = orthographic;
            camera.pixelRect = new Rect(0, 0, 800, 600); camera.nearClipPlane = .1f; camera.farClipPlane = 100;
            camera.transform.position = new Vector3(0, 4, -10);
            var character = Box(new Vector3(0, 2, 5), Vector3.one);
            character.AddComponent<DamageableTarget>();
            camera.transform.LookAt(character.transform.position);
            Vector3 reticle = camera.WorldToScreenPoint(character.transform.position);
            var ray = camera.ScreenPointToRay(reticle);
            Box(ray.GetPoint(25), Vector3.one * 3); // Background object.
            var self = Box(ray.GetPoint(2), Vector3.one * 2);
            Box(ray.GetPoint(3), Vector3.one * 2, self.transform);
            Box(ray.GetPoint(4), Vector3.one * 2).GetComponent<Collider>().isTrigger = true;
            Physics.SyncTransforms();
            Assert.That(character.GetComponent<Collider>().Raycast(ray, out var characterHit, 100), Is.True);
            var point = WeaponAimRaycast.Resolve(ray, 100, Mask, self.transform);
            Assert.That(Vector3.Distance(point, characterHit.point), Is.LessThan(.0001f));
            Assert.That(Vector2.Distance(camera.WorldToScreenPoint(point), reticle), Is.LessThan(.01f));
            var cover = Box(ray.GetPoint(7), Vector3.one * 2); Physics.SyncTransforms();
            Assert.That(cover.GetComponent<Collider>().Raycast(ray, out var coverHit, 100), Is.True);
            point = WeaponAimRaycast.Resolve(ray, 100, Mask, self.transform);
            Assert.That(Vector3.Distance(point, coverHit.point), Is.LessThan(.0001f), "Cover in front of the character wins");
        }

        [TestCase(25f, false)][TestCase(55f, true)][TestCase(75f, true)]
        public void ElevatedSlopedSurfaceUsesActualContactAtAnyCameraPitch(float pitch, bool orthographic)
        {
            var surface = Box(new Vector3(3, 7, 9), new Vector3(4, 3, .4f));
            surface.transform.rotation = Quaternion.Euler(15, 20, 0);
            var cameraObject = new GameObject("Elevated aim camera"); cleanup.Add(cameraObject);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = orthographic;
            camera.pixelRect = new Rect(0, 0, 800, 600);
            camera.transform.rotation = Quaternion.Euler(pitch, 30, 0);
            camera.transform.position = surface.transform.position - camera.transform.forward * 20;
            var ray = camera.ScreenPointToRay(camera.WorldToScreenPoint(surface.transform.position));
            Physics.SyncTransforms();
            Assert.That(surface.GetComponent<Collider>().Raycast(ray, out var expected, 100), Is.True);
            Assert.That(Vector3.Distance(WeaponAimRaycast.Resolve(ray, 100, Mask), expected.point), Is.LessThan(.0001f));
        }

        [Test]
        public void EmptySpaceUsesFarPointOnTheSameRay()
        {
            var ray = new Ray(new Vector3(300, 200, 100), new Vector3(.2f, .8f, .1f).normalized);
            Assert.That(WeaponAimRaycast.Resolve(ray, 80, 0), Is.EqualTo(ray.GetPoint(80)));
        }

        [TestCase(0, 0, 5)][TestCase(0, 5, 5)][TestCase(0, 5, 0)][TestCase(0, -5, 0)]
        public void FanUsesTrueThreeDimensionalShotDirectionAndKeepsAngularSpacing(float x, float y, float z)
        {
            var origin = new Vector3(1, 2, 3); var delta = new Vector3(x, y, z); var cursor = origin + delta;
            Assert.That(Vector3.Distance(GunplayMath.Sample(origin, cursor, 3, 7, 3), cursor), Is.LessThan(.00001f));
            for (int i = 0; i < 7; i++)
            {
                var sample = GunplayMath.Sample(origin, cursor, i, 7, 3);
                Assert.That(Vector3.Distance(origin, sample), Is.EqualTo(delta.magnitude).Within(.00001f));
                Assert.That(Vector3.Angle(sample - origin, delta), Is.EqualTo(Mathf.Abs((i - 3) * 3)).Within(.02f));
            }
            Assert.That(Mathf.Abs(Vector3.Dot(GunplayMath.ShotUp(delta), delta.normalized)), Is.LessThan(.00001f));
        }

        [Test]
        public void RayDistanceDistinguishesHeightAndRejectsTargetsBehindShooter()
        {
            Assert.That(GunplayMath.RayDistance(Vector3.zero, new Vector3(0, 5, 5), new Vector3(0, 5, 5)), Is.LessThan(.00001f));
            Assert.That(GunplayMath.RayDistance(Vector3.zero, new Vector3(0, 5, 5), new Vector3(0, 0, 5)), Is.GreaterThan(3));
            Assert.That(GunplayMath.RayDistance(Vector3.zero, Vector3.forward, Vector3.back), Is.EqualTo(float.PositiveInfinity));
            Assert.That(GunplayMath.RayDistance(Vector3.zero, Vector3.zero, Vector3.forward), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void ResolverUsesHeightAndKeepsHitTraceOnMuzzleRay()
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>(); cleanup.Add(weapon);
            weapon.baseAccuracy = 10;
            var elevated = Box(new Vector3(.1f, 5, 5), Vector3.one).AddComponent<DamageableTarget>();
            var lower = Box(new Vector3(0, 0, 5), Vector3.one).AddComponent<DamageableTarget>();
            foreach (var target in new[] { elevated, lower })
            {
                foreach (var zone in target.Zones) { zone.LocalCenter = Vector3.zero; zone.OuterRadius = .5f; }
                target.ResetTarget();
            }
            var cursor = new Vector3(0, 5, 5);
            var shot = GunplayResolver.Resolve(weapon, Vector3.zero, cursor, 0, 1, new[] { lower, elevated }, null, 42, random: () => 0);
            Assert.That(shot.Pellets[0].Target, Is.SameAs(elevated));
            Assert.That(shot.Pellets[0].Candidates.Count, Is.EqualTo(1));
            Assert.That(Vector3.Cross(shot.Pellets[0].End.normalized, cursor.normalized).magnitude, Is.LessThan(.00001f));
        }
    }
}
