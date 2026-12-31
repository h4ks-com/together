using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// The anime look's sunlight: rays streaming from the sun through the gaps between roofs, trees and clouds
    /// (Resources/Shaders/SunRays.shader), and a soft lens flare on the sun (a glow, a broad faint band and a few pale discs), both
    /// in the sun's colour, strongest at dusk, gone at night and in the eerie mood, and only while the sun is in or near the
    /// picture. Only the game's own camera gets them. A look with neither (Painted) runs nothing at all.
    /// Nothing of it may pulse. How much of the sun is open, and how bright it is, are kept in one tiny picture that follows the
    /// truth over a second or two, so a row of trees or poles passing before the sun leaves the light where it is; and at speed near
    /// the ground, on a train above all, rays, flare and the edges of shadows are turned well down, slowly.
    /// </summary>
    public class SunRays : MonoBehaviour
    {
        Material _mat; RaysPass _pass; bool _noShader;

        // ---- everything there is to turn (seconds, meters a second, shares)
        const float SeenIn = 0.7f;            // how slowly the light follows what stands before the sun
        const float SlowFrom = 5f, SlowFull = 13f, SlowOver = 2.5f;      // the speeds between which it calms down, and how long that takes
        const float RaysAtSpeed = 0.18f, FlareAtSpeed = 0.12f, ShadowsAtSpeed = 0.6f;
        const float Clear = 60f;              // this high over the ground nothing passes before the sun

        /// <summary>For the test: how strong the rays and the flare were last frame (0: not drawn).</summary>
        public static float RaysNow { get; private set; }
        public static float FlareNow { get; private set; }
        /// <summary>For the test: how many frames the rays were drawn in.</summary>
        public static int RaysFrames { get; private set; }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RaysNow = 0; FlareNow = 0; Quiet = 0; Shader.SetGlobalFloat(CalmId, 0);
        }
        void OnDestroy() { if (_mat != null) Destroy(_mat); _seen?.Release(); _seen = null; }

        static string Mood => LookRig.Instance != null ? LookRig.Instance.MoodNow : null;

        /// <summary>The sun as the sky draws it, and how much of it is up (0 below the horizon).</summary>
        static bool SkySun(out Vector3 dir, out Color colour)
        {
            Vector4 d = Shader.GetGlobalVector("_TgSkySunDir");
            dir = new Vector3(d.x, d.y, d.z); colour = Shader.GetGlobalColor("_TgSkySunColor");
            if (dir.sqrMagnitude < 1e-4f) return false;
            dir.Normalize();
            return true;
        }

        /// <summary>How much this mood has of a sunlight effect: all by day, more at dusk, none at night or in the eerie mood.</summary>
        static float ByMood(float dusk)
        {
            // (with the day turning there is some of each look at once)
            var moods = LookRig.Instance != null ? LookRig.Instance.Moods : null;
            return moods != null ? moods.Blend(m => ByMood(m, dusk)) * moods.SunInSky : ByMood(Mood, dusk);
        }
        static float ByMood(string mood, float dusk)
        {
            switch (mood)
            {
                case "night": case "eerie": return 0f;
                case "dusk": return dusk;
                default: return 1f;
            }
        }

        // how much of the sun is in the picture: all of it on screen, fading out as it goes off the edge, none behind
        static float InView(Camera cam, Vector3 sun, float margin) => InView(cam, sun, margin, out _);
        static float InView(Camera cam, Vector3 sun, float margin, out Vector3 vp)
        {
            vp = cam.WorldToViewportPoint(cam.transform.position + sun * 100f);
            if (vp.z <= 0) return 0f;
            float outside = Mathf.Max(0f, Mathf.Max(Mathf.Max(-vp.x, vp.x - 1f), Mathf.Max(-vp.y, vp.y - 1f)));
            return Mathf.Clamp01(1f - outside / margin);
        }

        // ---------------------------------------------------------------- calm at speed

        static readonly int CalmId = Shader.PropertyToID("_TgSunCalm");
        /// <summary>0: at rest or on foot; 1: going fast where things pass before the sun. It changes over a few seconds.</summary>
        public static float Quiet { get; private set; }
        float _goes, _speed, _came; Vector3 _was; bool _shadowsPut; RTHandle _seen; bool _fresh;

        void Update()
        {
            using var tookHere = Hitches.Took("air and rays");
            var cam = Camera.main; float dt = Time.unscaledDeltaTime; if (cam == null || dt <= 0) return;
            var at = cam.transform.position; float v = Vector3.Distance(at, _was) / Mathf.Max(dt, 0.002f); _was = at;
            if (v < 400f) _speed = Mathf.Lerp(_speed, v, 1f - Mathf.Exp(-dt / 0.5f));      // (more than that is not a ride but being somewhere else at once)
            bool low = at.y - BigLand.At(at.x, at.z) < Clear;
            float want = low ? Mathf.InverseLerp(SlowFrom, SlowFull, _speed) : 0f;
            _goes = Mathf.MoveTowards(_goes, want, dt / SlowOver); Quiet = Mathf.SmoothStep(0, 1, _goes);
            Shader.SetGlobalFloat(CalmId, Quiet);
        }

        // (after the look has set the sun: at speed the shadows of what stands by the way sweep through a coach, so they are softened)
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("air and rays");
            var sun = RenderSettings.sun; var L = Looks.Now; if (sun == null || L.sun == null) return;
            if (Quiet <= 0.001f && !_shadowsPut) return;
            _shadowsPut = Quiet > 0.001f; sun.shadowStrength = L.shadowStrength * Mathf.Lerp(1f, ShadowsAtSpeed, Quiet);
        }

        // ---------------------------------------------------------------- the rays

        void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType != CameraType.Game || cam != Camera.main) return;
            var L = Looks.Now;
            float s = 0f, f = 0f; Color tint = Color.white; Vector3 at = default;
            if ((L.rays > 0 || L.flare > 0) && !_noShader && SkySun(out var sun, out var sc))
            {
                float up = Mathf.Clamp01((sun.y + 0.02f) / 0.08f), seen = InView(cam, sun, 0.3f, out at);
                // (turning toward the sun brings the light up over a second, however fast one turns)
                _came = Mathf.Min(seen, Mathf.MoveTowards(_came, seen, Time.unscaledDeltaTime / 1.1f)); seen = Mathf.SmoothStep(0, 1, _came);
                s = L.rays * ByMood(L.raysDusk) * up * seen * Mathf.Lerp(1f, RaysAtSpeed, Quiet);
                f = L.flare * ByMood(1.25f) * up * seen * Mathf.Lerp(1f, FlareAtSpeed, Quiet);
                sc /= Mathf.Max(1e-3f, sc.maxColorComponent);
                tint = Color.Lerp(sc, Color.white, 0.25f);
            }
            if (s <= 0.002f) s = 0; if (f <= 0.002f) f = 0;
            RaysNow = s; FlareNow = f;
            if (s <= 0 && f <= 0) return;
            if (_mat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/SunRays");
                if (sh == null || !sh.isSupported) { _noShader = true; Debug.LogWarning("[Look] the sun rays shader is missing or not supported here"); return; }
                _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            _pass ??= new RaysPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1 };      // (after the ink lines)
            if (_seen == null) { _seen = RTHandles.Alloc(1, 1, GraphicsFormat.R16G16B16A16_SFloat, filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp, name: "_TgSunSeen"); _fresh = true; }
            _pass.material = _mat; _pass.seen = _seen; _pass.fresh = _fresh; _fresh = false;
            _pass.follow = 1f - Mathf.Exp(-Time.unscaledDeltaTime / SeenIn);
            _pass.tint = new Vector4(tint.r * s, tint.g * s, tint.b * s, 0);
            _pass.flare = new Vector4(tint.r * f, tint.g * f, tint.b * f, f);
            // (where the picture is stored top row first, as on DirectX, Vulkan and Metal, the full-screen passes' coordinates run
            // downward: measured by test_looks.sh, which finds the rays round the sun)
            _pass.sunAt = new Vector2(at.x, SystemInfo.graphicsUVStartsAtTop ? 1f - at.y : at.y);
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            data.scriptableRenderer.EnqueuePass(_pass);
            RaysFrames++;
        }

        class RaysPass : ScriptableRenderPass
        {
            public Material material; public Vector4 tint, flare; public Vector2 sunAt; public RTHandle seen; public bool fresh; public float follow;
            static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture"), BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            static readonly int RaySun = Shader.PropertyToID("_RaySun"), RayTint = Shader.PropertyToID("_RayTint"), RayFlare = Shader.PropertyToID("_RayFlare"), RaySeen = Shader.PropertyToID("_RaySeen");
            static readonly MaterialPropertyBlock[] Blocks = { new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock() };

            class Data { public Material material; public TextureHandle source; public int pass; public Vector4 sun, tint, flare; public MaterialPropertyBlock block; public TextureHandle seen; }

            void Draw(RenderGraph rg, string name, TextureHandle source, TextureHandle target, int pass, Vector4 sun, Vector4 tint, int block, bool add, bool depth, UniversalResourceData res, TextureHandle seenIs = default)
            {
                using (var builder = rg.AddRasterRenderPass<Data>(name, out var data))
                {
                    data.material = material; data.source = source; data.pass = pass; data.sun = sun; data.tint = tint; data.block = Blocks[block]; data.seen = seenIs; data.flare = flare;
                    if (seenIs.IsValid()) builder.UseTexture(seenIs, AccessFlags.Read);
                    builder.UseTexture(source, AccessFlags.Read);
                    if (depth) builder.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(target, 0, add ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data d, RasterGraphContext ctx) =>
                    {
                        d.block.Clear();
                        d.block.SetTexture(BlitTexture, d.source);
                        d.block.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0));
                        d.block.SetVector(RaySun, d.sun);
                        d.block.SetVector(RayTint, d.tint); d.block.SetVector(RayFlare, d.flare);
                        if (d.seen.IsValid()) d.block.SetTexture(RaySeen, d.seen);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3, 1, d.block);
                    });
                }
            }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                var cam = frameData.Get<UniversalCameraData>();
                if (material == null || !res.activeColorTexture.IsValid() || !res.cameraDepthTexture.IsValid()) return;
                var t = cam.cameraTargetDescriptor;
                int w = Mathf.Max(1, t.width / 4), h = Mathf.Max(1, t.height / 4);
                TextureHandle Small(string n) => rg.CreateTexture(new TextureDesc(w, h)
                {
                    name = n, format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                    msaaSamples = MSAASamples.None, clearBuffer = false,
                });
                var sky = Small("_TgRaysSky"); var a = Small("_TgRaysA"); var b = Small("_TgRaysB");
                Vector4 At(float smear) => new Vector4(sunAt.x, sunAt.y, smear, 0);
                var eased = rg.ImportTexture(seen, new ImportResourceParams { clearOnFirstUse = fresh, clearColor = Color.clear, discardOnLastUse = false });
                Draw(rg, "Together Rays: how open the sun is", res.activeColorTexture, eased, 3, At(follow), Vector4.zero, 4, true, true, res);
                Draw(rg, "Together Rays: sky around the sun", res.activeColorTexture, sky, 0, At(0), Vector4.zero, 0, false, true, res, eased);
                Draw(rg, "Together Rays: long smear", sky, a, 1, At(0.9f), Vector4.zero, 1, false, false, res);
                Draw(rg, "Together Rays: short smear", a, b, 1, At(0.9f / 24f), Vector4.zero, 2, false, false, res);
                Draw(rg, "Together Rays: add", b, res.activeColorTexture, 2, At(0), tint, 3, true, false, res, eased);
            }
        }
    }
}
