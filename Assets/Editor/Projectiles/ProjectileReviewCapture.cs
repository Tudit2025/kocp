using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Editor
{
    public static class ProjectileReviewCapture
    {
        public static void Capture()
        {
            var catalog = ProjectileCatalog.Load();
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Projectile review"); SceneManager.MoveGameObjectToScene(root, scene);
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); material.SetColor("_BaseColor", new Color(.18f, .21f, .23f));
            var old = RenderTexture.active;
            var target = RenderTexture.GetTemporary(720, 540, 24);
            var image = new Texture2D(720, 540, TextureFormat.RGB24, false);
            try
            {
                var camera = new GameObject("Review camera").AddComponent<Camera>(); camera.transform.SetParent(root.transform); camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.035f, .05f, .065f);
                camera.orthographic = true; camera.orthographicSize = 2.3f; camera.nearClipPlane = .01f; camera.farClipPlane = 40;
                camera.transform.position = new Vector3(0, 7, -5); camera.transform.LookAt(Vector3.up * .3f); camera.targetTexture = target;
                var sun = new GameObject("Review light").AddComponent<Light>(); sun.transform.SetParent(root.transform);
                sun.type = LightType.Directional; sun.intensity = 2; sun.transform.rotation = Quaternion.Euler(45, -35, 0);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.SetParent(root.transform);
                floor.transform.position = Vector3.down * .15f; floor.transform.localScale = new Vector3(9, .2f, 8); floor.GetComponent<Renderer>().sharedMaterial = material;
                void Save(string name)
                {
                    camera.Render(); RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 720, 540), 0, 0); image.Apply();
                    File.WriteAllBytes(ProjectileLibraryBuilder.Root + "/Preview/" + name + ".png", image.EncodeToPNG());
                }
                var blast = Object.Instantiate(catalog.Rocket.ExplosionPrefab, root.transform);
                blast.useAutoRandomSeed = false; blast.randomSeed = 21;
                foreach (float time in new[] { .08f, .25f, .65f, 1.3f })
                {
                    blast.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); blast.Simulate(time, true, true, false);
                    Save("Explosion-" + time.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                }
                Object.DestroyImmediate(blast.gameObject);
                foreach (var profile in new[] { catalog.Rocket, catalog.ContactGrenade, catalog.Bolt })
                {
                    var trail = Object.Instantiate(profile.TrailPrefab, root.transform);
                    var body = Object.Instantiate(profile.BodyPrefab, root.transform);
                    trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    trail.useAutoRandomSeed = false; trail.randomSeed = 17;
                    for (int i = 0; i < 45; i++)
                    {
                        trail.transform.position = new Vector3(-2 + i * .08f, .55f, 0);
                        trail.transform.rotation = Quaternion.LookRotation(Vector3.right);
                        trail.Simulate(.02f, true, i == 0, false);
                    }
                    body.transform.SetPositionAndRotation(trail.transform.position, trail.transform.rotation);
                    Save("Trail-" + profile.name);
                    Object.DestroyImmediate(body); Object.DestroyImmediate(trail.gameObject);
                }
                camera.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = old; RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image); Object.DestroyImmediate(material); Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
