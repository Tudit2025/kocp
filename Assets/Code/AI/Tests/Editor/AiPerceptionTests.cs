using NUnit.Framework;
using UnityEngine;
using UnityEditor.SceneManagement;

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
    }
}
