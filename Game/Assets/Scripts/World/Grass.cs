using System;
using System.Collections;
using System.Threading.Tasks;
using Together.Animals;
using Together.Avatars;
using Together.Build;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The grass of the whole land, blade by blade: deep and silky, leaning in broad waves as the gusts go over it, laid aside by whoever walks
    /// through it. It is the graphics card's work from beginning to end. Of the ground round about it is given small pictures (how high it is,
    /// what grows there, how thick and how tall, in what colors), worked out here on other threads, a strip at a time as one goes along. Every
    /// frame it goes over all the places round the eye where a blade might stand (GrassGrow.compute), keeps those that can be seen, and draws
    /// them, near ones with many joints, far ones as a sliver (Grass.shader). Seven lots lie over each other, each reaching further with fewer and
    /// broader blades, the last as whole tufts. A blade always has its whole height; it thins out at a distance of its own, so there is no line where any ends. From where they
    /// can't be told apart the ground itself is painted as the meadow they make (GrassFar.hlsl, in TownGround.shader), by the very same sums.
    /// Flowers, ferns and reeds are Meadow's.
    /// </summary>
    [DefaultExecutionOrder(9002)]
    public sealed class Grass : MonoBehaviour
    {
        /// <summary>THE SWITCH: false, and the meadows are drawn as they were before there was any of this (their own tufts come back by themselves).</summary>
        public static bool On = true;

        // ---- what it costs: how far one blade is from the next (m), how far the lot goes (m), how many of its blades may be stalks, its own number.
        // (too much for a graphics card? Widen the first number of the first two: a tenth wider is a fifth fewer blades. look.py has them too)
        static readonly Vector4[] Lots = { new Vector4(0.031f, 14, 0.006f, 11), new Vector4(0.08f, 42, 0.045f, 12), new Vector4(0.17f, 100, 0.05f, 13), new Vector4(0.35f, 210, 0.05f, 14), new Vector4(0.75f, 340, 0, 15), new Vector4(0.02f, 8, 0, 16), new Vector4(1.6f, 560, 0, 17) };      // (the fifth and the last are tufts from far off; the sixth is only where it is short)
        const float Reach = 560, Deep = 245;
        /// <summary>Up to here a blade has six joints, up to there three (both go over into the plainer kind before it), then none (m).</summary>
        const float Fine6 = 9.5f, Fine3 = 46f;
        /// <summary>How many blades of each kind there is room for.</summary>
        const int MostClose = 240_000, MostMiddle = 420_000, MostFar = 500_000, MostTufts = 260_000;
        /// <summary>Faster than this (meters a second) the finest picture of the ground isn't kept up (the wide one does); and from higher than this over the ground no blade can be seen.</summary>
        const float TooFast = 55f, TooHigh = 540f;

        public static Grass One { get; private set; }
        /// <summary>It is there, or will be in a moment.</summary>
        public static bool Works => On && One != null;
        public static void Begin(Transform under) { if (!On || One != null || !BigLand.There || Town.Town.Blind || !SystemInfo.supportsIndirectArgumentsBuffer) return; var go = new GameObject("Grass"); go.transform.SetParent(under, false); One = go.AddComponent<Grass>(); }

        // ------------------------------------------------------------------ the pictures of the ground round about

        /// <summary>A square of ground round the eye. It is kept rolled up: a spot's place in it is its own place on the land, over and over, so that when one moves on only the strip that is new is worked out.</summary>
        sealed class Level
        {
            /// <summary>S: how wide one spot of it is; N: how many to a side; Q: how many it moves on by; again: how often all of it is looked at anew (s).</summary>
            public readonly float S, again; public readonly int N, Q; public readonly bool coarse, fine; public readonly float[] high; public readonly Color32[] root, tip, more, ways, bloom; readonly Texture2D tHigh, tRoot, tTip, tMore, tWays, tBloom;
            public int ci, cj, ti, tj; public bool has; public Task job; public float worked, shown; int _sent = -1; readonly int _at, _a, _b, _c, _d, _e, _f;
            /// <summary>name: N the near one (no flowers: they stand there themselves), W the wide one, F the far one, L the whole land about (colors only).</summary>
            public Level(float s, int n, int q, float again, string name)
            {
                S = s; N = n; Q = q; this.again = again; fine = name == "N"; coarse = name == "L"; root = new Color32[n * n]; tip = new Color32[n * n]; high = new float[n * n]; more = new Color32[n * n]; ways = new Color32[n * n]; bloom = new Color32[n * n];
                Texture2D T(TextureFormat f, bool linear, string what) => new Texture2D(n, n, f, false, linear) { name = "grass: " + what, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                tRoot = T(TextureFormat.RGBA32, false, "roots"); tTip = T(TextureFormat.RGBA32, false, "tips"); if (!coarse) { tHigh = T(TextureFormat.RFloat, true, "how high"); tMore = T(TextureFormat.RGBA32, true, "slope, stiffness, glow"); if (name != "F") tWays = T(TextureFormat.RGBA32, true, "stalks and tufts"); } if (!fine) tBloom = T(TextureFormat.RGBA32, false, "flowers");
                _at = Shader.PropertyToID("_GrAt" + name); _a = Shader.PropertyToID("_GrHigh" + name); _b = Shader.PropertyToID("_GrRoot" + name); _c = Shader.PropertyToID("_GrTip" + name); _d = Shader.PropertyToID("_GrMore" + name); _e = Shader.PropertyToID("_GrWays" + name); _f = Shader.PropertyToID("_GrBloom" + name);
            }
            public int Slot(int i, int j) { int a = i % N, b = j % N; if (a < 0) a += N; if (b < 0) b += N; return b * N + a; }
            /// <summary>Hands one of its pictures over to the graphics card (one a frame, so that none of them is long); true when that was the last.</summary>
            public bool Send()
            {
                void P<T>(Texture2D t, T[] of, int id) where T : struct { if (t == null) return; t.SetPixelData(of, 0); t.Apply(false); Shader.SetGlobalTexture(id, t); }
                switch (++_sent) { case 0: P(tRoot, root, _b); return false; case 1: P(tTip, tip, _c); return false; case 2: P(tBloom, bloom, _f); return false; case 3: P(tHigh, high, _a); return false; case 4: P(tMore, more, _d); return false; default: P(tWays, ways, _e); _sent = -1; return true; }
            }
            public bool Sending => _sent >= 0;
            /// <summary>Where it is, how far it is good for (less the strip that may just be written over), and how much of it is let be seen.</summary>
            public Vector4 At => new Vector4(ci * S, cj * S, (N / 2 - Q - 1.5f) * S, has ? Mathf.SmoothStep(0, 1, shown) : 0);
            public void Tell() => Shader.SetGlobalVector(_at, At);
            public void On(ComputeShader c, int k) { c.SetVector(_at, At); c.SetTexture(k, _b, tRoot); c.SetTexture(k, _c, tTip); if (tHigh != null) c.SetTexture(k, _a, tHigh); if (tMore != null) c.SetTexture(k, _d, tMore); if (tWays != null) c.SetTexture(k, _e, tWays); if (tBloom != null) c.SetTexture(k, _f, tBloom); }
            public void Drop() { has = false; Tell(); foreach (var t in new[] { tHigh, tRoot, tTip, tMore, tWays, tBloom }) if (t != null) Destroy(t); }
            public float High(float x, float z) => high[Slot(Mathf.RoundToInt(x / S), Mathf.RoundToInt(z / S))];
            /// <summary>Does anything grow in this square? (looked at in twenty-five places)</summary>
            public bool Any(float x, float z, float size) { for (int b = 0; b < 5; b++) for (int a = 0; a < 5; a++) if (root[Slot(Mathf.RoundToInt((x + size * (a + 0.5f) / 5) / S), Mathf.RoundToInt((z + size * (b + 0.5f) / 5) / S))].a > 4) return true; return false; }
        }
        Level _near, _wide, _far, _land; bool _sentOne; GrassLawn _lawn;
        /// <summary>Is it open lawn there, at home or along the home street: nothing laid, built or stood on it? (near the eye only; for whatever else would grow in the lawn)</summary>
        public static bool Lawn(float x, float z) => One != null && One._lawn != null && One._lawn.Open(x, z);

        /// <summary>Moves a picture on to where the eye is now: what is new is worked out on another thread, and shown when it is done.</summary>
        void Follow(Level l, Vector3 eye, bool rest, float dt)
        {
            l.shown = Mathf.MoveTowards(l.shown, l.has ? 1 : 0, dt / 1.5f);
            if (l.job != null)
            {
                if (!l.job.IsCompleted) return; if (l.job.IsFaulted) { if (!_told) { _told = true; Debug.LogWarning("[Grass] " + l.job.Exception.GetBaseException()); } l.has = false; l.job = null; l.worked = Time.unscaledTime + 1f; return; }      // (something was being built just then: all of it again in a while)
                if (_sentOne) return; _sentOne = true; if (!l.Send()) return;
                // (somewhere else altogether: it comes slowly there, too)
                if (l.has && Mathf.Max(Mathf.Abs(l.ti - l.ci), Mathf.Abs(l.tj - l.cj)) > l.N / 3) { l.shown = 0; if (l == _wide) _all = 0; } l.job = null; l.ci = l.ti; l.cj = l.tj; l.has = true; l.worked = Time.unscaledTime;
            }
            if (rest || Time.unscaledTime < l.worked - 0.5f) return; int i = Mathf.RoundToInt(eye.x / l.S / l.Q) * l.Q, j = Mathf.RoundToInt(eye.z / l.S / l.Q) * l.Q; bool moved = !l.has || i != l.ci || j != l.cj, again = !moved && Time.unscaledTime - l.worked > l.again; if (!moved && !again) return;
            // (now and then all of it once more: somebody may have built or dug there)
            bool all = !l.has || again; l.ti = i; l.tj = j; _home = Shader.GetGlobalVector(HomeId); l.job = Send(l, Ground.Field, Town.Town.One, Street.Doc, i, j, all, l.ci, l.cj);
        }
        // (by itself, so that asking every frame whether there is anything to do costs no memory)
        static Task Send(Level l, GroundField F, Town.Town town, StreetDoc street, int i, int j, bool all, int oi, int oj) => Task.Run(() => Work(l, F, town, street, i, j, all, oi, oj));
        bool _told;

        static void Work(Level l, GroundField F, Town.Town town, StreetDoc street, int ci, int cj, bool all, int oi, int oj)
        {
            int h = l.N / 2; var g = new Ways { F = F, town = town, street = street, home = _home, coarse = l.coarse, feel = Mathf.Max(0.6f, l.S * 0.5f) };
            for (int j = cj - h; j < cj + h; j++) for (int i = ci - h; i < ci + h; i++)
            {
                if (!all && i >= oi - h && i < oi + h && j >= oj - h && j < oj + h) { i = oi + h - 1; continue; }
                g.At(i * l.S, j * l.S); int k = l.Slot(i, j); l.high[k] = g.high; l.root[k] = g.root; l.tip[k] = g.tip; l.more[k] = g.more; l.ways[k] = g.ways; l.bloom[k] = g.bloom;
            }
        }
        static Vector4 _home; static readonly int HomeId = Shader.PropertyToID("_TgHomeLand");

        // ------------------------------------------------------------------ what grows at a spot

        /// <summary>The same noise as the ground is painted with (TownLight.hlsl: th2, tn2), so that a blade and its ground agree.</summary>
        static float Fr(float a) => a - Mathf.Floor(a);
        static float Th(float x, float y) { x = Fr(x * 0.1031f); y = Fr(y * 0.1030f); float d = x * (y + 33.33f) + y * (x + 33.33f); x += d; y += d; return Fr((x + y) * y); }
        static float Tn(float x, float y) { float i = Mathf.Floor(x), j = Mathf.Floor(y), f = x - i, g = y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); float a = Th(i, j), b = Th(i + 1, j), c = Th(i, j + 1), d = Th(i + 1, j + 1); a += (b - a) * f; c += (d - c) * f; return a + (c - a) * g; }
        static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static Vector3 V(float r, float g, float b) => new Vector3(r, g, b);
        static Color32 C(Vector3 v, float a) => new Color32((byte)(Mathf.Clamp01(v.x) * 255 + 0.5f), (byte)(Mathf.Clamp01(v.y) * 255 + 0.5f), (byte)(Mathf.Clamp01(v.z) * 255 + 0.5f), (byte)(Mathf.Clamp01(a) * 255 + 0.5f));
        /// <summary>Many greens in one meadow: sunlit yellow-green and cool blue-green in broad patches (WildLand.hlsl: tgGreens is the same sum).</summary>
        static Vector3 Greens(float x, float z, float much) { float a = Sm(0.30f, 0.72f, Tn(x * 0.0137f + 21f, z * 0.0137f + 21f)), b = 0.95f + 0.10f * Tn(x * 0.043f + 5f, z * 0.043f + 5f); return Vector3.Lerp(Vector3.one, Vector3.Lerp(V(0.82f, 0.94f, 1.00f), V(1.12f, 1.05f, 0.80f), a) * b, much); }

        /// <summary>One kind of country's grass: how tall (meters), how thick, how much it keeps to drifts and how wide those are, how much of the ground's own color is in its tips and what color they are else; how many stalks with seeds, how much it stands in tufts, how stiff, how much its tips glow, and how much of the great painted sweeps of color goes over it.</summary>
        struct Sort { public float tall, thick, drift, wide, own, stalks, tuft, stiff, glow, sweep; public Vector3 tip; public Sort(float tall, float thick, float drift, float wide, float own, Vector3 tip, float stalks, float tuft, float stiff, float glow, float sweep) { this.tall = tall; this.thick = thick; this.drift = drift; this.wide = wide; this.own = own; this.tip = tip; this.stalks = stalks; this.tuft = tuft; this.stiff = stiff; this.glow = glow; this.sweep = sweep; } }
        // (Art/overhaul/grass/look.py has the same table and the same sums, to look at without the game)
        static readonly Sort[] Sorts =
        {
            /* city    */ new Sort(0.30f, 0.95f, 0.10f, 18, 0.30f, V(0.42f, 0.62f, 0.38f), 0.30f, 0.25f, 0.05f, 0, 0.90f),
            /* farm    */ new Sort(0.42f, 1.00f, 0.10f, 22, 0.25f, V(0.38f, 0.61f, 0.36f), 0.55f, 0.30f, 0.00f, 0, 1.00f),
            /* moor    */ new Sort(0.40f, 0.80f, 0.40f, 16, 0.30f, V(0.50f, 0.53f, 0.30f), 0.60f, 0.80f, 0.40f, 0, 0.25f),
            /* frost   */ new Sort(0.24f, 0.42f, 0.85f, 13, 0.30f, V(0.74f, 0.81f, 0.80f), 0.30f, 0.85f, 0.55f, 0, 0.00f),
            /* canyon  */ new Sort(0.21f, 0.30f, 1.00f, 14, 0.15f, V(0.74f, 0.63f, 0.45f), 0.45f, 0.95f, 0.50f, 0, 0.00f),
            /* dunes   */ new Sort(0.34f, 0.46f, 1.00f, 19, 0.08f, V(0.65f, 0.64f, 0.47f), 0.35f, 1.00f, 0.45f, 0, 0.00f),
            /* savanna */ new Sort(0.70f, 0.90f, 0.30f, 24, 0.20f, V(0.80f, 0.69f, 0.45f), 1.00f, 0.45f, 0.10f, 0, 0.15f),
            /* jungle  */ new Sort(0.36f, 0.60f, 0.50f, 12, 0.30f, V(0.25f, 0.53f, 0.29f), 0.05f, 0.50f, 0.05f, 0, 0.35f),
            /* wood    */ new Sort(0.28f, 0.65f, 0.50f, 11, 0.30f, V(0.36f, 0.57f, 0.31f), 0.15f, 0.55f, 0.05f, 0, 0.45f),
            /* marsh   */ new Sort(0.50f, 0.80f, 0.35f, 14, 0.30f, V(0.41f, 0.57f, 0.36f), 0.40f, 0.70f, 0.35f, 0, 0.35f),
            /* fire    */ new Sort(0.46f, 0.42f, 1.00f, 14, 0.08f, V(0.70f, 0.29f, 0.20f), 0.25f, 0.95f, 0.35f, 0.30f, 0.00f),
            /* isle    */ new Sort(0.38f, 0.95f, 0.15f, 17, 0.25f, V(0.35f, 0.61f, 0.39f), 0.40f, 0.35f, 0.10f, 0, 0.90f),
        };

        /// <summary>The great painted sweeps: long, lying the way the wind goes, emerald into spring green into lime, and gold and a little rose where the grass goes to seed (seed: how much it does).</summary>
        static Vector3 Sweep(float x, float z, out float seed)
        {
            float N(float a, float b, uint s) => BigLand.Noise(a, b, s); float u = x * 0.8645f + z * 0.5026f, v = -x * 0.5026f + z * 0.8645f + N(x / 260f, z / 260f, 31) * 60f;
            float a = Mathf.Clamp01(0.5f + 0.60f * N(u / 340f, v / 82f, 32) + 0.26f * N(u / 130f, v / 30f, 33) + 0.12f * N(u / 40f, v / 9f, 36)); seed = Sm(0.06f, 0.62f, N(u / 300f + 7.3f, v / 58f + 2.1f, 34) + 0.30f * N(u / 95f, v / 17f, 35));
            var c = Vector3.Lerp(Vector3.Lerp(V(0.23f, 0.49f, 0.29f), V(0.36f, 0.59f, 0.34f), Sm(0.05f, 0.50f, a)), V(0.57f, 0.73f, 0.39f), Sm(0.50f, 0.95f, a));
            return Vector3.Lerp(c, Vector3.Lerp(V(0.70f, 0.65f, 0.41f), V(0.68f, 0.53f, 0.49f), Sm(0.35f, 0.75f, Tn(x * 0.031f + 3f, z * 0.031f + 8f))), seed * 0.62f);
        }
        /// <summary>The flowers that color a far meadow, by Meadow.Bloom's numbers.</summary>
        static readonly Vector3[] Blooms = { V(0.90f, 0.90f, 0.80f), V(0.97f, 0.84f, 0.30f), V(0.90f, 0.36f, 0.27f), V(0.50f, 0.49f, 0.85f), V(0.72f, 0.48f, 0.70f), V(0.92f, 0.62f, 0.72f), V(0.95f, 0.95f, 0.89f), V(0.80f, 0.55f, 0.85f) };

        /// <summary>Everything about one spot after another (one of these to a thread).</summary>
        sealed class Ways
        {
            public GroundField F; public Town.Town town; public StreetDoc street; public Vector4 home; public float high; public Color32 root, tip, more, ways, bloom;
            /// <summary>How far to either side the slope is felt for; the land from far off (its roads, rails and towns are finer than its squares, and TownGround knows them).</summary>
            public float feel = 0.6f; public bool coarse;
            readonly float[] w = new float[BigLand.Kinds]; int _bi = int.MinValue, _bj; bool _lined, _rails; TownLay _lay; float _stalks, _tuft, _stiff, _glow, _shorn;

            public void At(float x, float z)
            {
                root = new Color32(110, 150, 112, 0); tip = new Color32(120, 170, 118, 0); more = new Color32(128, 128, 0, 0); ways = default; bloom = new Color32(230, 230, 204, 0); high = F.At(x, z); bool inland = TownPlan.Inland(new Vector2(-x, -z)); float sea = inland ? TownPlan.Sea - 9 : TownPlan.Sea; if (high < sea + 0.12f) return;      // (the hollows of the home street's lawns lie lower than the sea and are dry)
               
                int bi = Mathf.FloorToInt(x / 8f), bj = Mathf.FloorToInt(z / 8f);
                if (!coarse && (bi != _bi || bj != _bj)) { _bi = bi; _bj = bj; float cx = bi * 8 + 4f, cz = bj * 8 + 4f; _lay = TownLays.At(cx, cz, 6); _rails = Rail.Near(cx, cz, 10); _lined = BigLand.Lined(cx, cz) || BigLand.Lined(cx - 4, cz - 4) || BigLand.Lined(cx + 4, cz - 4) || BigLand.Lined(cx - 4, cz + 4) || BigLand.Lined(cx + 4, cz + 4); }
                float e = feel, sx = (F.At(x + e, z) - F.At(x - e, z)) / (2 * e), sz = (F.At(x, z + e) - F.At(x, z - e)) / (2 * e), level = 1f / Mathf.Sqrt(1 + sx * sx + sz * sz), own = BigLand.Own(x, z), thick = 0, tall = 0; Vector3 soil, tips;
                _stalks = _tuft = _stiff = _glow = _clover = _warm = 0; _shorn = 1; bool grows = level >= 0.77f && !(_rails && Rail.OnBed(x, high, z, 3.4f)) && !Shrines.On(x, z, -0.6f); Fields(x, z); if (grows) grows = own > 0.5f ? City(x, z, out thick, out tall) : Wild(x, z, out thick, out tall); if (!grows) thick = tall = 0;
                // (the colors are worked out where nothing grows, too: what lies between two spots is a mix of theirs, and must not be black)
                Colors(x, z, own, out soil, out tips, out float seed, out float swept); int flower = 0; float share = 0, petals = 0; if (grows && own < 0.5f) share = Meadow.Bloom(x, z, w, out flower); else if (grows) petals = share = 0.4f * Petals(x, z, out flower);
                if (inland) { float damp = 1 - Sm(0.10f, 0.40f, high - TownPlan.Sea); soil = Vector3.Scale(soil, Vector3.Lerp(Vector3.one, new Vector3(0.70f, 0.82f, 0.68f), damp)); tips = Vector3.Scale(tips, Vector3.Lerp(Vector3.one, new Vector3(0.70f, 0.84f, 0.72f), damp)); tall *= 1 + 0.7f * damp; } thick *= Sm(0.12f, 0.35f, high - sea); tall *= 1 + 0.28f * seed * swept; float stalks = _shorn < 1 ? 0 : _stalks * (0.40f + 1.3f * seed * swept + 0.4f * Tn(x * 0.06f + 11f, z * 0.06f + 4f));
                root = C(soil, thick * Sm(0.77f, 0.86f, level)); tip = C(tips, tall / 1.5f); more = C(V(0.5f - 0.498f * sx * level, 0.5f - 0.498f * sz * level, _stiff), _glow); ways = C(V(stalks, _tuft * _shorn, _clover), petals); bloom = C(Blooms[flower & 7], share);
            }

            float Drift(float x, float z, float wide, uint seed) => Mathf.Clamp01(0.5f + 0.75f * BigLand.Noise(x / wide, z / wide, seed) + 0.25f * BigLand.Noise(x * 2.7f / wide, z * 2.7f / wide, seed + 1));

            /// <summary>How far a spot lies outside the home street's land (m; under 0: in it).</summary>
            float Away(Vector2 p) => Mathf.Max(Mathf.Max(home.x - p.x, p.x - home.z), Mathf.Max(home.y - p.y, p.y - home.w));

            /// <summary>On the city's own land: wherever it isn't paved, cobbled, sand, water or a floor. In the home street it is mown, wherever there is no road or sidewalk (what else lies and stands there GrassLawn feels for), and it grows up slowly beyond.</summary>
            bool City(float x, float z, out float thick, out float tall)
            {
                thick = tall = 0; _stiff = 0.05f; var p = new Vector2(-x, -z); float off = Away(p), d = Drift(x, z, 19, 911), mown = 0.084f + 0.028f * d;
                if (off <= 0) { if (street == null || street.Field(p) < StreetDoc.Walk + 0.05f) return false; thick = 1; tall = mown; BigLand.Shares(x, z, w); return true; }
                if (town == null || town.Land == null) return false; var land = town.Land; if (land.At(p) < TownPlan.Sea + 0.12f && !TownPlan.Inland(p) || Together.Build.WildPonds.On(x, z)) return false;
                var sc = TownLand.MapScale; float fx = (p.x - TownPlan.X0) / sc.x - 0.5f, fy = (p.y - TownPlan.Y0) / sc.y - 0.5f; int mx = Mathf.FloorToInt(fx), my = Mathf.FloorToInt(fy); if (mx < 0 || my < 0 || mx >= TownLand.MW - 1 || my >= TownLand.MH - 1) return false; fx -= mx; fy -= my;
                Color32 c0 = land.map[my * TownLand.MW + mx], c1 = land.map[my * TownLand.MW + mx + 1], c2 = land.map[(my + 1) * TownLand.MW + mx], c3 = land.map[(my + 1) * TownLand.MW + mx + 1]; float In(byte a, byte b, byte c, byte e) => (Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, e, fx), fy) / 255f - 0.5f) * 16f;
                // (how far it is to the next paving; toward that the grass falls off to a hand's breadth over a step or two)
                float laid = In(c0.a, c1.a, c2.a, c3.a), bare = -Mathf.Max(Mathf.Max(In(c0.r, c1.r, c2.r, c3.r), In(c0.g, c1.g, c2.g, c3.g)), In(c0.b, c1.b, c2.b, c3.b) + 0.45f), to = Mathf.Max(laid, bare);
                if (to < 0.10f) return false; if (!coarse && town.Plan.At(p, 0.35f) != null) return false; if (!coarse) foreach (var q in town.Plan.pads) if (q.Out(p) < 0.25f) return false; if (!coarse && _lined && (BigLand.RoadOut(x, z) < 0.12f || BigLand.RiverOut(x, z) < 0.4f || BigLand.TrailOut(x, z) < -0.3f)) return false; if (!coarse && _lined) to = Mathf.Min(to, Mathf.Min(BigLand.RoadOut(x, z), BigLand.TrailOut(x, z) + 0.4f));
                float wild = Sm(0, 16, off + 6 * (d - 0.5f)); thick = Mathf.Lerp(1, 0.70f + 0.28f * d, wild); tall = Mathf.Lerp(mown, 0.15f + 0.22f * d * d, wild); _tuft = 0.25f * wild; _stalks = 0.30f * d * d * wild; Kinds(x, z, wild, ref thick, ref tall); Mow(wild, ref thick, ref tall); if (!coarse) { float up = Sm(0, 1.7f, to); tall = Mathf.Lerp(Mathf.Min(tall, 0.07f), tall, up); _stalks *= up; } BigLand.Shares(x, z, w); return true;
            }

            /// <summary>Open country is laid out in fields, none of them square: here one is mown, up and down in broad stripes (soft and pale), there one stands for hay, or deep and dark. Between two of them the meadow is its own. _mow, _hay, _dark: how much of each stands here; _stripe: which way this stripe was mown (-1 to 1); _hue: a field's own green (0 to 1).</summary>
            float _mow, _hay, _dark, _stripe, _hue, _field;
            void Fields(float x, float z)
            {
                const float Wide = 96; float a = x + 17 * BigLand.Noise(x / 58f, z / 58f, 971) + 4 * BigLand.Noise(x / 15f, z / 15f, 972), b = z + 17 * BigLand.Noise(x / 58f, z / 58f, 973) + 4 * BigLand.Noise(x / 15f, z / 15f, 974), one = 1e9f, two = 1e9f; int ci = Mathf.FloorToInt(a / Wide), cj = Mathf.FloorToInt(b / Wide), fi = 0, fj = 0;
                for (int j = cj - 1; j <= cj + 1; j++) for (int i = ci - 1; i <= ci + 1; i++) { float u = (i + 0.10f + 0.80f * Flora.Rnd(i, j, 981)) * Wide - a, v = (j + 0.10f + 0.80f * Flora.Rnd(i, j, 982)) * Wide - b, d = Mathf.Sqrt(u * u + v * v); if (d < one) { two = one; one = d; fi = i; fj = j; } else if (d < two) two = d; }
                float what = Flora.Rnd(fi, fj, 983), turn = Flora.Rnd(fi, fj, 984) * 3.1416f; _field = Sm(0.3f, coarse ? 9f : 2.6f, (two - one) * 0.5f); _hue = Flora.Rnd(fi, fj, 985); _mow = what < 0.34f ? _field : 0; _hay = what >= 0.34f && what < 0.50f ? _field : 0; _dark = what >= 0.50f && what < 0.66f ? _field : 0;
                _stripe = _mow > 0 && !coarse ? Mathf.Clamp(1.3f * Mathf.Sin((x * Mathf.Cos(turn) + z * Mathf.Sin(turn) + 1.2f * BigLand.Noise(x / 40f, z / 40f, 975)) * 6.2832f / 14f), -1, 1) * _mow : 0;
            }
            void Mow(float much, ref float thick, ref float tall) { float m = _mow * much; if (m > 0) { tall = Mathf.Lerp(tall, 0.085f + 0.02f * _hue, m); thick = Mathf.Lerp(thick, 1, m); _stalks *= 1 - m; _tuft *= 1 - m; _clover *= 1 - 0.5f * m; } tall *= 1 + 0.22f * (_dark + _hay) * much; _stalks = Mathf.Min(1, _stalks * (1 + 1.5f * _hay * much)); }
            /// <summary>Drifts of flowers on the city's own meadows, drawn out by the wind, of one color each and running into one another: what is seen of them from far off, and the heads that stand among the blades near by. A mown field has its daisies.</summary>
            float Petals(float x, float z, out int flower)
            {
                float u = x * 0.8645f + z * 0.5026f + 9 * BigLand.Noise(x / 30f, z / 30f, 991), v = -x * 0.5026f + z * 0.8645f + 9 * BigLand.Noise(x / 30f, z / 30f, 992), best = 0; flower = 6; float free = Mathf.Clamp01(Away(new Vector2(-x, -z)) / 40f);
                for (int q = 0; q < Drifts.Length; q++) { float s = Sm(0.32f, 0.80f, BigLand.Noise(u / 52f + 3.7f * q, v / 19f, 1000 + (uint)q) + 0.34f * BigLand.Noise(u / 13f, v / 6f, 1010 + (uint)q)); if (s > best) { best = s; flower = Drifts[q]; } }
                if (_mow > 0.5f) { flower = 6; best *= 0.45f; } return best * free;
            }
            static readonly int[] Drifts = { 6, 1, 2, 3, 5, 7 };

            /// <summary>Where grass keeps to drifts: thick only in a drift's middle, thinner and thinner over some meters, and single tufts a good way out.</summary>
            static float Feather(float x, float z, float d) { float mid = Sm(0.46f, 0.92f, d); return Mathf.Max(mid, Sm(0.20f, 0.55f, d) * 0.42f * Sm(0.52f, 0.78f, Tn(x * 0.42f + 13f, z * 0.42f + 13f))); }

            /// <summary>No meadow is one grass at one height: over five to twenty meters it stands taller or lower, goes to seed or not, gives way to clover; and animals have trodden their winding ways through it. warm: how much of the tall, sunburnt kind stands here (-1 to 1).</summary>
            float _clover, _warm;
            void Kinds(float x, float z, float much, ref float thick, ref float tall)
            {
                if (much < 0.02f) return; float n = Mathf.Clamp(1.5f * (0.65f * BigLand.Noise(x / 17f, z / 17f, 941) + 0.35f * BigLand.Noise(x / 6.5f, z / 6.5f, 942)), -1, 1), c = Sm(0.16f, 0.40f, BigLand.Noise(x / 14f, z / 14f, 951) + 0.30f * BigLand.Noise(x / 4.5f, z / 4.5f, 952)) * much; _warm = n * much;
                tall *= 1 + 0.40f * n * much; _stalks *= Mathf.Lerp(1, 0.30f + 1.7f * Sm(-0.10f, 0.35f, BigLand.Noise(x / 11f, z / 11f, 945) + 0.4f * n), much); tall *= 1 - 0.60f * c; _stalks *= 1 - 0.8f * c; _clover = c;
                if (feel > 0.8f) return;      // (a path is finer than the wide picture's squares)
                float P(float a, float b) => BigLand.Noise(a / 41f, b / 41f, 961) + 0.16f * BigLand.Noise(a / 9f, b / 9f, 962); float p = P(x, z), gx = P(x + 0.5f, z) - p, gz = P(x, z + 0.5f) - p, off = Mathf.Abs(p) * 0.5f / Mathf.Max(Mathf.Sqrt(gx * gx + gz * gz), 0.006f);
                float path = (1 - Sm(0.25f, 0.95f, off)) * Sm(-0.05f, 0.15f, BigLand.Noise(x / 150f, z / 150f, 963)) * much; tall *= 1 - 0.55f * path; thick *= 1 - 0.10f * path; _stalks *= 1 - path; _clover *= 1 - path;
            }

            bool Wild(float x, float z, out float thick, out float tall)
            {
                thick = tall = 0; float shorn = 1, thin = 1;
                if (!coarse && _lined) { if (BigLand.RoadOut(x, z) < 0.12f || BigLand.TrailOut(x, z) < -0.25f || BigLand.RiverOut(x, z) < 0.35f || BigLand.UnderBridge(x, z)) return false; thin = Mathf.Clamp01(Mathf.Min(BigLand.RoadOut(x, z), BigLand.TrailOut(x, z) + 0.6f) / 1.3f); }
                if (!coarse && _lay != null && _lay.Has(x, z)) { if (!TownLays.Green(x, z)) return false; switch (_lay.UseAt(x, z)) { case TownLay.Use.Green: case TownLay.Use.Lawn: shorn = 0.38f; break; case TownLay.Use.Hay: shorn = 0.5f; break; case TownLay.Use.Orchard: shorn = 0.7f; break; case TownLay.Use.Flowers: thin = 0.45f; break; } _shorn = shorn; }
                var lake = BigLand.LakeAt(x, z); if (lake != null && lake.y - high > -0.06f) return false; var cover = BigLand.CoverAt(x, z); if (cover.x > 0.46f) return false;
                BigLand.Shares(x, z, w); float all = 0; for (int q = 0; q < BigLand.Kinds; q++) { w[q] = w[q] * w[q] * w[q]; all += w[q]; } if (all <= 0) return false; float dunes = 0; for (int q = 0; q < BigLand.Kinds; q++) w[q] /= all; dunes = w[(int)BigLand.Kind.dunes];
                for (int q = 0; q < BigLand.Kinds; q++)
                {
                    if (w[q] < 0.02f) continue; var s = Sorts[q]; float d = Drift(x, z, s.wide, 900 + (uint)q * 7), there = Mathf.Lerp(1f, Feather(x, z, d), s.drift); thick += w[q] * s.thick * there; tall += w[q] * s.tall * (0.72f + 0.55f * d) * Mathf.Lerp(1f, 0.60f + 0.40f * there, s.drift); _stalks += w[q] * s.stalks; _tuft += w[q] * s.tuft; _stiff += w[q] * s.stiff; _glow += w[q] * s.glow;
                }
                // (the green lands; what grows in drifts has its own way)
                if (shorn >= 1) Kinds(x, z, Mathf.Clamp01(w[0] + w[1] + w[11] + 0.6f * (w[2] + w[6] + w[8] + w[9])), ref thick, ref tall); if (shorn >= 1) Mow(Mathf.Clamp01(w[0] + w[1] + w[11]), ref thick, ref tall);
                // on bare rock none; on a beach only the tufts that hold the dunes; under trees thinner and shorter
                float mid = Tn(-x * 0.19f, -z * 0.19f); thick *= 1 - Sm(0.30f, 0.55f, cover.w + (mid - 0.5f) * 0.5f); float beach = Sm(0.30f, 0.50f, cover.z + (mid - 0.5f) * 0.25f) * (1 - dunes); if (beach > 0) { float tuft = Sm(0.70f, 0.82f, Drift(x, z, 13, 977)) * 0.45f; thick = Mathf.Lerp(thick, tuft, beach); }
                thick *= 1 - 0.45f * cover.y; tall *= 1 - 0.25f * cover.y; thick *= 1 - Sm(0.25f, 0.46f, cover.x); thick *= thin; tall *= shorn * Mathf.Lerp(0.3f, 1f, thin); return thick > 0.015f;
            }

            /// <summary>The ground's own color at a spot (the soil of WildLand.hlsl, number for number; and the lawn of the city's own land), and the color of the tips.</summary>
            void Colors(float x, float z, float own, out Vector3 soil, out Vector3 tips, out float seed, out float swept)
            {
                float big = Tn(-x * 0.021f, -z * 0.021f), mid = Tn(-x * 0.19f, -z * 0.19f), fine = Tn(-x * 2.3f, -z * 2.3f); Vector3 lawn = V(0.6235f, 0.7569f, 0.4863f); soil = lawn; tips = Vector3.zero; float mine = Sm(0.35f, 0.65f, own + (mid - 0.5f) * 0.3f);
                float patchy = Tn(x * 0.055f, z * 0.055f), broad = Tn(x * 0.0085f + 9f, z * 0.0085f + 9f), tuft = Tn(x * 0.9f, z * 0.9f); var cover = BigLand.CoverAt(x, z); swept = 0; var sweep = Sweep(x, z, out seed);
                if (mine < 0.999f)
                {
                    float ax = x + (Tn(x * 0.011f, z * 0.011f) - 0.5f) * 70 + (Tn(x * 0.07f + 5.1f, z * 0.07f + 5.1f) - 0.5f) * 14, az = z + (Tn(x * 0.011f + 37.7f, z * 0.011f + 37.7f) - 0.5f) * 70 + (Tn(x * 0.07f + 71.3f, z * 0.07f + 71.3f) - 0.5f) * 14;
                    var k = _k; BigLand.Shares(ax, az, k); float all = 1e-4f; for (int q = 0; q < BigLand.Kinds; q++) { k[q] = k[q] * k[q] * k[q]; all += k[q]; } for (int q = 0; q < BigLand.Kinds; q++) k[q] /= all;
                    soil = lawn * k[0] + Vector3.Lerp(V(0.445f, 0.605f, 0.395f), V(0.530f, 0.655f, 0.410f), broad) * k[1]
                        + Vector3.Lerp(Vector3.Lerp(V(0.430f, 0.540f, 0.360f), V(0.580f, 0.600f, 0.400f), broad), V(0.600f, 0.420f, 0.575f), Sm(0.52f, 0.66f, patchy + (tuft - 0.5f) * 0.25f)) * k[2]
                        + V(0.560f, 0.620f, 0.490f) * k[3] + Vector3.Lerp(V(0.780f, 0.500f, 0.350f), V(0.835f, 0.590f, 0.430f), mid) * k[4]
                        + Vector3.Lerp(V(0.895f, 0.760f, 0.580f), V(0.950f, 0.855f, 0.690f), broad) * k[5] + Vector3.Lerp(V(0.720f, 0.660f, 0.380f), V(0.810f, 0.735f, 0.460f), patchy) * k[6]
                        + Vector3.Lerp(V(0.300f, 0.510f, 0.250f), V(0.360f, 0.560f, 0.275f), patchy) * k[7] + Vector3.Lerp(V(0.410f, 0.590f, 0.330f), V(0.580f, 0.415f, 0.240f), Sm(0.45f, 0.72f, patchy) * (0.35f + 0.65f * cover.y)) * k[8]
                        + Vector3.Lerp(V(0.400f, 0.540f, 0.320f), V(0.340f, 0.400f, 0.250f), Sm(0.5f, 0.68f, patchy)) * k[9] + Vector3.Lerp(V(0.255f, 0.240f, 0.262f), V(0.330f, 0.300f, 0.310f), patchy) * k[10] + Vector3.Lerp(V(0.440f, 0.650f, 0.400f), V(0.560f, 0.710f, 0.430f), broad) * k[11];
                    soil *= 0.93f + 0.09f * mid + 0.05f * fine; soil.Scale(Greens(x, z, Mathf.Clamp01(k[0] + 0.7f * k[1] + k[11] + 0.5f * k[2] + 0.6f * k[7] + 0.6f * k[8] + 0.4f * k[9])));
                    for (int q = 0; q < BigLand.Kinds; q++) { if (k[q] < 0.01f) continue; var s = Sorts[q]; tips += k[q] * Vector3.Lerp(s.tip, soil * 1.12f, s.own); swept += k[q] * s.sweep; }
                }
                if (mine > 0.001f)
                {
                    float wild = Mathf.Clamp01(Away(new Vector2(-x, -z)) / 60f);
                    var l = lawn; l.Scale(Vector3.Lerp(Vector3.one, Vector3.Lerp(V(0.931f, 0.975f, 0.958f), V(1.064f, 1.025f, 1.040f), big) * (0.97f + 0.04f * mid + 0.02f * fine), wild)); l.Scale(Greens(x, z, wild * 0.75f)); var s = Sorts[0]; var t = Vector3.Lerp(s.tip, l * 1.12f, s.own);
                    soil = Vector3.Lerp(soil, l, mine); tips = Vector3.Lerp(tips, t, mine); swept = Mathf.Lerp(swept, Mathf.Max(0.75f * wild, 0.25f), mine);
                }
                if (_shorn < 1) swept *= 0.5f; tips = Vector3.Lerp(tips, sweep, swept * 0.80f); tips.Scale(V(1 + 0.13f * _warm - 0.16f * _clover, 1 + 0.03f * _warm - 0.03f * _clover, 1 - 0.12f * _warm)); {
                    // (each field has a green of its own; a mown one shows which way each stripe lies)
                    float open = mine * Sm(0, 40, Away(new Vector2(-x, -z))) + (1 - mine) * Mathf.Clamp01(_k[0] + _k[1] + _k[11]); if (_shorn < 1) open = 0;
                    var own_ = Vector3.Lerp(V(0.88f, 0.97f, 0.97f), V(1.08f, 1.03f, 0.90f), _hue); tips.Scale(Vector3.Lerp(Vector3.one, own_, open * _field)); tips.Scale(Vector3.Lerp(Vector3.one, V(1.08f, 1.07f, 0.92f) * (1 + 0.065f * _stripe), open * _mow)); tips.Scale(Vector3.Lerp(Vector3.one, V(0.78f, 0.93f, 0.93f), open * _dark)); tips = Vector3.Lerp(tips, V(0.74f, 0.71f, 0.42f), 0.30f * open * _hay);
                }
                tips *= 0.81f + 0.10f * Tn(x * 0.11f + 3f, z * 0.11f + 3f);
            }
            readonly float[] _k = new float[BigLand.Kinds];
        }

        // ------------------------------------------------------------------ who goes through it

        /// <summary>Whoever is about, and where they were a moment ago.</summary>
        struct Goer { public Transform t; public Vector3 was; public float wide; }
        readonly Goer[] _goers = new Goer[24], _before = new Goer[24]; int _many; float _lookAt, _pressed = -99; readonly Vector4[] _feetA = new Vector4[24], _feetB = new Vector4[24]; RenderTexture _trod, _trodNew; Vector4 _trodAt; const float TreadHalf = 32; const int TreadSize = 384;

        void Goers(Vector3 eye)
        {
            if (Time.unscaledTime < _lookAt) return; _lookAt = Time.unscaledTime + 0.25f; int had = _many; Array.Copy(_goers, _before, had); _many = 0; const float near = 34f * 34f;
            void Add(Transform t, float wide)
            {
                if (_many >= _goers.Length || (t.position - eye).sqrMagnitude > near) return; for (int i = 0; i < _many; i++) if (_goers[i].t == t) return;
                var g = new Goer { t = t, was = t.position, wide = wide }; for (int i = 0; i < had; i++) if (ReferenceEquals(_before[i].t, t)) { g.was = _before[i].was; break; } _goers[_many++] = g;
            }
            // (my own character first: where it stands, not where the picture is taken from)
            var me = Media.Radio.LocalPlayer(); if (me != null) Add(me.transform, 0.52f); var people = AvatarBody.All; for (int i = 0; i < people.Count; i++) if (people[i] != null && people[i].isActiveAndEnabled && (me == null || (people[i].transform.position - me.transform.position).sqrMagnitude > 0.16f)) Add(people[i].transform, 0.52f);
            var animals = Creature.All; for (int i = 0; i < animals.Count; i++) { var c = animals[i]; if (c != null && c.isActiveAndEnabled && c.Long > 0.25f) Add(c.transform, Mathf.Clamp(c.Long * 0.34f, 0.12f, 0.9f)); }
        }

        /// <summary>The picture of what is trodden down moves on with the eye; whoever walks lays the grass aside, whoever flies low lays it over in a broad wake, and it stands up again by itself.</summary>
        void Tread(Vector3 eye, float dt)
        {
            Goers(eye); int n = 0; bool any = false;
            for (int i = 0; i < _many; i++)
            {
                ref var g = ref _goers[i]; if (g.t == null) continue; var at = g.t.position; var from = g.was; g.was = at; var go = new Vector2(at.x - from.x, at.z - from.z); float far = go.magnitude; if (far > 4f) { from = at; go = Vector2.zero; far = 0; }      // (put somewhere else: no trail between)
                float up = at.y - Ground.Field.At(at.x, at.z), fast = far / dt, hard = up < -0.8f ? 0 : 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.7f, up)), wide = g.wide;
                float wake = up > 0.15f && up < 7f ? Mathf.Clamp01(fast / 11f) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 7f, up))) * 0.85f : 0; if (wake > hard) { hard = wake; wide = Mathf.Max(g.wide * 2.2f, 0.5f) + 0.30f * up; } if (hard < 0.02f) continue;
                var way = far > 1e-4f ? go / far * Mathf.Clamp01(fast / 2f) : Vector2.zero; _feetA[n] = new Vector4(from.x, from.z, wide, hard); _feetB[n] = new Vector4(at.x, at.z, way.x, way.y); n++; any = true;
            }
            if (any) _pressed = Time.unscaledTime; if (Time.unscaledTime - _pressed > 20f && _trodAt.w > 0) { if (_trodAt.w == 1) { _trodAt = Vector4.zero; Shader.SetGlobalVector(TreadAtId, _trodAt); } return; } if (!any && _trodAt.w <= 0) return;
            const float cell = TreadHalf * 2 / TreadSize, step = cell * 24; var to = new Vector4(Mathf.Round(eye.x / step) * step, Mathf.Round(eye.z / step) * step, TreadHalf, 1);
            _grow.SetVector(TreadWasId, _trodAt); _grow.SetVector(TreadAtId, to); _grow.SetVector(TreadAgeId, new Vector4(Mathf.Exp(-dt / 2.6f), 1 - Mathf.Exp(-dt / 0.11f), n, 0)); _grow.SetVectorArray(FeetAId, _feetA); _grow.SetVectorArray(FeetBId, _feetB);
            _grow.SetTexture(_kTread, TreadFromId, _trod); _grow.SetTexture(_kTread, TreadToId, _trodNew); _grow.Dispatch(_kTread, TreadSize / 8, TreadSize / 8, 1); (_trod, _trodNew) = (_trodNew, _trod); _trodAt = to; Shader.SetGlobalTexture(TreadId, _trod); Shader.SetGlobalVector(TreadAtId, _trodAt);
        }

        // ------------------------------------------------------------------ whoever looks

        /// <summary>Pictures are also taken by cameras that are nobody's eye (a mirror, the phone, a drone): each that took one just now is asked about, too.</summary>
        static readonly Camera[] _eyes = new Camera[8]; static readonly int[] _eyeAt = new int[8]; static bool _asked;
        static void Looks_(ScriptableRenderContext _, Camera c)
        {
            if (One == null || c.cameraType != CameraType.Game || (c.cullingMask & 1) == 0) return; int free = -1; for (int i = 0; i < _eyes.Length; i++) { if (ReferenceEquals(_eyes[i], c)) { _eyeAt[i] = Time.frameCount; return; } if (free < 0 && (_eyes[i] == null || Time.frameCount - _eyeAt[i] > 30)) free = i; }
            if (free >= 0) { _eyes[free] = c; _eyeAt[free] = Time.frameCount; }
        }
        readonly Plane[] _view = new Plane[6]; readonly Vector4[] _views = new Vector4[16];
        int Views(Camera main)
        {
            int n = 0; void Add(Camera c, float room) { GeometryUtility.CalculateFrustumPlanes(c, _view); for (int q = 0; q < 4; q++) { var f = _view[q]; _views[n * 4 + q] = new Vector4(f.normal.x, f.normal.y, f.normal.z, f.distance + room); } n++; }
            Add(main, 0); for (int i = 0; i < _eyes.Length && n < 4; i++) { var c = _eyes[i]; if (c == null || c == main || Time.frameCount - _eyeAt[i] > 2) continue; Add(c, 1.5f); } return n;
        }

        // ------------------------------------------------------------------ the blades

        Material _mat; ComputeShader _grow; int _kGrow, _kTread; bool _ready, _plain; GraphicsBuffer _args; readonly Kind[] _kinds = new Kind[4]; readonly GraphicsBuffer.IndirectDrawIndexedArgs[] _none = new GraphicsBuffer.IndirectDrawIndexedArgs[4]; readonly int[] _from = new int[4];
        /// <summary>One of the four ways a blade is drawn (six joints, three, one triangle; a tuft of five triangles): the list of those, and in what order their corners come.</summary>
        sealed class Kind { public GraphicsBuffer blades, corners; public uint each; public RenderParams how; public MaterialPropertyBlock block; }
        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int GroundId = Id("_TgGrassy"), EyeId = Id("_TgFloraEye"), StandId = Id("_GrStand"), GrEyeId = Id("_GrEye"), TimeId = Id("_GrTime"), LotsId = Id("_GrLots"), DrawId = Id("_GrDraw"), BladesId = Id("_GrBlades"), TilesId = Id("_GrTiles"), FromId = Id("_From"), StepsId = Id("_Steps"), ViewsId = Id("_Views"),
            TreadId = Id("_GrTread"), TreadAtId = Id("_GrTreadAt"), TreadWasId = Id("_TreadWas"), TreadAgeId = Id("_TreadAge"), FeetAId = Id("_FeetA"), FeetBId = Id("_FeetB"), TreadFromId = Id("_TreadFrom"), TreadToId = Id("_TreadTo"), FeetId = Id("_GrFeet"), GustId = Id("_TgGust"), GustAtId = Id("_TgGustAt"), BlowId = Id("_TgBlow"), ClockId = Id("_Time");
        static readonly int[] Joints = { 6, 3, 1, 1 };

        /// <summary>The corners of so many blades, two and two up each, a triangle for the plainest.</summary>
        static GraphicsBuffer Corners(int joints, int blades, out uint each)
        {
            int per = joints > 1 ? joints * 2 + 2 : 3, n = joints > 1 ? joints * 6 : 3; var t = new int[n * blades]; int k = 0;
            for (int b = 0; b < blades; b++) { int o = b * per; if (joints == 1) { t[k++] = o; t[k++] = o + 2; t[k++] = o + 1; continue; } for (int q = 0; q < joints; q++, o += 2) { t[k++] = o; t[k++] = o + 2; t[k++] = o + 1; t[k++] = o + 1; t[k++] = o + 2; t[k++] = o + 3; } }
            var g = new GraphicsBuffer(GraphicsBuffer.Target.Index, t.Length, 4); g.SetData(t); each = (uint)t.Length; return g;
        }

        IEnumerator Start()
        {
            var sh = Resources.Load<Shader>("Shaders/Grass"); if (sh == null || !sh.isSupported) { Debug.LogWarning("[Grass] its shader is missing or not for this graphics card: the meadows stay as they were"); On = false; yield break; }
            while (Ground.Field == null || !Ground.HasBig) yield return null;
            _grow = SystemInfo.supportsComputeShaders ? Resources.Load<ComputeShader>("Shaders/GrassGrow") : null; if (_grow != null) { _grow = Instantiate(_grow); _kGrow = _grow.FindKernel("Grow"); _kTread = _grow.FindKernel("Tread"); if (!_grow.IsSupported(_kGrow) || !_grow.IsSupported(_kTread)) _grow = null; } _plain = _grow == null; if (_plain) Debug.Log("[Grass] this graphics card can't work out by itself where the blades stand: the plain way, with fewer of them");
            _mat = new Material(sh) { name = "grass" }; if (_plain) _mat.EnableKeyword("_GR_PLAIN"); _near = new Level(0.5f, 224, 8, 15, "N"); _wide = new Level(2f, 320, 4, 30, "W"); yield return null; _far = new Level(4f, 320, 8, 60, "F"); yield return null; _land = new Level(16f, 256, 8, 240, "L"); yield return null;
            for (int q = 0; q < 4; q++)
            {
                if (_plain && (q == 0 || q == 3)) continue; var k = _kinds[q] = new Kind { block = new MaterialPropertyBlock() }; k.corners = Corners(Joints[q], _plain ? 1024 : q == 3 ? 5 : 1, out k.each);
                if (_plain) { k.blades = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MostTiles, 16); k.block.SetBuffer(TilesId, k.blades); } else { k.blades = new GraphicsBuffer(GraphicsBuffer.Target.Append | GraphicsBuffer.Target.Structured, q == 0 ? MostClose : q == 1 ? MostMiddle : q == 2 ? MostFar : MostTufts, 40); k.block.SetBuffer(BladesId, k.blades); }
                k.how = new RenderParams(_mat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off, matProps = k.block }; _none[q] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = k.each };
            }
            if (!_plain)
            {
                _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 4, GraphicsBuffer.IndirectDrawIndexedArgs.size); _args.SetData(_none);
                RenderTexture T() { var t = new RenderTexture(TreadSize, TreadSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "grass: trodden", enableRandomWrite = true, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, useMipMap = false }; t.Create(); return t; }
                _trod = T(); _trodNew = T(); _grow.SetVectorArray(LotsId, Lots);
            }
            Shader.SetGlobalVectorArray(LotsId, Lots); _lawn = new GrassLawn(); if (!_asked) { _asked = true; RenderPipelineManager.beginCameraRendering += Looks_; } _ready = true;
        }
        void OnDestroy()
        {
            foreach (var id in new[] { GroundId, StandId, TreadAtId }) Shader.SetGlobalVector(id, Vector4.zero); _args?.Dispose(); foreach (var k in _kinds) { k?.blades?.Dispose(); k?.corners?.Dispose(); } _near?.Drop(); _wide?.Drop(); _far?.Drop(); _land?.Drop(); _lawn?.Drop(); _lawn = null;
            foreach (var t in new[] { _trod, _trodNew }) if (t != null) { t.Release(); Destroy(t); } if (_grow != null) Destroy(_grow); if (_mat != null) Destroy(_mat); if (_asked) { _asked = false; RenderPipelineManager.beginCameraRendering -= Looks_; } if (One == this) One = null;
        }

        float _speed, _all; Vector3 _was, _go;
        void LateUpdate() { using (Hitches.Took("grass")) { if (_ready) _lawn.Feel(Fly.Drone.Eye, Shader.GetGlobalVector(HomeId), !On || Down.Shut || WaterEyes.Under || WaterEyes.InDry || _speed > TooFast, Mathf.Max(Time.unscaledDeltaTime, 0.001f)); After(); if (_ready) _lawn.Hear(Mathf.Max(Time.unscaledDeltaTime, 0.001f)); } }
        void After()
        {
            if (!_ready) return; var cam = Camera.main; if (cam == null || Ground.Field == null) return; var eye = Fly.Drone.Eye; float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f), v = Vector3.Distance(eye, _was) / dt; bool there = v < 600f; if (there) _go = Vector3.Lerp(_go, (eye - _was) / dt, 1 - Mathf.Exp(-dt / 0.5f)); else _go = Vector3.zero; _was = eye; if (there) _speed = Mathf.Lerp(_speed, v, 1 - Mathf.Exp(-dt / 0.4f));
            float up = eye.y - Ground.Field.At(eye.x, eye.z); bool away = !On || Down.Shut || WaterEyes.Under || WaterEyes.InDry, rest = away || up > TooHigh, fast = _speed > TooFast; _sentOne = false;
            Vector3 Ahead(float most) => eye + Vector3.ClampMagnitude(new Vector3(_go.x, 0, _go.z) * 1.6f, most);      // (the ground is made ready where one is going, before one is there)
            Follow(_wide, Ahead(48), away || up > 700f, dt); Follow(_near, Ahead(4), rest || fast || up > 75f, dt); Follow(_far, Ahead(44), away || up > 900f, dt); Follow(_land, eye, away, dt); _near.Tell(); _wide.Tell(); _far.Tell(); _land.Tell();
            // (once, when all of it is new; then it stands)
            _all = Mathf.MoveTowards(_all, _wide.has && !rest ? 1 : 0, dt / 1.2f);
            float all = Mathf.SmoothStep(0, 1, _all), fine = all; Shader.SetGlobalVector(GroundId, new Vector4(_all, 200, 0, 0)); var stand = new Vector4(all, Deep, Mathf.Max(up, 0), 0); Shader.SetGlobalVector(StandId, stand); if (all <= 0) return;
            Shader.SetGlobalVector(EyeId, eye); Shader.SetGlobalVector(GrEyeId, new Vector4(eye.x, eye.y, eye.z, fine)); Shader.SetGlobalFloat(TimeId, Time.time);
            float near = Mathf.Clamp(Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.57735f, 0.25f, 1.25f); var box = new Bounds(eye, new Vector3(Reach * 2 + 20, 700, Reach * 2 + 20)); int cams = Views(cam); if (_plain) { Plainly(eye, up, fine, near, box, cams); return; }
            Tread(eye, dt); var g = _grow; int k = _kGrow; _near.On(g, k); _wide.On(g, k); _far.On(g, k); _lawn.On(g, k); g.SetTexture(k, TreadId, _trod); g.SetVector(TreadAtId, _trodAt); g.SetVector(FeetId, Vector4.zero); g.SetVector(GrEyeId, new Vector4(eye.x, eye.y, eye.z, fine)); g.SetVector(StandId, stand); g.SetFloat(TimeId, Time.time);
            var gust = Shader.GetGlobalTexture(GustId); g.SetTexture(k, GustId, gust != null ? gust : Texture2D.blackTexture); g.SetVector(GustAtId, Shader.GetGlobalVector(GustAtId)); g.SetFloat(BlowId, Shader.GetGlobalFloat(BlowId)); g.SetVector(ClockId, new Vector4(Time.time / 20, Time.time, Time.time * 2, Time.time * 3));
            g.SetVector(StepsId, new Vector4(Fine6, Fine3, near, 0)); g.SetVectorArray(ViewsId, _views); for (int q = 0; q < 4; q++) { _kinds[q].blades.SetCounterValue(0); g.SetBuffer(k, KindIds[q], _kinds[q].blades); }
            for (int q = 0; q < Lots.Length; q++)
            {
                float s = Lots[q].x * 8, r = Lots[q].y; if (up > r + 3 || q == 5 && !(fine > 0 && (_lawn.Near(eye, r) || Short(eye)))) continue; int n = Mathf.CeilToInt(2 * r / s) + 1; _from[0] = Mathf.FloorToInt((eye.x - r) / s) * 8; _from[1] = Mathf.FloorToInt((eye.z - r) / s) * 8; _from[2] = q; _from[3] = cams; g.SetInts(FromId, _from); g.Dispatch(k, n, n, 1);
            }
            for (int q = 0; q < 4; q++)
            {
                var d = _kinds[q]; GraphicsBuffer.CopyCount(d.blades, _args, q * GraphicsBuffer.IndirectDrawIndexedArgs.size + 4); d.block.SetVector(DrawId, DrawOf(q, near)); d.how.worldBounds = box; Graphics.RenderPrimitivesIndexedIndirect(d.how, MeshTopology.Triangles, d.corners, _args, 1, q);
            }
        }
        /// <summary>Is the grass right by the eye mown? (then there is one lot more of it, finer)</summary>
        bool Short(Vector3 eye) { for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int k = _near.Slot(Mathf.RoundToInt((eye.x + a * 4.5f) / _near.S), Mathf.RoundToInt((eye.z + b * 4.5f) / _near.S)); if (_near.root[k].a > 128 && _near.tip[k].a < 26) return true; } return false; }
        static readonly int[] KindIds = { Id("_Close"), Id("_Middle"), Id("_Far"), Id("_Tufts") };
        static Vector4 DrawOf(int q, float near) => q == 0 ? new Vector4(6, 6, Fine6, near) : q == 1 ? new Vector4(3, 30, Fine3, near) : new Vector4(1, q == 3 ? -1 : 0, 0, near);

        // ---- the plain way, for a graphics card that can't do the other: squares of 32 by 32 places, and each corner of a blade works out its blade by itself. Three of the five lots
        const int MostTiles = 1536; Vector4[][] _tiles; int _drawn;
        void Plainly(Vector3 eye, float up, float fine, float near, Bounds box, int cams)
        {
            _tiles ??= new[] { new Vector4[MostTiles], new Vector4[MostTiles] }; int a = 0, b = 0; var me = Media.Radio.LocalPlayer(); var at = me != null ? me.transform.position : eye; Shader.SetGlobalVector(FeetId, new Vector4(at.x, at.y, at.z, 1));
            for (int q = 1; q < Lots.Length; q++)
            {
                if (q == 2 || q > 4) continue; float s = Lots[q].x * 32, r = Lots[q].y, ball = s * 0.71f + 1.2f; if (up > r + 3) continue; int ci = Mathf.FloorToInt(eye.x / s), cj = Mathf.FloorToInt(eye.z / s), n = Mathf.CeilToInt(r / s);
                for (int j = cj - n; j <= cj + n; j++) for (int i = ci - n; i <= ci + n; i++)
                {
                    float x = (i + 0.5f) * s, z = (j + 0.5f) * s, dx = x - eye.x, dz = z - eye.z, d2 = dx * dx + dz * dz; if (d2 > (r + ball) * (r + ball)) continue; float y = _wide.High(x, z), rough = ball + s * 0.5f; bool seen = false;
                    for (int c = 0; c < cams && !seen; c++) { seen = true; for (int p = 0; p < 4 && seen; p++) { var f = _views[c * 4 + p]; seen = f.x * x + f.y * y + f.z * z + f.w > -rough; } } if (!seen || !_wide.Any(i * s, j * s, s)) continue;
                    var tile = new Vector4(i * 32, j * 32, q, 0); if (d2 * near * near < Fine3 * Fine3) { if (a < MostTiles) _tiles[0][a++] = tile; } else if (b < MostTiles) _tiles[1][b++] = tile;
                }
            }
            _drawn = a + b; for (int q = 1; q < 3; q++) { int n = q == 1 ? a : b; if (n == 0) continue; var d = _kinds[q]; d.blades.SetData(_tiles[q - 1], 0, 0, n); d.block.SetVector(DrawId, DrawOf(q, near)); d.how.worldBounds = box; Graphics.RenderPrimitivesIndexed(d.how, MeshTopology.Triangles, d.corners, (int)d.each, 0, n); }
        }

        /// <summary>For the tests (it waits for the graphics card: never while somebody plays).</summary>
        public string Shown()
        {
            if (!_ready) return "no grass yet"; if (_plain) return $"{_drawn} squares of grass, the plain way"; var a = new GraphicsBuffer.IndirectDrawIndexedArgs[4]; _args.GetData(a); uint t = 0; for (int q = 0; q < 4; q++) t += a[q].instanceCount * (a[q].indexCountPerInstance / 3);
            return $"{a[0].instanceCount} blades close by, {a[1].instanceCount} further off, {a[2].instanceCount} far, {a[3].instanceCount} tufts, {t / 1000}k triangles";
        }
    }
}
