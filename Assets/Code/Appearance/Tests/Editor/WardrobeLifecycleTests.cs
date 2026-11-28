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
        public IEnumerator WardrobeRunsAndRestoresItsAppearanceInPlayMode()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/AppearanceWardrobe.unity");
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            for (int i = 0; i < 10; i++) yield return null;
            var wardrobe = Object.FindFirstObjectByType<AppearanceWardrobe>();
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
            Assert.That(AppearanceMeshCache.Count, Is.Zero);
            appearance.enabled = true;
            yield return null;
            Assert.That(appearance.SaveJson(), Is.EqualTo(json));
            Assert.That(wardrobe.Weapons.State.Rounds, Is.EqualTo(rounds));
            LogAssert.NoUnexpectedReceived();
            Time.captureDeltaTime = 0;
            yield return new ExitPlayMode();
        }
    }
}
