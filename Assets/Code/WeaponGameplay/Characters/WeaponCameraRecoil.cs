using UnityEngine;
using UnityEngine.Rendering;

namespace Kocp.WeaponGameplay
{
    // Render-only projection jitter. Aiming rays and camera followers always see the clean camera.
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class WeaponCameraRecoil : MonoBehaviour
    {
        public GameWeaponController Source { get; private set; }
        public Vector2 OffsetPixels { get; private set; }
        Camera view;
        Vector2 impulse;
        float age = WeaponRecoilMath.CameraDuration;
        Matrix4x4 originalProjection;
        bool applied, automaticProjection;

        public void Bind(GameWeaponController source)
        {
            if (Source == source) return;
            if (Source) Source.GunplayResolved -= OnShot;
            Source = source; Clear();
            if (Source) Source.GunplayResolved += OnShot;
        }
        void OnShot(GunplayShot shot)
        {
            if (!isActiveAndEnabled || !Source || !Source.isActiveAndEnabled) return;
            float strength = WeaponRecoilMath.CameraKickPixels(Source.State.Definition.recoilPerShot);
            var random = new ShotRandom(shot.Seed ^ 0x9e3779b9u);
            Vector2 direction = new Vector2(random.Next() * 1.4f - .7f, 1).normalized;
            impulse = Vector2.ClampMagnitude(OffsetPixels + direction * strength, WeaponRecoilMath.MaximumCameraPixels);
            age = 0; OffsetPixels = impulse;
        }
        public void Tick(float dt)
        {
            if (!Source || !Source.isActiveAndEnabled || (Source.Combatant && !Source.Combatant.Alive)) { Clear(); return; }
            age = Mathf.Min(WeaponRecoilMath.CameraDuration, age + Mathf.Max(0, dt));
            float t = age / WeaponRecoilMath.CameraDuration;
            OffsetPixels = impulse * ((1 - t) * (1 - t) * Mathf.Cos(t * Mathf.PI * 4));
        }
        void Update() => Tick(Time.unscaledDeltaTime);
        public void ApplyRenderOffset()
        {
            if (applied || !isActiveAndEnabled || OffsetPixels.sqrMagnitude < .000001f) return;
            if (!view) view = GetComponent<Camera>();
            originalProjection = view.projectionMatrix;
            // Writing projectionMatrix opts a camera out of automatic FOV/aspect updates.
            // Preserve custom frusta, but return ordinary cameras to automatic projection after rendering.
            view.ResetProjectionMatrix();
            Matrix4x4 automatic = view.projectionMatrix;
            automaticProjection = true;
            for (int i = 0; i < 16; i++)
                if (Mathf.Abs(automatic[i] - originalProjection[i]) > .000001f) { automaticProjection = false; break; }
            Vector2 pixels = OffsetPixels * (view.pixelHeight / 900f);
            Vector3 shift = new Vector3(2 * pixels.x / Mathf.Max(1, view.pixelWidth), 2 * pixels.y / Mathf.Max(1, view.pixelHeight), 0);
            view.projectionMatrix = Matrix4x4.Translate(shift) * originalProjection;
            applied = true;
        }
        public void RestoreProjection()
        {
            if (applied && view)
            {
                if (automaticProjection) view.ResetProjectionMatrix();
                else view.projectionMatrix = originalProjection;
            }
            applied = false;
        }
        void Clear() { RestoreProjection(); impulse = OffsetPixels = Vector2.zero; age = WeaponRecoilMath.CameraDuration; }
        void BeginRender(ScriptableRenderContext context, Camera camera) { if (camera == view) ApplyRenderOffset(); }
        void EndRender(ScriptableRenderContext context, Camera camera) { if (camera == view) RestoreProjection(); }
        void OnPreCull() { if (!GraphicsSettings.currentRenderPipeline) ApplyRenderOffset(); }
        void OnPostRender() { if (!GraphicsSettings.currentRenderPipeline) RestoreProjection(); }
        void OnEnable()
        {
            view = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += BeginRender;
            RenderPipelineManager.endCameraRendering += EndRender;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginRender;
            RenderPipelineManager.endCameraRendering -= EndRender;
            Bind(null); Clear();
        }
    }
}
