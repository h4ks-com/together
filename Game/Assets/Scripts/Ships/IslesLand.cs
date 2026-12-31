using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The sea made wider, with the pirates' nine isles in it. The big land is written down as one square of 10,240 m; the ground is now
    /// one square of 16,384 m on the very same lattice (X0, Z0, Size), and the old one is laid into it as it is, number for number, when the game
    /// starts. Round it lies deep sea, and over that the isles (Resources/World/isles, made by Art/ships/isles/export.py). What rolls its dice by where
    /// it stands in the square (trees, meadows, things to pick, shrines) goes on counting from the old corner (OldX, OldZ), so nothing on the old
    /// land has moved.
    /// </summary>
    public static partial class BigLand
    {
        /// <summary>The square the big land's own files are of.</summary>
        public const float OldX = -3072f, OldZ = -7168f, OldSize = 10240f; const int OldN = 1281, OldK = 641;
        const int Oi = (int)((OldX - X0) / Cell), Oj = (int)((OldZ - Z0) / Cell);      // (where its first node lies in the new square)
        const ushort Bed = 1685;      // (the floor of the deep sea, -46.3 m, as it is written down: 2 cm steps up from -80 m)

        /// <summary>One of the isles: its name, the square it was made in (nodes of 8 m), its land's outer edges.</summary>
        public sealed class Isle { public string id, name; public int i0, j0, n, m; public Rect land; }
        public static Isle[] Isles { get; private set; } = new Isle[0];
        /// <summary>The roads of the big land itself; behind them in Roads come the foot trails of the isles, from each village to what is worth seeing.</summary>
        public static IEnumerable<Road> OldRoads { get { for (int k = 0; k < Roads.Length - _trails; k++) yield return Roads[k]; } }
        /// <summary>What a trail of the isles ends at, if one ends here (for the signposts).</summary>
        public static string TrailEnd(Vector2 p) { for (int k = Roads.Length - _trails; k < Roads.Length; k++) { var r = Roads[k]; int e = r.x.Length - 1; if ((new Vector2(r.x[e], r.z[e]) - p).sqrMagnitude < 14f * 14f && !string.IsNullOrEmpty(r.to)) return r.to; } return null; }
        static int _trails;
        static JObject _isles; static RectInt[] _lakeBox; static ushort[] _cellNo;

        /// <summary>The isle a spot is on, or in the shallows of (none: null).</summary>
        public static Isle IsleAt(float x, float z, float room = 40f) { foreach (var s in Isles) if (x > s.land.xMin - room && x < s.land.xMax + room && z > s.land.yMin - room && z < s.land.yMax + room) return s; return null; }
        /// <summary>The name of the isle a spot is on.</summary>
        public static string IsleNameAt(float x, float z) => IsleAt(x, z)?.name;

        /// <summary>The files as they were read, laid into the wider square, and the isles over them (on the main thread, a few hundredths of a second). False: they are not whole.</summary>
        static bool Widen(Func<string, byte[]> B, Func<string, string> J)
        {
            Together.Ships.IslesHarbor.Early(); if (_rawH.Length != OldN * OldN * 2 || _own == null || _own.Length != OldN * OldN || _kinds == null || _kinds.Length != OldK * OldK * Kinds || _cover == null || _cover.Length != OldN * OldN * 4 || _lake == null || _lake.Length != OldN * OldN || _waterJ == null) return false;
            var sw = System.Diagnostics.Stopwatch.StartNew(); byte[] oh = _rawH, oo = _own, ok = _kinds, oc = _cover, ol = _lake, h = new byte[N * N * 2], own = new byte[N * N], kinds = new byte[K * K * Kinds], cover = new byte[N * N * 4], lake = new byte[N * N];
            var isles = new List<(Isle s, byte[] b)>(); string told = J("isles/isles"); _isles = told != null ? JObject.Parse(told) : null;
            if (_isles != null) foreach (var t in _isles["boxes"])
            {
                var s = new Isle { id = (string)t["id"], name = (string)t["name"], i0 = (int)t["i0"], j0 = (int)t["j0"], n = (int)t["n"], m = (int)t["m"] }; var l = t["land"]; s.land = Rect.MinMaxRect((float)l[0], (float)l[1], (float)l[2], (float)l[3]);
                var b = B("isles/" + s.id); if (b == null || b.Length < 24 || b[0] != 'T' || BitConverter.ToInt32(b, 4) != s.i0 || BitConverter.ToInt32(b, 8) != s.j0 || BitConverter.ToInt32(b, 12) != s.n || BitConverter.ToInt32(b, 16) != s.m) { Debug.LogError("[Land] the isle " + s.id + " is not whole: left out"); continue; } isles.Add((s, b));
            }
            // the old square as it is; round it the sea's floor, coming from the depth it has at that square's edge to the deep's own over 600 m
            const int Run = 75; byte lo = (byte)(Bed & 255), hi = (byte)(Bed >> 8);
            Parallel.For(0, N, j =>
            {
                int q = j - Oj, r = q < 0 ? 0 : q > OldN - 1 ? OldN - 1 : q, dj = Math.Abs(q - r), at = j * N * 2;
                for (int i = 0; i < N; i++)
                {
                    int p = i - Oi, e = p < 0 ? 0 : p > OldN - 1 ? OldN - 1 : p, d = Math.Max(dj, Math.Abs(p - e)); if (d == 0) { i += OldN - 1; continue; }
                    if (d >= Run) { h[at + i * 2] = lo; h[at + i * 2 + 1] = hi; continue; }
                    float t = Smooth(d / (float)Run); int o = (r * OldN + e) * 2, v = Mathf.RoundToInt(Mathf.Lerp(oh[o] | oh[o + 1] << 8, Bed, t)); h[at + i * 2] = (byte)v; h[at + i * 2 + 1] = (byte)(v >> 8);
                }
                if (dj != 0) return; Buffer.BlockCopy(oh, q * OldN * 2, h, at + Oi * 2, OldN * 2); Buffer.BlockCopy(oo, q * OldN, own, j * N + Oi, OldN); Buffer.BlockCopy(oc, q * OldN * 4, cover, (j * N + Oi) * 4, OldN * 4); Buffer.BlockCopy(ol, q * OldN, lake, j * N + Oi, OldN);
            });
            Parallel.For(0, K, j =>
            {
                int q = j - Oj / 2, at = j * K * Kinds; bool old = q >= 0 && q < OldK; for (int i = 0; i < K; i++) { if (old && i == Oi / 2) { i += OldK - 1; continue; } kinds[at + i * Kinds + (int)Kind.isle] = 255; }
                if (old) Buffer.BlockCopy(ok, q * OldK * Kinds, kinds, at + Oi / 2 * Kinds, OldK * Kinds);
            });
            foreach (var (s, b) in isles) Lay(s, b, h, kinds, cover, lake);
            if (_isles != null) Dig((JArray)_isles["dig"]);
            _rawH = h; _own = own; _kinds = kinds; _cover = cover; _lake = lake; Isles = isles.ConvertAll(q => q.s).ToArray();
            // the isles' lakes and brooks go in behind the land's own (and so into its mark)
            if (_isles != null)
            {
                var w = JObject.Parse(_waterJ); foreach (var l in _isles["lakes"]) ((JArray)w["lakes"]).Add(l.DeepClone()); foreach (var r in _isles["rivers"]) ((JArray)w["rivers"]).Add(r.DeepClone()); w["dig"] = _isles["dig"].DeepClone(); _waterJ = w.ToString(Newtonsoft.Json.Formatting.None);
                if (_roadsJ != null) { var r = JObject.Parse(_roadsJ); foreach (var t in _isles["roads"]) { ((JArray)r["roads"]).Add(t.DeepClone()); _trails++; } _roadsJ = r.ToString(Newtonsoft.Json.Formatting.None); }
            }
            Boxed(lake); Numbered(h); Debug.Log($"[Land] laid into the wider sea with {Isles.Length} isles in {sw.ElapsedMilliseconds} ms"); return true;
        }

        /// <summary>An isle over what is there: all of it from 80 m inside its square's edge, less and less toward that edge (deep sea both).</summary>
        static void Lay(Isle s, byte[] b, byte[] h, byte[] kinds, byte[] cover, byte[] lake)
        {
            int nk = BitConverter.ToInt32(b, 20), n = s.n, m = s.m, a = 24 + nk, c = a + n * m * 2, l = c + n * m * 4, k0 = l + n * m, kn = (n + 1) / 2, km = (m + 1) / 2;
            Parallel.For(0, m, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    int q = j * n + i, k = (s.j0 + j) * N + s.i0 + i; float w = Smooth(Math.Min(Math.Min(i, n - 1 - i), Math.Min(j, m - 1 - j)) / 10f); int v = b[a + q * 2] | b[a + q * 2 + 1] << 8; if (w < 1f) v = Mathf.RoundToInt(Mathf.Lerp(h[k * 2] | h[k * 2 + 1] << 8, v, w));
                    h[k * 2] = (byte)v; h[k * 2 + 1] = (byte)(v >> 8); if (w < 1f) continue; Buffer.BlockCopy(b, c + q * 4, cover, k * 4, 4); lake[k] = b[l + q];
                }
            });
            for (int j = 0; j < km; j++) for (int i = 0; i < kn; i++)
            {
                float w = Smooth(Math.Min(Math.Min(i, kn - 1 - i), Math.Min(j, km - 1 - j)) / 5f); int at = ((s.j0 / 2 + j) * K + s.i0 / 2 + i) * Kinds, left = 255, most = 0;
                for (int q = 0; q < Kinds; q++) { int v = (int)(kinds[at + q] * (1 - w)); kinds[at + q] = (byte)v; }
                for (int q = 0; q < nk; q++) { int o = at + b[24 + q]; kinds[o] = (byte)Math.Min(255, kinds[o] + Mathf.RoundToInt(b[k0 + (j * kn + i) * nk + q] * w)); }
                for (int q = 0; q < Kinds; q++) { left -= kinds[at + q]; if (kinds[at + q] > kinds[at + most]) most = q; } kinds[at + most] = (byte)Mathf.Clamp(kinds[at + most] + left, 0, 255);
            }
        }

        static Vector3[] _dig = new Vector3[0]; static Rect _digBox;
        /// <summary>Asked by this thread for the sea's floor as it was before the channel was dug (the ferries' ways were found over that).</summary>
        [ThreadStatic] internal static bool Undug;
        static void Dig(JArray way)
        {
            if (way == null) return; _dig = new Vector3[way.Count]; float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f;
            for (int k = 0; k < _dig.Length; k++) { var q = _dig[k] = new Vector3((float)way[k][0], (float)way[k][1], (float)way[k][2]); x0 = Mathf.Min(x0, q.x - q.z - 26); x1 = Mathf.Max(x1, q.x + q.z + 26); z0 = Mathf.Min(z0, q.y - q.z - 26); z1 = Mathf.Max(z1, q.y + q.z + 26); }
            _digBox = Rect.MinMaxRect(x0, z0, x1, z1);
        }
        /// <summary>The channel dug in the sea's floor off Leftover, so deep ships come to its dock: 7.6 m of water, its sides running up by three in ten. Only ever the floor of the sea.</summary>
        static float Dug(float x, float z, float y)
        {
            const float Floor = Sea - 7.6f, Slope = 0.3f; if (y > Sea - 1.5f || y < Floor) return y; float best = 1e9f; var p = _dig;
            for (int s = 0; s + 1 < p.Length; s++) { float ex = p[s + 1].x - p[s].x, ez = p[s + 1].y - p[s].y, t = Mathf.Clamp01(((x - p[s].x) * ex + (z - p[s].y) * ez) / (ex * ex + ez * ez)), dx = x - p[s].x - ex * t, dz = z - p[s].y - ez * t; best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz) - Mathf.Lerp(p[s].z, p[s + 1].z, t)); }
            float to = Floor + Mathf.Max(0, best) * Slope; return to >= y ? y : Mathf.Lerp(y, to, Smooth((Sea - 1.5f - y) / 1.2f));
        }
        /// <summary>Where a spot lies in the lattice (worked out from the old corner, so on the old land it comes to the very same number as before).</summary>
        static void In(float x, float z, float cell, int oi, int oj, int n, out int i, out int j, out float fu, out float fv)
        {
            float u = (x - OldX) / cell, v = (z - OldZ) / cell; i = Mathf.FloorToInt(u); j = Mathf.FloorToInt(v); fu = u - i; fv = v - j; i += oi; j += oj;
            if (i < 0) { i = 0; fu = 0; } else if (i > n - 2) { i = n - 2; fu = 1; } if (j < 0) { j = 0; fv = 0; } else if (j > n - 2) { j = n - 2; fv = 1; }
        }

        /// <summary>The names of the isles and their villages, behind the land's own.</summary>
        static string IslePlaces(string text)
        {
            if (_isles == null || string.IsNullOrEmpty(text)) return text; var j = JObject.Parse(text); foreach (var k in new[] { "towns", "regions" }) { if (!(j[k] is JArray a)) j[k] = a = new JArray(); foreach (var t in _isles[k]) a.Add(t.DeepClone()); }
            _isles = null; return j.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>Far out on the floor of the deep, where nothing has any small shape (and nobody works one out).</summary>
        static bool Flat(int i, int j, float y) => y < -40f && (i < Oi || j < Oj || i >= Oi + OldN || j >= Oj + OldN);

        /// <summary>Deep water all round a spot (the maps have one color for it, whatever lies under it).</summary>
        public static bool OpenSea(float x, float z)
        {
            if (_h == null) return false; int i = (int)((x - X0) / Cell), j = (int)((z - Z0) / Cell); if (i < 0 || j < 0 || i >= N - 1 || j >= N - 1) return true; int k = j * N + i; const float Down = Sea - 12f;
            return _h[k] < Down && _h[k + 1] < Down && _h[k + N] < Down && _h[k + N + 1] < Down && _own[k] == 0;
        }

        static void Boxed(byte[] lake)
        {
            var b = new int[256][]; for (int j = 0; j < N; j++) for (int i = 0, k = j * N; i < N; i++, k++) { int id = lake[k]; if (id == 0) continue; var q = b[id]; if (q == null) { b[id] = new[] { i, j, i, j }; continue; } if (i < q[0]) q[0] = i; if (i > q[2]) q[2] = i; if (j > q[3]) q[3] = j; }
            _lakeBox = new RectInt[256]; for (int k = 0; k < 256; k++) if (b[k] != null) { int x0 = Mathf.Max(0, b[k][0] - 3), z0 = Mathf.Max(0, b[k][1] - 3); _lakeBox[k] = new RectInt(x0, z0, Mathf.Min(N - 1, b[k][2] + 4) - x0, Mathf.Min(N - 1, b[k][3] + 4) - z0); }
        }
        /// <summary>The squares of 8 m a lake can lie in (for its water's surface).</summary>
        public static RectInt LakeBox(int id) => _lakeBox == null ? new RectInt(0, 0, N - 1, N - 1) : _lakeBox[id & 255];

        /// <summary>Every square of 64 m by its number, which what can be picked there rolls its dice by and is remembered by: on the old land what it always was, and the isles' squares after those.</summary>
        static void Numbered(byte[] h)
        {
            const int S = 256, Old = 160; var no = new ushort[S * S]; int next = Old * Old, oi = Oi / 8, oj = Oj / 8;
            for (int j = 0; j < S; j++) for (int i = 0; i < S; i++)
            {
                if (i >= oi && j >= oj && i < oi + Old && j < oj + Old) { no[j * S + i] = (ushort)((j - oj) * Old + i - oi); continue; }
                bool any = false; for (int b = 0; b <= 8 && !any; b++) for (int a = 0; a <= 8 && !any; a++) { int k = ((j * 8 + b) * N + i * 8 + a) * 2; any = (h[k] | h[k + 1] << 8) > 3775; }      // (higher than 4.5 m down)
                no[j * S + i] = any && next < 32768 ? (ushort)next++ : ushort.MaxValue;
            }
            _cellNo = no;
        }
        /// <summary>A square of 64 m's number (-1: open sea, there is nothing).</summary>
        public static int CellNo(int ci, int cj) { if (_cellNo == null || ci < 0 || cj < 0 || ci >= 256 || cj >= 256) return -1; int n = _cellNo[cj * 256 + ci]; return n == ushort.MaxValue ? -1 : n; }

        // ------------------------------------------------------------------ the picture of the isles' trails and brooks

        /// <summary>One picture for all nine, three by three (the land's own roads have theirs: BigWater.Pictures); each spot of it 2.75 m. Shaders: _TgIsleLines, _TgIsles (its corner, and where in the picture).</summary>
        const int Slot = 1024; const float Dot = 2.75f; static Texture2D _isleLines;
        public static System.Collections.IEnumerator IslePictures()
        {
            var at = new Vector4[9]; for (int k = 0; k < 9; k++) at[k] = new Vector4(1e7f, 1e7f, 0, 0); for (int k = 0; k < Isles.Length && k < 9; k++) { var c = Isles[k].land.center; at[k] = new Vector4(c.x - Slot * Dot / 2, c.y - Slot * Dot / 2, k % 3, k / 3); }
            Shader.SetGlobalVectorArray("_TgIsles", at); Shader.SetGlobalTexture("_TgIsleLines", Texture2D.blackTexture); if (Isles.Length == 0) yield break;
            var job = Task.Run(() =>
            {
                const int W = Slot * 3, Box = 16; var o = new byte[W * W * 2];
                Parallel.For(0, Math.Min(9, Isles.Length) * (Slot / Box), n =>
                {
                    int s = n / (Slot / Box), bj = n % (Slot / Box); float x0 = at[s].x, z0 = at[s].y; int px = s % 3 * Slot, py = s / 3 * Slot;
                    for (int bi = 0; bi < Slot / Box; bi++)
                    {
                        bool any = false; for (int q = 0; q < 9 && !any; q++) any = Lined(x0 + (bi * Box + q % 3 * 7.5f + 0.5f) * Dot, z0 + (bj * Box + q / 3 * 7.5f + 0.5f) * Dot); if (!any) continue;
                        for (int j = bj * Box; j < (bj + 1) * Box; j++) for (int i = bi * Box; i < (bi + 1) * Box; i++)
                        {
                            float x = x0 + (i + 0.5f) * Dot, z = z0 + (j + 0.5f) * Dot; int k = ((py + j) * W + px + i) * 2; o[k] = Enc(-RoadOut(x, z)); o[k + 1] = Enc(-RiverOut(x, z));
                        }
                    }
                });
                return o;
            });
            while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogError("[Land] the isles' trails: " + job.Exception.InnerException); yield break; }
            if (_isleLines != null) UnityEngine.Object.Destroy(_isleLines); _isleLines = new Texture2D(Slot * 3, Slot * 3, TextureFormat.RG16, true, true) { name = "the isles' trails and brooks", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            _isleLines.SetPixelData(job.Result, 0); _isleLines.Apply(true, true); Shader.SetGlobalTexture("_TgIsleLines", _isleLines);
        }
        static byte Enc(float inside) => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + inside / 32f) * 255), 0, 255);
    }
}
