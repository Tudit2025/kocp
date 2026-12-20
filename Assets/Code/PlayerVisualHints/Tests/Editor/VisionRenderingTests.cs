using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using System.Collections;
using System.IO;
using Kocp.PlayerVisualHints.Vision;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class VisionRenderingTests
    {
        [UnityTest]
        public IEnumerator FogFeatureUsesRealSceneDepthAndOnlyTheBoundCamera()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            var cameraRoot = new GameObject("Fog integration camera");
            var camera = cameraRoot.AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 20;
            camera.transform.SetPositionAndRotation(new Vector3(0, 30, 10), Quaternion.Euler(90, 0, 0));
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            var surface = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            surface.Create(); camera.targetTexture = surface;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0, -.5f, 10); ground.transform.localScale = new Vector3(100, 1, 100);
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); material.SetColor("_BaseColor", Color.black);
            ground.GetComponent<Renderer>().sharedMaterial = material;
            var hint = cameraRoot.AddComponent<ScreenSpaceVisionHint>(); hint.ViewCamera = camera;
            hint.HatchColor = Color.clear; hint.FogColor = Color.white;
            var pixels = new Texture2D(512, 512, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            try
            {
                hint.Present(new PlayerVisualState(Vector3.zero));
                yield return null; yield return null;
                RenderTexture.active = surface; pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); pixels.Apply();
                foreach (float distance in new[] { 10f, 15, 20, 25 })
                {
                    var p = camera.WorldToViewportPoint(new Vector3(0, 0, distance));
                    float red = pixels.GetPixel((int)(p.x * 512), (int)(p.y * 512)).r;
                    float expected = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(15, 25, distance));
                    // A linear RT avoids display conversion, but tolerate half-pixel world reconstruction.
                    Assert.That(red, Is.EqualTo(expected).Within(.04f), "World distance " + distance);
                }
                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PlayerVisualHints"));
                Directory.CreateDirectory(output); File.WriteAllBytes(Path.Combine(output, "DistanceFog.png"), pixels.EncodeToPNG());
                hint.Hide(); yield return null; yield return null;
                RenderTexture.active = surface; pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); pixels.Apply();
                Assert.That(pixels.GetPixel(256, 450).r, Is.LessThan(.02f), "Unbound views retain their original scene color");
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null;
                hint.ReleaseResources(); Object.Destroy(cameraRoot); Object.Destroy(ground);
                Object.Destroy(material); Object.Destroy(pixels); surface.Release(); Object.Destroy(surface);
            }
            yield return new ExitPlayMode();
        }
        [UnityTearDown] public IEnumerator LeavePlayMode()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyDepthOccludedPixelsReceiveTheFactionTint(bool friendly)
        {
            var highlight = new Material(Resources.Load<Shader>("PlayerVisualHints/OccludedCharacter"));
            var opaque = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var mesh = quad.GetComponent<MeshFilter>().sharedMesh;
            var surface = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var pixels = new Texture2D(128, 128, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            var command = new CommandBuffer();
            try
            {
                Color tint = friendly ? new Color(.025f, .26f, .075f, 1) : new Color(.32f, .025f, .035f, 1);
                highlight.SetColor("_OccludedTint", tint); opaque.SetColor("_BaseColor", Color.blue);
                surface.Create(); command.SetRenderTarget(surface); command.ClearRenderTarget(true, true, Color.black);
                command.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-1, 1, -1, 1, .1f, 10));
                var actor = Matrix4x4.TRS(new Vector3(0, 0, -3), Quaternion.identity, Vector3.one * 1.5f);
                command.DrawMesh(mesh, actor, opaque, 0, 0);
                // Cover the left half of an otherwise visible target.
                command.DrawMesh(mesh, Matrix4x4.TRS(new Vector3(-.5f, 0, -2), Quaternion.identity, new Vector3(1, 2, 1)), opaque, 0, 0);
                command.DrawMesh(mesh, actor, highlight, 0, 0);
                Graphics.ExecuteCommandBuffer(command);
                RenderTexture.active = surface; pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0); pixels.Apply();
                Color covered = pixels.GetPixel(40, 64), exposed = pixels.GetPixel(88, 64);
                Color expected = QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint;
                Assert.That(covered.r, Is.EqualTo(expected.r).Within(.01f));
                Assert.That(covered.g, Is.EqualTo(expected.g).Within(.01f));
                Assert.That(exposed.b, Is.GreaterThan(.9f), "Exposed pixels retain their original material");
                Assert.That(exposed.r, Is.LessThan(.03f));
            }
            finally
            {
                RenderTexture.active = previous; command.Release(); surface.Release();
                Object.DestroyImmediate(surface); Object.DestroyImmediate(pixels); Object.DestroyImmediate(quad);
                Object.DestroyImmediate(highlight); Object.DestroyImmediate(opaque);
            }
        }

        [Test]
        public void VisionShadersCompileAndBothRendererAssetsIncludeTheFeature()
        {
            foreach (string name in new[] { "OccludedCharacter", "DistanceFog" })
            {
                var shader = Resources.Load<Shader>("PlayerVisualHints/" + name);
                Assert.That(shader, Is.Not.Null);
                Assert.That(ShaderUtil.ShaderHasError(shader), Is.False, name);
            }
            foreach (string path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                bool found = false;
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset && asset.GetType().Name == "PlayerVisionRendererFeature") found = true;
                Assert.That(found, Is.True, path);
            }
        }

        [Test]
        public void FogShaderLeaves15MetresClearAndProgressivelyFadesTo25Metres()
        {
            var material = new Material(Resources.Load<Shader>("PlayerVisualHints/DistanceFog"));
            var depth = new Texture2D(4, 1, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point };
            var surface = new RenderTexture(128, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var pixels = new Texture2D(128, 32, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            var previousMatrix = Shader.GetGlobalMatrix("unity_MatrixInvVP");
            var command = new CommandBuffer();
            try
            {
                // Synthetic depth reconstructs z=10,15,20,25m, independently of the camera position.
                float[] distances = { 10, 15, 20, 25 };
                for (int x = 0; x < 4; x++) depth.SetPixel(x, 0, new Color(distances[x] / 30, 0, 0, 1));
                depth.Apply(); surface.Create();
                var inverse = Matrix4x4.zero; inverse.m22 = 30; inverse.m33 = 1;
                material.SetVector("_VisionOrigin", Vector4.zero);
                material.SetVector("_FogRange", new Vector4(15, 10, 0, 0)); material.SetColor("_FogColor", Color.white);
                command.SetRenderTarget(surface); command.ClearRenderTarget(false, true, Color.black);
                command.SetGlobalMatrix("unity_MatrixInvVP", inverse);
                command.SetGlobalTexture("_BlitTexture", depth);
                command.SetGlobalVector("_BlitScaleBias", new Vector4(1, 1, 0, 0));
                command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
                Graphics.ExecuteCommandBuffer(command);
                RenderTexture.active = surface; pixels.ReadPixels(new Rect(0, 0, 128, 32), 0, 0); pixels.Apply();
                Assert.That(pixels.GetPixel(16, 16).r, Is.LessThan(.02f));
                Assert.That(pixels.GetPixel(48, 16).r, Is.LessThan(.02f), "15m is still clear");
                Assert.That(pixels.GetPixel(80, 16).r, Is.EqualTo(.5f).Within(.03f));
                Assert.That(pixels.GetPixel(112, 16).r, Is.GreaterThan(.98f));
            }
            finally
            {
                Shader.SetGlobalMatrix("unity_MatrixInvVP", previousMatrix); RenderTexture.active = previous;
                command.Release(); surface.Release(); Object.DestroyImmediate(surface);
                Object.DestroyImmediate(material); Object.DestroyImmediate(depth); Object.DestroyImmediate(pixels);
            }
        }
    }
}
