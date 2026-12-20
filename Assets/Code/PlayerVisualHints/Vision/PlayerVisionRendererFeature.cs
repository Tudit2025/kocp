using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Kocp.PlayerVisualHints.Vision
{
    // Runs on the selected player's camera only, before post-processing and the HUD.
    public sealed class PlayerVisionRendererFeature : ScriptableRendererFeature
    {
        VisionPass pass;
        Material enemy, friendly, fog;
        public override void Create()
        {
            DisposeMaterials();
            var highlightShader = Resources.Load<Shader>("PlayerVisualHints/OccludedCharacter");
            var fogShader = Resources.Load<Shader>("PlayerVisualHints/DistanceFog");
            if (highlightShader) { enemy = CoreUtils.CreateEngineMaterial(highlightShader); friendly = CoreUtils.CreateEngineMaterial(highlightShader); }
            if (fogShader) fog = CoreUtils.CreateEngineMaterial(fogShader);
            pass = new VisionPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var hint = ScreenSpaceVisionHint.ForCamera(data.cameraData.camera);
            if (!hint || !enemy || !friendly || !fog || data.cameraData.cameraType != CameraType.Game) return;
            hint.ConfigureWorldMaterial(fog);
            enemy.SetColor("_OccludedTint", hint.EnemyOccludedColor);
            friendly.SetColor("_OccludedTint", hint.FriendlyOccludedColor);
            pass.Hint = hint; pass.Enemy = enemy; pass.Friendly = friendly; pass.Fog = fog;
            renderer.EnqueuePass(pass);
        }
        protected override void Dispose(bool disposing) => DisposeMaterials();
        void DisposeMaterials() { CoreUtils.Destroy(enemy); CoreUtils.Destroy(friendly); CoreUtils.Destroy(fog); }

        sealed class VisionPass : ScriptableRenderPass
        {
            public ScreenSpaceVisionHint Hint;
            public Material Enemy, Friendly, Fog;
            sealed class HighlightData { public ScreenSpaceVisionHint Hint; public Material Enemy, Friendly; public int LayerMask; }
            sealed class FogData { public TextureHandle Depth; public Material Material; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                if (Hint.Highlights.Count > 0 && resources.activeDepthTexture.IsValid())
                using (var builder = graph.AddRasterRenderPass<HighlightData>("Visible characters: occluded parts", out var data))
                {
                    data.Hint = Hint; data.Enemy = Enemy; data.Friendly = Friendly; data.LayerMask = camera.camera.cullingMask;
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc(static (HighlightData d, RasterGraphContext context) =>
                    {
                        foreach (var item in d.Hint.Highlights)
                        {
                            var renderer = item.Renderer;
                            if (!renderer || !renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy ||
                                (d.LayerMask & (1 << renderer.gameObject.layer)) == 0) continue;
                            for (int submesh = 0; submesh < item.SubmeshCount; submesh++)
                                context.cmd.DrawRenderer(renderer, item.Friendly ? d.Friendly : d.Enemy, submesh, 0);
                        }
                    });
                }
                if (!resources.cameraDepthTexture.IsValid()) return;
                using (var builder = graph.AddRasterRenderPass<FogData>("Player distance fog (15m)", out var data))
                {
                    data.Depth = resources.cameraDepthTexture; data.Material = Fog;
                    builder.UseTexture(data.Depth, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (FogData d, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, d.Depth, new Vector4(1, 1, 0, 0), d.Material, 0));
                }
            }
        }
    }
}
