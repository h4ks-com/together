using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What is stood on: TerrainColliders of the ground's own heights and triangles. All over the island, always, at the
    /// full half metre. The big land is far too large for that, so there: tiles 128 m square at the full half metre round
    /// everyone and everything that stands, rides, walks or lies on it (whoever that is says so: Need), and under all the
    /// rest of it tiles 1 km square of its 8 m heights, so that a line of sight always meets the hills and nothing ever
    /// falls out of the world. Where there is a fine tile the coarse one has a hole of just its size.
    /// </summary>
    public partial class Ground
    {
        const int TileN = 1024, FineN = 256, FarN = 128, FarStep = WorldField.Coarse;      // squares a side: the island's (512 m), a fine one of the big land's (128 m), a coarse one (1 km, 8 m squares)

        sealed class Tile
        {
            public int i0, j0, n, step; public float lo, high; public TerrainData td; public GameObject go; public float needed;
            public RectInt Rect => new RectInt(i0, j0, n * step, n * step);
        }
        static readonly double[] TileMs = new double[4];

        /// <summary>A tile of the ground at the full half metre, from this square on, standing.</summary>
        static Tile Stand(W w, int i0, int j0, int n)
        {
            var made = System.Diagnostics.Stopwatch.StartNew(); float S = GroundField.S;
            var t = new Tile { i0 = i0, j0 = j0, n = n, step = 1, td = new TerrainData { heightmapResolution = n + 1 } };
            t.td.enableHolesTextureCompression = false;
            t.go = new GameObject($"Ground solid {i0 / n} {j0 / n}"); t.go.transform.SetParent(w.root.transform, false);
            TileMs[3] += made.Elapsed.TotalMilliseconds;
            Solid(w, t, new RectInt(0, 0, w.F.W - 1, w.F.H - 1), true);
            var sw = System.Diagnostics.Stopwatch.StartNew(); t.go.AddComponent<TerrainCollider>().terrainData = t.td; TileMs[2] += sw.Elapsed.TotalMilliseconds;
            return t;
        }
        static void Down(Tile t) { if (t.go != null) Destroy(t.go); if (t.td != null) Destroy(t.td); }
        static IEnumerable<Tile> Standing(W w) => _fine.Count > 0 ? w.tiles.Concat(_fine.Values) : w.tiles;

        /// <summary>What is stood on, over some samples of one tile: which half-metre squares are holes (those in a canal, and
        /// those a house or a pool reaches into; what is left of those is made exactly, in Extra), and the heights. A height
        /// with nothing but holes round it in this tile is put right down at the bottom (well under everything):
        /// PhysX still feels the points along a tile's edge in its overlap and sweep tests where every square round them is a
        /// hole (a row of them across a canal at street height, where a tile's edge crosses it), and down there nothing can
        /// reach them. No solid square changes; the field and what is drawn are left as they are.</summary>
        static void Solid(W w, Tile t, RectInt r, bool fresh = false)
        {
            var F = t.n == FineN && w.Big != null ? w.Big.Around(t.i0, t.j0) : w.F; var td = t.td; int bi = t.i0, bj = t.j0, last = t.n - 1; float S = GroundField.S;
            // the squares to say (those of r, and one round them), and one more round those to judge their corners by
            int i0 = Mathf.Max(bi, r.xMin - 1), i1 = Mathf.Min(bi + last, r.xMax + 1), j0 = Mathf.Max(bj, r.yMin - 1), j1 = Mathf.Min(bj + last, r.yMax + 1);
            if (r.xMax >= F.W - 1) i1 = bi + last; if (r.yMax >= F.H - 1) j1 = bj + last;      // (past the field's edge: its last heights, carried on)
            if (i0 > i1 || j0 > j1) return;
            int m0 = Mathf.Max(bi, i0 - 1), m1 = Mathf.Min(bi + last, i1 + 1), n0 = Mathf.Max(bj, j0 - 1), n1 = Mathf.Min(bj + last, j1 + 1);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            float x0 = F.X(m0), x1 = F.X(m1 + 1), z0 = F.Z(n0), z1 = F.Z(n1 + 1);
            bool any = w.holes.Any(h => h.hi.x > x0 && h.lo.x < x1 && h.hi.y > z0 && h.lo.y < z1);
            bool[,] solid = null;
            if (any)
            {
                solid = new bool[n1 - n0 + 1, m1 - m0 + 1];
                for (int j = n0; j <= n1; j++) for (int i = m0; i <= m1; i++) solid[j - n0, i - m0] = true;
                foreach (var h in w.holes)
                {
                    if (h.hi.x <= x0 || h.lo.x >= x1 || h.hi.y <= z0 || h.lo.y >= z1) continue;
                    int hi0 = Mathf.Max(m0, F.I(h.lo.x)), hi1 = Mathf.Min(m1, F.I(h.hi.x)), hj0 = Mathf.Max(n0, F.J(h.lo.y)), hj1 = Mathf.Min(n1, F.J(h.hi.y));
                    for (int j = hj0; j <= hj1; j++)
                        for (int i = hi0; i <= hi1; i++)
                        {
                            if (!solid[j - n0, i - m0]) continue;
                            float cx0 = F.X(i), cz0 = F.Z(j);
                            if (h.canal) { if (cx0 + S / 2 > h.lo.x && cx0 + S / 2 < h.hi.x && cz0 + S / 2 > h.lo.y && cz0 + S / 2 < h.hi.y) solid[j - n0, i - m0] = false; continue; }
                            if (Touches(h, cx0, cz0, S)) solid[j - n0, i - m0] = false;
                        }
                }
            }
            // (a new tile with no hole in it is solid all over already: nothing to say)
            if (any || !fresh)
            {
                var say = new bool[j1 - j0 + 1, i1 - i0 + 1];
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) say[j - j0, i - i0] = !any || solid[j - n0, i - m0];
                td.SetHolesDelayLOD(i0 - bi, j0 - bj, say);
                td.SyncTexture(TerrainData.HolesTextureName);
            }
            TileMs[1] += sw.Elapsed.TotalMilliseconds; sw.Restart();
            // the heights at the corners of those squares
            int si0 = i0, si1 = i1 + 1, sj0 = j0, sj1 = j1 + 1, wide = si1 - si0 + 1, tall = sj1 - sj0 + 1;
            var hs = new float[tall, wide]; var low = new float[tall]; var top = new float[tall]; const float Open = float.NegativeInfinity;
            Parallel.For(sj0, sj1 + 1, j =>
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = si0; i <= si1; i++)
                {
                    bool open = any;
                    for (int cj = j - 1; cj <= j && open; cj++)
                        for (int ci = i - 1; ci <= i && open; ci++)
                        {
                            if (ci < bi || cj < bj || ci > bi + last || cj > bj + last) continue;      // (a square of the next tile: not this one's)
                            if (ci < m0 || ci > m1 || cj < n0 || cj > n1 || solid[cj - n0, ci - m0]) open = false;
                        }
                    float y = open ? Open : F.Get(Math.Min(i, F.W - 1), Math.Min(j, F.H - 1)); hs[j - sj0, i - si0] = y; if (open) continue; if (y < lo) lo = y; if (y > hi) hi = y;
                }
                low[j - sj0] = lo; top[j - sj0] = hi;
            });
            float least = float.MaxValue, most = float.MinValue; for (int k = 0; k < tall; k++) { if (low[k] < least) least = low[k]; if (top[k] > most) most = top[k]; }
            if (least > most) { least = 0; most = 1; }      // (nothing but holes)
            // (a tile reaches from well under its lowest ground to a little over its highest, so its heights are kept to a
            // few millimetres however high the hills round it; when the ground is raised or dug out of that, all of it is said again)
            bool whole = i0 == bi && j0 == bj && i1 == bi + last && j1 == bj + last;
            if (fresh || least < t.lo + 6f || most > t.lo + t.high - 0.5f)
            {
                if (!whole) { Solid(w, t, t.Rect); return; }
                t.lo = Mathf.Floor(least) - 14f; t.high = Mathf.Ceil(most) + 8f - t.lo; td.size = new Vector3(t.n * S, t.high, t.n * S); t.go.transform.position = new Vector3(F.X(bi), t.lo, F.Z(bj));
            }
            Parallel.For(0, tall, j => { for (int i = 0; i < wide; i++) hs[j, i] = hs[j, i] == Open ? 0f : (hs[j, i] - t.lo) / t.high; });
            td.SetHeightsDelayLOD(si0 - bi, sj0 - bj, hs);      // (nothing of it is drawn: no levels of detail to work out, only what is stood on)
            td.SyncHeightmap();
            TileMs[0] += sw.Elapsed.TotalMilliseconds;
        }

        // ------------------------------------------------------------------ the big land, coarse, all of it

        static Tile[] _far; static int _farN;
        /// <summary>The coarse tiles under the whole big land, made one after another.</summary>
        static IEnumerable<object> Hills(W w)
        {
            _fine.Clear(); _asked.Clear(); _far = null; if (w.Big == null) yield break;
            _farN = Mathf.CeilToInt((w.F.W - 1) / (float)(FarN * FarStep)); var far = new Tile[_farN * _farN]; float S = GroundField.S;
            for (int b = 0; b < _farN; b++) for (int a = 0; a < _farN; a++)
            {
                var t = far[b * _farN + a] = new Tile { i0 = a * FarN * FarStep, j0 = b * FarN * FarStep, n = FarN, step = FarStep }; float lo = float.MaxValue, hi = float.MinValue;
                for (int j = 0; j <= FarN; j++) for (int i = 0; i <= FarN; i++) { float y = w.F.Get(t.i0 + i * FarStep, t.j0 + j * FarStep); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                t.lo = Mathf.Floor(lo) - 14f; t.high = Mathf.Ceil(hi) + 8f - t.lo;
                t.td = new TerrainData { heightmapResolution = FarN + 1 }; t.td.enableHolesTextureCompression = false; t.td.size = new Vector3(FarN * FarStep * S, t.high, FarN * FarStep * S);
                t.go = new GameObject($"Ground hills {a} {b}"); t.go.transform.SetParent(w.root.transform, false); t.go.transform.position = new Vector3(w.F.X(t.i0), t.lo, w.F.Z(t.j0));
                FarSolid(w, t, new RectInt(0, 0, FarN, FarN)); t.go.AddComponent<TerrainCollider>().terrainData = t.td;
                yield return null;
            }
            _far = far;
        }
        /// <summary>Is this 8 m square of the coarse ground covered by a fine tile (the island's or a near one)?</summary>
        static bool Fine(W w, int ci, int cj)
        {
            int i = ci * FarStep, j = cj * FarStep; if (_fine.ContainsKey((i / FineN, j / FineN))) return true;
            return Islands(w, i, j);
        }
        /// <summary>Is this square under one of the island's own tiles (which reach a little past its rectangle)?</summary>
        static bool Islands(W w, int i, int j) { int tx = Mathf.CeilToInt((w.D.W - 1) / (float)TileN) * TileN, tz = Mathf.CeilToInt((w.D.H - 1) / (float)TileN) * TileN; return i >= w.Big.Di && j >= w.Big.Dj && i < w.Big.Di + tx && j < w.Big.Dj + tz; }
        /// <summary>A coarse tile over some of its squares: holes where fine ones are, heights elsewhere (and points with only
        /// holes round them at the bottom, as in Solid).</summary>
        static void FarSolid(W w, Tile t, RectInt r)
        {
            int ti = t.i0 / FarStep, tj = t.j0 / FarStep, i0 = Mathf.Max(0, r.xMin - 1), i1 = Mathf.Min(FarN - 1, r.xMax), j0 = Mathf.Max(0, r.yMin - 1), j1 = Mathf.Min(FarN - 1, r.yMax);
            var say = new bool[j1 - j0 + 1, i1 - i0 + 1]; for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) say[j - j0, i - i0] = !Fine(w, ti + i, tj + j);
            t.td.SetHolesDelayLOD(i0, j0, say); t.td.SyncTexture(TerrainData.HolesTextureName);
            bool At(int i, int j) => i >= 0 && j >= 0 && i < FarN && j < FarN && !Fine(w, ti + i, tj + j);
            var hs = new float[j1 - j0 + 2, i1 - i0 + 2];
            for (int j = j0; j <= j1 + 1; j++) for (int i = i0; i <= i1 + 1; i++) hs[j - j0, i - i0] = At(i, j) || At(i - 1, j) || At(i, j - 1) || At(i - 1, j - 1) ? (w.F.Get(t.i0 + i * FarStep, t.j0 + j * FarStep) - t.lo) / t.high : 0f;
            t.td.SetHeightsDelayLOD(i0, j0, hs); t.td.SyncHeightmap();
        }

        // ------------------------------------------------------------------ the big land, fine, where it is needed

        static readonly Dictionary<(int, int), Tile> _fine = new Dictionary<(int, int), Tile>();
        static readonly Dictionary<(int, int), Task> _asked = new Dictionary<(int, int), Task>();
        static readonly List<(Vector3 at, float reach, float till)> _need = new List<(Vector3, float, float)>();
        /// <summary>Somebody or something is on the ground here (or soon will be): the ground round it stands at the full half
        /// metre from now on, for a few seconds after the last time this was said. Costs next to nothing; say it every half
        /// second or so. (The player at this computer needn't be said.)</summary>
        public static void Need(Vector3 at, float reach = 24f) { if (HasBig && _need.Count < 512) _need.Add((at, reach, Time.unscaledTime + 2.5f)); }
        /// <summary>Everywhere out on the big land that somebody or something is on the ground just now, this computer's own player first.</summary>
        public static void Feet(List<Vector3> into)
        {
            var me = Together.Media.Radio.LocalPlayer(); if (me != null) { var p = me.transform.position; if (_hereAt > 0 && _hereGoing.sqrMagnitude > 64f) into.Add(p + _hereGoing * 0.6f); into.Add(p); } float now = Time.unscaledTime;
            foreach (var (at, _, till) in _need) { if (now > till) continue; bool new1 = true; foreach (var q in into) if ((q - at).sqrMagnitude < 9f) { new1 = false; break; } if (new1) into.Add(at); }
        }
        static Vector3 _hereGoing;
        /// <summary>Is the ground at a spot stood on at the full half metre now?</summary>
        public static bool Firm(Vector3 at)
        {
            var w = _w; if (w == null) return false; if (w.Big == null) return true; int i = w.F.I(at.x), j = w.F.J(at.z);
            return Islands(w, i, j) || !w.F.Covers(at.x, at.z) || _fine.ContainsKey((i / FineN, j / FineN));
        }
        /// <summary>The ground at a spot made firm at once (someone is put down there from far away: no falling through the difference).</summary>
        public static void FirmNow(Vector3 at) { Shrines.StandNow(at); if (Deep.There && Deep.StationAt(at + Vector3.up * 0.5f) != null) DeepRoad.Need(at, true); var w = _w; if (w == null || w.Big == null || Firm(at)) return; Put(w, (w.F.I(at.x) / FineN, w.F.J(at.z) / FineN)); Physics.SyncTransforms(); }

        static void Put(W w, (int a, int b) k)
        {
            if (_fine.ContainsKey(k)) return; var t = Stand(w, k.a * FineN, k.b * FineN, FineN); t.needed = Time.unscaledTime; _fine[k] = t; Beneath(w, k);
        }
        /// <summary>The coarse ground under a fine tile that came or went.</summary>
        static void Beneath(W w, (int a, int b) k)
        {
            if (_far == null) return; int per = FarN * FarStep / FineN, a = k.a / per, b = k.b / per; if (a >= _farN || b >= _farN) return; int n = FineN / FarStep;
            FarSolid(w, _far[b * _farN + a], new RectInt((k.a - a * per) * n, (k.b - b * per) * n, n, n));
        }
        static float _everyone;
        /// <summary>Everybody this computer moves about or sees moving, wherever they are: other players and companions, the people
        /// and animals of the town, pets out on an errand, wild ones, and whatever is rolling or falling.</summary>
        static void Everyone(W w)
        {
            if (Time.unscaledTime < _everyone) return; _everyone = Time.unscaledTime + 0.6f;
            void Say(Vector3 p) { if (!Islands(w, w.F.I(p.x), w.F.J(p.z)) && w.F.Covers(p.x, p.z)) Need(p); }
            var net = Together.Net.NetGame.Instance; if (net != null) foreach (var p in net.Others) if (p != null && p.gameObject.activeInHierarchy) Say(p.transform.position);
            foreach (var n in Together.Build.Npc.All) if (n != null && n.Present) Say(n.transform.position);
            foreach (var p in Together.Animals.Pets.Mine) if (p.body != null) Say(p.body.transform.position);
            foreach (var p in Together.Animals.Wildlife.Places()) Say(p);
            foreach (var b in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (!b.isKinematic && !b.IsSleeping()) Say(b.position);
        }
        static Vector3 _hereWas; static float _hereAt;
        static readonly List<(int, int)> _off = new List<(int, int)>();
        void Underfoot(W w)
        {
            if (w.Big == null || !w.solid) return; float now = Time.unscaledTime;
            Everyone(w);
            // whoever plays here: further ahead the faster they go
            var me = Together.Media.Radio.LocalPlayer(); (int, int)? under = null; bool one = false;
            if (me != null)
            {
                var p = me.transform.position; var v = now > _hereAt ? (p - _hereWas) / (now - _hereAt) : Vector3.zero; if (v.magnitude > 200f) v = Vector3.zero; _hereWas = p; _hereAt = now; _hereGoing = Vector3.Lerp(_hereGoing, v, 0.2f);
                Around(w, p, 40f, now, ref one, ref under); if (v.sqrMagnitude > 16f) { var ahead = p + v * 1.2f; Around(w, ahead, 24f, now, ref one, ref under); under = null; Around(w, p, 0f, now, ref one, ref under); }
                // (nothing firm right under somebody low over the ground: made this instant)
                if (under != null && p.y < w.F.At(p.x, p.z) + 12f) { Put(w, under.Value); one = true; }
            }
            for (int k = _need.Count - 1; k >= 0; k--) { var (at, reach, till) = _need[k]; (int, int)? u = null; Around(w, at, reach, now, ref one, ref u); if (now > till) { _need[k] = _need[_need.Count - 1]; _need.RemoveAt(_need.Count - 1); } }
            // the ones nobody has needed for a while: one let go a frame
            if (!one && _fine.Count > 0) { (int, int)? old = null; foreach (var kv in _fine) if (now - kv.Value.needed > 8f) { old = kv.Key; break; } if (old != null) { var t = _fine[old.Value]; _fine.Remove(old.Value); Beneath(w, old.Value); Down(t); } }
        }
        /// <summary>The fine tiles within a reach of a spot: kept, asked for, or (at most one a frame, when its page is ready) put up.</summary>
        void Around(W w, Vector3 p, float reach, float now, ref bool one, ref (int, int)? under)
        {
            float S = GroundField.S; int max = (w.F.W - 1) / FineN - 1, a0 = Mathf.FloorToInt((p.x - reach - w.F.X0) / S / FineN), a1 = Mathf.FloorToInt((p.x + reach - w.F.X0) / S / FineN), b0 = Mathf.FloorToInt((p.z - reach - w.F.Z0) / S / FineN), b1 = Mathf.FloorToInt((p.z + reach - w.F.Z0) / S / FineN);
            if (a1 < 0 || b1 < 0 || a0 > max || b0 > max) return; bool high = p.y > w.F.At(p.x, p.z) + 120f; if (high) return;      // (far up in the air: the coarse ground does)
            for (int b = Mathf.Max(0, b0); b <= Mathf.Min(max, b1); b++) for (int a = Mathf.Max(0, a0); a <= Mathf.Min(max, a1); a++)
            {
                if (_fine.TryGetValue((a, b), out var t)) { t.needed = now; continue; }
                if (Islands(w, a * FineN, b * FineN)) continue;
                bool here = p.x >= w.F.X(a * FineN) && p.x < w.F.X((a + 1) * FineN) && p.z >= w.F.Z(b * FineN) && p.z < w.F.Z((b + 1) * FineN); if (here) under = (a, b);
                if (!w.Big.Has(a * FineN, b * FineN))
                {
                    if (!_asked.TryGetValue((a, b), out var job) || job.IsCompleted) { int ia = a * FineN, jb = b * FineN; var big = w.Big; _asked[(a, b)] = Task.Run(() => { big.Around(ia, jb); }); if (_asked.Count > 256) foreach (var k in _asked.Where(q => q.Value.IsCompleted).Select(q => q.Key).ToList()) _asked.Remove(k); }
                    continue;
                }
                if (one) continue; one = true; if (here) under = null; Put(w, (a, b));
            }
        }
        /// <summary>For the tests: how much of the big land is firm now.</summary>
        public static string FirmShown() => $"{_fine.Count} fine tiles, {(_far == null ? 0 : _far.Length)} coarse ones, {(_w?.Big != null ? _w.Big.Kept : 0)} pages kept";
    }
}
