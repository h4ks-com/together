using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Together.World
{
    /// <summary>
    /// The wind over the land, as something that travels. A picture of gusts, half a kilometer a side and running on into itself, slides
    /// over the country with the wind: each gust comes on over some fifteen meters, holds, and lets go slowly over fifty. Everything
    /// that bends goes by it (Resources/Shaders/Wind.hlsl): one sees a gust run through the grass, reach a wood, go up through its crowns
    /// and out over the next meadow. A second, finer picture goes over it at another pace, so that no two gusts are alike.
    /// </summary>
    public sealed class Winds : MonoBehaviour
    {
        // ---- everything there is to turn
        /// <summary>How fast gusts travel on a fair day (meters a second), and how much faster in the hardest weather.</summary>
        const float Pace = 8.5f, PaceHard = 6f;
        /// <summary>How wide the two pictures lie over the land (meters).</summary>
        const float Wide = 512f, Fine = 149f;
        const int N = 128;

        /// <summary>The way it blows (level; not quite one long, as the shaders have always had it).</summary>
        public static readonly Vector2 Way = new Vector2(0.86f, 0.50f);
        static readonly int GustId = Shader.PropertyToID("_TgGust"), AtId = Shader.PropertyToID("_TgGustAt");
        static Texture2D _picture; static Vector2[] _p; static double _a, _b; static Vector4 _at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (Net.NetGame.Headless || _picture != null) return; var g = new GameObject("Winds"); DontDestroyOnLoad(g); g.AddComponent<Winds>(); Make(); }

        void Update()
        {
            using var tookHere = Hitches.Took("air and rays");
            float dt = Mathf.Min(Time.deltaTime, 0.1f), v = Pace + PaceHard * Mathf.Clamp01(Shader.GetGlobalFloat("_TgBlow"));
            // (how far it has come, not how long it has blown: when it freshens nothing jumps)
            _a = (_a + dt * v) % 1e5; _b = (_b + dt * v * 0.62) % 1e5; Send();
        }
        static void Send()
        {
            // (kept inside one picture's width, so that the shaders' small numbers stay exact)
            float F(double d, float way, float wide) => (float)((d * way / wide) % 1.0);
            _at = new Vector4(F(_a, Way.x, Wide), F(_a, Way.y, Wide), F(_b, Way.x, Fine), F(_b, Way.y, Fine)); Shader.SetGlobalVector(AtId, _at);
        }

        /// <summary>How hard it gusts at a spot now, 0 to 1: the same as the shaders have it.</summary>
        public static float At(float x, float z)
        {
            if (_p == null) return 0.4f; float a = Look(x / Wide - _at.x, z / Wide - _at.y).x, b = Look(x / Fine - _at.z, z / Fine - _at.w).y; return Mathf.Clamp01(a * 0.78f + b * 0.30f - 0.04f);
        }
        static Vector2 Look(float u, float v)
        {
            u = Mathf.Repeat(u, 1) * N - 0.5f; v = Mathf.Repeat(v, 1) * N - 0.5f; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v); float fu = u - i, fv = v - j; Vector2 P(int a, int b) => _p[((b % N + N) % N) * N + (a % N + N) % N];
            return Vector2.Lerp(Vector2.Lerp(P(i, j), P(i + 1, j), fu), Vector2.Lerp(P(i, j + 1), P(i + 1, j + 1), fu), fv);
        }

        static void Make()
        {
            // smooth lumps that run on over the edges, longer across the wind than along it: a gust is a front
            float Lumps(float x, float y, int cells, int seed)
            {
                float u = x * cells, v = y * cells; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v); float fu = u - i, fv = v - j; fu = fu * fu * fu * (fu * (fu * 6 - 15) + 10); fv = fv * fv * fv * (fv * (fv * 6 - 15) + 10);
                float H(int a, int b) { a = (a % cells + cells) % cells; b = (b % cells + cells) % cells; uint h = (uint)(a * 374761393 + b * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
                return Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), fu), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), fu), fv);
            }
            float Raw(float x, float y, bool fine) => fine ? Lumps(x, y, 7, 3) * 0.65f + Lumps(x, y, 13, 5) * 0.35f : Lumps(x, y, 5, 11) * 0.55f + Lumps(x, y, 9, 23) * 0.35f + Lumps(x, y, 17, 31) * 0.10f;
            Vector2 way = Way.normalized, across = new Vector2(-way.y, way.x); var raw = new Vector2[N * N];
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float x = (i + 0.5f) / N, y = (j + 0.5f) / N; float a = 0, b = 0; for (int k = -2; k <= 2; k++) { a += Raw(x + across.x * k * 0.022f, y + across.y * k * 0.022f, false); b += Raw(x + across.x * k * 0.03f, y + across.y * k * 0.03f, true); }
                raw[j * N + i] = new Vector2(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.40f, 0.68f, a / 5)), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.33f, 0.68f, b / 5)));
            }
            // it lets go slowly: what a gust has bent stays so for a while behind it (the gust itself lies further on, the way it goes)
            _p = raw; var got = new Vector2[N * N]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                var best = Vector2.zero; for (int k = 0; k <= 24; k++) { float m = k * 4f; var q = Look((i + 0.5f) / N + way.x * m / Wide, (j + 0.5f) / N + way.y * m / Wide); var f = Look((i + 0.5f) / N + way.x * m * 0.3f / Fine, (j + 0.5f) / N + way.y * m * 0.3f / Fine); float left = Mathf.Exp(-m / 34f); best.x = Mathf.Max(best.x, q.x * left); best.y = Mathf.Max(best.y, f.y * left); }
                got[j * N + i] = best;
            }
            _p = got; _picture = new Texture2D(N, N, GraphicsFormat.R16G16_SFloat, TextureCreationFlags.None) { name = "gusts", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            var h = new ushort[N * N * 2]; for (int k = 0; k < got.Length; k++) { h[k * 2] = Mathf.FloatToHalf(got[k].x); h[k * 2 + 1] = Mathf.FloatToHalf(got[k].y); }
            _picture.SetPixelData(h, 0); _picture.Apply(false, true); Shader.SetGlobalTexture(GustId, _picture); Send();
        }
    }
}
