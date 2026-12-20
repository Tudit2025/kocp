using Kocp.Combat;
using System.Collections.Generic;
using System.Linq;
using Kocp.PlayerVisualHints.Combat;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class PlayerVisualHintTests
    {
        sealed class Source : IPlayerVisualStateSource
        {
            public bool Available = true;
            public int Reads;
            public PlayerVisualState State = new PlayerVisualState(Vector3.zero, true, new PlayerVitals(80, 100, 5, 20));
            public bool TryGetVisualState(out PlayerVisualState state)
            { Reads++; state = State; return Available; }
        }

        sealed class Hint : IPlayerVisualHint
        {
            public int Updates;
            public PlayerVisualState? State;
            public void Present(PlayerVisualState state) { Updates++; State = state; }
            public void Hide() => State = null;
        }

        readonly List<GameObject> objects = new List<GameObject>();
        GameObject Create(string name)
        {
            var obj = new GameObject(name); objects.Add(obj); return obj;
        }
        PlayerVisualHintSystem System(Source source)
        {
            var system = Create("Hints").AddComponent<PlayerVisualHintSystem>();
            system.AutomaticUpdate = false; system.Bind(source); return system;
        }

        [TearDown]
        public void Cleanup()
        {
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void RuntimeAssemblyDoesNotReferenceGameplaySamplesOrInput()
        {
            var names = typeof(PlayerVisualHintSystem).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.That(names.Any(n => n.StartsWith("Kocp.") || n == "Unity.InputSystem"), Is.False);
        }

        [Test]
        public void OneSnapshotFeedsIndependentViewsAndDuplicateRegistrationIsIgnored()
        {
            var source = new Source(); var system = System(source); var a = new Hint(); var b = new Hint();
            system.Register(a); system.Register(a); system.Register(b); system.Tick();
            Assert.That(source.Reads, Is.EqualTo(1));
            Assert.That(a.Updates, Is.EqualTo(1)); Assert.That(b.Updates, Is.EqualTo(1));
            system.Unregister(a); system.Tick();
            Assert.That(a.State.HasValue, Is.False); Assert.That(a.Updates, Is.EqualTo(1));
            Assert.That(b.Updates, Is.EqualTo(2));
        }

        [Test]
        public void RebindingImmediatelyClearsOldActorAndNullUnbinds()
        {
            var system = System(new Source()); var hint = new Hint(); system.Register(hint); system.Tick();
            var replacement = new Source { State = new PlayerVisualState(new Vector3(20, 1, 3)) };
            system.Bind(replacement); Assert.That(hint.State.HasValue, Is.False);
            system.Tick(); Assert.That(hint.State.Value.FeetPosition, Is.EqualTo(replacement.State.FeetPosition));
            system.Bind(null); system.Tick();
            Assert.That(hint.State.HasValue, Is.False); Assert.That(system.CurrentState.HasValue, Is.False);
        }

        [Test]
        public void HideDisableAndMissingActorClearViewsAndReenableRecovers()
        {
            var source = new Source(); var system = System(source); var hint = new Hint(); system.Register(hint);
            system.Tick(); system.Visible = false; system.Tick(); Assert.That(hint.State.HasValue, Is.False);
            system.Visible = true; system.Tick(); Assert.That(hint.State.HasValue, Is.True);
            // EditMode does not dispatch MonoBehaviour lifecycle callbacks; scene tests cover OnDisable.
            system.enabled = false; system.Tick(); Assert.That(hint.State.HasValue, Is.False);
            system.enabled = true; system.Tick(); Assert.That(hint.State.HasValue, Is.True);
            source.Available = false; system.Tick(); Assert.That(hint.State.HasValue, Is.False);
        }

        [Test]
        public void NonFinitePositionHidesInsteadOfMovingTransforms()
        {
            var source = new Source(); var system = System(source); var hint = new Hint(); system.Register(hint);
            system.Tick(); source.State = new PlayerVisualState(new Vector3(float.NaN, 0, 0)); system.Tick();
            Assert.That(hint.State.HasValue, Is.False);
        }

        [Test]
        public void MarkerPreservesAuthoredOffsetRotationScaleAndParentVisibility()
        {
            var source = new Source(); var system = System(source);
            var marker = Create("Existing ring").transform;
            marker.rotation = Quaternion.Euler(0, 30, 0); marker.localScale = Vector3.one * 2;
            var ring = system.gameObject.AddComponent<PlayerSelectionRingHint>(); ring.Marker = marker;
            ring.WorldOffset = new Vector3(-3, .07f, 2); system.Register(ring);
            var group = Create("Markers"); marker.SetParent(group.transform, true);
            var rotation = marker.rotation; var scale = marker.localScale;
            foreach (var feet in new[] { Vector3.zero, new Vector3(2, 4, 6), new Vector3(-100, 0, 200), Vector3.zero })
            {
                source.State = new PlayerVisualState(feet); system.Tick();
                Assert.That(marker.position, Is.EqualTo(feet + ring.WorldOffset));
                Assert.That(marker.rotation, Is.EqualTo(rotation)); Assert.That(marker.localScale, Is.EqualTo(scale));
            }
            group.SetActive(false); system.Tick(); Assert.That(marker.gameObject.activeInHierarchy, Is.False);
            group.SetActive(true); system.Tick(); Assert.That(marker.gameObject.activeInHierarchy, Is.True);
            source.State = new PlayerVisualState(Vector3.zero, false); system.Tick();
            Assert.That(marker.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void HealthIsOptionalAndDeathIsStillDisplayed()
        {
            var source = new Source(); var system = System(source);
            var health = system.gameObject.AddComponent<PlayerHealthHint>(); system.Register(health); system.Tick();
            Assert.That(health.DisplayText, Is.EqualTo("生命 80/100   护甲 5/20"));
            source.State = new PlayerVisualState(Vector3.zero, true, new PlayerVitals(0, 100)); system.Tick();
            Assert.That(health.Vitals.HasValue, Is.True); Assert.That(health.Vitals.Value.HealthFraction, Is.Zero);
            source.State = new PlayerVisualState(Vector3.zero); system.Tick();
            Assert.That(health.Vitals.HasValue, Is.False); Assert.That(health.DisplayText, Is.Empty);
        }

        [Test]
        public void InvalidVitalsAreBoundedAtPresentationBoundary()
        {
            var value = new PlayerVitals(200, 100, -1, float.PositiveInfinity);
            Assert.That(value.HealthFraction, Is.EqualTo(1)); Assert.That(value.Armor, Is.Zero); Assert.That(value.MaximumArmor, Is.Zero);
            value = new PlayerVitals(float.NaN, float.NaN);
            Assert.That(value.Health, Is.Zero); Assert.That(value.HealthFraction, Is.Zero);
        }

        [Test]
        public void DeferredDamageIsVisibleWithoutSubtractingItFromActualHealth()
        {
            var source = new Source { State = new PlayerVisualState(Vector3.zero, true, new PlayerVitals(100, 100, 50, 90, 20, 120)) };
            var system = System(source); var hint = system.gameObject.AddComponent<PlayerHealthHint>(); system.Register(hint); system.Tick();
            Assert.That(hint.Vitals.Value.HealthFraction, Is.EqualTo(1)); Assert.That(hint.Vitals.Value.HasLethalDebt, Is.True);
            Assert.That(hint.DisplayText, Does.Contain("临时甲 20")); Assert.That(hint.DisplayText, Does.Contain("待扣伤害 120"));
            Assert.That(hint.DisplayText, Does.Contain("需要治疗"));
        }

        [Test]
        public void DisabledOrDestroyedViewDoesNotStopOtherHints()
        {
            var system = System(new Source()); var hint = new Hint();
            var health = Create("Health").AddComponent<PlayerHealthHint>(); system.Register(health); system.Register(hint);
            system.Tick(); health.enabled = false; system.Tick();
            Assert.That(health.Vitals.HasValue, Is.False); Assert.That(hint.State.HasValue, Is.True);
            health.enabled = true; system.Tick(); Assert.That(health.Vitals.HasValue, Is.True);
            Object.DestroyImmediate(health.gameObject); Assert.DoesNotThrow(system.Tick);
            Assert.That(hint.State.HasValue, Is.True);
        }

        [Test]
        public void VitalsUseCurrentLifeLimitsUntilAnExplicitReset()
        {
            var actor = Create("Player");
            var combatant = actor.AddComponent<DamageableTarget>();
            combatant.HealthConfiguration.TemporaryArmorLimit = 30;
            combatant.ResetTarget();
            var source = Create("Source").AddComponent<CombatPlayerVisualSource>();
            source.Actor = actor.transform; source.Combatant = combatant;
            combatant.HealthConfiguration.TemporaryArmorLimit = 60;
            Assert.That(source.TryGetVisualState(out var before), Is.True);
            Assert.That(before.Vitals.Value.MaximumTemporaryArmor, Is.EqualTo(30));
            combatant.ResetTarget();
            Assert.That(source.TryGetVisualState(out var after), Is.True);
            Assert.That(after.Vitals.Value.MaximumTemporaryArmor, Is.EqualTo(60));
        }

        [Test]
        public void WeaponAdapterObservesDamageArmorDeathAndResetWithoutChangingGameplay()
        {
            var actor = Create("Player"); var combatant = actor.AddComponent<DamageableTarget>();
            combatant.MaximumHealth = 100; combatant.MaximumArmor = 20;  combatant.ResetTarget();
            var system = System(null); var source = system.gameObject.AddComponent<CombatPlayerVisualSource>();
            source.Actor = actor.transform; source.Combatant = combatant; system.Bind(source);
            var health = system.gameObject.AddComponent<PlayerHealthHint>(); system.Register(health);
            combatant.ApplyHit(HitZone.UpperChest, 50, 0); system.Tick();
            Assert.That(health.Vitals.Value.Health, Is.EqualTo(70)); Assert.That(health.Vitals.Value.Armor, Is.Zero);
            combatant.ApplyDamage(1000); system.Tick(); Assert.That(health.Vitals.Value.Health, Is.Zero);
            combatant.ResetTarget(); system.Tick(); Assert.That(health.Vitals.Value.Health, Is.EqualTo(100));
            Assert.That(health.Vitals.Value.Armor, Is.EqualTo(20)); Assert.That(combatant.HitCount, Is.Zero);
            combatant.enabled = false; system.Tick(); Assert.That(health.Vitals.HasValue, Is.False);
            Assert.That(system.CurrentState.HasValue, Is.True, "The ring can exist without vitals");
            actor.SetActive(false); system.Tick(); Assert.That(system.CurrentState.HasValue, Is.False);
        }

        [Test]
        public void DestroyedSourceClearsStaleDataDespiteInterfaceReference()
        {
            var actor = Create("Player"); var source = actor.AddComponent<CombatPlayerVisualSource>(); source.Actor = actor.transform;
            var system = System(null); system.Bind(source); var hint = new Hint(); system.Register(hint); system.Tick();
            Assert.That(hint.State.HasValue, Is.True);
            Object.DestroyImmediate(actor); Assert.DoesNotThrow(system.Tick); Assert.That(hint.State.HasValue, Is.False);
        }
    }
}
