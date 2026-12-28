using System;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponAttachmentTests
    {
        const string Root = "Assets/Game/WeaponAttachments/Holographic/";
        readonly List<Object> cleanup = new List<Object>();
        WeaponDefinition Bare => AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_hka.asset");
        WeaponDefinition Holo => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(Root + "HK416_Holographic.asset");
        T Own<T>(T value) where T : Object { cleanup.Add(value); return value; }
        WeaponDefinition Copy() => Own(Object.Instantiate(Holo));
        WeaponAttachmentDefinition Attachment(params WeaponStatModifier[] modifiers)
        {
            var attachment = Own(ScriptableObject.CreateInstance<WeaponAttachmentDefinition>());
            attachment.id = "test"; attachment.displayName = "Test"; attachment.modifiers = modifiers;
            return attachment;
        }
        [TearDown] public void Cleanup()
        { for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i]) Object.DestroyImmediate(cleanup[i]); cleanup.Clear(); }

        [Test] public void BareWeaponPreservesExistingDefinitionAndStats()
        {
            using var state = new WeaponState(Bare);
            Assert.That(state.Definition, Is.SameAs(Bare));
            Assert.That(state.Rounds, Is.EqualTo(Bare.capacity));
            Assert.That(new WeaponAttachmentHudCache().Read(state.Definition), Is.Empty);
            state.Dispose(); Assert.That(Bare, Is.Not.Null);
        }
        [Test] public void HolographicPresetChangesEffectiveAimWithoutMutatingSharedAssets()
        {
            Assert.That(Holo, Is.Not.Null, "Generate the holographic example assets first.");
            string original = EditorJsonUtility.ToJson(Holo);
            using var first = new WeaponState(Holo);
            using var second = new WeaponState(Holo);
            Assert.That(first.BaseDefinition, Is.SameAs(Holo));
            Assert.That(first.Definition, Is.Not.SameAs(Holo));
            Assert.That(first.Definition, Is.Not.SameAs(second.Definition));
            Assert.That(first.Definition.aimedHalfAngleDegrees, Is.EqualTo(Bare.aimedHalfAngleDegrees * .8f).Within(.00001f));
            Assert.That(first.Definition.spreadRecoveryRate, Is.EqualTo(Bare.spreadRecoveryRate * 1.15f).Within(.00001f));
            first.SetAccuracyState(WeaponAccuracyState.Aimed); first.RecoverGunplay(10);
            Assert.That(first.SpreadHalfAngleDegrees, Is.EqualTo(first.Definition.aimedHalfAngleDegrees).Within(.00001f));
            Assert.That(first.TryFire(0, true), Is.True);
            Assert.That(second.Rounds, Is.EqualTo(Bare.capacity));
            Assert.That(first.Definition.damage, Is.EqualTo(Bare.damage));
            Assert.That(EditorJsonUtility.ToJson(Holo), Is.EqualTo(original));
            var effective = first.Definition; first.Dispose(); first.Dispose();
            Assert.That(effective == null, Is.True); Assert.That(Holo != null, Is.True);
        }
        [Test] public void MixedModifiersHaveFixedPhasesIndependentOfSlotOrder()
        {
            var weapon = Copy(); weapon.damage = 100;
            var add = Attachment(new WeaponStatModifier(WeaponAttachmentStat.Damage, WeaponModifierOperation.FlatAdd, 10));
            var percent = Attachment(new WeaponStatModifier(WeaponAttachmentStat.Damage, WeaponModifierOperation.PercentAdd, .2f));
            var multiply = Attachment(new WeaponStatModifier(WeaponAttachmentStat.Damage, WeaponModifierOperation.Multiply, .9f));
            weapon.attachmentSlots = new[] {
                new WeaponAttachmentSlot { id = "a", attachment = add },
                new WeaponAttachmentSlot { id = "b", attachment = percent },
                new WeaponAttachmentSlot { id = "c", attachment = multiply }
            };
            using var first = new WeaponState(weapon);
            Array.Reverse(weapon.attachmentSlots);
            using var second = new WeaponState(weapon);
            Assert.That(first.Definition.damage, Is.EqualTo(118.8f).Within(.0001f));
            Assert.That(second.Definition.damage, Is.EqualTo(first.Definition.damage));
            Assert.That(weapon.damage, Is.EqualTo(100));
        }
        [Test] public void CapacityModifierIsAppliedBeforeAmmoInitializationAndReload()
        {
            var weapon = Copy(); weapon.attachmentSlots = new[] { new WeaponAttachmentSlot {
                attachment = Attachment(new WeaponStatModifier(WeaponAttachmentStat.Capacity, WeaponModifierOperation.FlatAdd, 10))
            } };
            using var state = new WeaponState(weapon);
            Assert.That(state.Rounds, Is.EqualTo(40));
            using var empty = new WeaponState(weapon, 0, 50);
            var reload = new WeaponReloadSession(empty); Assert.That(reload.Begin(), Is.True);
            reload.Tick(100); reload.Tick(100);
            Assert.That(empty.Rounds, Is.EqualTo(40)); Assert.That(empty.Reserve, Is.EqualTo(10));
        }
        [Test] public void ModelIsOptionalAndDisplayHudNeverFallsBackIntoWeaponHud()
        {
            var weapon = Copy(); var attachment = Own(Object.Instantiate(weapon.attachmentSlots[0].attachment));
            weapon.attachmentSlots[0].attachment = attachment;
            attachment.visualPrefab = null; attachment.weaponHud.icon = null;
            using var state = new WeaponState(weapon);
            var root = Own(new GameObject("weapon without attachment model"));
            WeaponAttachmentVisuals.Create(state.Definition, root.transform);
            Assert.That(root.transform.childCount, Is.Zero);
            Assert.That(attachment.displayHud.icon, Is.Not.Null);
            Assert.That(new WeaponAttachmentHudCache().Read(state.Definition), Is.Empty);
            Assert.That(state.Definition.aimedHalfAngleDegrees, Is.LessThan(Bare.aimedHalfAngleDegrees));
        }
        [Test] public void WeaponHudUsesSlotRectAndAdditionalIconAtEveryTileSize()
        {
            var cache = new WeaponAttachmentHudCache(); var entries = cache.Read(Holo);
            Assert.That(entries.Count, Is.EqualTo(1)); Assert.That(cache.Read(Holo), Is.SameAs(entries));
            var slot = Holo.attachmentSlots[0];
            Assert.That(entries[0].Icon, Is.SameAs(slot.attachment.weaponHud.icon));
            Assert.That(entries[0].Icon, Is.Not.SameAs(slot.attachment.displayHud.icon));
            var texture = Own(new Texture2D(200, 100));
            var fitted = CombatHudWeaponDrawing.Fit(new Rect(10, 20, 100, 100), texture);
            Assert.That(fitted, Is.EqualTo(new Rect(10, 45, 100, 50)));
            var placed = entries[0].Place(fitted);
            Assert.That(placed.x, Is.EqualTo(fitted.x + slot.hudRect.x * fitted.width));
            Assert.That(placed.y, Is.EqualTo(fitted.y + slot.hudRect.y * fitted.height));
            var smaller = entries[0].Place(new Rect(0, 0, fitted.width / 2, fitted.height / 2));
            Assert.That(smaller.size, Is.EqualTo(placed.size / 2));
        }
        [Test] public void ModelUsesAuthoredSlotTransform()
        {
            var model = Own(Object.Instantiate(Holo.visualPrefab));
            WeaponAttachmentVisuals.Create(Holo, model.transform);
            var child = model.transform.Find("Attachment_optic");
            Assert.That(child, Is.Not.Null);
            Assert.That(child.localPosition, Is.EqualTo(Holo.attachmentSlots[0].modelPosition));
            Assert.That(child.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(0));
        }
        [Test] public void InvalidTypeDuplicateSlotAndMissingModelAnchorAreRejected()
        {
            var weapon = Copy(); weapon.attachmentSlots[0].type = WeaponAttachmentType.Muzzle;
            Assert.Throws<InvalidOperationException>(() => new WeaponState(weapon));
            weapon.attachmentSlots[0].type = WeaponAttachmentType.Optic;
            weapon.attachmentSlots[0].modelAnchorPath = "missing";
            Assert.Throws<InvalidOperationException>(() => new WeaponState(weapon));
            weapon.attachmentSlots[0].modelAnchorPath = "";
            weapon.attachmentSlots = new[] { weapon.attachmentSlots[0], weapon.attachmentSlots[0] };
            Assert.Throws<InvalidOperationException>(() => new WeaponState(weapon));
        }
        [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)] [TestCase(-1f)]
        public void InvalidMultipliersAreRejected(float value)
        {
            var weapon = Copy(); weapon.attachmentSlots[0].attachment = Attachment(
                new WeaponStatModifier(WeaponAttachmentStat.AimedHalfAngle, WeaponModifierOperation.Multiply, value));
            Assert.Throws<InvalidOperationException>(() => new WeaponState(weapon));
        }
        [Test] public void IllegalFinalStatsAreRejectedWithoutClampingAwayConfigurationErrors()
        {
            var weapon = Copy(); weapon.attachmentSlots[0].attachment = Attachment(
                new WeaponStatModifier(WeaponAttachmentStat.AimedHalfAngle, WeaponModifierOperation.FlatAdd, 20));
            Assert.Throws<InvalidOperationException>(() => new WeaponState(weapon));
            Assert.That(weapon.aimedHalfAngleDegrees, Is.EqualTo(Bare.aimedHalfAngleDegrees));
        }
        sealed class ShotWorld : IWeaponShotWorld
        {
            public WeaponFireContext Context;
            public GunplayShot Resolve(WeaponFireContext context)
            {
                Context = context;
                return GunplayResolver.Resolve(context.Definition, context.Origin, context.Cursor,
                    context.BloomDegrees, context.Suppression, Array.Empty<DamageableTarget>(), null, context.Seed,
                    stanceSpreadDegrees: context.StanceSpreadDegrees);
            }
        }
        [Test] public void ActualShotResolverReceivesModifiedSpread()
        {
            using var system = new WeaponSystem(new[] { Holo }); var world = new ShotWorld();
            system.SetCommand(false, false, false, Vector3.forward * 20, aiming: true); system.Tick(10);
            system.SetCommand(true, true, false, Vector3.forward * 20, aiming: true); system.Tick(0);
            Assert.That(system.ProcessFire(world, Vector3.zero, Vector3.zero), Is.True);
            Assert.That(world.Context.Definition, Is.SameAs(system.State.Definition));
            Assert.That(system.LastShot.SpreadHalfAngleDegrees, Is.EqualTo(Bare.aimedHalfAngleDegrees * .8f).Within(.00001f));
        }
        [Test] public void CharacterPresetCreatesSightAndReleasesEffectiveDefinition()
        {
            var actor = Own(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "HolographicPlayer.prefab")));
            var controller = actor.GetComponent<GameWeaponController>(); controller.Initialize();
            Assert.That(controller.Equipped.transform.Find("Attachment_optic"), Is.Not.Null);
            Assert.That(controller.State.BaseDefinition, Is.SameAs(Holo));
            Assert.That(controller.State.Definition.aimedHalfAngleDegrees, Is.LessThan(Bare.aimedHalfAngleDegrees));
            var effective = controller.State.Definition;
            // EditMode does not run ordinary MonoBehaviour lifecycle callbacks.
            typeof(GameWeaponController).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(controller, null);
            Object.DestroyImmediate(actor);
            Assert.That(effective == null, Is.True);
            Assert.That(Holo != null, Is.True);
        }
    }
}
