using System.IO;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Weapons.Editor
{
    // Render real particle systems in a disposable scene, without saving another gameplay scene.
    public static class WeaponParticlePreview
    {
        public static void Capture()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Particle review"); SceneManager.MoveGameObjectToScene(root, scene);
            Material backdrop = null;
            var previous = RenderTexture.active;
            RenderTexture target = null; Texture2D image = null;
            try
            {
                var library = AssetDatabase.LoadAssetAtPath<WeaponParticleLibrary>(WeaponParticleBuilder.Root + "/Resources/WeaponParticles/Library.asset");
                var camera = new GameObject("Review camera").AddComponent<Camera>(); camera.transform.SetParent(root.transform);
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.045f, .055f, .07f);
                camera.orthographic = true; camera.orthographicSize = .9f; camera.nearClipPlane = .01f; camera.farClipPlane = 20;
                camera.transform.position = new Vector3(0, 2.2f, -3.5f); camera.transform.LookAt(new Vector3(0, .2f, 0));
                backdrop = new Material(Shader.Find("Universal Render Pipeline/Unlit")); backdrop.SetColor("_BaseColor", new Color(.13f, .15f, .18f));
                for (int i = 0; i < 3; i++)
                {
                    var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube); plinth.transform.SetParent(root.transform);
                    plinth.transform.position = new Vector3((i - 1) * 1.05f, -.05f, .15f); plinth.transform.localScale = new Vector3(.94f, .1f, 1);
                    plinth.GetComponent<Renderer>().sharedMaterial = backdrop;
                }
                var flash = Object.Instantiate(library.MuzzleFlash, root.transform); Prepare(flash);
                flash.Emit(new ParticleSystem.EmitParams { position = new Vector3(-1.05f, .28f, -.15f), startSize = .65f,
                    rotation3D = new Vector3(0, 25, 15), velocity = Vector3.zero, startLifetime = .06f }, 1);
                flash.Simulate(.012f, false, false, false);
                var casing = Object.Instantiate(library.Casing, root.transform); Prepare(casing);
                for (int i = 0; i < 5; i++)
                    casing.Emit(new ParticleSystem.EmitParams { position = new Vector3(-.25f + i * .1f, .3f + i * .045f, .05f),
                        startSize = .10f, velocity = new Vector3(.6f, .3f, 0), rotation3D = new Vector3(25 + i * 30, 45, i * 60), startLifetime = 2 }, 1);
                casing.Simulate(.08f, false, false, false);
                var impact = Object.Instantiate(library.SurfaceImpact, root.transform); Prepare(impact);
                Color[] palette = { new Color(.28f, .62f, .2f), new Color(.62f, .32f, .12f), new Color(.7f, .72f, .74f) };
                for (int group = 0; group < 3; group++) for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2 / 9;
                    impact.Emit(new ParticleSystem.EmitParams { position = new Vector3(.85f + group * .2f, .12f, -.2f + group * .22f),
                        velocity = new Vector3(Mathf.Cos(a) * .5f, .8f + (i % 3) * .2f, Mathf.Sin(a) * .5f), startSize = .065f,
                        startLifetime = .55f, startColor = palette[group], rotation3D = new Vector3(i * 25, i * 40, 15) }, 1);
                }
                impact.Simulate(.12f, false, false, false);
                target = RenderTexture.GetTemporary(1440, 900, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image = new Texture2D(1440, 900, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0); image.Apply();
                int warmPixels = 0, greenPixels = 0;
                foreach (var pixel in image.GetPixels32())
                {
                    if (pixel.r > 80 && pixel.r > pixel.b * 1.5f) warmPixels++;
                    if (pixel.g > 45 && pixel.g > pixel.r * 1.3f) greenPixels++;
                }
                if (warmPixels < 100 || greenPixels < 20)
                    throw new System.InvalidOperationException("Particle preview did not render the flame/casings and colored debris.");
                Directory.CreateDirectory(WeaponParticleBuilder.Root + "/Preview");
                File.WriteAllBytes(WeaponParticleBuilder.Root + "/Preview/ParticleReview.png", image.EncodeToPNG());
                camera.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = previous;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (image) Object.DestroyImmediate(image);
                if (backdrop) Object.DestroyImmediate(backdrop);
                Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void Prepare(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var emission = ps.emission; emission.enabled = false;
            ps.useAutoRandomSeed = false; ps.randomSeed = 19;
            ps.Play();
        }
    }
}
