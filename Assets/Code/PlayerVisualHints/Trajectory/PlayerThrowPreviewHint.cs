using UnityEngine;
using UnityEngine.Rendering;

namespace Kocp.PlayerVisualHints.Trajectory
{
    /// <summary>The sole curve and first-impact renderer, driven exclusively by the visual hint system.</summary>
    public sealed class PlayerThrowPreviewHint : MonoBehaviour, IPlayerVisualHint
    {
        public Material SharedMaterial;
        public Transform IgnoreRoot;
        [Min(.001f)] public float CurveWidth = .035f;
        [Min(.01f)] public float LandingRadius = .35f;
        [Min(.001f)] public float LandingWidth = .045f;
        [Min(0)] public float SurfaceOffset = .015f;
        [Range(12, 96)] public int LandingSegments = 48;
        [Range(8, 2048)] public int MaxSteps = 512;
        public Color CurveColor = Color.white;
        public Color LandingColor = Color.white;
        public ThrowPreviewModel Model { get; } = new ThrowPreviewModel();
        public LineRenderer Curve { get; private set; }
        public LineRenderer Landing { get; private set; }
        public bool IsShowing => Curve && Curve.enabled;
        readonly PhysicsThrowPreviewCollision physics = new PhysicsThrowPreviewCollision();
        IThrowPreviewCollision customCollision;

        public void BindCollision(IThrowPreviewCollision collision) => customCollision = collision;

        public void Present(PlayerVisualState state)
        {
            if (!isActiveAndEnabled || !state.IsSelected || !state.ThrowPreview.HasValue ||
                !state.ThrowPreview.Value.IsValid || !SharedMaterial)
            { Hide(); return; }
            physics.IgnoreRoot = IgnoreRoot;
            Model.Predict(state.ThrowPreview.Value, customCollision ?? physics, Time.fixedDeltaTime, Mathf.Clamp(MaxSteps, 8, 2048));
            if (Model.Points.Count < 2) { HideRenderers(); return; }
            EnsureResources();
            Curve.sharedMaterial = Landing.sharedMaterial = SharedMaterial;
            Curve.startWidth = Curve.endWidth = Mathf.Max(.001f, CurveWidth);
            Curve.startColor = Curve.endColor = CurveColor;
            Curve.positionCount = Model.Points.Count;
            for (int i = 0; i < Model.Points.Count; i++) Curve.SetPosition(i, Model.Points[i]);
            Curve.enabled = true;
            Landing.enabled = Model.HasImpact;
            if (!Model.HasImpact) { Landing.positionCount = 0; return; }
            int count = Mathf.Clamp(LandingSegments, 12, 96);
            Landing.positionCount = count;
            Landing.startWidth = Landing.endWidth = Mathf.Max(.001f, LandingWidth);
            Landing.startColor = Landing.endColor = LandingColor;
            var normal = Model.Impact.Normal.sqrMagnitude > .001f ? Model.Impact.Normal.normalized : Vector3.up;
            var rotation = Quaternion.FromToRotation(Vector3.up, normal);
            var center = Model.Impact.Point + normal * Mathf.Max(0, SurfaceOffset);
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2 / count;
                Landing.SetPosition(i, center + rotation * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Mathf.Max(.01f, LandingRadius));
            }
        }

        void EnsureResources()
        {
            if (!Curve) Curve = CreateLine("Throw preview curve", false);
            if (!Landing) Landing = CreateLine("Throw preview impact", true);
        }
        LineRenderer CreateLine(string label, bool loop)
        {
            var root = new GameObject(label); root.transform.SetParent(transform, false);
            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.loop = loop; line.enabled = false;
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            // Shared scene materials can be lit/normal-mapped; supply valid normals and tangents.
            line.generateLightingData = true;
            line.numCapVertices = 3; line.numCornerVertices = 3;
            return line;
        }
        public void Hide() { Model.Clear(); HideRenderers(); }
        void HideRenderers()
        {
            if (Curve) { Curve.enabled = false; Curve.positionCount = 0; }
            if (Landing) { Landing.enabled = false; Landing.positionCount = 0; }
        }
        public void ReleaseResources()
        {
            Hide();
            Release(Curve); Release(Landing); Curve = Landing = null;
        }
        static void Release(LineRenderer line)
        {
            if (!line) return;
            if (Application.isPlaying) Destroy(line.gameObject); else DestroyImmediate(line.gameObject);
        }
        void OnDisable() => ReleaseResources();
        void OnDestroy() => ReleaseResources();
    }
}
