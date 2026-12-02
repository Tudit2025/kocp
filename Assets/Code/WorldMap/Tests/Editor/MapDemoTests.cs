using System.Collections;
using System.Linq;
using System.IO;
using Kocp.Combat;
using Kocp.WorldMap.Editor;
using Kocp.WorldMap.Samples;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.WorldMap.Tests
{
    public sealed class MapDemoTests
    {
        [Test] public void ShippedSceneAndLayoutHaveAllTestCasesAndDifferentTiles()
        {
            EditorSceneManager.OpenScene(MapDemoBuilder.ScenePath);
            var controls = Object.FindFirstObjectByType<MapDemoControls>(); Assert.That(controls, Is.Not.Null);
            controls.World.Layout.Validate(); Assert.That(controls.World.Layout.Dimensions, Is.EqualTo(new Vector2Int(3,2)));
            Assert.That(controls.World.Layout.Tiles.Distinct().Count(), Is.EqualTo(3));
            Assert.That(controls.Targets.Length, Is.EqualTo(4)); Assert.That(controls.Targets.Count(x=>x.Moving), Is.EqualTo(1));
            Assert.That(EditorBuildSettings.scenes.Any(s=>s.enabled&&s.path==MapDemoBuilder.ScenePath), Is.True);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [UnityTest] public IEnumerator PlayingSceneWrapsMotorAndMovingTargetsAndDamagesAnImage()
        {
            EditorSceneManager.OpenScene(MapDemoBuilder.ScenePath);
            yield return new EnterPlayMode();
            yield return VerifyPlay();
            yield return new ExitPlayMode();
        }
        static IEnumerator VerifyPlay()
        {
            Time.captureDeltaTime = 1f/60; Time.timeScale = 1;
            yield return null; yield return null;
            var controls = Object.FindFirstObjectByType<MapDemoControls>(); controls.enabled = false;
            Assert.That(controls.World.Chunks.Count, Is.EqualTo(6));
            controls.JumpToCase(0); Physics.SyncTransforms();
            yield return null;
            CaptureView(controls.ViewCamera);
            Assert.That(controls.Shoot(new Ray(new Vector3(588,2.5f,100),Vector3.right)), Is.True);
            Assert.That(controls.Targets[0].GetComponent<DamageableTarget>().HitCount, Is.EqualTo(1));
            var replica = controls.Replicas.Replicas.First(r=>r.Authority==controls.Targets[0].GetComponent<MapEntity>());
            Assert.That(replica.GetComponent<DamageableTarget>(), Is.Null);
            int before = controls.Player.WrapCount;
            controls.Motor.SetCommand(Vector3.right,Vector3.right,true,false);
            for (int i = 0; i < 70; i++) yield return null;
            Assert.That(controls.Player.WrapCount, Is.GreaterThan(before));
            Assert.That(controls.Player.transform.position.x, Is.InRange(0,100));
            Assert.That(controls.Motor.Velocity.x, Is.GreaterThan(15));
            Assert.That(controls.Player.transform.position.y, Is.GreaterThan(-.5f), "Crossing the seam must retain ground collision.");
            controls.Motor.Stop();
            controls.JumpToCase(2); controls.Motor.SetCommand(new Vector3(1,0,1),new Vector3(1,0,1),true,false);
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(controls.Player.transform.position.x, Is.InRange(0,80)); Assert.That(controls.Player.transform.position.z, Is.InRange(0,80));
            Assert.That(controls.Targets[3].GetComponent<MapEntity>().WrapCount, Is.GreaterThan(0));
            var expected = controls.Player.transform.position + controls.ViewCamera.GetComponent<MapDemoCamera>().Offset;
            Assert.That(Vector3.Distance(controls.ViewCamera.transform.position, expected), Is.LessThan(.1f));
            controls.Motor.Stop();
            controls.JumpToCase(0);
            var targetEntity = controls.Targets[0].GetComponent<MapEntity>();
            Assert.That(controls.Replicas.Replicas.Any(r=>r.Authority==targetEntity), Is.True);
            targetEntity.gameObject.SetActive(false);
            Assert.That(controls.Replicas.Replicas.Any(r=>r.Authority==targetEntity), Is.False, "OnDisable must immediately remove image endpoints.");
            targetEntity.gameObject.SetActive(true); controls.Replicas.Refresh();
            Assert.That(controls.Replicas.Replicas.Any(r=>r.Authority==targetEntity), Is.True);
        }
        static void CaptureView(Camera camera)
        {
            var previous = RenderTexture.active; var previousTarget = camera.targetTexture;
            var render = new RenderTexture(1280,720,24); var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture = render; camera.Render(); RenderTexture.active = render;
                image.ReadPixels(new Rect(0,0,1280,720),0,0); image.Apply();
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/WorldMap")); Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory,"Scene.png"),image.EncodeToPNG());
            }
            finally { camera.targetTexture = previousTarget; RenderTexture.active = previous; Object.DestroyImmediate(image); Object.DestroyImmediate(render); }
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.captureDeltaTime = 0; Time.timeScale = 1;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }
}
