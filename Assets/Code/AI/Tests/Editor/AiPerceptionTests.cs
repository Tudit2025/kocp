using NUnit.Framework;
using UnityEngine;
using UnityEditor.SceneManagement;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Vision;

namespace Kocp.AI.Tests
{
    public sealed class AiPerceptionTests
    {
        sealed class Actor : IAiActor
        {
            public Transform Root { get; }
            public bool Available => Root;
            public bool Alive => Available;
            public int Team { get; set; }
            public Vector3 Position => Root.position;
            public Vector3 Eye => Position + Vector3.up * 1.6f;
            public Vector3 AimPoint => Position + Vector3.up * 1.2f;
            public Vector3 Muzzle => AimPoint;
            public Vector3 Velocity => Vector3.zero;
            public float BrakingAcceleration => 7;
            public float Radius => .22f;
            public float Height => 1.8f;
            public float HealthFraction => 1;
            public float Suppression => 1;
            public float WeaponRange => 20;
            public bool NeedsReload => false;
            public bool HasReserve => true;
            public bool Reloading => false;
            public Actor(string name, Vector3 p, int team) { Root = new GameObject(name).transform; Root.position = p; Team = team; AiWorld.Register(this); }
            public float Speed(bool run, bool crouch) => 2;
            public void TakeControl() { }
            public void ReleaseControl() { }
            public void Command(Vector3 move, Vector3 face, bool run, bool crouch, Vector3 aim, bool aiming, bool fire) { }
            public bool Reload() => true;
        }
        Actor observer, enemy, friend;
        AiPerception perception;
        GameObject wall;
        [SetUp]
        public void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            observer = new Actor("Observer without any humanoid rig", Vector3.zero, 1);
            enemy = new Actor("Enemy without any weapon system", new Vector3(0, 0, 8), 0);
            friend = new Actor("Friend", new Vector3(2, 0, 4), 1);
            perception = observer.Root.gameObject.AddComponent<AiPerception>(); perception.Bind(observer);
        }
        [TearDown]
        public void Teardown()
        {
            foreach (var actor in new[] { observer, enemy, friend }) { AiWorld.Unregister(actor); if (actor.Root) Object.DestroyImmediate(actor.Root.gameObject); }
            if (wall) Object.DestroyImmediate(wall);
        }
        void Block()
        {
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0, 1.5f, 4); wall.transform.localScale = new Vector3(4, 3, 1);
            Physics.SyncTransforms();
        }
        [Test]
        public void SightAndFireStopAt15MetresEvenWithLegacyConfiguration()
        {
            perception.ViewDistanceRatio = 1;
            perception.ViewDistance = 100;
            enemy.Root.position = Vector3.forward * 15;
            Assert.That(perception.CanSee(enemy, out _), Is.True);
            enemy.Root.position = Vector3.forward * 15.01f;
            Assert.That(perception.CanSee(enemy, out _), Is.False);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
        }
        [Test]
        public void DefaultRatioGivesThePlayerAnEarlierSightlineInFrontAndBehind()
        {
            Assert.That(perception.ViewDistanceRatio, Is.EqualTo(.9f));
            Assert.That(perception.EffectiveViewDistance, Is.EqualTo(13.5f).Within(.001f));
            Assert.That(perception.EffectiveRearViewDistance, Is.EqualTo(1.8f).Within(.001f));
            enemy.Root.position = Vector3.forward * 13.49f;
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.True);
            enemy.Root.position = Vector3.forward * 14;
            var player = new PlayerVisionModel();
            player.Rebuild(new PlayerVisualState(observer.Position), perception.ViewAngle, perception.EyeHeight,
                perception.ViewDistance, 1025, new PhysicsVisionOcclusion { IgnoreRoot = observer.Root }, perception.RearViewDistance);
            Assert.That(player.IsVisible(enemy.Position), Is.True);
            Assert.That(perception.CanSee(enemy, out _), Is.False);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
            enemy.Root.position = Vector3.back * 1.79f;
            Assert.That(perception.CanSee(enemy, out _), Is.True);
            enemy.Root.position = Vector3.back * 1.81f;
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
        }
        [TestCase(0f, 0f, 0f)]
        [TestCase(.5f, 7.5f, 1f)]
        [TestCase(1f, 15f, 2f)]
        [TestCase(1.5f, 15f, 3f)]
        public void RatioScalesBothDistancesAndPreservesTheGlobalLimit(float ratio, float front, float rear)
        {
            perception.ViewDistance = 100; perception.ViewDistanceRatio = ratio;
            Assert.That(perception.EffectiveViewDistance, Is.EqualTo(front).Within(.001f));
            Assert.That(perception.EffectiveRearViewDistance, Is.EqualTo(rear).Within(.001f));
            enemy.Root.position = Vector3.forward * (front + .01f);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
            enemy.Root.position = Vector3.back * (rear + .01f);
            Assert.That(perception.CanSee(enemy, out _), Is.False);
            if (front > 0)
            {
                enemy.Root.position = Vector3.forward * (front - .01f);
                Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.True);
            }
        }
        [Test]
        public void ReducingRatioImmediatelyRevokesCachedFirePermission()
        {
            perception.Tick(1, true);
            Assert.That(perception.Visible, Is.True);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.True);
            perception.ViewDistanceRatio = .5f;
            Assert.That(perception.Visible, Is.True, "The perception scan is intentionally stale.");
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
        }
        [Test]
        public void OcclusionFreezesLastSeenPositionAndExpiresMemory()
        {
            perception.Tick(1, true); Assert.That(perception.Visible, Is.True); Assert.That(perception.Target, Is.SameAs(enemy));
            Vector3 remembered = perception.LastSeenPosition;
            Block(); enemy.Root.position += Vector3.forward * 2;
            perception.Tick(2, true);
            Assert.That(perception.Visible, Is.False); Assert.That(perception.LastSeenPosition, Is.EqualTo(remembered));
            Assert.That(perception.HasMemory(2), Is.True);
            perception.Tick(20, true); Assert.That(perception.Target, Is.Null); Assert.That(perception.HasMemory(20), Is.False);
        }
        [Test]
        public void HearingCreatesAClueWithoutAcquiringHiddenTarget()
        {
            Block();
            perception.Hear(new AiNoise(enemy, enemy.Eye, 30, 3));
            Assert.That(perception.HasClue(3), Is.True); Assert.That(perception.Target, Is.Null);
            Vector3 heard = perception.CluePosition; enemy.Root.position += Vector3.right * 5;
            Assert.That(perception.CluePosition, Is.EqualTo(heard));
        }
        [Test]
        public void FacingAndFactionAreRespected()
        {
            observer.Root.rotation = Quaternion.Euler(0, 180, 0); perception.Tick(1, true);
            Assert.That(perception.Target, Is.Null);
            observer.Root.rotation = Quaternion.identity; enemy.Team = 1; perception.Tick(2, true);
            Assert.That(perception.Target, Is.Null);
        }
        [Test]
        public void CoverReservationCannotBeStolen()
        {
            var cover = observer.Root.gameObject.AddComponent<AiCoverPoint>();
            var first = observer.Root.gameObject.AddComponent<AiBrain>();
            var second = enemy.Root.gameObject.AddComponent<AiBrain>();
            Assert.That(cover.Reserve(first), Is.True); Assert.That(cover.Reserve(second), Is.False);
            cover.Release(second); Assert.That(cover.Occupant, Is.SameAs(first));
            cover.Release(first); Assert.That(cover.Reserve(second), Is.True);
        }
        [TestCase(-80f, false)]
        [TestCase(-61f, true)]
        [TestCase(-59f, true)]
        [TestCase(0f, true)]
        [TestCase(59f, true)]
        [TestCase(61f, true)]
        [TestCase(80f, false)]
        [TestCase(180f, false)]
        public void AiUsesThePlayersHorizontalViewCone(float angle, bool expected)
        {
            perception.ViewDistanceRatio = 1;
            enemy.Root.position = Quaternion.Euler(0, angle, 0) * Vector3.forward * 8;
            var model = new PlayerVisionModel();
            model.Rebuild(new PlayerVisualState(observer.Position, forward: observer.Root.forward), perception.ViewAngle,
                perception.EyeHeight, perception.ViewDistance, 1025, new PhysicsVisionOcclusion { IgnoreRoot = observer.Root });
            Assert.That(model.IsVisible(enemy.Position), Is.EqualTo(expected));
            Assert.That(perception.CanSee(enemy, out _), Is.EqualTo(expected));
        }
        [Test]
        public void RearArcMatchesPlayerVisionAndCannotSeeOrFireThroughRearCover()
        {
            perception.ViewDistanceRatio = 1;
            enemy.Root.position = Vector3.back * 1.9f;
            Assert.That(perception.CanSee(enemy, out _), Is.True);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.True);
            var model = new PlayerVisionModel();
            model.Rebuild(new PlayerVisualState(observer.Position), perception.ViewAngle, perception.EyeHeight,
                perception.ViewDistance, 1025, new PhysicsVisionOcclusion { IgnoreRoot = observer.Root }, perception.RearViewDistance);
            Assert.That(model.IsVisible(enemy.Position), Is.True);
            enemy.Root.position = Vector3.back * 2.1f;
            Assert.That(perception.CanSee(enemy, out _), Is.False);
            perception.RearViewDistance = 3;
            Assert.That(perception.CanSee(enemy, out _), Is.True);
            perception.RearViewDistance = 0;
            Assert.That(perception.CanSeePoint(Vector3.back), Is.False);
            perception.RearViewDistance = 2; enemy.Root.position = Vector3.back * 1.9f;
            Block(); wall.transform.position = new Vector3(0, 1.5f, -.9f); wall.transform.localScale = new Vector3(3, 3, .2f);
            Assert.That(perception.CanSee(enemy, out _), Is.False);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
            model.Rebuild(new PlayerVisualState(observer.Position), perception.ViewAngle, perception.EyeHeight,
                perception.ViewDistance, 1025, new PhysicsVisionOcclusion { IgnoreRoot = observer.Root }, perception.RearViewDistance);
            Assert.That(model.IsVisible(enemy.Position), Is.False);
        }
        [Test]
        public void CachedVisibilityCannotAuthorizeShotsAfterTurningOrWallMovement()
        {
            perception.Tick(1, true);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.True);
            observer.Root.rotation = Quaternion.Euler(0, 180, 0);
            Assert.That(perception.Visible, Is.True, "The deliberately stale scan remains cached");
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
            observer.Root.rotation = Quaternion.identity;
            Block(); wall.transform.position += Vector3.right * 20;
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.True);
            wall.transform.position -= Vector3.right * 20; // No Tick or Physics.SyncTransforms here.
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
        }
        [Test]
        public void PlayerEyeHeightShadowAndPhysicalMuzzleBothRestrictShots()
        {
            Block(); wall.transform.position = new Vector3(0, .7f, 4); wall.transform.localScale = new Vector3(4, 1.4f, 1);
            Assert.That(perception.CanSee(enemy, out _), Is.True, "Standing eyes see over low cover");
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False, "Muzzle remains behind cover");
            perception.EyeHeight = .8f;
            Assert.That(perception.CanSee(enemy, out _), Is.False, "Lowered eye-height cone is occluded");
        }
        [Test]
        public void AimOutsideVisionAndEyeInsideWallFailClosed()
        {
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint + Vector3.right * 30), Is.False);
            Assert.That(perception.CanFireAt(enemy, observer.Eye - Vector3.forward * 5), Is.False);
            Block(); wall.transform.position = new Vector3(0, 1.5f, 0);
            Assert.That(perception.CanSee(enemy, out _), Is.False);
            Assert.That(perception.CanFireAt(enemy, enemy.AimPoint), Is.False);
        }
    }
}
