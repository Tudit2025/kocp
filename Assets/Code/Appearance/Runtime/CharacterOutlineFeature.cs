using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Kocp.Appearance
{
    public sealed class CharacterOutlineFeature : ScriptableRendererFeature
    {
        public Material Material;
        OutlinePass pass;
        public override void Create() { pass=new OutlinePass{renderPassEvent=RenderPassEvent.AfterRenderingTransparents}; }
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data)
        {
            if(!Material||!CharacterOutline.AnyEnabled||data.cameraData.cameraType==CameraType.Preview)return;
            pass.material=Material;renderer.EnqueuePass(pass);
        }
        sealed class OutlinePass:ScriptableRenderPass
        {
            public Material material;
            readonly List<ShaderTagId> tags=new List<ShaderTagId>{new ShaderTagId("UniversalForwardOnly"),new ShaderTagId("UniversalForward"),new ShaderTagId("SRPDefaultUnlit")};
            sealed class MaskData { public RendererListHandle renderers; }
            sealed class EdgeData { public TextureHandle mask;public Material material; }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var resources=frame.Get<UniversalResourceData>();var camera=frame.Get<UniversalCameraData>();
                var rendering=frame.Get<UniversalRenderingData>();var lights=frame.Get<UniversalLightData>();
                var descriptor=camera.cameraTargetDescriptor;
                descriptor.depthBufferBits=0;
                descriptor.graphicsFormat=UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                var mask=UniversalRenderer.CreateRenderGraphTexture(graph,descriptor,"Character silhouette",true);
                var drawing=RenderingUtils.CreateDrawingSettings(tags,rendering,camera,lights,camera.defaultOpaqueSortFlags);
                drawing.overrideMaterial=material;drawing.overrideMaterialPassIndex=0;
                var filtering=new FilteringSettings(RenderQueueRange.opaque,-1,CharacterOutline.RenderingLayer);
                using(var builder=graph.AddRasterRenderPass<MaskData>("Character silhouette mask",out var data))
                {
                    data.renderers=graph.CreateRendererList(new RendererListParams(rendering.cullResults,drawing,filtering));
                    builder.UseRendererList(data.renderers);builder.SetRenderAttachment(mask,0);
                    if(resources.activeDepthTexture.IsValid())builder.SetRenderAttachmentDepth(resources.activeDepthTexture,AccessFlags.Read);
                    builder.SetRenderFunc(static(MaskData d,RasterGraphContext context)=>context.cmd.DrawRendererList(d.renderers));
                }
                using(var builder=graph.AddRasterRenderPass<EdgeData>("Pale red character outline",out var data))
                {
                    data.mask=mask;data.material=material;
                    builder.UseTexture(mask,AccessFlags.Read);builder.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static(EdgeData d,RasterGraphContext context)=>Blitter.BlitTexture(context.cmd,d.mask,new Vector4(1,1,0,0),d.material,1));
                }
            }
        }
    }
}
