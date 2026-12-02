using System;
using System.Linq;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.PlayerVisualHints.Combat;
using Kocp.Throwables.Combat;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Architecture.Tests
{
    public sealed class ModuleBoundaryTests
    {
        [Test] public void WeaponLogicAndCombatAdaptersDoNotRequireCharacterAnimationOrSamples()
        {
            foreach (var type in new[] { typeof(WeaponState), typeof(DamageableTarget), typeof(CharacterMotor),
                typeof(ThrowableDamageAdapter), typeof(CombatPlayerVisualSource) })
            {
                var dependencies = type.Assembly.GetReferencedAssemblies().Select(a => a.Name);
                Assert.That(dependencies.Any(name => name.Contains("ProceduralAnimation") || name.EndsWith(".Samples") ||
                    name == "Unity.InputSystem" || name == "Kocp.WeaponGameplay.Characters"), Is.False, type.FullName);
            }
        }
        [Test] public void MovedScriptsStillResolveToTheirRuntimeTypes()
        {
            AssertScript("Assets/Code/Combat/Runtime/DamageableTarget.cs", typeof(DamageableTarget));
            AssertScript("Assets/Code/CharacterMotion/Runtime/CharacterMotor.cs", typeof(CharacterMotor));
            AssertScript("Assets/Code/Throwables/Combat/ThrowableDamageAdapter.cs", typeof(ThrowableDamageAdapter));
            AssertScript("Assets/Code/PlayerVisualHints/Combat/CombatPlayerVisualSource.cs", typeof(CombatPlayerVisualSource));
        }
        static void AssertScript(string path, Type type)
        {
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            Assert.That(script, Is.Not.Null, path);
            Assert.That(script.GetClass(), Is.EqualTo(type), path);
        }
        [Test] public void OnlyCurrentScenesAndNoRetiredBodiesAreShipped()
        {
            var expected = new[] { "Assets/Scenes/AppearanceWardrobe.unity", "Assets/Scenes/CharacterDemo.unity", "Assets/Scenes/ParkPrototype03.unity", "Assets/Scenes/WorldMapDemo.unity" };
            var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path).ToArray();
            Assert.That(scenes, Is.EqualTo(expected));
            Assert.That(EditorBuildSettings.scenes.Select(scene => scene.path), Is.EquivalentTo(expected));
            Assert.That(EditorBuildSettings.scenes.All(scene => scene.enabled), Is.True);
            foreach (string path in expected)
                Assert.That(AssetDatabase.GetDependencies(path, true).Any(dependency =>
                    dependency.StartsWith("Assets/Art/Characters/Prototype01/") || dependency.StartsWith("Assets/Art/Characters/Prototype02/") ||
                    dependency.StartsWith("Assets/Art/Characters/Appearance/") || dependency.StartsWith("Assets/Game/Appearance/")), Is.False, path);
        }
        [Test] public void GamePrefabsHaveNoMissingScriptsAfterAssemblyMoves()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject), Is.Zero, path + "/" + node.name);
            }
        }
        [TestCase("Assets/Scenes/CharacterDemo.unity")]
        [TestCase("Assets/Scenes/ParkPrototype03.unity")]
        [TestCase("Assets/Scenes/AppearanceWardrobe.unity")]
        [TestCase("Assets/Scenes/WorldMapDemo.unity")]
        public void PlayableScenesHaveNoMissingScripts(string path)
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(path);
                foreach (var root in scene.GetRootGameObjects())
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject), Is.Zero, path + "/" + node.name);
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); }
        }
    }
}
