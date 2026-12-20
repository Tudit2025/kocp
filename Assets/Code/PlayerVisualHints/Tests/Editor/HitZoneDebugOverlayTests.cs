using System.Collections.Generic;
using System.Reflection;
using Kocp.Combat;
using Kocp.PlayerVisualHints.Combat;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class HitZoneDebugOverlayTests
    {
        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<DamageableTarget> targets = new List<DamageableTarget>();
        readonly List<HitZoneDebugOverlay.Region> regions = new List<HitZoneDebugOverlay.Region>();
        HitZoneDebugOverlay overlay;
        DamageableTarget enemy;
        GameObject Make(string name) { var result = new GameObject(name); objects.Add(result); return result; }
        static void Lifecycle(DamageableTarget target, string method) => typeof(DamageableTarget)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);
        DamageableTarget Actor(int team, bool child = false)
        {
            var root = Make("Team " + team); root.AddComponent<CombatAffiliation>().Team = team;
            var body = child ? Make("Nested damage receiver") : root;
            if (child) body.transform.SetParent(root.transform, false);
            var target = body.AddComponent<DamageableTarget>(); targets.Add(target);
            Lifecycle(target, "OnEnable"); return target;
        }
        [SetUp] public void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            overlay = Make("Diagnostics").AddComponent<HitZoneDebugOverlay>();
            overlay.Observer = Actor(0); enemy = Actor(1, true);
        }
        [TearDown] public void Cleanup()
        {
            foreach (var target in targets) if (target) Lifecycle(target, "OnDisable");
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
            targets.Clear(); objects.Clear(); regions.Clear();
        }
        [Test] public void OnlyLivingHostilesAreIncludedAndTeamChangesTakeEffectImmediately()
        {
            Actor(0); Actor(-1);
            var inactive = Actor(1); inactive.gameObject.SetActive(false);
            var dead = Actor(1); dead.ApplyHit(HitZone.Head, 100000, 5);
            overlay.CollectRegions(regions);
            Assert.That(regions.Count, Is.EqualTo(4)); Assert.That(regions.TrueForAll(r => r.Target == enemy), Is.True);
            enemy.GetComponentInParent<CombatAffiliation>().Team = 0;
            overlay.CollectRegions(regions); Assert.That(regions, Is.Empty);
            overlay.Observer.GetComponent<CombatAffiliation>().Team = -1;
            enemy.GetComponentInParent<CombatAffiliation>().Team = 1;
            overlay.CollectRegions(regions); Assert.That(regions, Is.Empty);
        }
        [Test] public void RegionsReadLiveBoneAnchorsAndBothAuthoredWorldSpaceRadii()
        {
            var anchor = Make("Animated head").transform; anchor.SetParent(enemy.transform, false);
            enemy.Zones[0].Anchor = anchor; enemy.Zones[0].LocalCenter = new Vector3(.03f, .12f, -.02f);
            enemy.Zones[0].SphereRadius = .135f; enemy.Zones[0].OuterRadius = .11f;
            float health = enemy.Health; var collider = enemy.gameObject.AddComponent<BoxCollider>();
            enemy.transform.localScale = Vector3.one * 2;
            anchor.SetLocalPositionAndRotation(new Vector3(0, 1.4f, 0), Quaternion.Euler(18, 30, 0));
            overlay.CollectRegions(regions); var first = regions.Find(r => r.Zone == 0);
            Assert.That(first.Center, Is.EqualTo(anchor.TransformPoint(enemy.Zones[0].LocalCenter)));
            Assert.That(first.SphereRadius, Is.EqualTo(.135f)); Assert.That(first.ProbabilityRadius, Is.EqualTo(.11f));
            anchor.position += new Vector3(1, -.5f, 2); enemy.Zones[0].OuterRadius = .16f;
            overlay.CollectRegions(regions); var moved = regions.Find(r => r.Zone == 0);
            Assert.That(Vector3.Distance(first.Center, moved.Center), Is.GreaterThan(2));
            Assert.That(moved.ProbabilityRadius, Is.EqualTo(.16f));
            Assert.That(enemy.Health, Is.EqualTo(health)); Assert.That(collider.enabled, Is.True);
            Assert.That(enemy.GetComponents<Collider>().Length, Is.EqualTo(1), "Diagnostics must not create hit colliders");
        }
        [Test] public void ToggleDisableDeathAndRespawnCannotLeaveStaleRegions()
        {
            overlay.CollectRegions(regions); Assert.That(regions.Count, Is.EqualTo(4));
            overlay.Visible = false; overlay.CollectRegions(regions); Assert.That(regions, Is.Empty);
            overlay.Visible = true; overlay.enabled = false; overlay.CollectRegions(regions); Assert.That(regions, Is.Empty);
            overlay.enabled = true; enemy.ApplyHit(HitZone.Head, 100000, 5);
            overlay.CollectRegions(regions); Assert.That(regions, Is.Empty);
            enemy.ResetTarget(); overlay.CollectRegions(regions); Assert.That(regions.Count, Is.EqualTo(4));
        }
    }
}
