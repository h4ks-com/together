using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// Soft reflections in what is smooth: polished floors, tiles, varnished wood, wet sand (Resources/Shaders/Reflections.shader;
    /// how smooth a thing is, it says itself in its DepthNormals pass). They are found in the picture itself, after the solid
    /// things and the sky and before the ink lines, only for the camera one looks through. Every picture is worked out from itself
    /// alone, so nothing swims, trails or sparkles.
    /// Set Amount (0 to 1); nobody has to put anything in a scene or on the renderer. At 0 nothing at all is drawn or asked for,
    /// and the shaders write what they always wrote.
    /// </summary>
    public static class ReflectionsFeature
    {
        static readonly int GlossId = Shader.PropertyToID("_TgGloss");
        static float _amount; static bool _listening, _noShader; static Material _mat; static ReflectionsPass _pass;

        /// <summary>For tests: how many pictures they were drawn in.</summary>
        public static int Frames { get; private set; }

        /// <summary>How much of the reflections there is: 0 none (nothing runs), 1 all.</summary>
        public static float Amount
        {
            get => _amount;
            set
            {
                float to = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || _noShader ? 0f : Mathf.Clamp01(value);
                if (to <= 0.002f) to = 0f;
                if (to == _amount) return;
                _amount = to; Shader.SetGlobalFloat(GlossId, to);
                if (to > 0f == _listening) return;
                _listening = to > 0f;
                if (_listening) RenderPipelineManager.beginCameraRendering += Begin; else RenderPipelineManager.beginCameraRendering -= Begin;
            }
        }

        static void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType != CameraType.Game || cam.orthographic || cam != Camera.main) return;
            if (_mat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/Reflections");
                if (sh == null || !sh.isSupported) { Debug.LogWarning("[Look] the reflections shader is missing or not supported here"); _noShader = true; Amount = 0f; return; }
                _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            _pass ??= new ReflectionsPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents - 1 };      // (just before the ink lines)
            _pass.material = _mat; _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            data.scriptableRenderer.EnqueuePass(_pass);
            Frames++;
        }

        sealed class ReflectionsPass : ScriptableRenderPass
        {
            public Material material;
            const int Small = 0, Find = 1, Soften = 5, LayOver = 6;
            static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture"), BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            static readonly int SizeId = Shader.PropertyToID("_ReflSize"), HalfId = Shader.PropertyToID("_ReflHalf"), SceneId = Shader.PropertyToID("_ReflScene"), FoundId = Shader.PropertyToID("_ReflFound"), DepthId = Shader.PropertyToID("_TgDepth");
            static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

            class Data { public Material material; public TextureHandle picture, solid, small, found, soft; public int find; public Vector4 size, half; }

            static void Fresh(Data d)
            {
                Block.Clear(); Block.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0)); Block.SetVector(SizeId, d.size); Block.SetVector(HalfId, d.half);
            }

            static void Work(Data d, UnsafeGraphContext ctx)
            {
                var cmd = ctx.cmd;
                Fresh(d); Block.SetTexture(BlitTexture, d.picture);
                cmd.SetRenderTarget(d.small, 0); cmd.DrawProcedural(Matrix4x4.identity, d.material, Small, MeshTopology.Triangles, 3, 1, Block);
                cmd.GenerateMips((RenderTexture)d.small);
                Fresh(d); Block.SetTexture(SceneId, d.small); Block.SetTexture(DepthId, d.solid);
                cmd.SetRenderTarget(d.found, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store); cmd.DrawProcedural(Matrix4x4.identity, d.material, d.find, MeshTopology.Triangles, 3, 1, Block);
                Fresh(d); Block.SetTexture(FoundId, d.found);
                cmd.SetRenderTarget(d.soft, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store); cmd.DrawProcedural(Matrix4x4.identity, d.material, Soften, MeshTopology.Triangles, 3, 1, Block);
            }

            static void Lay(Data d, RasterGraphContext ctx)
            {
                Fresh(d); Block.SetTexture(FoundId, d.soft);
                ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, LayOver, MeshTopology.Triangles, 3, 1, Block);
            }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>(); var cam = frameData.Get<UniversalCameraData>();
                if (material == null || res.isActiveTargetBackBuffer || !res.activeColorTexture.IsValid() || !res.activeDepthTexture.IsValid() || !res.cameraDepthTexture.IsValid() || !res.cameraNormalsTexture.IsValid()) return;
                int w = cam.cameraTargetDescriptor.width, h = cam.cameraTargetDescriptor.height, hw = (w + 1) / 2, hh = (h + 1) / 2;
                if (w < 16 || h < 16) return;
                var size = new Vector4(w, h, 1f / w, 1f / h); var half = new Vector4(hw, hh, 1f / hw, 1f / hh);
                var deep = rg.GetTextureDesc(res.activeDepthTexture); int dots = deep.bindTextureMS ? (int)deep.msaaSamples : 1;

                var t = new TextureDesc(hw, hh) { name = "_TgReflSmall", format = GraphicsFormat.B10G11R11_UFloatPack32, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, msaaSamples = MSAASamples.None, clearBuffer = false, useMipMap = true, autoGenerateMips = false };
                var small = rg.CreateTexture(t);
                t.name = "_TgReflFound"; t.format = GraphicsFormat.R16G16B16A16_SFloat; t.filterMode = FilterMode.Point; t.useMipMap = false;
                var found = rg.CreateTexture(t); t.name = "_TgReflSoft"; var soft = rg.CreateTexture(t);

                using (var builder = rg.AddUnsafePass<Data>("Together Reflections: find", out var d))
                {
                    d.material = material; d.picture = res.activeColorTexture; d.solid = res.activeDepthTexture; d.small = small; d.found = found; d.soft = soft; d.size = size; d.half = half;
                    d.find = Find + (dots >= 8 ? 3 : dots >= 4 ? 2 : dots >= 2 ? 1 : 0);
                    builder.UseTexture(d.picture, AccessFlags.Read); builder.UseTexture(d.solid, AccessFlags.Read);
                    builder.UseTexture(res.cameraDepthTexture, AccessFlags.Read); builder.UseTexture(res.cameraNormalsTexture, AccessFlags.Read);
                    builder.UseTexture(small, AccessFlags.ReadWrite); builder.UseTexture(found, AccessFlags.ReadWrite); builder.UseTexture(soft, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (Data data, UnsafeGraphContext ctx) => Work(data, ctx));
                }
                using (var builder = rg.AddRasterRenderPass<Data>("Together Reflections: lay over", out var d))
                {
                    d.material = material; d.soft = soft; d.size = size; d.half = half;
                    builder.UseTexture(soft, AccessFlags.Read); builder.UseTexture(res.cameraDepthTexture, AccessFlags.Read); builder.UseTexture(res.cameraNormalsTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);      // keep what is there
                    builder.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read);          // test only
                    builder.SetRenderFunc(static (Data data, RasterGraphContext ctx) => Lay(data, ctx));
                }
            }
        }
    }
}
