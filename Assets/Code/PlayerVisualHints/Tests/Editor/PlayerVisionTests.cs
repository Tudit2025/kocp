using System.Collections.Generic;
using System.IO;
using Kocp.PlayerVisualHints.Vision;
using Kocp.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class PlayerVisionTests
    {
        const int Layer = 30;
        static readonly Vector3 Feet = new Vector3(2000, 0, 2000);
        readonly List<GameObject> objects = new List<GameObject>();
        sealed class OpenSpace : IPlayerVisionOcclusion
        {
            public bool ContainsEye(Vector3 eye) => false;
            public float Trace(Vector3 eye, Vector3 direction, float distance) => distance;
        }
        GameObject Create(string name)
        {
            var obj = new GameObject(name); obj.layer = Layer; objects.Add(obj); return obj;
        }
        BoxCollider Box(Vector3 offset, Vector3 size)
        {
            var obj = Create("Vision blocker"); obj.transform.position = Feet + offset;
            var collider = obj.AddComponent<BoxCollider>(); collider.size = size; return collider;
        }
        PhysicsVisionOcclusion PhysicsQuery(Transform ignore = null) => new PhysicsVisionOcclusion { Layers = 1 << Layer, IgnoreRoot = ignore };
        static PlayerVisualState State(Vector3? forward = null) => new PlayerVisualState(Feet, forward: forward);
        static PlayerVisionModel Build(IPlayerVisionOcclusion query, Vector3? forward = null, float height = 1.6f)
        {
            var model = new PlayerVisionModel(); model.Rebuild(State(forward), 120, height, 20, 1025, query); return model;
        }
        Camera Camera(bool orthographic = true)
        {
            var camera = Create("Vision camera").AddComponent<Camera>();
            camera.orthographic = orthographic; camera.orthographicSize = 8; camera.aspect = 1;
            camera.transform.SetPositionAndRotation(Feet + Vector3.up * 12, Quaternion.Euler(90, 0, 0));
            camera.nearClipPlane = .1f; camera.farClipPlane = 100; return camera;
        }
        ScreenSpaceVisionHint Hint(Camera camera)
        {
            var hint = Create("Vision hint").AddComponent<ScreenSpaceVisionHint>();
            hint.ViewCamera = camera; hint.OccluderLayers = 1 << Layer; hint.ViewDistance = 20; return hint;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var obj in objects)
                if (obj && obj.TryGetComponent<ScreenSpaceVisionHint>(out var hint)) hint.ReleaseResources();
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void VisionNeverExceeds15MetresIncludingLegacyUnlimitedSettings()
        {
            var hint = Hint(Camera());
            foreach (float distance in new[] { 0, 15, 22, 100 })
            {
                hint.ViewDistance = distance; hint.Present(State());
                Assert.That(hint.Model.Distance, Is.EqualTo(15));
                Assert.That(hint.Model.IsVisible(Feet + Vector3.forward * 15), Is.True);
                Assert.That(hint.Model.IsVisible(Feet + Vector3.forward * 15.01f), Is.False);
            }
            hint.ViewDistance = 8; hint.Present(State());
            Assert.That(hint.Model.Distance, Is.EqualTo(8));
        }

        [TestCase(1f)]
        [TestCase(1.7777778f)]
        [TestCase(2.3333333f)]
        public void FollowCameraShows20MetresAcrossAspectRatios(float aspect)
        {
            Assert.That(PlayerViewFraming.OrthographicSize(aspect) * 2 * aspect, Is.EqualTo(20).Within(.001f));
            float distance = PlayerViewFraming.PerspectiveDistance(aspect, 60);
            Assert.That(2 * distance * Mathf.Tan(30 * Mathf.Deg2Rad) * aspect, Is.EqualTo(20).Within(.001f));
        }

        [Test]
        public void ForwardFanAndRoundedSidesTurnWithThePlayer()
        {
            var model = Build(new OpenSpace());
            foreach (float angle in new[] { -59f, 0, 59f })
                Assert.That(model.IsVisible(Feet + Quaternion.Euler(0, angle, 0) * Vector3.forward * 5), Is.True);
            foreach (float angle in new[] { -85f, 85f, 180f })
                Assert.That(model.IsVisible(Feet + Quaternion.Euler(0, angle, 0) * Vector3.forward * 5), Is.False);
            model = Build(new OpenSpace(), Vector3.right);
            Assert.That(model.IsVisible(Feet + Vector3.right * 5), Is.True);
            Assert.That(model.IsVisible(Feet + Vector3.forward * 5), Is.False);
        }

        [Test]
        public void FlipperHasShortRearArcAndTangentSidesWithin15Metres()
        {
            var model = Build(new OpenSpace());
            Assert.That(model.IsVisible(Feet - Vector3.forward * 2), Is.True);
            Assert.That(model.IsVisible(Feet - Vector3.forward * 2.01f), Is.False);
            Assert.That(model.IsVisible(Feet + Vector3.right * 3.9f), Is.True);
            Assert.That(model.IsVisible(Feet + Vector3.right * 4.1f), Is.False);
            foreach (float bearing in new[] { -179.9f, 179.9f, -180, 180 })
                Assert.That(model.IsVisible(Feet + Quaternion.Euler(0, bearing, 0) * Vector3.forward * 1.9f), Is.True,
                    "The rear texture seam must not create a blind slit");
            Assert.That(HorizontalFieldOfView.ReachAtAngle(90, 120, 15), Is.EqualTo(4).Within(.001f));
            Assert.That(HorizontalFieldOfView.ReachAtAngle(120, 120, 15), Is.EqualTo(2.3094f).Within(.001f));
            float previous = 15;
            for (int bearing = 0; bearing <= 180; bearing++)
            {
                float reach = HorizontalFieldOfView.ReachAtAngle(bearing, 120, 15);
                Assert.That(reach, Is.InRange(2, previous + .0001f), "Sides taper continuously toward the rear");
                Assert.That(reach, Is.EqualTo(HorizontalFieldOfView.ReachAtAngle(-bearing, 120, 15)).Within(.0001f));
                previous = reach;
            }
            model = Build(new OpenSpace(), Vector3.right);
            Assert.That(model.IsVisible(Feet - Vector3.right * 1.9f), Is.True);
            Assert.That(model.IsVisible(Feet - Vector3.right * 2.1f), Is.False);
        }

        [Test]
        public void RearRangeIsConfigurableAndWallsStillBlockIt()
        {
            var hint = Hint(Camera()); hint.RearViewDistance = 3; hint.Present(State());
            Assert.That(hint.Model.IsVisible(Feet - Vector3.forward * 2.9f), Is.True);
            hint.RearViewDistance = 0; hint.Present(State());
            Assert.That(hint.Model.IsVisible(Feet - Vector3.forward), Is.False);
            Assert.That(hint.Model.IsVisible(Feet + Quaternion.Euler(0, 61, 0) * Vector3.forward * 5), Is.False);
            hint.RearViewDistance = 100; hint.ViewDistance = 1; hint.Present(State());
            Assert.That(hint.Model.RearDistance, Is.EqualTo(1), "Rear range cannot exceed the configured total range");
            Assert.That(hint.Model.IsVisible(Feet - Vector3.forward * 1.1f), Is.False);
            hint.RearViewDistance = 2; hint.ViewDistance = 15;
            var wall = Box(new Vector3(0, 1.5f, -.75f), new Vector3(3, 3, .2f)); hint.Present(State());
            Assert.That(hint.Model.IsVisible(Feet - Vector3.forward * 1.5f), Is.False);
            wall.transform.position += Vector3.right * 5; hint.Present(State());
            Assert.That(hint.Model.IsVisible(Feet - Vector3.forward * 1.5f), Is.True);
        }

        [Test]
        public void TallBoxOccludesOnlyBehindItsEyeHeightSilhouette()
        {
            Box(new Vector3(0, 1, 4), new Vector3(2, 2, 1));
            var model = Build(PhysicsQuery());
            Assert.That(model.IsVisible(Feet + new Vector3(0, 0, 3)), Is.True);
            Assert.That(model.IsVisible(Feet + new Vector3(0, 0, 6)), Is.False);
            Assert.That(model.IsVisible(Feet + new Vector3(4, 0, 6)), Is.True);
        }

        [Test]
        public void ShortBoxDoesNotBlockStandingEyesButBlocksLowerEyes()
        {
            Box(new Vector3(0, .5f, 4), new Vector3(3, 1, 1));
            Assert.That(Build(PhysicsQuery()).IsVisible(Feet + Vector3.forward * 6), Is.True);
            Assert.That(Build(PhysicsQuery(), height: .8f).IsVisible(Feet + Vector3.forward * 6), Is.False);
        }

        [Test]
        public void TriggersOwnCollidersAndExcludedLayersDoNotBlockVision()
        {
            var actor = Box(new Vector3(0, 1, 0), new Vector3(1, 2, 1));
            var equipment = Box(new Vector3(0, 1.6f, 1), Vector3.one);
            equipment.transform.SetParent(actor.transform, true);
            var trigger = Box(new Vector3(0, 1, 3), new Vector3(2, 2, 1)); trigger.isTrigger = true;
            var excluded = Box(new Vector3(0, 1, 4), new Vector3(2, 2, 1)); excluded.gameObject.layer = 29;
            Assert.That(Build(PhysicsQuery(actor.transform)).IsVisible(Feet + Vector3.forward * 6), Is.True);
            Box(new Vector3(0, 1, 5), new Vector3(2, 2, 1));
            Assert.That(Build(PhysicsQuery(actor.transform)).IsVisible(Feet + Vector3.forward * 6), Is.False);
        }

        [Test]
        public void StartingInsideForeignBoxDoesNotSeeThroughIt()
        {
            Box(new Vector3(0, 1, 0), new Vector3(3, 3, 3));
            var model = Build(PhysicsQuery());
            Assert.That(model.IsVisible(Feet), Is.False);
            Assert.That(model.IsVisible(Feet + Vector3.forward * 5), Is.False);
        }

        [Test]
        public void MovingAndDisablingColliderUpdatesWithoutWaitingForPhysicsStep()
        {
            var box = Box(new Vector3(0, 1, 4), new Vector3(2, 2, 1));
            Assert.That(Build(PhysicsQuery()).IsVisible(Feet + Vector3.forward * 6), Is.False);
            box.transform.position += Vector3.right * 10;
            Assert.That(Build(PhysicsQuery()).IsVisible(Feet + Vector3.forward * 6), Is.True);
            box.transform.position -= Vector3.right * 10; box.enabled = false;
            Assert.That(Build(PhysicsQuery()).IsVisible(Feet + Vector3.forward * 6), Is.True);
        }

        [Test]
        public void CrowdedRayBufferStillFindsTheNearestBlocker()
        {
            for (int i = 0; i < 35; i++) Box(new Vector3(0, 1, 3 + i * .4f), new Vector3(1, 2, .1f));
            var model = Build(PhysicsQuery());
            Assert.That(model.NormalizedDistances[512] * model.Distance, Is.EqualTo(2.95f).Within(.01f));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ScreenProjectionMatchesCameraRaysForEitherCameraType(bool orthographic)
        {
            var camera = Camera(orthographic); camera.transform.rotation = Quaternion.Euler(55, 30, 0);
            var viewport = new Vector2(.37f, .63f);
            Assert.That(PlayerVisionProjection.PointOnFeetPlane(camera, viewport, Feet.y, out var point), Is.True);
            // Unity's own near-plane ray loses precision at 2 km. Use the translated camera as the reference.
            camera.transform.position -= Feet;
            var plane = new Plane(Vector3.up, Vector3.zero); var ray = camera.ViewportPointToRay(viewport);
            Assert.That(plane.Raycast(ray, out float distance), Is.True);
            Assert.That(Vector3.Distance(point, Feet + ray.GetPoint(distance)), Is.LessThan(.003f));
            camera.transform.position += Feet;
            var screen = camera.WorldToViewportPoint(point);
            Assert.That(Vector2.Distance(new Vector2(screen.x, screen.y), viewport), Is.LessThan(.0003f));
        }

        [Test]
        public void AutomaticDistanceCoversViewportAndGrowsWithZoom()
        {
            var camera = Camera();
            float near = PlayerVisionProjection.ScreenDistance(camera, Feet);
            camera.orthographicSize *= 2;
            Assert.That(PlayerVisionProjection.ScreenDistance(camera, Feet), Is.GreaterThan(near * 1.8f));
        }

        [Test]
        public void OverlayUsesScreenSpaceAndNeverInterceptsPointerInputOrCreatesWorldRenderers()
        {
            var hint = Hint(Camera()); hint.Present(State());
            Assert.That(hint.IsShowing, Is.True);
            Assert.That(hint.OverlayCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(hint.OverlayCanvas.GetComponentInChildren<RawImage>().raycastTarget, Is.False);
            Assert.That(hint.GetComponentsInChildren<GraphicRaycaster>().Length, Is.Zero);
            Assert.That(hint.GetComponentsInChildren<Renderer>().Length, Is.Zero);
            var material = hint.OverlayMaterial;
            hint.Hide(); Assert.That(hint.IsShowing, Is.False);
            hint.Present(State()); Assert.That(hint.OverlayMaterial, Is.SameAs(material));
            hint.Present(new PlayerVisualState(Feet, false)); Assert.That(hint.IsShowing, Is.False);
            hint.ReleaseResources(); Assert.That(material == null, Is.True);
            hint.Present(State()); Assert.That(hint.IsShowing, Is.True);
        }

        // Draw the actual UI shader into a pixel-sized surface, with the same UVs as the RawImage.
        static Texture2D Draw(ScreenSpaceVisionHint hint, int size = 256)
        {
            var target = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active; target.Create(); RenderTexture.active = target;
            var image = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            GL.Clear(false, true, new Color(.1f, .2f, .3f, 1));
            GL.PushMatrix();
            try
            {
                hint.OverlayMaterial.SetVector("_ViewportPixels", new Vector4(0, 0, size, size));
                GL.LoadOrtho(); Assert.That(hint.OverlayMaterial.SetPass(0), Is.True);
                GL.Begin(GL.QUADS);
                GL.TexCoord2(0, 0); GL.Vertex3(0, 0, 0);
                GL.TexCoord2(1, 0); GL.Vertex3(1, 0, 0);
                GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0);
                GL.TexCoord2(0, 1); GL.Vertex3(0, 1, 0);
                GL.End(); image.ReadPixels(new Rect(0, 0, size, size), 0, 0); image.Apply();
            }
            finally { GL.PopMatrix(); RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); }
            return image;
        }

        [Test]
        public void FullFlipperShaderFootprintMatchesTheCpuVisibilityModel()
        {
            var camera = Camera(); camera.orthographicSize = 18;
            var hint = Hint(camera); hint.BindOcclusion(new OpenSpace());
            hint.HatchColor = Color.white; hint.StripeSpacing = hint.StripeWidth = 16; hint.Present(State());
            var image = Draw(hint);
            try
            {
                for (int y = 4; y < 256; y += 8)
                for (int x = 4; x < 256; x += 8)
                {
                    Assert.That(PlayerVisionProjection.PointOnFeetPlane(camera, new Vector2((x + .5f) / 256, (y + .5f) / 256),
                        Feet.y, out var point), Is.True);
                    bool clearPixel = image.GetPixel(x, y).r < .2f;
                    Assert.That(clearPixel, Is.EqualTo(hint.Model.IsVisible(point)), "Pixel " + x + ", " + y);
                }
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PlayerVisualHints"));
                Directory.CreateDirectory(directory); File.WriteAllBytes(Path.Combine(directory, "FlipperVision.png"), image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
        }

        [Test]
        public void ShaderShowsRearArcButHatchesRearWallsAndOutsideRange()
        {
            var hint = Hint(Camera()); hint.Present(State());
            var open = Draw(hint);
            Box(new Vector3(0, 1.5f, -.75f), new Vector3(3, 3, .2f)); hint.Present(State());
            var blocked = Draw(hint);
            try
            {
                float blockedMax = 0, farMax = 0;
                for (int x = 112; x < 144; x++)
                {
                    Assert.That(open.GetPixel(x, 104).r, Is.EqualTo(.1f).Within(.008f), "Nearby rear arc remains clear");
                    blockedMax = Mathf.Max(blockedMax, blocked.GetPixel(x, 104).r);
                    farMax = Mathf.Max(farMax, open.GetPixel(x, 80).r);
                }
                Assert.That(blockedMax, Is.GreaterThan(.15f), "Nearby rear walls still produce a hatch");
                Assert.That(farMax, Is.GreaterThan(.15f), "Beyond the rear range remains hidden");
            }
            finally { Object.DestroyImmediate(open); Object.DestroyImmediate(blocked); }
        }

        [Test]
        public void ShaderKeepsVisiblePixelsUnchangedAndHatchesOccludedAndRearPixels()
        {
            Box(new Vector3(0, 1, 4), new Vector3(2, 2, 1));
            var hint = Hint(Camera()); hint.Present(State());
            var image = Draw(hint);
            try
            {
                Assert.That(image.GetPixel(128, 160).r, Is.EqualTo(.1f).Within(.015f), "Unobstructed forward pixels stay untouched");
                foreach (int y in new[] { 224, 48 }) // Wall shadow and behind the player.
                {
                    float min = 1, max = 0;
                    for (int x = 112; x < 144; x++)
                    { float red = image.GetPixel(x, y).r; min = Mathf.Min(min, red); max = Mathf.Max(max, red); }
                    Assert.That(min, Is.EqualTo(.1f).Within(.008f), "Stripe gaps leave the scene untouched, with no gray wash");
                    Assert.That(max, Is.InRange(.15f, .23f), "Invisible areas receive only faint stripes");
                }
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PlayerVisualHints"));
                Directory.CreateDirectory(directory); File.WriteAllBytes(Path.Combine(directory, "VisionMask.png"), image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
        }

        [Test]
        public void HatchPixelsStayFixedWhileCameraMovesZoomsAndChangesResolution()
        {
            var camera = Camera(); var hint = Hint(camera); hint.Present(State());
            var before = Draw(hint);
            camera.transform.position += Vector3.right * 1.5f; camera.orthographicSize = 10;
            hint.Present(State()); var after = Draw(hint);
            var larger = Draw(hint, 512);
            try
            {
                float min = 1, max = 0;
                for (int x = 64; x < 100; x++)
                {
                    var a = before.GetPixel(x, 24); var b = after.GetPixel(x, 24);
                    Assert.That(Mathf.Abs(a.r - b.r), Is.LessThan(.01f), "World motion cannot move the hatch");
                    Assert.That(Mathf.Abs(a.r - larger.GetPixel(x, 24).r), Is.LessThan(.01f), "Spacing stays in pixels at a larger resolution");
                    min = Mathf.Min(min, a.r); max = Mathf.Max(max, a.r);
                }
                Assert.That(max - min, Is.InRange(.04f, .13f), "The overlay contains subtle diagonal stripes");
            }
            finally { Object.DestroyImmediate(before); Object.DestroyImmediate(after); Object.DestroyImmediate(larger); }
        }
    }
}
