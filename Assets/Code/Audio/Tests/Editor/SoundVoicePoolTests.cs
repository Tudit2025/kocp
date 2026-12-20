using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.Audio.Tests
{
    public sealed class SoundVoicePoolTests
    {
        [UnityTest]
        public IEnumerator ReusedVoiceResetsSpatialPolicyAndReleaseFreesCapacity()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            var root = new GameObject("shared playback");
            var clip = AudioClip.Create("pool test", 480000, 1, 48000, false);
            var pool = new SoundVoicePool(root.transform, 1);
            var curve = AnimationCurve.Linear(0, 1, 1, 0);
            var first = pool.Play(new SoundVoiceRequest(clip, Vector3.right, 1, -3, 1, 2, 70, 80, 1, rolloff: curve));
            Assert.That(first, Is.Not.Null); Assert.That(first.rolloffMode, Is.EqualTo(AudioRolloffMode.Custom));
            Assert.That(pool.Play(new SoundVoiceRequest(clip, Vector3.zero, 1, 0, 0, 1, 10, 128, 2)), Is.Null);
            pool.ReleaseEmitter(1);
            var second = pool.Play(new SoundVoiceRequest(clip, Vector3.left, .95f, -6, 0, 1, 10, 128, 2));
            Assert.That(second, Is.SameAs(first)); Assert.That(second.rolloffMode, Is.EqualTo(AudioRolloffMode.Linear));
            Assert.That(second.spatialBlend, Is.Zero); Assert.That(second.transform.position, Is.EqualTo(Vector3.left));
            Assert.That(pool.Stolen, Is.Zero);
            pool.Muted = true; pool.Tick(.1f); Assert.That(second.mute, Is.True);
            pool.StopAll(); pool.Muted = false;
            Assert.That(pool.Play(new SoundVoiceRequest(clip, Vector3.zero, 1, 0, 1, 1, 10, 255)), Is.Not.Null);
            Assert.That(pool.Stolen, Is.Zero); Assert.That(root.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(1));
            Object.Destroy(root); Object.Destroy(clip);
            yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator Cleanup() { if (Application.isPlaying) yield return new ExitPlayMode(); }
    }
}
