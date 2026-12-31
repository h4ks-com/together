using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The big land's shape: one designed land, the same on every computer (drawn by Art/world, kept in Resources/World).
    /// The heights are written down every 8 m; between them the ground is a smooth surface through those heights, with the
    /// small shape of its kind of country on it (tussocks, boulders, gullies: noise, but the same noise at the same spot
    /// for everybody), the rivers' beds and banks cut into it and the roads laid along it. All of it is a sum anyone can
    /// ask for at any spot, on any thread, and always get the same answer to: nothing about the ground depends on what has
    /// been looked at before or on where anybody is.
    /// </summary>
    public static partial class BigLand
    {
        public const float X0 = -8192f, Z0 = -8192f, Size = 16384f, Cell = 8f, Sea = -1f;
        public const int N = 2049, K = 1025;
        public enum Kind { city, farm, moor, frost, canyon, dunes, savanna, jungle, wood, marsh, fire, isle }
        public const int Kinds = 12;

        /// <summary>There is a big land (its files are in this build). Set by Load.</summary>
        public static bool There { get; private set; }

        static byte[] _rawH, _own, _kinds, _cover, _lake; static string _waterJ, _roadsJ, _railJ;
        static float[] _h; static byte[] _amp, _rough; static bool _loaded;
        static Lazy<bool> _ready;
        /// <summary>Changes whenever anything the ground's shape comes from does (Ground's kept errors are only good for the same one).</summary>
        public static uint Stamp { get; private set; }

        /// <summary>The files read (on the main thread: only there can they be).</summary>
        public static void Load()
        {
            if (_loaded) return; _loaded = true;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-smallland") >= 0) return;
            byte[] B(string n) { var t = Resources.Load<TextAsset>("World/" + n); if (t == null) return null; var b = t.bytes; Resources.UnloadAsset(t); return b; }
            string J(string n) { var t = Resources.Load<TextAsset>("World/" + n); return t == null ? null : t.text; }
            _rawH = B("heights"); if (_rawH == null) { Debug.Log("[Land] no big land in this build"); return; }
            _own = B("own"); _kinds = B("kinds"); _cover = B("cover"); _lake = B("lake"); _waterJ = J("water"); _roadsJ = J("roads");
            if (!Widen(B, J) || _rawH.Length != N * N * 2 || _own == null || _own.Length != N * N || _kinds == null || _kinds.Length != K * K * Kinds || _cover == null || _cover.Length != N * N * 4 || _lake == null || _lake.Length != N * N || _waterJ == null || _roadsJ == null)
            { Debug.LogError("[Land] the big land's files are not whole: left out"); return; }
            There = true; ReadPlaces(IslePlaces(J("places"))); _towns = TownLays.Load(); _railJ = J("rail"); Deep.Read(_railJ); _ready = new Lazy<bool>(Prepare, true);
        }
        /// <summary>Ready to be asked (worked out by whoever asks first).</summary>
        static bool Go => There && _ready.Value;
        /// <summary>Everything worked out that can be ahead (on another thread, while the game starts).</summary>
        public static void Warm() { if (There) _ = _ready.Value; }

        // ------------------------------------------------------------------ the small shape of each kind of country

        const int Oct = 4;
        static readonly float[] Wave = { 27f, 11.3f, 4.7f, 1.9f };
        // how far up and down it goes, in metres, at each of those wavelengths
        static readonly float[,] Amp =
        {
            { 0.10f, 0.04f, 0.010f, 0.000f },      // city
            { 0.38f, 0.12f, 0.035f, 0.010f },      // farm
            { 0.85f, 0.38f, 0.160f, 0.060f },      // moor: tussocks
            { 1.20f, 0.60f, 0.260f, 0.080f },      // frost
            { 0.70f, 0.42f, 0.200f, 0.070f },      // canyon
            { 0.45f, 0.10f, 0.030f, 0.012f },      // dunes
            { 0.45f, 0.15f, 0.050f, 0.018f },      // savanna
            { 0.95f, 0.45f, 0.170f, 0.050f },      // jungle: roots and hollows
            { 0.75f, 0.32f, 0.110f, 0.035f },      // wood
            { 0.22f, 0.18f, 0.100f, 0.030f },      // marsh: hummocks
            { 1.10f, 0.75f, 0.380f, 0.140f },      // fire: broken lava
            { 0.45f, 0.18f, 0.070f, 0.022f },      // isle
        };
        static readonly float[] Rock = { 1.30f, 0.80f, 0.42f, 0.17f };      // what a steep face has besides
        static readonly float[] Rough = { 0f, 0f, 0.25f, 0.7f, 0.55f, 0f, 0f, 0.15f, 0.1f, 0f, 0.85f, 0.1f };      // (ribs and edges, not swells)
        const float AmpStep = 0.02f;

        static float Smooth(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

        static bool Prepare()
        {
            var h = new float[N * N]; for (int k = 0; k < h.Length; k++) h[k] = -80f + 0.02f * (_rawH[k * 2] | _rawH[k * 2 + 1] << 8);
            var amp = new byte[N * N * Oct]; var rough = new byte[N * N];
            Parallel.For(0, N, j =>
            {
                var w = new float[Kinds];
                for (int i = 0; i < N; i++)
                {
                    int k = j * N + i; if (Flat(i, j, h[k])) continue; KindsAt(i * 0.5f, j * 0.5f, w);
                    float gx = (h[j * N + Math.Min(i + 1, N - 1)] - h[j * N + Math.Max(i - 1, 0)]) / (2 * Cell), gz = (h[Math.Min(j + 1, N - 1) * N + i] - h[Math.Max(j - 1, 0) * N + i]) / (2 * Cell);
                    float steep = Smooth((Mathf.Sqrt(gx * gx + gz * gz) - 0.42f) / 0.45f), r = 0;
                    // (calmer on sand, in lakes and under the sea, where water and wind have smoothed it)
                    float calm = 1f - 0.85f * _cover[k * 4 + 2] / 255f; if (_lake[k] != 0) calm *= 0.25f; calm *= Mathf.Lerp(0.35f, 1f, Smooth((h[k] - (Sea - 2.5f)) / 3.5f));
                    for (int q = 0; q < Kinds; q++) r += w[q] * Rough[q];
                    for (int o = 0; o < Oct; o++)
                    {
                        float a = 0; for (int q = 0; q < Kinds; q++) a += w[q] * Amp[q, o];
                        a = (a * (1 + 0.8f * steep) + Rock[o] * steep) * calm;
                        amp[k * Oct + o] = (byte)Mathf.Clamp(Mathf.RoundToInt(a / AmpStep), 0, 255);
                    }
                    rough[k] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(Mathf.Max(r, steep * 0.75f)));
                }
            });
            // (the ground of the Makers' Seats, leveled when the land was made, keeps level: next to none of the small bumps there)
            foreach (var s in Seats)
            {
                if (s.level <= 0) continue; float reach = s.level + 14f; int i0 = Mathf.Max(0, Mathf.FloorToInt((s.at.x - reach - X0) / Cell)), i1 = Mathf.Min(N - 1, Mathf.CeilToInt((s.at.x + reach - X0) / Cell)), j0 = Mathf.Max(0, Mathf.FloorToInt((s.at.z - reach - Z0) / Cell)), j1 = Mathf.Min(N - 1, Mathf.CeilToInt((s.at.z + reach - Z0) / Cell));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    float dx = X0 + i * Cell - s.at.x, dz = Z0 + j * Cell - s.at.z, f = 0.06f + 0.94f * Smooth((Mathf.Sqrt(dx * dx + dz * dz) - s.level - 2f) / 12f); if (f >= 1f) continue;
                    for (int o = 0; o < Oct; o++) amp[(j * N + i) * Oct + o] = (byte)Mathf.RoundToInt(amp[(j * N + i) * Oct + o] * f);
                }
            }
            _amp = amp; _rough = rough; _h = h; _rawH = null;
            Lines();
            uint st = 2166136261; void Mix(byte[] b) { for (int k = 0; k < b.Length; k += 7) st = (st ^ b[k]) * 16777619; } void MixS(string s) { for (int k = 0; k < s.Length; k++) st = (st ^ s[k]) * 16777619; }
            for (int k = 0; k < h.Length; k += 3) st = (st ^ (uint)Mathf.RoundToInt(h[k] * 50)) * 16777619; Mix(_own); Mix(_kinds); Mix(_cover); Mix(_lake); MixS(_waterJ); MixS(_roadsJ); if (Rail.Go) st = (st ^ Rail.Mark) * 16777619; if (_railJ != null) MixS(_railJ); st = (st ^ Shape) * 16777619; if (_towns != 0) st = (st ^ _towns) * 16777619; Stamp = st;
            _waterJ = null; _roadsJ = null;
            return true;
        }
        /// <summary>The number of this way of working the ground out: one more whenever the sums below change.</summary>
        const uint Shape = 7; static uint _towns;

        /// <summary>The shares of each kind of country at a place on the 16 m grid (u, v in its squares).</summary>
        static void KindsAt(float u, float v, float[] w)
        {
            int i = Mathf.Clamp((int)u, 0, K - 2), j = Mathf.Clamp((int)v, 0, K - 2); KindsIn(i, j, Mathf.Clamp01(u - i), Mathf.Clamp01(v - j), w);
        }
        static void KindsIn(int i, int j, float fu, float fv, float[] w)
        {
            int a = (j * K + i) * Kinds, b = a + Kinds, c = a + K * Kinds, d = c + Kinds;
            for (int q = 0; q < Kinds; q++) w[q] = ((_kinds[a + q] * (1 - fu) + _kinds[b + q] * fu) * (1 - fv) + (_kinds[c + q] * (1 - fu) + _kinds[d + q] * fu) * fv) / 255f;
        }

        // ------------------------------------------------------------------ noise, the same everywhere

        static readonly float[] Gx = new float[64], Gy = new float[64];
        static BigLand() { for (int k = 0; k < 64; k++) { Gx[k] = Mathf.Cos(k * Mathf.PI / 32f + 0.05f) * 1.41f; Gy[k] = Mathf.Sin(k * Mathf.PI / 32f + 0.05f) * 1.41f; } }
        static int Hash(int x, int y, uint s) { unchecked { uint h = (uint)x * 374761393u ^ (uint)y * 668265263u ^ s; h = (h ^ (h >> 13)) * 1274126177u; return (int)((h ^ (h >> 16)) & 63); } }
        /// <summary>Smooth noise, about -1 to 1, once up and down a unit.</summary>
        public static float Noise(float x, float y, uint seed)
        {
            int ix = (int)x, iy = (int)y; if (x < ix) ix--; if (y < iy) iy--; float fx = x - ix, fy = y - iy;
            float u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            int a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            float n0 = Gx[a] * fx + Gy[a] * fy, n1 = Gx[b] * (fx - 1) + Gy[b] * fy, n2 = Gx[c] * fx + Gy[c] * (fy - 1), n3 = Gx[d] * (fx - 1) + Gy[d] * (fy - 1);
            n0 += (n1 - n0) * u; n2 += (n3 - n2) * u; return n0 + (n2 - n0) * v;
        }

        // ------------------------------------------------------------------ reading it

        /// <summary>Reads the land's heights at one spot after another (quickest along x in a row). One for each thread.</summary>
        public sealed class Reader
        {
            int _ci = -1, _cj = -1; float _z = float.NaN; readonly float[] p = new float[16], c = new float[4], aL = new float[Oct], aR = new float[Oct]; float rL, rR;
            float[] _was;
            /// <summary>The land itself, with its small shape, before rivers and roads.</summary>
            public float Natural(float x, float z)
            {
                var h = _h; float u = (x - OldX) / Cell, v = (z - OldZ) / Cell; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v); u -= i; v -= j; i += Oi; j += Oj; if (i < 0) i = 0; else if (i > N - 2) i = N - 2; if (j < 0) j = 0; else if (j > N - 2) j = N - 2;
                float fu = u, fv = v; if (fu < 0) fu = 0; else if (fu > 1) fu = 1; if (fv < 0) fv = 0; else if (fv > 1) fv = 1;
                bool other = i != _ci || j != _cj || _was != h;
                if (other)
                {
                    _ci = i; _cj = j; _was = h;
                    for (int b = 0; b < 4; b++) { int jj = j - 1 + b; jj = jj < 0 ? 0 : jj > N - 1 ? N - 1 : jj; for (int a = 0; a < 4; a++) { int ii = i - 1 + a; ii = ii < 0 ? 0 : ii > N - 1 ? N - 1 : ii; p[b * 4 + a] = h[jj * N + ii]; } }
                }
                if (other || z != _z)
                {
                    _z = z; float f2 = fv * fv, f3 = f2 * fv, w0 = 0.5f * (-fv + 2 * f2 - f3), w1 = 0.5f * (2 - 5 * f2 + 3 * f3), w2 = 0.5f * (fv + 4 * f2 - 3 * f3), w3 = 0.5f * (f3 - f2);
                    for (int a = 0; a < 4; a++) c[a] = w0 * p[a] + w1 * p[4 + a] + w2 * p[8 + a] + w3 * p[12 + a];
                    int k = j * N + i;
                    for (int o = 0; o < Oct; o++) { float a0 = _amp[k * Oct + o], a1 = _amp[(k + 1) * Oct + o], b0 = _amp[(k + N) * Oct + o], b1 = _amp[(k + N + 1) * Oct + o]; aL[o] = (a0 + (b0 - a0) * fv) * AmpStep; aR[o] = (a1 + (b1 - a1) * fv) * AmpStep; }
                    rL = (_rough[k] + (_rough[k + N] - _rough[k]) * fv) / 255f; rR = (_rough[k + 1] + (_rough[k + N + 1] - _rough[k + 1]) * fv) / 255f;
                }
                float t2 = fu * fu, t3 = t2 * fu;
                float y = 0.5f * (-fu + 2 * t2 - t3) * c[0] + 0.5f * (2 - 5 * t2 + 3 * t3) * c[1] + 0.5f * (fu + 4 * t2 - 3 * t3) * c[2] + 0.5f * (t3 - t2) * c[3];
                float r = rL + (rR - rL) * fu;
                for (int o = 0; o < Oct; o++)
                {
                    float a = aL[o] + (aR[o] - aL[o]) * fu; if (a < 0.004f) continue;
                    float n = Noise(x / Wave[o] + o * 13.7f, z / Wave[o] - o * 7.3f, (uint)(9176 + o * 7919));
                    if (r > 0.01f) { float e = 0.75f - 2f * (n < 0 ? -n : n); n += (e - n) * r; }
                    y += a * n;
                }
                return y;
            }
            /// <summary>The ground: the land with the rivers cut into it and the roads laid along it.</summary>
            public float At(float x, float z) => Cut(x, z, Natural(x, z));
        }
        [ThreadStatic] static Reader _mine;
        static Reader Mine => _mine ??= new Reader();
        /// <summary>The ground at one spot (outside the island's own land; there, TownLand joins the two).</summary>
        public static float At(float x, float z) => Go ? Mine.At(x, z) : Sea - 6.2f;

        /// <summary>How much of the ground at a spot is the island's own (1: all of it, as the island was made; 0: the big land's).</summary>
        public static float Own(float x, float z)
        {
            if (!There) return 1f;
            In(x, z, Cell, Oi, Oj, N, out int i, out int j, out float fu, out float fv); int k = j * N + i;
            return ((_own[k] * (1 - fu) + _own[k + 1] * fu) * (1 - fv) + (_own[k + N] * (1 - fu) + _own[k + N + 1] * fu) * fv) / 255f;
        }
        public static Reader ReaderHere() { Warm(); return Mine; }

        // ------------------------------------------------------------------ rivers and roads

        public sealed class River { public string name, into; public float[] x, z, y, half, deep; }
        public sealed class Road { public string from, to; public float half; public float[] x, z, y; }
        public sealed class Lake { public int id; public string name; public float y, deep, x, z, islet; }      // (islet: how wide the dry spot in its very middle is)
        public struct Bridge { public float x, z, dir, len, y, w, ya, yb; public string road, over; }      // (w: how wide its road is; ya, yb: how high the road comes to it at its two ends)
        public static River[] Rivers { get; private set; } = new River[0];
        public static Road[] Roads { get; private set; } = new Road[0];
        public static Lake[] Lakes { get; private set; } = new Lake[0];
        public static Bridge[] Bridges { get; private set; } = new Bridge[0];

        struct Seg { public float ax, az, bx, bz, ya, yb, ha, hb, da, db; public byte what, stop; public int of; }      // what: 0 river, 1 road, 2 a trail (trodden, not laid: it leaves the ground as it is); stop: 1 a bridge begins at its a, 2 at its b
        const float Box = 32f; const int Boxes = 512;
        static Seg[] _seg = new Seg[0]; static int[] _from, _list;
        const float RiverReach = 24f, RoadReach = 9f;

        static void Lines()
        {
            var w = JObject.Parse(_waterJ); var r = JObject.Parse(_roadsJ); var seg = new List<Seg>();
            var lakes = new List<Lake>(); foreach (var l in w["lakes"]) lakes.Add(new Lake { id = (int)l["id"], name = (string)l["name"], y = (float)l["y"], deep = (float?)l["deep"] ?? 5f, x = (float)l["at"][0], z = (float)l["at"][1], islet = l["islet"] is JArray dry && dry.Count > 2 ? (float)dry[2] : 0f });
            var rivers = new List<River>();
            foreach (var q in w["rivers"])
            {
                var pts = (JArray)q["pts"]; int n = pts.Count; if (n < 2) continue;
                var v = new River { name = (string)q["name"], into = (string)q["into"], x = new float[n], z = new float[n], y = new float[n], half = new float[n], deep = new float[n] };
                for (int k = 0; k < n; k++) { var p = pts[k]; v.x[k] = (float)p[0]; v.z[k] = (float)p[1]; v.y[k] = (float)p[2]; v.half[k] = (float)p[3]; v.deep[k] = (float)p[4]; }
                for (int k = 0; k + 1 < n; k++) seg.Add(new Seg { ax = v.x[k], az = v.z[k], bx = v.x[k + 1], bz = v.z[k + 1], ya = v.y[k], yb = v.y[k + 1], ha = v.half[k], hb = v.half[k + 1], da = v.deep[k], db = v.deep[k + 1], of = rivers.Count });
                rivers.Add(v);
            }
            var bridges = new List<Bridge>(); foreach (var b in r["bridges"]) bridges.Add(new Bridge { x = (float)b["x"], z = (float)b["z"], dir = (float)b["dir"], len = (float)b["len"], y = (float)b["y"], road = (string)b["road"], over = (string)b["over"] });
            bool OnBridge(float x, float z) { foreach (var b in bridges) { float dx = x - b.x, dz = z - b.z, c = Mathf.Cos(b.dir), s = Mathf.Sin(b.dir); if (Mathf.Abs(dx * c + dz * s) < b.len / 2 + 0.05f && Mathf.Abs(dz * c - dx * s) < 4f) return true; } return false; }
            var roads = new List<Road>();
            foreach (var q in r["roads"])
            {
                var pts = (JArray)q["pts"]; int n = pts.Count; if (n < 2) continue;
                var v = new Road { from = (string)q["from"], to = (string)q["to"], half = (float)q["half"], x = new float[n], z = new float[n], y = new float[n] };
                for (int k = 0; k < n; k++) { var p = pts[k]; v.x[k] = (float)p[0]; v.z[k] = (float)p[1]; v.y[k] = (float)p[2]; }
                for (int k = 0; k + 1 < n; k++)
                {
                    // (a bridge's span lays no ground: the road's pieces are cut at half metres and those over it left out)
                    float len = Mathf.Sqrt((v.x[k + 1] - v.x[k]) * (v.x[k + 1] - v.x[k]) + (v.z[k + 1] - v.z[k]) * (v.z[k + 1] - v.z[k])); int m = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f)); int from = -1; bool cutBefore = false;
                    void Add(int a, int b, bool sa, bool sb) { float t0 = a / (float)m, t1 = b / (float)m; seg.Add(new Seg { what = 1, of = roads.Count, stop = (byte)((sa ? 1 : 0) | (sb ? 2 : 0)), ax = Mathf.Lerp(v.x[k], v.x[k + 1], t0), az = Mathf.Lerp(v.z[k], v.z[k + 1], t0), ya = Mathf.Lerp(v.y[k], v.y[k + 1], t0), bx = Mathf.Lerp(v.x[k], v.x[k + 1], t1), bz = Mathf.Lerp(v.z[k], v.z[k + 1], t1), yb = Mathf.Lerp(v.y[k], v.y[k + 1], t1), ha = v.half, hb = v.half }); }
                    if (!Near(bridges, v.x[k], v.z[k], len)) { Add(0, m, false, false); continue; }
                    for (int s = 0; s <= m; s++)
                    {
                        float t = (s + 0.5f) / m; bool on = s == m || OnBridge(Mathf.Lerp(v.x[k], v.x[k + 1], t), Mathf.Lerp(v.z[k], v.z[k + 1], t));
                        if (!on && from < 0) from = s;
                        if (on && from >= 0) { Add(from, s, cutBefore, s < m); from = -1; }
                        if (on) cutBefore = true;
                    }
                }
                roads.Add(v);
            }
            for (int k = 0; k < bridges.Count; k++)
            {
                var b = bridges[k]; float c = Mathf.Cos(b.dir), s = Mathf.Sin(b.dir); b.w = 5f; float High(float x, float z) { float best = 1e9f, y = b.y; foreach (var q in roads) for (int p = 0; p + 1 < q.x.Length; p++) { float ex = q.x[p + 1] - q.x[p], ez = q.z[p + 1] - q.z[p], l2 = ex * ex + ez * ez; if (l2 < 1e-6f) continue; float t = Mathf.Clamp01(((x - q.x[p]) * ex + (z - q.z[p]) * ez) / l2), dx = x - q.x[p] - ex * t, dz = z - q.z[p] - ez * t, d = dx * dx + dz * dz; if (d < best) { best = d; y = Mathf.Lerp(q.y[p], q.y[p + 1], t); b.w = q.half * 2; } } return y; }
                b.ya = High(b.x - c * b.len / 2, b.z - s * b.len / 2); b.yb = High(b.x + c * b.len / 2, b.z + s * b.len / 2); bridges[k] = b;
            }
            foreach (var l in TownLays.All) foreach (var b in l.bridges) bridges.Add(new Bridge { x = b.x, z = b.z, dir = b.dir, len = b.len, y = (b.ya + b.yb) / 2, ya = b.ya, yb = b.yb, w = 4.8f, road = b.lane, over = b.over });      // (and those of the towns' lanes)
            // the trails to the Makers' Seats, up to the level ground of each
            foreach (var s in Seats) for (int k = 0; k + 1 < s.way.Length; k++)
                { Vector2 a = s.way[k], b2 = s.way[k + 1]; if ((b2 - new Vector2(s.at.x, s.at.z)).magnitude < s.level) break; seg.Add(new Seg { what = 2, ax = a.x, az = a.y, bx = b2.x, bz = b2.y, ha = Trail, hb = Trail }); }
            // the paths from the railway's stations into their villages
            foreach (var rp in Rail.Paths) for (int k = 0; k + 1 < rp.way.Length; k++) seg.Add(new Seg { what = 2, ax = rp.way[k].x, az = rp.way[k].y, bx = rp.way[k + 1].x, bz = rp.way[k + 1].y, ha = 1.25f, hb = 1.25f });
            // which of them come near each square of 32 m
            var count = new int[Boxes * Boxes + 1]; var sg = seg.ToArray();
            void Over(in Seg s, Action<int> each)
            {
                float m = s.what == 0 ? Mathf.Max(s.ha, s.hb) + RiverReach : s.ha + RoadReach;
                int i0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(s.ax, s.bx) - m - X0) / Box), 0, Boxes - 1), i1 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(s.ax, s.bx) + m - X0) / Box), 0, Boxes - 1), j0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(s.az, s.bz) - m - Z0) / Box), 0, Boxes - 1), j1 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(s.az, s.bz) + m - Z0) / Box), 0, Boxes - 1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) each(j * Boxes + i);
            }
            foreach (var s in sg) Over(s, b => count[b + 1]++);
            for (int k = 0; k < Boxes * Boxes; k++) count[k + 1] += count[k];
            var at = (int[])count.Clone(); var list = new int[count[Boxes * Boxes]];
            for (int k = 0; k < sg.Length; k++) { int n = k; Over(sg[k], b => list[at[b]++] = n); }
            Rivers = rivers.ToArray(); Roads = roads.ToArray(); Lakes = lakes.ToArray(); Bridges = bridges.ToArray(); _from = count; _list = list; _seg = sg;
        }
        static bool Near(List<Bridge> bs, float x, float z, float len) { foreach (var b in bs) { float r = b.len / 2 + len + 6; if ((b.x - x) * (b.x - x) + (b.z - z) * (b.z - z) < r * r) return true; } return false; }

        /// <summary>The ground at a spot with the rivers' beds and banks cut into it and the roads laid on it.</summary>
        public static float Cut(float x, float z, float y) => Rail.Level(x, z, TownLays.On(x, z, Carve(x, z, y)));      // (then, where a town was laid out, its lanes and floors; and last of all the railway's way)
        internal static float Carve(float x, float z, float y)
        {
            if (Deep.There) y = Deep.Level(x, z, y); if (z > _digBox.yMin && z < _digBox.yMax && x > _digBox.xMin && x < _digBox.xMax && !Undug) y = Dug(x, z, y);
            int bi = (int)((x - X0) / Box), bj = (int)((z - Z0) / Box); if (x < X0 || z < Z0 || bi >= Boxes || bj >= Boxes) return y;
            int b = bj * Boxes + bi, k0 = _from[b], k1 = _from[b + 1]; if (k0 == k1) return y;
            float cap = float.MaxValue, bank = float.MinValue, road = float.MaxValue, roadY = 0;
            for (int k = k0; k < k1; k++)
            {
                ref var s = ref _seg[_list[k]]; float ex = s.bx - s.ax, ez = s.bz - s.az, l2 = ex * ex + ez * ez, t = l2 > 1e-8f ? ((x - s.ax) * ex + (z - s.az) * ez) / l2 : 0, over = 0;
                if (t < 0) { if ((s.stop & 1) != 0) over = -t; t = 0; } else if (t > 1) { if ((s.stop & 2) != 0) over = t - 1; t = 1; }
                float dx = x - (s.ax + ex * t), dz = z - (s.az + ez * t), d = Mathf.Sqrt(dx * dx + dz * dz), ys = s.ya + (s.yb - s.ya) * t, half = s.ha + (s.hb - s.ha) * t;
                if (s.what == 0)
                {
                    if (d > half + RiverReach) continue;
                    if (d < half) { float q = d / half, c = ys - (s.da + (s.db - s.da) * t) * (1 - q * q); if (c < cap) cap = c; }
                    else
                    {
                        float o = d - half, c = ys + 0.35f * o + 0.055f * o * o; if (o > 16f) { float q = (o - 16f) / 8f; c += 120f * q * q * q; }      // (no step where a river's reach ends in a gorge)
                        if (c < cap) cap = c;
                        // (and where the land beside it lies lower than the water, a low bank to hold it)
                        float f = ys + 0.14f * Mathf.Min(o, 1f) - 0.45f * Mathf.Max(0, o - 3f); if (f > bank) bank = f;
                    }
                }
                else if (s.what == 1) { if (over > 0) d += over * Mathf.Sqrt(l2) * 3f; d -= half; if (d < road) { road = d; roadY = ys; } }
            }
            // (only a little: where a river runs out into a lake or the sea there is no bank to make)
            if (bank > y) y += (bank - y) * Smooth(1.6f - (bank - y) / 0.8f);
            if (cap < y + 0.5f) { float e = 0.5f - Mathf.Abs(y - cap); y = Mathf.Min(y, cap); if (e > 0 && cap > y - 0.0001f) y -= e * e * 0.5f; }
            if (road < RoadReach)
            {
                float wide = Mathf.Clamp(Mathf.Abs(y - roadY) * 1.7f, 1.6f, RoadReach);
                if (road < wide) y += (roadY - y) * (1 - Smooth(road / wide));
            }
            return y;
        }

        // ------------------------------------------------------------------ what country it is, for whoever wants to know

        /// <summary>The kind of country most of a spot is.</summary>
        public static Kind KindOf(float x, float z)
        {
            if (!There) return Kind.city; var w = _w12 ??= new float[Kinds]; Shares(x, z, w); int best = 0; for (int q = 1; q < Kinds; q++) if (w[q] > w[best]) best = q; return (Kind)best;
        }
        [ThreadStatic] static float[] _w12;
        /// <summary>How much of a spot is each kind of country (twelve numbers that add up to one).</summary>
        public static void Shares(float x, float z, float[] into) { In(x, z, 16f, Oi / 2, Oj / 2, K, out int i, out int j, out float fu, out float fv); KindsIn(i, j, fu, fv, into); }
        /// <summary>What covers a spot, each 0 to 1: snow, trees, beach sand, bare rock.</summary>
        public static Vector4 CoverAt(float x, float z)
        {
            if (!There) return Vector4.zero;
            In(x, z, Cell, Oi, Oj, N, out int i, out int j, out float fu, out float fv); int k = (j * N + i) * 4;
            Vector4 r = default; for (int q = 0; q < 4; q++) r[q] = ((_cover[k + q] * (1 - fu) + _cover[k + 4 + q] * fu) * (1 - fv) + (_cover[k + N * 4 + q] * (1 - fu) + _cover[k + N * 4 + 4 + q] * fu) * fv) / 255f; return r;
        }
        /// <summary>The files as they are, for the ground's pictures (TownGround.shader).</summary>
        public static byte[] KindBytes => _kinds; public static byte[] CoverBytes => _cover; public static byte[] LakeBytes => _lake; public static byte[] OwnBytes => _own;
        /// <summary>The land's height at an 8 m node, without its small shape.</summary>
        public static float Node(int i, int j) => Go ? _h[Mathf.Clamp(j, 0, N - 1) * N + Mathf.Clamp(i, 0, N - 1)] : Sea - 6.2f;
        /// <summary>A road or a river comes near this spot's square of 32 m.</summary>
        public static bool Lined(float x, float z) { if (!Go || x < X0 || z < Z0) return false; int bi = (int)((x - X0) / Box), bj = (int)((z - Z0) / Box); return bi < Boxes && bj < Boxes && _from[bj * Boxes + bi] < _from[bj * Boxes + bi + 1]; }
        /// <summary>Under one of the roads' bridges, or right beside it: nothing tall may grow there.</summary>
        public static bool UnderBridge(float x, float z, float room = 0.7f)
        {
            foreach (var b in Bridges) { float dx = x - b.x, dz = z - b.z; if (dx * dx + dz * dz > (b.len / 2 + 6) * (b.len / 2 + 6)) continue; float c = Mathf.Cos(b.dir), s = Mathf.Sin(b.dir); if (Mathf.Abs(dx * c + dz * s) < b.len / 2 + 0.8f + room && Mathf.Abs(dz * c - dx * s) < Mathf.Max(b.w, 5f) * 0.6f + 0.3f + room) return true; }
            return false;
        }
        /// <summary>How far a spot is from the edge of the nearest road (under 0: on it), out to nine metres.</summary>
        public static float RoadOut(float x, float z) => Out(x, z, 1);
        /// <summary>How far a spot is from the water's edge of the nearest river (under 0: in it), out to twenty-four metres.</summary>
        public static float RiverOut(float x, float z) => Out(x, z, 0);
        /// <summary>How far a spot is from the edge of the nearest trail (under 0: on it), out to nine meters.</summary>
        public static float TrailOut(float x, float z) => Out(x, z, 2);
        const float Trail = 0.95f;
        static float Out(float x, float z, int what)
        {
            if (!Go || x < X0 || z < Z0) return 99f; int bi = (int)((x - X0) / Box), bj = (int)((z - Z0) / Box); if (bi >= Boxes || bj >= Boxes) return 99f; float best = 99f;
            for (int k = _from[bj * Boxes + bi], e = _from[bj * Boxes + bi + 1]; k < e; k++) { ref var s = ref _seg[_list[k]]; if (s.what != what) continue; float d = Seg2(in s, x, z, out float t) - (s.ha + (s.hb - s.ha) * t); if (d < best) best = d; }
            return best;
        }
        static float Seg2(in Seg s, float x, float z, out float t) { float ex = s.bx - s.ax, ez = s.bz - s.az, l2 = ex * ex + ez * ez; t = l2 > 1e-8f ? Mathf.Clamp01(((x - s.ax) * ex + (z - s.az) * ez) / l2) : 0; float dx = x - s.ax - ex * t, dz = z - s.az - ez * t; return Mathf.Sqrt(dx * dx + dz * dz); }
        /// <summary>Is this spot in a river, and how high does its water stand there (and how fast does it fall, which way)?</summary>
        public static bool RiverAt(float x, float z, out float surface, out Vector2 flow, out string name)
        {
            surface = 0; flow = default; name = null; if (!Go || x < X0 || z < Z0) return false; int bi = (int)((x - X0) / Box), bj = (int)((z - Z0) / Box); if (bi >= Boxes || bj >= Boxes) return false; float best = 0f; bool got = false;
            for (int k = _from[bj * Boxes + bi], e = _from[bj * Boxes + bi + 1]; k < e; k++)
            {
                ref var s = ref _seg[_list[k]]; if (s.what != 0) continue; float half, d = Seg2(in s, x, z, out float t) - (half = s.ha + (s.hb - s.ha) * t); if (d >= best) continue;
                best = d; got = true; surface = s.ya + (s.yb - s.ya) * t; float l = Mathf.Max(0.01f, Mathf.Sqrt((s.bx - s.ax) * (s.bx - s.ax) + (s.bz - s.az) * (s.bz - s.az))); float fall = Mathf.Max(0, (s.ya - s.yb) / l); flow = new Vector2(s.bx - s.ax, s.bz - s.az) / l * Mathf.Min(3f, 0.35f + 5f * Mathf.Sqrt(fall)); name = Rivers[s.of].name;
            }
            return got;
        }
        /// <summary>The lake whose water stands over this spot (none: null), going by the drawn lakes and the true ground.</summary>
        public static Lake LakeAt(float x, float z)
        {
            if (!Go) return null; int i = Mathf.RoundToInt((x - OldX) / Cell) + Oi, j = Mathf.RoundToInt((z - OldZ) / Cell) + Oj; if (i < 0 || j < 0 || i >= N || j >= N) return null;
            for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int ii = i + a, jj = j + b; if (ii < 0 || jj < 0 || ii >= N || jj >= N) continue; int id = _lake[jj * N + ii]; if (id == 0) continue; foreach (var l in Lakes) if (l.id == id) return l; }
            return null;
        }
    }
}
