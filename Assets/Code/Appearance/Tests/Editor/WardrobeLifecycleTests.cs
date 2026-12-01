using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Kocp.Appearance.Samples;

namespace Kocp.Appearance.Tests
{
    public sealed class WardrobeLifecycleTests
    {
        [UnityTest]
        public IEnumerator TrainingModesKeepOnlyOneInputRangeAndCameraActive()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode();
            var modes = Object.FindFirstObjectByType<Kocp.Appearance.Samples.CharacterTrainingModes>();
            Assert.That(modes, Is.Not.Null);
            for (int i = 0; i < 4; i++)
            {
                bool throwing = i % 2 == 0;
                modes.SetThrowMode(throwing);
                yield return null;
                Assert.That(modes.ThrowRange.activeInHierarchy, Is.EqualTo(throwing));
                Assert.That(modes.WeaponRange.activeInHierarchy, Is.EqualTo(!throwing));
                Assert.That(System.Array.FindAll(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None), c => c.enabled).Length, Is.EqualTo(1));
                Assert.That(System.Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None), c => c.enabled).Length, Is.EqualTo(1));
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator WardrobeRunsAndRestoresItsAppearanceInPlayMode()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            for (int i = 0; i < 10; i++) yield return null;
            var demo=Object.FindFirstObjectByType<CharacterDemoControls>();
            Assert.That(demo,Is.Not.Null);demo.OpenWardrobe();
            for(int i=0;i<3;i++)yield return null;
            var wardrobe = demo.Wardrobe;
            Assert.That(wardrobe, Is.Not.Null);
            Assert.That(wardrobe.Font, Is.Not.Null, "Wardrobe must have a usable system font.");
            var appearance = wardrobe.Appearance;
            foreach (var preset in appearance.Catalog.presets)
            {
                appearance.Apply(preset);
                for (int i = 0; i < 20; i++) yield return null;
                Assert.That(wardrobe.Animation.CurrentPose, Is.Not.Null);
                Assert.That(appearance.Target.sharedMesh, Is.Not.Null);
                Assert.That(appearance.Target.sharedMaterials.Length, Is.LessThanOrEqualTo(7));
            }
            string json = appearance.SaveJson();
            int rounds = wardrobe.Weapons.State.Rounds;
            appearance.enabled = false;
            yield return null;
            Assert.That(appearance.Target.sharedMesh,Is.Not.Null,"Disabling appearance must retain the serialized dressed outfit.");
            appearance.enabled = true;
            yield return null;
            Assert.That(appearance.SaveJson(), Is.EqualTo(json));
            Assert.That(wardrobe.Weapons.State.Rounds, Is.EqualTo(rounds));
            demo.SetOutlines(true);foreach(var character in demo.Characters)Assert.That(character.OutlineEnabled,Is.True);
            demo.CloseWardrobe();yield return null;
            Assert.That(demo.Demo.Player.ControlsEnabled,Is.True);Assert.That(wardrobe.Motor.enabled,Is.True);
            Assert.That(wardrobe.Animation.StateSource,Is.SameAs(wardrobe.Input));
            demo.OpenWardrobe();yield return null;Assert.That(appearance.SaveJson(),Is.EqualTo(json));
            demo.CloseWardrobe();demo.SetOutlines(false);
            LogAssert.NoUnexpectedReceived();
            Time.captureDeltaTime = 0;
            yield return new ExitPlayMode();
        }
    }
}
