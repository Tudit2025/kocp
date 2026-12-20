using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Kocp.Vision;

namespace Kocp.PlayerVisualHints.Vision
{
    /// <summary>A non-interactive screen overlay. No mesh, decal, projector or world material is changed.</summary>
    public sealed class ScreenSpaceVisionHint : MonoBehaviour, IPlayerVisualHint
    {
        public Camera ViewCamera;
        public Transform IgnoreRoot;
        [NonSerialized] public float DistanceMultiplier = 1;
        public LayerMask OccluderLayers = Physics.DefaultRaycastLayers;
        [Range(1, 360)] public float ViewAngle = HorizontalFieldOfView.DefaultAngle;
        [Min(0)] public float EyeHeight = HorizontalFieldOfView.DefaultEyeHeight;
        [Tooltip("Maximum 15 metres. Zero uses the same 15 metre limit.")]
        [Range(0, HorizontalFieldOfView.MaximumDistance)] public float ViewDistance = HorizontalFieldOfView.MaximumDistance;
        [Tooltip("Short rear visibility and rounded sides of the fan. Zero restores the forward cone.")]
        [Range(0, HorizontalFieldOfView.MaximumDistance)] public float RearViewDistance = HorizontalFieldOfView.DefaultRearDistance;
        public Color FogColor = new Color(.48f, .53f, .55f, 1);
        [Min(1)] public float FogFadeDistance = 10;
        public Color EnemyOccludedColor = new Color(.32f, .025f, .035f, 1);
        public Color FriendlyOccludedColor = new Color(.025f, .26f, .075f, 1);
        [Range(65, 4097)] public int RayCount = 1025;
        public Color HatchColor = new Color(.8f, .8f, .8f, .16f);
        [Min(2)] public float StripeSpacing = 16;
        [Min(.5f)] public float StripeWidth = 1;
        public int SortingOrder = -100;
        public PlayerVisionModel Model { get; } = new PlayerVisionModel();
        public Canvas OverlayCanvas { get; private set; }
        public Material OverlayMaterial { get; private set; }
        public bool IsShowing => OverlayCanvas && OverlayCanvas.enabled;
        public event Action<PlayerVisionModel> Updated;
        public event Action Hidden;
        public readonly List<VisionHighlight> Highlights = new List<VisionHighlight>();
        static readonly List<ScreenSpaceVisionHint> active = new List<ScreenSpaceVisionHint>();
        public static ScreenSpaceVisionHint ForCamera(Camera camera)
        {
            foreach (var hint in active) if (hint && hint.IsShowing && hint.ViewCamera == camera) return hint;
            return null;
        }

        readonly PhysicsVisionOcclusion physics = new PhysicsVisionOcclusion();
        IPlayerVisionOcclusion customOcclusion;
        Texture2D distances;
        RawImage image;
        static readonly int[] OriginIds = { Shader.PropertyToID("_Origin00"), Shader.PropertyToID("_Origin10"),
            Shader.PropertyToID("_Origin01"), Shader.PropertyToID("_Origin11") };
        static readonly int[] DirectionIds = { Shader.PropertyToID("_Direction00"), Shader.PropertyToID("_Direction10"),
            Shader.PropertyToID("_Direction01"), Shader.PropertyToID("_Direction11") };

        public void BindOcclusion(IPlayerVisionOcclusion occlusion) => customOcclusion = occlusion;
        public float DistanceAt(Vector3 feet) => HorizontalFieldOfView.LimitDistance(ViewDistance) * Mathf.Clamp(DistanceMultiplier, 1, 10);

        public void ConfigureWorldMaterial(Material material)
        {
            material.SetVector("_VisionOrigin", Model.Feet);
            material.SetColor("_FogColor", FogColor);
            material.SetVector("_FogRange", new Vector4(Model.Distance, Mathf.Max(1, FogFadeDistance), 0, 0));
        }

