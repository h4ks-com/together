using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    // What is in the air, drawn (Resources/Shaders/Wonder.shader): mist, shafts of light, the glow round lamps, in one walk through the air at a quarter of the
    // picture's size, laid over it to the exact edge of everything. Only for the game's own camera, and nothing at all is drawn when there is nothing of it.
    public sealed partial class Wonder
    {
        // ------------------------------------------------------------------ the glow round lamps

        /// <summary>Lamps whose light is reckoned from somewhere else than where they hang (a step before their wall): where they hang.</summary>
        public static readonly Dictionary<Light, Vector3> Hung = new Dictionary<Light, Vector3>();
        const int HaloN = 24; const float HaloFar = 44f, HaloNear = 28f;
        sealed class Halo { public Light l; public float now, power, d; public Vector3 color; public bool goes; }
        readonly Halo[] _halos = NewHalos(); static Halo[] NewHalos() { var h = new Halo[HaloN]; for (int i = 0; i < HaloN; i++) h[i] = new Halo(); return h; }
        readonly Vector4[] _haloAt = new Vector4[HaloN], _haloColor = new Vector4[HaloN]; int _haloCount; readonly List<(float d, Light l)> _seen = new List<(float, Light)>(64); float _seenNext; bool _seenNew;

        /// <summary>The lamps in the picture, a few times a second, as the picture's own list has them (called while it is put together).</summary>
        void See(UniversalLightData lights)
        {
            if (Time.unscaledTime < _seenNext || !lights.visibleLights.IsCreated) return; _seenNext = Time.unscaledTime + 0.25f; _seenNew = true; _seen.Clear(); var eye = Fly.Drone.Eye; var all = lights.visibleLights;
            for (int i = 0; i < all.Length && _seen.Count < 64; i++)
            {
                var v = all[i]; if (v.lightType != LightType.Point && v.lightType != LightType.Spot || v.range < 1.2f) continue; var m = v.localToWorldMatrix; float d = (new Vector3(m.m03, m.m13, m.m23) - eye).magnitude; if (d > HaloFar) continue; var l = v.light; if (l != null) _seen.Add((d, l));
            }
            _seen.Sort(ByFar);
        }
        static readonly System.Comparison<(float d, Light l)> ByFar = (a, b) => a.d.CompareTo(b.d);

        void Halos(float dt, Vector3 eye, float evening)
        {
            if (_seenNew)
            {
                // (one that glows keeps its place while it burns and is near, in the picture or not; a new one takes only a place that has gone dark)
                _seenNew = false; foreach (var (far, l) in _seen) { Halo free = null; bool has = false; foreach (var h in _halos) { if (h.l == l) { has = true; break; } if (h.l == null && free == null) free = h; } if (has) continue; if (free == null) { Halo last = null; foreach (var h in _halos) if (!h.goes && (last == null || h.d > last.d)) last = h; if (last != null && last.d > far + 5f) last.goes = true; break; }      // (all taken: the furthest goes out slowly and leaves its place to a nearer one)
                    free.l = l; free.goes = false; free.d = far; free.now = free.power = 0; free.color = Tint(l); }
            }
            _haloCount = 0;
            foreach (var h in _halos)
            {
                if (ReferenceEquals(h.l, null)) continue; if (h.l == null) { h.l = null; h.now = 0; continue; }      // (its lamp is no more)
                var at = Hung.TryGetValue(h.l, out var hung) ? hung : h.l.transform.position; float d = (at - eye).magnitude; h.d = d; bool on = !h.goes && h.l.enabled && h.l.gameObject.activeInHierarchy && d < HaloFar; h.power = Mathf.MoveTowards(h.power, on ? Mathf.Min(1.4f, h.l.intensity) : 0, dt * 0.45f);
                h.now = Mathf.MoveTowards(h.now, on && evening > 0.02f ? evening : 0, dt / LampOver); if (h.now <= 0.001f || h.power <= 0.001f) { if (!on) h.l = null; continue; }
                h.color = Vector3.MoveTowards(h.color, Tint(h.l), dt * 0.4f); float k = Glow * Mathf.SmoothStep(0, 1, h.now) * h.power * (1 - S(HaloNear, HaloFar - 2f, d)) * (0.45f + 0.75f * Damp); if (k < 1e-5f) continue;
                _haloAt[_haloCount] = new Vector4(at.x, at.y, at.z, Mathf.Clamp(h.l.range * 0.55f, 1.6f, 4.2f) * (0.8f + 0.35f * Damp)); _haloColor[_haloCount++] = h.color * k;
            }
        }
        static Vector3 Tint(Light l) { var c = l.color.linear; float m = Mathf.Max(0.05f, c.maxColorComponent); return new Vector3(c.r, c.g, c.b) / m; }

        // ------------------------------------------------------------------ the billows of the mist

        Texture3D _puffs; Task<byte[]> _puffing; const int Puff = 48;
        Texture3D Puffs()
        {
            if (_puffs != null) return _puffs; if (_puffing == null) { _puffing = Task.Run(MakePuffs); return null; } if (!_puffing.IsCompleted || _puffing.IsFaulted) return null;
            _puffs = new Texture3D(Puff, Puff, Puff, TextureFormat.R8, true) { name = "billows", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave }; _puffs.SetPixelData(_puffing.Result, 0); _puffs.Apply(true, true); _puffing = Task.FromResult<byte[]>(null); return _puffs;
        }
        /// <summary>Soft noise that runs into itself on every side.</summary>
        static byte[] MakePuffs()
        {
            const int N = Puff; var o = new float[N * N * N]; float lo = 9, hi = -9;
            float R(int x, int y, int z, int s) { uint h = unchecked((uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u + (uint)s * 1274126177u); unchecked { h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; } return (h & 0xffff) / 65535f; }
            float F(float t) => t * t * t * (t * (t * 6 - 15) + 10);
            for (int oct = 0; oct < 3; oct++)
            {
                int c = 3 << oct; float amp = oct == 0 ? 1f : oct == 1 ? 0.5f : 0.22f, per = c / (float)N;
                for (int z = 0; z < N; z++) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x * per, v = y * per, w = z * per; int i = (int)u, j = (int)v, k = (int)w, i1 = (i + 1) % c, j1 = (j + 1) % c, k1 = (k + 1) % c; u = F(u - i); v = F(v - j); w = F(w - k); float L(float a, float b, float t) => a + (b - a) * t;
                    o[(z * N + y) * N + x] += amp * L(L(L(R(i, j, k, oct), R(i1, j, k, oct), u), L(R(i, j1, k, oct), R(i1, j1, k, oct), u), v), L(L(R(i, j, k1, oct), R(i1, j, k1, oct), u), L(R(i, j1, k1, oct), R(i1, j1, k1, oct), u), v), w);
                }
            }
            foreach (float f in o) { if (f < lo) lo = f; if (f > hi) hi = f; } var b = new byte[o.Length]; for (int i = 0; i < b.Length; i++) b[i] = (byte)(255f * (o[i] - lo) / (hi - lo)); return b;
        }

        // ------------------------------------------------------------------ drawn

        Material _mat; AirPass _pass; bool _none;
        /// <summary>For tests: in how many pictures it was drawn.</summary>
        public static int Frames { get; private set; }

        void Begin(ScriptableRenderContext _, Camera cam)
        {
            if (_none || !_open || cam.cameraType != CameraType.Game || cam != Camera.main || cam.orthographic || _moods == null || Looks.Now.rays <= 0) return;
            bool something = Mist > 0.003f || Shafts > 0.02f || _haloCount > 0 || Bow > 0.003f || _warm > 0.01f || Woods * OldHere > 0.01f; var puffs = Puffs(); if (!something && _seenNext > Time.unscaledTime - 1f) return;
            if (_mat == null) { var sh = Resources.Load<Shader>("Shaders/Wonder"); if (sh == null || !sh.isSupported) { _none = true; Debug.LogWarning("[Wonder] the shader of what is in the air is missing or not supported here"); return; } _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave }; }
            var data = cam.GetUniversalAdditionalCameraData(); if (data == null || data.scriptableRenderer == null) return; _pass ??= new AirPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1, of = this }; var p = _pass;
            p.material = _mat; p.puffs = puffs; float mist = puffs != null && _land.has ? Mathf.SmoothStep(0, 1, Mist) * MistMost : 0; p.mist = new Vector4(mist, Shafts, 0, Gold);
            var P = cam.projectionMatrix; var t = cam.transform; Vector3 r = t.right / P.m00, u = t.up / P.m11, f = t.forward; float down = SystemInfo.graphicsUVStartsAtTop ? -1f : 1f;      // (as in SunRays: there the picture is stored top row first)
            p.ray0 = f + r * (P.m02 - 1f) + u * (P.m12 - down); p.rayX = r * 2f; p.rayY = u * (2f * down);
            // the mist's own color is that of the air near by, a little toward the sky's low light (FarAir has both as light, not as a screen shows them)
            Vector4 near = Shader.GetGlobalVector(AirNear), far = Shader.GetGlobalVector(AirFar); p.color = Vector4.Lerp(near, far, 0.55f) * 0.92f; var L = Shader.GetGlobalVector(TownGlow); p.warm = L.sqrMagnitude > 1e-4f ? new Vector4(L.x, L.y, L.z, 0) / Mathf.Max(0.3f, Mathf.Max(L.x, Mathf.Max(L.y, L.z))) : new Vector4(1f, 0.55f, 0.24f, 0);
            p.haloAt = _haloAt; p.haloColor = _haloColor; p.halos = _haloCount; data.scriptableRenderer.EnqueuePass(p); Frames++;
        }
        static readonly int AirNear = Shader.PropertyToID("_TgAirNear"), AirFar = Shader.PropertyToID("_TgAirFar"), TownGlow = Shader.PropertyToID("_TgTownGlow");

        sealed class AirPass : ScriptableRenderPass
        {
            public Wonder of; public Material material; public Texture3D puffs; public Vector4 mist, ray0, rayX, rayY, color, warm; public Vector4[] haloAt, haloColor; public int halos;
            static readonly int BlitScaleBias = Id("_BlitScaleBias"), Depth = Id("_TgDepth"), Raw = Id("_ShadowRaw"), RawSize = Id("_ShadowSize"), Deep = Id("_AirDeep"), DeepAt = Id("_AirDeepAt"), Shade = Id("_AirShade"), ShadeHow = Id("_AirShadeHow"), Hills = Id("_AirHills"), A = Id("_AirA"), B = Id("_AirB"), PuffsId = Id("_AirPuffs"),
                MistId = Id("_AirMist"), Size = Id("_AirSize"), Ray0 = Id("_AirRay0"), RayX = Id("_AirRayX"), RayY = Id("_AirRayY"), Color_ = Id("_AirMistColor"), Warm = Id("_AirWarm"), HaloAt = Id("_HaloAt"), HaloColor = Id("_HaloColor"), HaloCount = Id("_HaloN");
            static int Id(string n) => Shader.PropertyToID(n);
            class Data { public AirPass of; public MaterialPropertyBlock block; public int pass; public TextureHandle a, b, c; public int ia, ib, ic; public Vector4 size, how; public bool all; }
            readonly MaterialPropertyBlock[] _blocks = { new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock() };
            const int Soft = 512, Land = 256; static int _can = -1;

            void Step(RenderGraph rg, string name, int block, int pass, TextureHandle to, TextureHandle to2, Vector4 size, Vector4 how, bool over, bool all, TextureHandle a, int ia, TextureHandle b = default, int ib = 0, TextureHandle c = default, int ic = 0)
            {
                using (var builder = rg.AddRasterRenderPass<Data>(name, out var d))
                {
                    d.of = this; d.block = _blocks[block]; d.pass = pass; d.size = size; d.how = how; d.all = all; d.a = a; d.b = b; d.c = c; d.ia = ia; d.ib = ib; d.ic = ic;
                    if (a.IsValid()) builder.UseTexture(a, AccessFlags.Read); if (b.IsValid()) builder.UseTexture(b, AccessFlags.Read); if (c.IsValid()) builder.UseTexture(c, AccessFlags.Read);
                    builder.SetRenderAttachment(to, 0, over ? AccessFlags.ReadWrite : AccessFlags.WriteAll); if (to2.IsValid()) builder.SetRenderAttachment(to2, 1, AccessFlags.WriteAll); builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data q, RasterGraphContext x) =>
                    {
                        var m = q.block; var o = q.of; m.Clear(); m.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0)); m.SetVector(Size, q.size); if (q.a.IsValid()) m.SetTexture(q.ia, q.a); if (q.b.IsValid()) m.SetTexture(q.ib, q.b); if (q.c.IsValid()) m.SetTexture(q.ic, q.c);
                        m.SetVector(q.pass == 4 ? RawSize : ShadeHow, q.how); m.SetVector(Ray0, o.ray0); m.SetVector(RayX, o.rayX); m.SetVector(RayY, o.rayY);
                        if (q.all) { m.SetVector(MistId, o.mist); m.SetVector(Color_, o.color); m.SetVector(Warm, o.warm); m.SetVectorArray(HaloAt, o.haloAt); m.SetVectorArray(HaloColor, o.haloColor); m.SetFloat(HaloCount, o.halos); if (o.puffs != null) m.SetTexture(PuffsId, o.puffs); }
                        x.cmd.DrawProcedural(Matrix4x4.identity, o.material, q.pass, MeshTopology.Triangles, 3, 1, m);
                    });
                }
            }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); var cam = frame.Get<UniversalCameraData>(); of.See(frame.Get<UniversalLightData>()); if (material == null || res.isActiveTargetBackBuffer || !res.activeColorTexture.IsValid() || !res.activeDepthTexture.IsValid()) return;
                if (mist.x <= 0.002f && mist.y <= 0.02f && halos == 0 && Bow <= 0.003f && of._warm <= 0.01f && Woods * OldHere <= 0.01f) return;
                if (_can < 0) _can = SystemInfo.IsFormatSupported(GraphicsFormat.R32G32_SFloat, GraphicsFormatUsage.Linear | GraphicsFormatUsage.Render) ? 1 : 0;
                var t = cam.cameraTargetDescriptor; int w = (t.width + 3) / 4, h = (t.height + 3) / 4; var size = new Vector4(w, h, t.width, t.height);
                TextureHandle New(string n, int a, int b, GraphicsFormat f, FilterMode by) => rg.CreateTexture(new TextureDesc(a, b) { name = n, format = f, filterMode = by, wrapMode = TextureWrapMode.Clamp, msaaSamples = MSAASamples.None, clearBuffer = false });
                var from = res.activeDepthTexture; var desc = rg.GetTextureDesc(from); int dots = desc.bindTextureMS ? (int)desc.msaaSamples : 1, by_ = dots >= 8 ? 3 : dots >= 4 ? 2 : dots >= 2 ? 1 : 0;
                var deep = New("_TgAirDeep", w, h, GraphicsFormat.R32G32_SFloat, FilterMode.Point); Step(rg, "Together Air: how far one sees", 0, by_, deep, default, size, default, false, false, from, Depth);
                // the shadows made soft (only of one map, or of four in a square)
                var sh = frame.Get<UniversalShadowData>(); int parts = sh.mainLightShadowCascadesCount; bool shade = _can == 1 && mist.y > 0.02f && sh.supportsMainLightShadows && (parts == 4 || parts == 1) && res.mainShadowsTexture.IsValid() && sh.mainLightShadowmapWidth > 64; TextureHandle soft = default;
                if (shade) { soft = New("_TgAirShade", Soft, Soft, GraphicsFormat.R32G32_SFloat, FilterMode.Bilinear); Step(rg, "Together Air: soft shadows", 1, 4, soft, default, size, new Vector4(sh.mainLightShadowmapWidth, sh.mainLightShadowmapHeight, parts, 0), false, false, res.mainShadowsTexture, Raw); }
                TextureHandle hills = default; if (mist.x > 0.002f) { hills = New("_TgAirHills", Land, Land, GraphicsFormat.R16_SFloat, FilterMode.Bilinear); Step(rg, "Together Air: the hills' shadows", 2, 5, hills, default, size, default, false, false, default, 0); }
                var none = rg.defaultResources.blackTexture; var a1 = New("_TgAirNear1", w, h, GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Point); var b1 = New("_TgAirFar1", w, h, GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Point); var a2 = New("_TgAirNear2", w, h, GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Point); var b2 = New("_TgAirFar2", w, h, GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Point);
                Step(rg, "Together Air: through the air", 3, 6, a1, b1, size, new Vector4(1.5f / Soft, 1.5f / Soft, shade ? 1 : 0, 0), false, true, deep, Deep, shade ? soft : none, Shade, hills.IsValid() ? hills : none, Hills);
                Step(rg, "Together Air: evened out", 4, 7, a2, b2, size, default, false, false, deep, Deep, a1, A, b1, B); Over(rg, 8 + by_, res.activeColorTexture, from, deep, a2, b2, size);
            }

            class Last { public AirPass of; public TextureHandle depth, deep, a, b; public Vector4 size; public int pass; }
            void Over(RenderGraph rg, int pass, TextureHandle to, TextureHandle depth, TextureHandle deep, TextureHandle a, TextureHandle b, Vector4 size)
            {
                using (var builder = rg.AddRasterRenderPass<Last>("Together Air: laid over", out var d))
                {
                    d.of = this; d.depth = depth; d.deep = deep; d.a = a; d.b = b; d.size = size; d.pass = pass; builder.UseTexture(depth, AccessFlags.Read); builder.UseTexture(deep, AccessFlags.Read); builder.UseTexture(a, AccessFlags.Read); builder.UseTexture(b, AccessFlags.Read); builder.SetRenderAttachment(to, 0, AccessFlags.ReadWrite); builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Last q, RasterGraphContext x) =>
                    {
                        var o = q.of; var m = o._blocks[5]; m.Clear(); m.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0)); m.SetVector(Size, q.size); m.SetTexture(Depth, q.depth); m.SetTexture(DeepAt, q.deep); m.SetTexture(A, q.a); m.SetTexture(B, q.b); m.SetVector(Ray0, o.ray0); m.SetVector(RayX, o.rayX); m.SetVector(RayY, o.rayY);
                        x.cmd.DrawProcedural(Matrix4x4.identity, o.material, q.pass, MeshTopology.Triangles, 3, 1, m);
                    });
                }
            }
        }
    }
}
