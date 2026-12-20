using System.Linq;
using Kocp.Combat.CharacterMotion;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Combat.Tests
{
    public sealed class HealthAssetTests
    {
        [Test] public void SavedCombatCharactersUseNewHealthConfigurationAndExplicitMovementAdapter()
        {
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/ParkPrototype03/Characters" })
                .Select(AssetDatabase.GUIDToAssetPath).Concat(new[] { "Assets/Game/Weapons/Player_Weapons.prefab", "Assets/Game/Throwables/Prefabs/Player_ThrowableSample.prefab" });
            foreach (var path in paths)
            {
                var actor = AssetDatabase.LoadAssetAtPath<GameObject>(path); var target = actor.GetComponent<DamageableTarget>();
                Assert.That(target, Is.Not.Null, path); Assert.That(target.HealthConfiguration.MaximumHealth, Is.EqualTo(100), path);
                Assert.That(target.HealthConfiguration.MaximumArmor, Is.EqualTo(90), path);
                Assert.That(target.HealthConfiguration.ArmorGrade, Is.EqualTo(3), path);
                var adapter = actor.GetComponent<HealthMovementAdapter>(); Assert.That(adapter, Is.Not.Null, path);
                Assert.That(adapter.Target, Is.SameAs(target), path); Assert.That(adapter.Motor, Is.Not.Null, path);
            }
        }

        [Test] public void SavedTrainingTargetsCoverAllThreeArmorClasses()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
                var targets = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DamageableTarget>(true))
                    .Where(target => target.name.StartsWith("PracticeTarget_")).OrderBy(target => target.name).ToArray();
                Assert.That(targets.Length, Is.EqualTo(3));
                for (int i = 0; i < targets.Length; i++)
                {
                    Assert.That(targets[i].HealthConfiguration.MaximumHealth, Is.EqualTo(100));
                    Assert.That(targets[i].HealthConfiguration.MaximumArmor, Is.EqualTo(new[] { 50, 90, 130 }[i]));
                    Assert.That(targets[i].HealthConfiguration.ArmorGrade, Is.EqualTo(i + 2));
                }
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); }
        }
    }
}
