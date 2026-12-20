using System.Linq;
using Kocp.Combat;
using Kocp.Throwables.Combat;
using Kocp.Throwables.Samples;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Throwables.Tests
{
    public sealed class ThrowableTargetBoundaryTests
    {
        [SetUp] public void EmptyScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        [Test]
        public void LegacyTrainingTargetHasOneHealthOwnerAndOneBlastReceiver()
        {
            var root = new GameObject("legacy target");
            var blast = new GameObject("blast");
            try
            {
                var label = root.AddComponent<ThrowableSampleTarget>(); label.Initialize(); label.Initialize();
                Assert.That(root.GetComponents<DamageableTarget>().Length, Is.EqualTo(1));
                Assert.That(root.GetComponents<MonoBehaviour>().OfType<IThrowableHitReceiver>().Count(), Is.EqualTo(1));
                root.AddComponent<BoxCollider>(); root.AddComponent<SphereCollider>();
                var effect = blast.AddComponent<RadialDamageEffect>(); effect.MaximumDamage = 20; effect.RequireLineOfSight = false;
                Physics.SyncTransforms();
                effect.Execute(new ThrowableDetonation(null, Vector3.zero));
                Assert.That(label.Health, Is.EqualTo(80).Within(.001f));
                Assert.That(label.HitCount, Is.EqualTo(1), "Multiple colliders cannot double-commit blast damage");
                label.Combatant.ApplyDamage(10);
                Assert.That(label.Health, Is.EqualTo(70).Within(.001f), "Other attack types share the same health");
                label.ResetHealth();
                Assert.That(label.Combatant.Health, Is.EqualTo(100)); Assert.That(label.HitCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(blast); }
        }
        [Test]
        public void AddingTrainingLabelPreservesExistingCombatState()
        {
            var root = new GameObject("existing target");
            try
            {
                var target = root.AddComponent<DamageableTarget>(); target.MaximumHealth = 150; target.ResetTarget(); target.ApplyDamage(25);
                var label = root.AddComponent<ThrowableSampleTarget>(); label.Initialize();
                Assert.That(label.Combatant, Is.SameAs(target));
                Assert.That(label.MaximumHealth, Is.EqualTo(150)); Assert.That(label.Health, Is.EqualTo(125));
                Assert.That(label.HitCount, Is.EqualTo(1)); Assert.That(root.GetComponents<ThrowableDamageAdapter>().Length, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
