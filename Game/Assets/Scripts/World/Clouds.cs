using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// Real clouds over the island, low enough to fly a balloon through and up above: heaps with flat undersides between
    /// Base and Top, drifting slowly. Going through one, everything goes white. They take their colours from the sky of
    /// the moment. Up there the sky's painted clouds thin out, because you are above the weather.
    /// </summary>
    public class Clouds : MonoBehaviour
    {
        public const float Base = 290f, Top = 365f, Reach = 4200f;
        /// <summary>With the painted sky they are seen only from up here: from the ground its own clouds are the clouds.</summary>
        const float Under = Base - 90f; static readonly int RichSky = Shader.PropertyToID("_TgSkyRich");
        const int Layers = 9, N = 256;
        static Clouds _one;
        /// <summary>When these are drawn just now, for other clouds to come before or after.</summary>
        public static int Queue { get; private set; } = 2950;
        public static void Ensure()
        {
            if (_one != null) return;
            var go = new GameObject("Clouds"); DontDestroyOnLoad(go); _one = go.AddComponent<Clouds>();
        }

        static float[] _n; Texture2D _tex; Material _mat, _mist; Mesh _up, _down; MeshFilter _mf; MeshRenderer _mr, _sheet; float _in; static float _cover = 0.5f;
        static float Drift => Time.time * 1.6f;

        void Awake()
        {
            var sh = Resources.Load<Shader>("Shaders/Clouds"); if (sh == null) { enabled = false; return; }
            MakeNoise();
            _tex = new Texture2D(N, N, TextureFormat.RFloat, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "cloud noise" };
            _tex.SetPixelData(_n, 0); _tex.Apply(true);
            _mat = new Material(sh); _mat.SetTexture("_Noise", _tex); _mat.SetFloat("_Reach", Reach);
            _mat.SetFloat("_Slab", (Top - Base) / (Layers - 1)); _mat.SetFloat("_Depth", Top - Base); _mat.SetFloat("_Gather", 1); _mat.SetFloat("_Under", Under);
            _up = Stack(false); _down = Stack(true); Soften();
            _mf = gameObject.AddComponent<MeshFilter>(); _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.sharedMaterial = _mat; _mr.shadowCastingMode = ShadowCastingMode.Off; _mr.receiveShadows = false; _mr.lightProbeUsage = LightProbeUsage.Off; _mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // the white inside one: a sheet right before the eyes
            var q = new GameObject("In the cloud"); q.transform.SetParent(transform, false);
            var m = new Mesh { vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(-1, 1), new Vector3(1, 1) }, triangles = new[] { 0, 2, 1, 1, 2, 3 }, bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f) };
            q.AddComponent<MeshFilter>().sharedMesh = m; _sheet = q.AddComponent<MeshRenderer>();
            _mist = new Material(Resources.Load<Shader>("Shaders/Mist")); _sheet.sharedMaterial = _mist; _sheet.shadowCastingMode = ShadowCastingMode.Off; _sheet.enabled = false;
        }

        static void MakeNoise()
        {
            if (_n != null) return;
            _n = new float[N * N]; float lo = 9, hi = -9;
            var rnd = new System.Random(5);
            for (int o = 0, cells = 4; o < 5; o++, cells *= 2)
            {
                var g = new float[cells * cells]; for (int i = 0; i < g.Length; i++) g[i] = (float)rnd.NextDouble();
                float amp = Mathf.Pow(0.5f, o);
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x * cells / (float)N, v = y * cells / (float)N; int a = (int)u, b = (int)v; u -= a; v -= b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
                    int a1 = (a + 1) % cells, b1 = (b + 1) % cells;
                    float w = Mathf.Lerp(Mathf.Lerp(g[b * cells + a], g[b * cells + a1], u), Mathf.Lerp(g[b1 * cells + a], g[b1 * cells + a1], u), v);
                    _n[y * N + x] += (o < 1 ? w : 1 - Mathf.Abs(w * 2 - 1)) * amp;      // (billows: rounded heaps)
                }
            }
            foreach (float f in _n) { lo = Mathf.Min(lo, f); hi = Mathf.Max(hi, f); }
            for (int i = 0; i < _n.Length; i++) _n[i] = (_n[i] - lo) / (hi - lo);
        }

        // ---- the shadows they throw on the land (Resources/Shaders/Air.hlsl, tgCloud)
        /// <summary>How much less of the sun there is under one, how much more between them, and how fast one may go before they are left out (meters a second: at such a pace light and shade would come too quickly).</summary>
        const float Shade = 0.36f, Between = 0.06f, FastFrom = 32f, FastFull = 60f;
        static readonly int ShadeId = Shader.PropertyToID("_TgCloud"), ShadeAt = Shader.PropertyToID("_TgCloudAt"), ShadeTo = Shader.PropertyToID("_TgCloudTo");
        Texture2D _soft; float _shade, _pace; Vector3 _wasAt; bool _begun;

        /// <summary>The same heaps, softened, for their shadows: the big shapes in one half of the picture, the middling ones in the other.</summary>
        void Soften()
        {
            const int M = 128; var a = new float[M * M]; for (int y = 0; y < M; y++) for (int x = 0; x < M; x++) a[y * M + x] = (_n[y * 2 * N + x * 2] + _n[y * 2 * N + x * 2 + 1] + _n[(y * 2 + 1) * N + x * 2] + _n[(y * 2 + 1) * N + x * 2 + 1]) * 0.25f;
            float[] Blur(float[] f, float s) { int r = Mathf.CeilToInt(s * 2.5f); for (int pass = 0; pass < 2; pass++) { var g = new float[M * M]; for (int y = 0; y < M; y++) for (int x = 0; x < M; x++) { float t = 0, w = 0; for (int k = -r; k <= r; k++) { float q = Mathf.Exp(-k * k / (2 * s * s)); w += q; t += q * (pass == 0 ? f[y * M + (x + k + M) % M] : f[(y + k + M) % M * M + x]); } g[y * M + x] = t / w; } f = g; } return f; }
            float[] big = Blur(a, 1f), mid = Blur(a, 3f); _soft = new Texture2D(M, M, UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16_SFloat, UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain) { name = "cloud shadows", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat };
            var h = new ushort[M * M * 2]; for (int k = 0; k < a.Length; k++) { h[k * 2] = Mathf.FloatToHalf(big[k]); h[k * 2 + 1] = Mathf.FloatToHalf(mid[k]); }
            _soft.SetPixelData(h, 0); _soft.Apply(true, true); Shader.SetGlobalTexture(ShadeId, _soft);
        }

        void Shadows(Vector3 eye)
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.002f), v = Vector3.Distance(eye, _wasAt) / dt; _wasAt = eye; if (v < 400f) _pace = Mathf.Lerp(_pace, v, 1f - Mathf.Exp(-dt / 0.7f));
            var sun = RenderSettings.sun; var moods = LookRig.Instance != null ? LookRig.Instance.Moods : null; Vector3 to = sun != null ? -sun.transform.forward : Vector3.up; float want = 0;
            if (sun != null && !WaterEyes.Under) want = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.10f, 0.28f, to.y)) * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FastFrom, FastFull, _pace))) * Mathf.InverseLerp(0.4f, 1f, Down.Fill) * (moods != null ? 1f - Mathf.Clamp01((moods.Share("night") + moods.Share("eerie")) * 3f) : 1f);
            want *= Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.52f, 0.64f, _cover));      // (under a sky full of them there is little sun left to take away)
            _shade = _begun ? Mathf.MoveTowards(_shade, want, dt / 5f) : want; _begun = true; float s = Town.Town.Map ? 0f : _shade, up = Mathf.Max(0.1f, to.y);
            Shader.SetGlobalVector(ShadeAt, new Vector4(Drift, _cover, Between * s, (Shade + Between) * s)); Shader.SetGlobalVector(ShadeTo, new Vector4(to.x / up, to.z / up, Base + 15f, 1f / (Top - Base)));
        }

        static float Look(float u, float v)
        {
            u = Mathf.Repeat(u, 1) * N - 0.5f; v = Mathf.Repeat(v, 1) * N - 0.5f; int a = Mathf.FloorToInt(u), b = Mathf.FloorToInt(v); u -= a; v -= b;
            float G(int x, int y) => _n[((y % N + N) % N) * N + (x % N + N) % N];
            return Mathf.Lerp(Mathf.Lerp(G(a, b), G(a + 1, b), u), Mathf.Lerp(G(a, b + 1), G(a + 1, b + 1), u), v);
        }

        /// <summary>How deep in cloud a place is (over 0: in one). The same sum as the shader's.</summary>
        public static float Thick(Vector3 p)
        {
            float h = (p.y - Base) / (Top - Base); if (h < 0 || h > 1) return -1;
            MakeNoise();
            float x = p.x - Drift, z = p.z;
            float n = Look(x / 2600f, z / 2600f) * 0.5f + Look(x / 610f + 0.37f, z / 610f + 0.37f) * 0.36f + Look(x / 143f + h * 0.07f, z / 143f + h * 0.07f) * 0.14f;
            return (n - (1 - _cover + 0.34f * h * h + 0.10f * Mathf.Pow(1 - h, 6))) * 7f;
        }

        static Mesh Stack(bool flip)
        {
            const int R = 40; float[] rings = { 0, 60, 150, 320, 700, 1500, 2700, Reach };
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            for (int l0 = 0; l0 < Layers; l0++)
            {
                int l = flip ? Layers - 1 - l0 : l0; float h = l / (float)(Layers - 1), y = Mathf.Lerp(Base, Top, h); int at = v.Count;
                for (int r = 0; r < rings.Length; r++) for (int k = 0; k < R; k++) { float a = k * Mathf.PI * 2 / R; v.Add(new Vector3(Mathf.Cos(a) * rings[r], y, Mathf.Sin(a) * rings[r])); uv.Add(new Vector2(0, h)); }
                for (int r = 0; r + 1 < rings.Length; r++) for (int k = 0; k < R; k++) { int a = at + r * R + k, b = at + r * R + (k + 1) % R; t.AddRange(new[] { a, a + R, b, b, a + R, b + R }); }
            }
            var m = new Mesh { name = "clouds" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.bounds = new Bounds(new Vector3(0, (Base + Top) / 2, 0), new Vector3(Reach * 2, Top - Base + 10, Reach * 2)); return m;
        }

        void LateUpdate() { using (Hitches.Took("clouds")) After(); }
        void After()
        {
            var eye = Together.Fly.Drone.Eye;
            transform.position = new Vector3(eye.x, 0, eye.z);
            bool drawn = eye.y > Under || Shader.GetGlobalFloat(RichSky) < 0.999f; if (_mr.enabled != drawn) _mr.enabled = drawn;
            // seen from below the nearest sheet is the lowest, so the highest is drawn first; from above the other way round
            _mf.sharedMesh = eye.y < (Base + Top) / 2 ? _down : _up;
            var sky = RenderSettings.skybox; if (sky == null || !sky.HasProperty("_CloudColor")) return;
            Color light = sky.GetColor("_CloudColor"), shade = sky.GetColor("_CloudShade"), far = sky.GetColor("_Horizon");
            _cover = Mathf.Lerp(0.42f, 0.64f, sky.GetFloat("_CloudAmount"));
            _mat.SetColor("_Light", light); _mat.SetColor("_Shade", shade); _mat.SetColor("_Far", far); _mat.SetColor("_Sun", sky.GetColor("_SunColor")); _mat.SetVector("_SunDir", sky.GetVector("_SunDir"));
            _mat.SetFloat("_Cover", _cover); _mat.SetFloat("_Drift", Drift); Shadows(eye);
            // (from above they lie over the sea and the lakes, which are drawn at 2980; from below the sea is nearer than they are)
            int queue = eye.y < (Base + Top) / 2 ? 2950 : 2981; if (_mat.renderQueue != queue) _mat.renderQueue = Queue = queue;
            Shader.SetGlobalFloat("_TgAloft", Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Base - 60, Top + 40, eye.y)));
            _in = Mathf.Lerp(_in, Mathf.Clamp01(Thick(eye)), 1 - Mathf.Exp(-3 * Time.deltaTime));
            bool show = _in > 0.01f; if (_sheet.enabled != show) _sheet.enabled = show;
            if (show) _mist.SetColor("_Color", new Color(Mathf.Lerp(shade.r, light.r, 0.6f), Mathf.Lerp(shade.g, light.g, 0.6f), Mathf.Lerp(shade.b, light.b, 0.6f), _in));
        }
    }
}
