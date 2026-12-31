using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// Draws the ink outline over everything solid. The lines come from the scene's depth and normal pictures, which
    /// hold only the room; avatars use their own shaders and are missing from them. So the pass draws on top of the
    /// existing picture (keeping it where it draws nothing) and is depth-tested against the real depth buffer: wherever
    /// an avatar or anything else stands in front, the lines are hidden behind it.
    /// It comes after the sky and before all that one can see through (clouds, mist, glass, water): those lie over the
    /// lines of what is behind them just as they lie over the things themselves. Drawn last of all, the lines of a whole
    /// town shone through the cloud it is hidden in.
    /// </summary>
    public class InkOutlineFeature : ScriptableRendererFeature
    {
        public Material material;
        InkPass _pass;

        public override void Create()
        {
            _pass = new InkPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null) return;
            var type = renderingData.cameraData.cameraType;
            if (type == CameraType.Preview || type == CameraType.Reflection) return;
            _pass.material = material;
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(_pass);
        }

        class InkPass : ScriptableRenderPass
        {
            public Material material;
            static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
            static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

            class Data
            {
                public Material material;
                public TextureHandle copy;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (!res.activeColorTexture.IsValid() || !res.activeDepthTexture.IsValid()) return;

                // a copy of the picture so far, for the shader to read the colour under each line
                var desc = renderGraph.GetTextureDesc(res.cameraColor);
                desc.name = "_TogetherInkSource";
                desc.clearBuffer = false;
                var copy = renderGraph.CreateTexture(desc);
                renderGraph.AddBlitPass(res.activeColorTexture, copy, Vector2.one, Vector2.zero, passName: "Together Ink Copy");

                using (var builder = renderGraph.AddRasterRenderPass<Data>("Together Ink Outline", out var data))
                {
                    data.material = material;
                    data.copy = copy;
                    builder.UseTexture(copy, AccessFlags.Read);
                    if (res.cameraDepthTexture.IsValid()) builder.UseTexture(res.cameraDepthTexture);
                    if (res.cameraNormalsTexture.IsValid()) builder.UseTexture(res.cameraNormalsTexture);
                    builder.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);       // keep what is there
                    builder.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read);           // test only
                    builder.SetRenderFunc((Data d, RasterGraphContext ctx) =>
                    {
                        Block.Clear();
                        Block.SetTexture(BlitTexture, d.copy);
                        Block.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0));
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, Block);
                    });
                }
            }
        }
    }
}
