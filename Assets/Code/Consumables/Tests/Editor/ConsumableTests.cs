using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kocp.Combat;
using Kocp.Consumables.Characters;
using Kocp.Health;
using Kocp.ProceduralAnimation;
using Kocp.Projectiles;
using Kocp.Projectiles.Combat;
using Kocp.Throwables;
using Kocp.Throwables.Animation;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Consumables.Tests
{
    public sealed class ConsumableTests
    {
        readonly List<Object> cleanup = new List<Object>();
        ConsumableCatalog Catalog => ConsumableCatalog.Load();
        ConsumableDefinition Item(string id) => Catalog.Find(id);
        [UnityTest] public IEnumerator DisabledConsumableInputReleasesOnlyItsOwnActionBlock()
        {
            yield return new EnterPlayMode();
            var go = new GameObject("Input owners"); cleanup.Add(go);
            var player = go.AddComponent<Kocp.PlayerControl.WeaponGameInput>();
            var input = go.AddComponent<Kocp.Consumables.Samples.ConsumablePlayerInput>();
            input.Player = player;
            var otherOwner = new object();
            player.SetActionBlock(input, true);
            player.SetActionBlock(otherOwner, true);
            input.enabled = false;
            Assert.That(player.ExternalActionActive, Is.True);
            player.SetActionBlock(otherOwner, false);
            Assert.That(player.ExternalActionActive, Is.False);
            yield return new ExitPlayMode();
        }
        [SetUp] public void Setup() { if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); }
        [TearDown] public void Cleanup()
        {
            foreach (var p in ProjectileInstance.Active.ToArray()) p.Cancel();
            if (ProjectileEffectWorld.Current) Object.DestroyImmediate(ProjectileEffectWorld.Current.gameObject);
            foreach (var o in cleanup) if (o) Object.DestroyImmediate(o); cleanup.Clear();
            if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [UnityTearDown] public IEnumerator LeavePlay() { if (Application.isPlaying) yield return new ExitPlayMode(); }
        DamageableTarget Target(Vector3 position = default, int team = 1, bool armored = false)
        {
            var go = new GameObject("Medical target"); cleanup.Add(go); go.transform.position = position;
            go.AddComponent<CombatAffiliation>().Team = team;
            var t = go.AddComponent<DamageableTarget>(); t.HealthConfiguration = HealthSettings.ForArmor(armored ? ArmorClass.Medium : ArmorClass.None);
            t.HealthConfiguration.RegenerationPerSecond = 0; t.ResetTarget(); return t;
        }
        [Test] public void CatalogProvidesAllFifteenReadyAssetsAndTransparentMasks()
        {
            Assert.That(Catalog, Is.Not.Null); Assert.That(Catalog.Items.Length, Is.EqualTo(15));
            Assert.That(Catalog.Items.Select(i => i.Id).Distinct().Count(), Is.EqualTo(15));
            Assert.That(Catalog.Items.Count(i => i.IsThrowable), Is.EqualTo(8));
            foreach (var item in Catalog.Items)
            {
                item.Validate(); Assert.That(item.HeldPrefab && item.Icon && item.CompletionEffect, Is.True, item.Id);
                Assert.That(item.PrepareSound.IsValid && item.UseSound.IsValid && item.CancelSound.IsValid, Is.True, item.Id);
                var pixels = item.Icon.GetPixels(); Assert.That(pixels.Count(p => p.a == 0), Is.GreaterThan(pixels.Length / 3));
                Assert.That(pixels.Any(p => p.a > .9f), Is.True);
                Assert.That(pixels.Where(p => p.a > 0).All(p => p.r == 1 && p.g == 1 && p.b == 1), Is.True);
                if (item.IsThrowable) Assert.That(item.ThrowablePrefab && item.Projectile && item.DetonateSound, Is.True);
            }
        }
        [Test] public void InventoryPartiallyPicksUpAndReusesFreedCells()
        {
            var inventory = new ConsumableInventory(2, 2); var plate = Item("armor_plating"); var repair = Item("armor_repair");
            Assert.That(inventory.Add(plate, 3), Is.EqualTo(2)); Assert.That(inventory.Add(repair, 1), Is.Zero);
            Assert.That(inventory.Remove(plate, 1), Is.EqualTo(1)); Assert.That(inventory.Add(repair, 9), Is.EqualTo(4));
            Assert.That(inventory.Count(plate), Is.EqualTo(1)); Assert.That(inventory.Count(repair), Is.EqualTo(4));
        }
        [Test] public void FailedAndReentrantEffectsNeverDoubleSpend()
        {
            var inventory = new ConsumableInventory(); var item = Item("first_aid"); inventory.Add(item, 2);
            Assert.That(inventory.TryCommit(item, () => false), Is.False);
            Assert.That(inventory.Count(item), Is.EqualTo(2));
            Assert.That(inventory.TryCommit(item, () => { Assert.That(inventory.TryCommit(item, () => true), Is.False); Assert.That(inventory.Remove(item, 2), Is.Zero); return true; }), Is.True);
            Assert.That(inventory.Count(item), Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => inventory.TryCommit(item, () => throw new InvalidOperationException()));
            Assert.That(inventory.Count(item), Is.EqualTo(1));
        }
        [Test] public void QuickKeysChooseCleanseThenActualRatiosAndDoNothingAtFullVitals()
        {
            var target = Target(armored: true); var inventory = new ConsumableInventory(); foreach (var item in Catalog.Items) inventory.Add(item, 1);
            Assert.That(ConsumableSelection.Medical(Catalog, inventory, target.Vitals), Is.Null);
            target.ApplyDamage(50); // Armor is lower as a fraction than life.
            Assert.That(ConsumableSelection.Medical(Catalog, inventory, target.Vitals), Is.EqualTo(Item("armor_repair")));
            target.AddTemporaryArmor(60, 60, 8);
            Assert.That(ConsumableSelection.Medical(Catalog, inventory, target.Vitals), Is.EqualTo(Item("armor_repair")));
            target.ApplyStatus(HealthStatus.Bleeding, 20);
            Assert.That(ConsumableSelection.Medical(Catalog, inventory, target.Vitals), Is.EqualTo(Item("cleanse")));
            Assert.That(inventory.Count(Item("cleanse")), Is.EqualTo(1));
        }
        [Test] public void FutureDebtDoesNotCreateCurrentHealingDemand()
        {
            var target = Target(); var inventory = new ConsumableInventory(); inventory.Add(Item("first_aid"), 2);
            target.TryActivateDeferral(); target.ApplyDamage(40);
            Assert.That(target.PendingDamage, Is.EqualTo(40));
            Assert.That(ConsumableSelection.Medical(Catalog, inventory, target.Vitals), Is.Null);
        }
        [Test] public void ArmorItemsDoNotHealAndPlatingDecaysOverEightSeconds()
        {
            var target = Target(armored: true); target.ApplyHit(HitZone.UpperChest, 40, 5); target.ApplyDamage(45);
            float hp = target.Health;
            Assert.That(MedicalEffects.Apply(Item("armor_repair"), target), Is.True); Assert.That(target.Health, Is.EqualTo(hp));
            float armor = target.Armor;
            Assert.That(MedicalEffects.Apply(Item("armor_plating"), target), Is.True);
            Assert.That(target.TemporaryArmor, Is.EqualTo(60)); target.Advance(4);
            Assert.That(target.TemporaryArmor, Is.EqualTo(30).Within(.001)); target.Advance(4);
            Assert.That(target.TemporaryArmor, Is.EqualTo(0).Within(.001)); Assert.That(target.Health, Is.EqualTo(hp)); Assert.That(target.Armor, Is.EqualTo(armor));
        }
        [Test] public void FirstAidClampsAndRecoveryContinuesThroughDamage()
        {
            var target = Target(); target.ApplyDamage(70);
            Assert.That(MedicalEffects.Apply(Item("first_aid"), target), Is.True); Assert.That(target.Health, Is.EqualTo(90));
            target.ApplyDamage(60); Assert.That(MedicalEffects.Apply(Item("recovery"), target), Is.True);
            target.Advance(2); Assert.That(target.Health, Is.EqualTo(46).Within(.01));
            target.ApplyDamage(10); target.Advance(6); Assert.That(target.Health, Is.EqualTo(84).Within(.01));
            target.Advance(1); Assert.That(target.Health, Is.EqualTo(84).Within(.01));
        }
        [Test] public void CleanseOnlyClearsBleedingPoisonAndAdrenalinePreservesDebt()
        {
            var target = Target(); target.ApplyDamage(30);
            foreach (HealthStatus status in Enum.GetValues(typeof(HealthStatus))) target.ApplyStatus(status, 50);
            MedicalEffects.Apply(Item("cleanse"), target);
            Assert.That(target.Vitals.Statuses.Bleeding + target.Vitals.Statuses.Poison, Is.Zero);
            Assert.That(target.Vitals.Statuses.Burning, Is.EqualTo(50)); Assert.That(target.Vitals.Statuses.Concussion, Is.EqualTo(50));
            Assert.That(target.Health, Is.EqualTo(80)); target.ResetTarget(); target.ApplyDamage(20);
            MedicalEffects.Apply(Item("adrenaline"), target); Assert.That(target.Health, Is.EqualTo(90));
            target.ApplyDamage(40); Assert.That(target.PendingDamage, Is.EqualTo(40));
            target.Advance(5); Assert.That(target.PendingDamage, Is.EqualTo(0).Within(.001)); Assert.That(target.Health, Is.EqualTo(50).Within(.01));
        }
        [UnityTest] public IEnumerator SprayRestoresOnlyFriendsAndOutlivesItsOwner()
        {
            yield return new EnterPlayMode();
            var world = ProjectileEffectWorld.Ensure(); var owner = Target(); var friend = Target(Vector3.right, 1); var enemy = Target(Vector3.left, 2);
            friend.ApplyDamage(60); enemy.ApplyDamage(60);
            Assert.That(MedicalEffects.Apply(Item("healing_spray"), owner), Is.True);
            owner.ApplyDamage(1000); world.Tick(2);
            Assert.That(friend.Health, Is.EqualTo(64).Within(.001)); Assert.That(enemy.Health, Is.EqualTo(40));
            world.Tick(6); Assert.That(ProjectileArea.Active, Is.Empty);
            yield return new ExitPlayMode();
        }
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float a, float b, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }
        sealed class Spawner : IThrowableSpawner
        { public bool Accept = true; public int Spawned; public bool TrySpawn(ThrowLaunch launch) { if (Accept) Spawned++; return Accept; } }
        ConsumableController Actor(out GameWeaponController weapons, out AnimationInput input)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab")); cleanup.Add(go);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animation = go.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.StateSource = null; animation.Initialize(new Ground());
            weapons = go.GetComponent<GameWeaponController>(); weapons.Initialize(); weapons.Combatant.HealthConfiguration = HealthSettings.ForArmor(ArmorClass.Medium); weapons.Combatant.HealthConfiguration.RegenerationPerSecond = 0; weapons.Combatant.ResetTarget();
            var launcher = go.AddComponent<ThrowableLauncher>(); launcher.AutomaticTick = false; launcher.Definition = Catalog.ThrowSettings;
            go.AddComponent<RigidbodyThrowableSpawner>(); go.AddComponent<ProceduralThrowAdapter>();
            var actor = go.AddComponent<ConsumableController>(); actor.Catalog = Catalog; actor.Initialize();
            input = new AnimationInput { Grounded = true, Weapon = 1, AimPoint = new Vector3(0, 1.3f, 10) };
            for (int i = 0; i < 60; i++) { weapons.Tick(1f / 60); animation.Evaluate(input, 1f / 60); }
            return actor;
        }
        [Test] public void MedicalAnimationCommitsOnceAndBlocksWeaponActions()
        {
            var actor = Actor(out var weapons, out var input); var repair = Item("armor_repair"); actor.Inventory.Add(repair, 2); actor.Target.ApplyDamage(50);
            Assert.That(actor.Prepare(repair), Is.True); Assert.That(actor.Inventory.Count(repair), Is.EqualTo(2)); Assert.That(actor.Confirm(), Is.True);
            Assert.That(weapons.RequestReload(), Is.False); int slot = weapons.CurrentIndex;
            weapons.RequestEquip((slot + 1) % weapons.Catalog.weapons.Length); Assert.That(weapons.CurrentIndex, Is.EqualTo(slot));
            for (int i = 0; i < 181; i++) { weapons.Tick(1f / 60); actor.Animation.Evaluate(input, 1f / 60); }
            Assert.That(actor.UsingMedical, Is.False); Assert.That(actor.Inventory.Count(repair), Is.EqualTo(1));
            actor.Animation.Evaluate(input, 1); Assert.That(actor.Inventory.Count(repair), Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator DamageCancelAndDisableRetainItemsAndNeverHeal()
        {
            yield return new EnterPlayMode();
            var actor = Actor(out _, out var input); var repair = Item("armor_repair"); actor.Inventory.Add(repair, 2); actor.Target.ApplyDamage(50);
            Assert.That(actor.Prepare(repair) && actor.Confirm(), Is.True); actor.Animation.Evaluate(input, .2f); actor.Target.ApplyDamage(2);
            float armor = actor.Target.Armor; for (int i = 0; i < 30; i++) actor.Animation.Evaluate(input, 1f / 60);
            Assert.That(actor.Target.Armor, Is.EqualTo(armor)); Assert.That(actor.Inventory.Count(repair), Is.EqualTo(2));
            Assert.That(actor.Prepare(repair) && actor.Confirm(), Is.True); actor.enabled = false;
            for (int i = 0; i < 240; i++) actor.Animation.Evaluate(input, 1f / 60);
            Assert.That(actor.Inventory.Count(repair), Is.EqualTo(2)); Assert.That(actor.Target.Armor, Is.EqualTo(armor));
            yield return new ExitPlayMode();
        }
        [Test] public void ThrowReleaseUsesBackpackAndFailedSpawnRetainsItsItem()
        {
            var actor = Actor(out _, out var input); var item = Item("grenade_he"); var spawner = new Spawner { Accept = false };
            actor.Launcher.BindSpawner(spawner); actor.Inventory.Add(item, 2);
            Assert.That(actor.Prepare(item) && actor.Confirm(), Is.True);
            for (int i = 0; i < 90; i++) actor.Animation.Evaluate(input, 1f / 60);
            Assert.That(actor.Inventory.Count(item), Is.EqualTo(2)); spawner.Accept = true;
            Assert.That(actor.Confirm(), Is.True);
            for (int i = 0; i < 90; i++) actor.Animation.Evaluate(input, 1f / 60);
            Assert.That(actor.Inventory.Count(item), Is.EqualTo(1)); Assert.That(spawner.Spawned, Is.EqualTo(1));
        }
        [Test] public void DeathDropsPreparedButNotAlreadySpentStockOnlyOnce()
        {
            var actor = Actor(out _, out _); var item = Item("grenade_he"); actor.Inventory.Add(item, 2); actor.Inventory.TryCommit(item, () => true);
            Assert.That(actor.Prepare(item), Is.True); actor.Target.ApplyDamage(1000); actor.Target.ApplyDamage(1000);
            Assert.That(actor.Inventory.Count(item), Is.Zero); Assert.That(Object.FindObjectsByType<ConsumablePickup>(FindObjectsSortMode.None).Sum(p => p.Count), Is.EqualTo(1));
        }
        [Test] public void ExternalAnimationCancellationCannotCompleteTreatment()
        {
            var actor = Actor(out _, out var input); var item = Item("first_aid"); actor.Inventory.Add(item, 1);
            actor.Target.ApplyHit(HitZone.UpperChest, 50, 5); float health = actor.Target.Health;
            Assert.That(actor.Prepare(item) && actor.Confirm(), Is.True); actor.Animation.CancelInteraction();
            for (int i = 0; i < 180; i++) actor.Animation.Evaluate(input, 1f / 60);
            Assert.That(actor.Inventory.Count(item), Is.EqualTo(1)); Assert.That(actor.Target.Health, Is.EqualTo(health));
        }
        [Test] public void BallisticSolverReachesSelectedLandingFromActualReleaseOrigin()
        {
            var actor = Actor(out _, out _); actor.Prepare(Item("grenade_he")); actor.SetAimPoint(new Vector3(0, 0, 12));
            var origin = new Vector3(.2f, 1.6f, .3f); var velocity = actor.SolveVelocity(origin, Vector3.forward, Vector3.right * 3);
            float t = Vector3.ProjectOnPlane(actor.AimPoint - origin, Vector3.up).magnitude / Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            var point = origin + velocity * t + Physics.gravity * (.5f * t * t);
            Assert.That(Vector3.Distance(point, actor.AimPoint), Is.LessThan(.001));
            Assert.That(velocity.magnitude, Is.EqualTo(Mathf.Sqrt(Physics.gravity.magnitude * 15)).Within(.001));
        }
        [TestCase(15f)] [TestCase(18f)] [TestCase(100f)]
        public void DistantAimStopsAtFifteenMetresEvenWithOldSerializedRange(float requestedDistance)
        {
            var go = new GameObject("Throw range"); cleanup.Add(go);
            var actor = go.AddComponent<ConsumableController>(); actor.MaximumThrowRange = 18;
            go.transform.position = new Vector3(20, 0, -10);
            actor.SetAimPoint(go.transform.position + Vector3.forward * requestedDistance);
            Assert.That(Vector3.Distance(actor.AimPoint, go.transform.position), Is.EqualTo(15).Within(.0001f));
            var origin = go.transform.position + new Vector3(.2f, 1.6f, .3f);
            var velocity = actor.SolveVelocity(origin, Vector3.forward, Vector3.right * 30);
            Assert.That(velocity, Is.EqualTo(actor.SolveVelocity(origin, Vector3.forward, Vector3.zero)));
            float time = Vector3.ProjectOnPlane(actor.AimPoint - origin, Vector3.up).magnitude / Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            Assert.That(Vector3.Distance(origin + velocity * time + Physics.gravity * (.5f * time * time), actor.AimPoint), Is.LessThan(.001f));
        }
        [Test]
        public void MovingBeforeReleaseReclampsTargetAndUsesSharedPreviewVelocity()
        {
            var actor = Actor(out _, out _); var item = Item("grenade_he");
            actor.Inventory.Add(item, 1); Assert.That(actor.Prepare(item), Is.True);
            actor.SetAimPoint(Vector3.forward * 100);
            actor.transform.position = Vector3.back * 2;
            var origin = actor.transform.position + Vector3.up * 1.6f;
            var spawner = new Spawner(); actor.Launcher.BindSpawner(spawner);
            Vector3 velocity = actor.Launcher.PreviewVelocity(origin, Vector3.forward, Vector3.right * 20);
            ThrowLaunch released = default; actor.Launcher.Released += launch => released = launch;
            Assert.That(actor.Launcher.TryThrowFrom(origin, Vector3.forward, Vector3.right * 20), Is.True);
            Assert.That(released.Velocity, Is.EqualTo(velocity));
            float time = 15 / velocity.z;
            var landing = origin + velocity * time + Physics.gravity * (.5f * time * time);
            Assert.That(Vector3.Distance(landing, actor.transform.position + Vector3.forward * 15), Is.LessThan(.001f));
        }
    }
}
