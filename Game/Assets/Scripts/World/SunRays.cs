using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// The anime look's sunlight: rays streaming from the sun through the gaps between roofs, trees and clouds
    /// (Resources/Shaders/SunRays.shader), and a lens flare on the sun (glow, halo, a streak and a chain of ghosts), both in
    /// the sun's colour, strongest at dusk, gone at night and in the eerie mood, and only while the sun is in or near the
    /// picture. Only the game's own camera gets them. A look with neither (Painted) runs nothing at all.
    /// </summary>
    public class SunRays : MonoBehaviour
    {
        Material _mat; RaysPass _pass; bool _noShader;
        LensFlareComponentSRP _flare; LensFlareDataSRP _flareData; Light _flareOn;

        /// <summary>For the test: how strong the rays and the flare were last frame (0: not drawn).</summary>
        public static float RaysNow { get; private set; }
        public static float FlareNow { get; private set; }
        /// <summary>For the test: how many frames the rays were drawn in.</summary>
        public static int RaysFrames { get; private set; }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            if (_flare != null) _flare.enabled = false;
            RaysNow = 0; FlareNow = 0;
        }
        void OnDestroy() { if (_mat != null) Destroy(_mat); if (_flareData != null) Destroy(_flareData); }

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

        void Update() => Flare();

        // ---------------------------------------------------------------- the rays

        void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType != CameraType.Game || cam != Camera.main) return;
            var L = Looks.Now;
            float s = 0f; Color tint = Color.white; Vector3 at = default;
            if (L.rays > 0 && !_noShader && SkySun(out var sun, out var sc))
            {
                float up = Mathf.Clamp01((sun.y + 0.02f) / 0.08f);
                s = L.rays * ByMood(L.raysDusk) * up * InView(cam, sun, 0.3f, out at);
                sc /= Mathf.Max(1e-3f, sc.maxColorComponent);
                tint = Color.Lerp(sc, Color.white, 0.25f);
            }
            RaysNow = s;
            if (s <= 0.002f) return;
            if (_mat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/SunRays");
                if (sh == null || !sh.isSupported) { _noShader = true; Debug.LogWarning("[Look] the sun rays shader is missing or not supported here"); return; }
                _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            _pass ??= new RaysPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1 };      // (after the ink lines)
            _pass.material = _mat;
            _pass.tint = new Vector4(tint.r * s, tint.g * s, tint.b * s, 0);
            // (where the picture is stored top row first, as on DirectX, Vulkan and Metal, the full-screen passes' coordinates run
            // downward: measured by test_looks.sh, which finds the rays round the sun)
            _pass.sunAt = new Vector2(at.x, SystemInfo.graphicsUVStartsAtTop ? 1f - at.y : at.y);
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            data.scriptableRenderer.EnqueuePass(_pass);
            RaysFrames++;
        }

        class RaysPass : ScriptableRenderPass
        {
            public Material material; public Vector4 tint; public Vector2 sunAt;
            static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture"), BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            static readonly int RaySun = Shader.PropertyToID("_RaySun"), RayTint = Shader.PropertyToID("_RayTint");
            static readonly MaterialPropertyBlock[] Blocks = { new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock() };

            class Data { public Material material; public TextureHandle source; public int pass; public Vector4 sun, tint; public MaterialPropertyBlock block; }

            void Draw(RenderGraph rg, string name, TextureHandle source, TextureHandle target, int pass, Vector4 sun, Vector4 tint, int block, bool add, bool depth, UniversalResourceData res)
            {
                using (var builder = rg.AddRasterRenderPass<Data>(name, out var data))
                {
                    data.material = material; data.source = source; data.pass = pass; data.sun = sun; data.tint = tint; data.block = Blocks[block];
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
                        d.block.SetVector(RayTint, d.tint);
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
                Draw(rg, "Together Rays: sky around the sun", res.activeColorTexture, sky, 0, At(0), Vector4.zero, 0, false, true, res);
                Draw(rg, "Together Rays: long smear", sky, a, 1, At(0.9f), Vector4.zero, 1, false, false, res);
                Draw(rg, "Together Rays: short smear", a, b, 1, At(0.9f / 24f), Vector4.zero, 2, false, false, res);
                Draw(rg, "Together Rays: add", b, res.activeColorTexture, 2, At(0), tint, 3, true, false, res);
            }
        }

        // ---------------------------------------------------------------- the lens flare

        void Flare()
        {
            var L = Looks.Now; var sunLight = RenderSettings.sun;
            float s = 0f;
            if (L.flare > 0 && sunLight != null && sunLight.type == LightType.Directional && SkySun(out var sun, out _))
            {
                var cam = Camera.main;
                float up = Mathf.Clamp01((sun.y + 0.01f) / 0.06f);
                s = cam != null ? L.flare * ByMood(1.25f) * up : 0f;
            }
            FlareNow = s;
            if (s <= 0.002f) { if (_flare != null && _flare.enabled) _flare.enabled = false; return; }
            if (_flare == null || _flareOn != sunLight)
            {
                if (_flare != null) _flare.enabled = false;
                _flareOn = sunLight;
                _flare = sunLight.GetComponent<LensFlareComponentSRP>();
                if (_flare == null) _flare = sunLight.gameObject.AddComponent<LensFlareComponentSRP>();
                _flareData ??= MakeFlare();
                _flare.lensFlareData = _flareData;
                _flare.useOcclusion = true; _flare.sampleCount = 16; _flare.allowOffScreen = false; _flare.attenuationByLightShape = false; _flare.scale = 1f;
            }
            _flare.intensity = s;
            if (!_flare.enabled) _flare.enabled = true;
        }

        /// <summary>The flare, made here (nothing to load): a soft glow and a thin halo round the sun, a long streak across it, and
        /// a chain of six-sided ghosts and soft discs through the middle of the picture, warm near the sun and cool far from it.</summary>
        /// <remarks>How Unity reads the two numbers (LensFlareCommonSRP, LensFlareCommon.hlsl): edgeOffset 1 fades from the very middle
        /// to the rim, edgeOffset 0 is a flat disc with a hard rim; the fade is raised to e^(4 × (1 − fallOff)), so a low fallOff is a
        /// tight point and fallOff 1 a straight fade. The glow and the streak fade all the way (they were flat plates at dusk); the
        /// core and the ghosts keep crisp rims on purpose.</remarks>
        static LensFlareDataSRP MakeFlare()
        {
            var d = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            d.name = "Sun flare (anime look)"; d.hideFlags = HideFlags.HideAndDontSave;
            LensFlareDataElementSRP E(SRPLensFlareType type, float pos, float scale, float intensity, Color tint)
                => new LensFlareDataElementSRP { flareType = type, position = pos, uniformScale = scale, localIntensity = intensity, tint = tint, modulateByLightColor = true, blendMode = SRPLensFlareBlendMode.Additive };
            var glow = E(SRPLensFlareType.Circle, 0f, 7f, 0.35f, new Color(1f, 0.92f, 0.8f, 1f)); glow.fallOff = 0.7f; glow.edgeOffset = 1f;
            var core = E(SRPLensFlareType.Circle, 0f, 1.6f, 0.9f, new Color(1f, 0.98f, 0.92f, 1f)); core.fallOff = 0.6f; core.edgeOffset = 0.2f;
            var halo = E(SRPLensFlareType.Ring, 0f, 11f, 0.14f, new Color(0.85f, 0.95f, 1f, 1f)); halo.ringThickness = 0.035f; halo.fallOff = 0.5f;
            var streak = E(SRPLensFlareType.Circle, 0f, 1f, 0.42f, new Color(1f, 0.93f, 0.85f, 1f)); streak.sizeXY = new Vector2(26f, 0.16f); streak.fallOff = 0.72f; streak.edgeOffset = 1f;
            var hexes = E(SRPLensFlareType.Polygon, 0.3f, 1.1f, 0.16f, Color.white); hexes.sideCount = 6; hexes.sdfRoundness = 0.12f; hexes.fallOff = 0.7f; hexes.edgeOffset = 0.06f;
            hexes.allowMultipleElement = true; hexes.count = 5; hexes.distribution = SRPLensFlareDistribution.Uniform; hexes.lengthSpread = 1.3f;
            var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.85f), 0.5f), new GradientColorKey(new Color(0.45f, 0.85f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            hexes.colorGradient = grad;
            var far = E(SRPLensFlareType.Circle, 1.15f, 3.2f, 0.1f, new Color(0.55f, 0.85f, 1f, 1f)); far.fallOff = 0.8f; far.edgeOffset = 0.05f;
            var mid = E(SRPLensFlareType.Circle, 0.62f, 0.7f, 0.22f, new Color(0.7f, 1f, 0.8f, 1f)); mid.fallOff = 0.5f; mid.edgeOffset = 0.1f;
            d.elements = new[] { glow, core, halo, streak, hexes, mid, far };
            return d;
        }
    }
}
