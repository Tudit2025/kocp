using System.Collections;
using Kocp.Networking.Scenes;
using Kocp.PlayerControl;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.Networking.Tests
{
    public sealed class NetworkSceneLifecycleTests
    {
        [UnityTest] public IEnumerator TuningRangeServerCloneKeepsNetworkExecutionAfterStart()
        {
            yield return new EnterPlayMode();
            EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/WeaponTuningRange.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null; yield return null; yield return null;
            var bridge = new NetworkSceneBridge(true);
            var actor = bridge.SpawnPlayer(0);
            yield return null; yield return null;
            Assert.That(actor.Input.ControlsEnabled, Is.False, "A cloned scene controller must not restart local input on a server actor.");
            Assert.That(actor.Animation.StateSource, Is.TypeOf<NetworkAnimationSource>());
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator CharacterSessionEntryPreservesLocalGameplay()
        {
            yield return new EnterPlayMode();
            EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/CharacterDemo.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null; yield return null; yield return null;
            Verify("Assets/Scenes/CharacterDemo.unity");
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator SkillSessionEntryPreservesLocalGameplay()
        {
            yield return new EnterPlayMode();
            EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Skills/SkillTraining.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null; yield return null; yield return null;
            Verify("Assets/Game/Skills/SkillTraining.unity");
            yield return new ExitPlayMode();
        }
        static void Verify(string path)
        {
                var content = Resources.Load<NetworkContent>("Networking/Content");
                Assert.That(content, Is.Not.Null);
                Assert.That(content.WorldPrefab, Is.Not.Null);
                Assert.That(content.Fingerprint(path), Is.Not.Null.And.Not.Empty, path);
                Assert.That(Object.FindFirstObjectByType<NetworkSceneSession>(), Is.Not.Null);
                Assert.That(NetworkGameWorld.Current, Is.Null, "The session panel must not silently start a server or client.");
                var player = Object.FindFirstObjectByType<WeaponGameInput>();
                Assert.That(player, Is.Not.Null);
                Assert.That(player.Motor.AutomaticSimulation, Is.True);
                Assert.That(player.Weapons.HasSimulationAuthority, Is.True);
        }
    }
}
