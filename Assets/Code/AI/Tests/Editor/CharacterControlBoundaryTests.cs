using System.Collections;
using Kocp.AI.Characters;
using Kocp.CharacterMotion;
using Kocp.ProceduralAnimation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.AI.Tests
{
    public sealed class AlternateCharacterCommands : MonoBehaviour, ICharacterCommandSource
    {
        public CharacterMotor Motor;
        public CharacterMotor ControlledMotor => Motor;
    }

    public sealed class CharacterControlBoundaryTests
    {
        [UnityTest]
        public IEnumerator AiSuspendsIndependentCommandSourcesAndRestoresTheirOriginalEnabledStates()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab");
            var actor = Object.Instantiate(prefab);
            var motor = actor.GetComponent<CharacterMotor>();
            var animator = actor.GetComponent<ProceduralAnimator>();
            var previous = animator.StateSource;
            var enabledSource = actor.AddComponent<AlternateCharacterCommands>(); enabledSource.Motor = motor;
            var disabledSource = actor.AddComponent<AlternateCharacterCommands>(); disabledSource.Motor = motor; disabledSource.enabled = false;
            var child = new GameObject("independent actor"); child.transform.SetParent(actor.transform);
            var unrelated = child.AddComponent<AlternateCharacterCommands>(); unrelated.Motor = child.AddComponent<CharacterMotor>();
            var adapter = actor.AddComponent<CharacterAiAdapter>();
            adapter.TakeControl(); adapter.TakeControl();
            Assert.That(enabledSource.enabled, Is.False);
            Assert.That(disabledSource.enabled, Is.False);
            Assert.That(unrelated.enabled, Is.True, "A different motor is not controlled by this AI");
            Assert.That(animator.StateSource, Is.SameAs(adapter));
            adapter.ReleaseControl(); adapter.ReleaseControl();
            Assert.That(enabledSource.enabled, Is.True);
            Assert.That(disabledSource.enabled, Is.False, "Repeated takeover must not overwrite saved enabled states");
            Assert.That(animator.StateSource, Is.SameAs(previous));
            Object.Destroy(actor);
            yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator Cleanup() { if (Application.isPlaying) yield return new ExitPlayMode(); }
    }
}