        public void Present(PlayerVisualState state)
        {
            if (!isActiveAndEnabled || !ViewCamera || !ViewCamera.isActiveAndEnabled || !state.IsSelected || !state.IsValid)
            { Hide(); return; }
            EnsureResources();
            physics.Layers = OccluderLayers; physics.IgnoreRoot = IgnoreRoot;
            float baseDistance = HorizontalFieldOfView.LimitDistance(ViewDistance);
            Model.Rebuild(state, Mathf.Clamp(ViewAngle, 1, 360), Mathf.Max(0, EyeHeight), baseDistance,
                Mathf.Clamp(RayCount, 65, 4097), customOcclusion ?? physics, Mathf.Max(0, RearViewDistance), Mathf.Clamp(DistanceMultiplier, 1, 10));
            if (!distances || distances.width != Model.samples.Length)
            {
                Release(distances);
                distances = new Texture2D(Model.samples.Length, 1, TextureFormat.RFloat, false, true)
                { name = "Player vision distances", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            }
            distances.SetPixelData(Model.samples, 0);
            distances.Apply(false, false);
            OverlayMaterial.SetTexture("_VisibilityTex", distances);
            OverlayMaterial.SetVector("_Vision", new Vector4(PlayerVisionModel.SampleAngle * Mathf.Deg2Rad, Model.Distance, Model.samples.Length, 0));
            OverlayMaterial.SetVector("_Player", new Vector4(0, 0, Model.Forward.x, Model.Forward.z));
            OverlayMaterial.SetColor("_HatchColor", HatchColor);
            OverlayMaterial.SetVector("_Hatch", new Vector4(Mathf.Max(2, StripeSpacing), Mathf.Clamp(StripeWidth, .5f, Mathf.Max(2, StripeSpacing)), 0, 0));
            var pixels = ViewCamera.pixelRect;
            OverlayMaterial.SetVector("_ViewportPixels", new Vector4(pixels.x, pixels.y, pixels.width, pixels.height));
            for (int corner = 0; corner < 4; corner++)
            {
                PlayerVisionProjection.ViewportRay(ViewCamera, new Vector2(corner & 1, corner >> 1), out var origin, out var direction);
                // Keep fragment calculations relative to the player, not large world coordinates.
                OverlayMaterial.SetVector(OriginIds[corner], origin - Model.Feet);
                OverlayMaterial.SetVector(DirectionIds[corner], direction);
            }
            image.rectTransform.anchorMin = ViewCamera.rect.min;
            image.rectTransform.anchorMax = ViewCamera.rect.max;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            OverlayCanvas.targetDisplay = ViewCamera.targetDisplay;
            OverlayCanvas.sortingOrder = SortingOrder;
            OverlayCanvas.enabled = true;
            Updated?.Invoke(Model);
        }

        void EnsureResources()
        {
            if (OverlayCanvas) return;
            var shader = Resources.Load<Shader>("PlayerVisualHints/ScreenSpaceVision");
            if (!shader) throw new System.InvalidOperationException("Missing PlayerVisualHints/ScreenSpaceVision shader.");
            OverlayMaterial = new Material(shader) { name = "Player vision UI", hideFlags = HideFlags.HideAndDontSave };
            var root = new GameObject("Vision UI Overlay", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(transform, false);
            OverlayCanvas = root.GetComponent<Canvas>();
            OverlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            OverlayCanvas.enabled = false;
            var graphic = new GameObject("Visibility hatch", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            graphic.transform.SetParent(root.transform, false);
            image = graphic.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.maskable = false;
            image.texture = Texture2D.whiteTexture;
            image.material = OverlayMaterial;
            // No GraphicRaycaster or EventSystem: the overlay cannot consume pointer input.
        }

        public void Hide()
        {
            if (OverlayCanvas) OverlayCanvas.enabled = false;
            Highlights.Clear();
            Hidden?.Invoke();
        }
        public void ReleaseResources()
        {
            Hide();
            if (OverlayCanvas) Release(OverlayCanvas.gameObject);
            Release(OverlayMaterial); Release(distances);
            OverlayCanvas = null; OverlayMaterial = null; distances = null; image = null;
        }
        static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        void OnDisable() { active.Remove(this); ReleaseResources(); }
        void OnDestroy() => ReleaseResources();
    }
}
