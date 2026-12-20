using System.Collections.Generic;
using System.Reflection;
using Kocp.Combat;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Vision;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class EnemyMarkerTests
    {
        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<DamageableTarget> targets = new List<DamageableTarget>();
        readonly List<EnemyMarkerHint.Marker> markers = new List<EnemyMarkerHint.Marker>();
        EnemyMarkerHint hint;
        DamageableTarget enemy;

        GameObject Make(string name) { var value = new GameObject(name); objects.Add(value); return value; }
        static void Lifecycle(DamageableTarget target, string method) => typeof(DamageableTarget)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        DamageableTarget Actor(int team, bool nested = false)
        {
            var root = Make("Team " + team); root.AddComponent<CombatAffiliation>().Team = team;
            var body = nested ? Make("Damage receiver") : root;
            if (nested) body.transform.SetParent(root.transform, false);
            var target = body.AddComponent<DamageableTarget>(); targets.Add(target);
            target.MaximumHealth = 100; target.MaximumArmor = 0; target.ResetTarget();
            Lifecycle(target, "OnEnable"); return target;
        }

        [SetUp] public void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            hint = Make("Enemy markers").AddComponent<EnemyMarkerHint>();
            hint.Observer = Actor(0);
            hint.ViewCamera = Make("Camera").AddComponent<Camera>();
            hint.ViewCamera.transform.position = new Vector3(0, 3, -10);
            hint.ViewCamera.transform.LookAt(new Vector3(0, 1, 6));
            enemy = Actor(1, true); enemy.transform.parent.position = Vector3.forward * 6;
            hint.Present(new PlayerVisualState(Vector3.zero));
        }

        [TearDown] public void Cleanup()
        {
            foreach (var target in targets) if (target) Lifecycle(target, "OnDisable");
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
            targets.Clear(); objects.Clear(); markers.Clear();
        }

        [Test] public void DamageAndHealingKeepTheMarkerUntilDeathAndResetRestoresIt()
        {
            hint.CollectMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1));
            Assert.That(markers[0].Target, Is.EqualTo(enemy));
            enemy.ApplyHit(HitZone.UpperChest, 35, 5);
            hint.CollectMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1));
            enemy.Heal(20);
            hint.CollectMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1));
            Assert.That(enemy.Health, Is.EqualTo(85)); Assert.That(enemy.HitCount, Is.EqualTo(1));
            enemy.ApplyHit(HitZone.UpperChest, 1000, 5);
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            enemy.ResetTarget(); hint.CollectMarkers(markers);
            Assert.That(markers.Count, Is.EqualTo(1)); Assert.That(markers[0].Target, Is.EqualTo(enemy));
        }

        [Test] public void FriendlyUnknownInactiveAndDisabledTargetsAreExcluded()
        {
            Actor(0); Actor(-1);
            var inactive = Actor(1); inactive.gameObject.SetActive(false);
            var disabled = Actor(1); disabled.enabled = false;
            hint.CollectMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1)); Assert.That(markers[0].Target, Is.EqualTo(enemy));
            var affiliation = enemy.GetComponentInParent<CombatAffiliation>();
            affiliation.Team = 0; hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            affiliation.Team = 1; hint.Observer.GetComponent<CombatAffiliation>().Team = -1;
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
        }

        [Test] public void UnifiedHudIncludesObservedAlliesButStillExcludesObserverAndUnknownTeams()
        {
            hint.ShowAllies = true;
            var friend = Actor(0); friend.transform.position = new Vector3(1,0,5);
            Actor(-1);
            hint.CollectMarkers(markers);
            Assert.That(markers.Count, Is.EqualTo(2));
            Assert.That(markers.Exists(m => m.Target == friend), Is.True);
            Assert.That(markers.Exists(m => m.Target == hint.Observer), Is.False);
        }

        [Test] public void MovingHeadAndCameraProjectionKeepMarkersAboveTheActorAndOffscreenMarkersHidden()
        {
            var head = Make("Animated head").transform; head.SetParent(enemy.transform, false);
            head.localPosition = Vector3.up * 1.7f;
            enemy.Zones[0].Anchor = head; enemy.Zones[0].LocalCenter = Vector3.zero;
            hint.CollectMarkers(markers); var standing = markers[0].Rect;
            head.position += Vector3.down * .6f;
            hint.CollectMarkers(markers); Assert.That(markers[0].Rect.y, Is.GreaterThan(standing.y));
            Assert.That(markers[0].Rect.size, Is.EqualTo(standing.size));
            var screenHead = hint.ViewCamera.WorldToScreenPoint(head.position);
            Assert.That(markers[0].Rect.yMax, Is.LessThan(Screen.height - screenHead.y));
            enemy.transform.parent.position = Vector3.right * 1000;
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            enemy.transform.parent.position = Vector3.back * 30;
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            enemy.transform.parent.position = Vector3.forward * 6;
            hint.ViewCamera.farClipPlane = 5;
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
        }

        [Test] public void HiddenSystemDisabledHintAndDestroyedEnemyLeaveNoStaleMarkers()
        {
            hint.CollectMarkers(markers); Assert.That(markers, Is.Not.Empty);
            hint.Hide(); hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            hint.Present(new PlayerVisualState(Vector3.zero));
            hint.enabled = false; hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            hint.enabled = true; hint.Present(new PlayerVisualState(Vector3.zero));
            hint.CollectMarkers(markers); Assert.That(markers, Is.Not.Empty);
            Lifecycle(enemy, "OnDisable"); Object.DestroyImmediate(enemy.gameObject);
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
        }

        [Test] public void OccludedAndOutOfVisionEnemiesDoNotRevealTheirMarkers()
        {
            var vision = hint.gameObject.AddComponent<ScreenSpaceVisionHint>();
            vision.ViewCamera = hint.ViewCamera; vision.IgnoreRoot = hint.Observer.transform; vision.OccluderLayers = 1 << 30;
            hint.Visibility = hint.gameObject.AddComponent<CombatVisionPresentation>(); hint.Visibility.Bind(vision);
            hint.CollectMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1));
            var wall = Make("Cover"); wall.layer = 30; wall.transform.position = new Vector3(0, 1.5f, 3);
            wall.AddComponent<BoxCollider>().size = new Vector3(4, 3, .5f); Physics.SyncTransforms();
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            wall.SetActive(false); Physics.SyncTransforms();
            hint.CollectMarkers(markers); Assert.That(markers.Count, Is.EqualTo(1));
            hint.Observer.transform.rotation = Quaternion.Euler(0, 180, 0);
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            hint.Observer.transform.rotation = Quaternion.identity;
            enemy.transform.parent.position = Vector3.forward * 25;
            hint.CollectMarkers(markers); Assert.That(markers, Is.Empty);
            Assert.That(enemy.enabled && enemy.gameObject.activeInHierarchy, Is.True);
            Assert.That(enemy.Health, Is.EqualTo(100));
        }
    }
}
