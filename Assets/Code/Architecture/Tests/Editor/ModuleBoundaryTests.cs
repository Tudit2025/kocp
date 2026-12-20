using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kocp.CharacterMotion;
using Kocp.SceneManagement.Editor;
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
        static DemoSceneCatalog.SceneEntry[] MaintainedScenes => DemoSceneCatalog.MaintainedScenes;
        static string[] MaintainedScenePaths => MaintainedScenes.Select(scene => scene.path).ToArray();
        [Test] public void SerializedProductionAssetsHaveNoUnresolvedGuidsOrMissingScripts()
        {
            var checkedGuids = new HashSet<string>();
            var extensions = new HashSet<string> { ".asset", ".prefab", ".unity", ".mat", ".controller", ".overrideController", ".renderTexture", ".playable" };
            var reference = new Regex(@"guid: ([0-9a-f]{32})");
            foreach (string path in AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && extensions.Contains(Path.GetExtension(path))))
            {
                string text = File.ReadAllText(path);
                if (!text.StartsWith("%YAML", StringComparison.Ordinal)) continue;
                Assert.That(text, Does.Not.Contain("m_Script: {fileID: 0}"), path);
                foreach (Match match in reference.Matches(text))
                {
                    string guid = match.Groups[1].Value;
                    if (guid.StartsWith("0000000000000000", StringComparison.Ordinal) || !checkedGuids.Add(guid)) continue;
                    Assert.That(AssetDatabase.GUIDToAssetPath(guid), Is.Not.Empty, path + ": unresolved " + guid);
                }
            }
        }
        [Test] public void AiCharacterAdapterDoesNotDependOnPlayerInput()
        {
            var dependencies = typeof(Kocp.AI.Characters.CharacterAiAdapter).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.That(dependencies, Does.Not.Contain("Kocp.PlayerControl"));
            Assert.That(dependencies, Does.Not.Contain("Unity.InputSystem"));
        }
        [Test] public void WeaponAudioPlaybackLivesInIntegrationRatherThanWeaponStateAssembly()
        {
            Assert.That(typeof(WeaponAudioWorld).Assembly, Is.SameAs(typeof(GameWeaponController).Assembly));
            Assert.That(typeof(WeaponAudioWorld).Assembly, Is.Not.SameAs(typeof(WeaponSystem).Assembly));
            AssertScript("Assets/Code/WeaponGameplay/Characters/WeaponAudioWorld.cs", typeof(WeaponAudioWorld));
            Assert.That(AssetDatabase.GUIDToAssetPath("126d9b91685699f45887a529f35e91e8"),
                Is.EqualTo("Assets/Code/WeaponGameplay/Characters/WeaponAudioWorld.cs"));
        }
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
            var expected = MaintainedScenePaths.OrderBy(path => path).ToArray();
            var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path).ToArray();
            Assert.That(scenes, Is.EqualTo(expected));
            Assert.That(EditorBuildSettings.scenes.Select(scene => scene.path),
                Is.EqualTo(MaintainedScenes.Where(scene => scene.inBuild).Select(scene => scene.path)));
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
        [TestCaseSource(nameof(MaintainedScenePaths))]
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
