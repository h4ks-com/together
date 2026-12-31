using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Together.Build;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// The way on foot over the big land. The land is looked at in squares of eight metres: water too deep to wade, cliffs
    /// and the sea are shut, roads (and their bridges) are quickest, open country costs more the steeper it is. Where a way
    /// crosses the island it goes by the town's own map there (TownLand), so a companion, a pet and the line to a waypoint
    /// all go from a street in the city to a hilltop in the mountains by one way.
    /// </summary>
    public static class FarWays
    {
        const int M = BigLand.N - 1; const float C = BigLand.Cell;
        const byte Shut = 0, Open = 1, Road = 2, Isle = 3, Wade = 4, Steep = 5;      // (Steep: too steep to go up, but one can scramble down it)
        /// <summary>For checking: with this on nobody scrambles down steep ground (how it was before).</summary>
        public static bool NoScramble;
        static byte[] _go; static float[] _y; static Dictionary<int, Vector2> _via; static Task _making; static readonly object Lock = new object();

        /// <summary>For checking: how long the last way took to find (ms), and how many squares were looked at.</summary>
        public static float Took { get; private set; }
        public static int Looked { get; private set; }
        public static float MadeIn { get; private set; }

        /// <summary>The map of the land is made, on another thread, so that it is there when a way is first asked for.</summary>
        public static Task Warm() { lock (Lock) { if (_making == null && BigLand.There) _making = Task.Run(Make); return _making; } }

        static Vector2 Mid(int k) => new Vector2(BigLand.X0 + (k % M + 0.5f) * C, BigLand.Z0 + (k / M + 0.5f) * C);
        static int At(float x, float z) { int i = Mathf.FloorToInt((x - BigLand.X0) / C), j = Mathf.FloorToInt((z - BigLand.Z0) / C); return i < 0 || j < 0 || i >= M || j >= M ? -1 : j * M + i; }

        static void Make()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); BigLand.Warm(); var go = new byte[M * M]; var y = new float[M * M]; var via = new Dictionary<int, Vector2>();
            Parallel.For(0, M, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 2) }, j =>
            {
                for (int i = 0; i < M; i++)
                {
                    int k = j * M + i; float a = BigLand.Node(i, j), b = BigLand.Node(i + 1, j), c = BigLand.Node(i, j + 1), d = BigLand.Node(i + 1, j + 1), h = (a + b + c + d) / 4; y[k] = h; var m = Mid(k);
                    if (BigLand.Own(m.x, m.y) >= 0.5f) { go[k] = Isle; continue; }
                    float top = TownPlan.Sea; var lake = BigLand.LakeAt(m.x, m.y); if (lake != null) top = Mathf.Max(top, lake.y);
                    float gx = (b + d - a - c) / (2 * C), gz = (c + d - a - b) / (2 * C), g2 = gx * gx + gz * gz; if (g2 > 0.9f) { if (g2 < 4f && h > top + 0.2f) go[k] = Steep; continue; }      // (a cliff of over 63 degrees stays shut both ways)
                    go[k] = top - h > 0.9f ? Shut : top - h > 0.15f ? Wade : Open;
                }
            });
            // rivers shut what they run through, where they are too deep to wade
            foreach (var r in BigLand.Rivers) for (int s = 0; s + 1 < r.x.Length; s++)
            {
                float dx = r.x[s + 1] - r.x[s], dz = r.z[s + 1] - r.z[s], len = Mathf.Sqrt(dx * dx + dz * dz); int n = Mathf.Max(1, Mathf.CeilToInt(len / 2f)); var side = len > 0.01f ? new Vector2(-dz, dx) / len : Vector2.zero;
                for (int q = 0; q <= n; q++)
                {
                    float t = q / (float)n, half = Mathf.Lerp(r.half[s], r.half[s + 1], t), deep = Mathf.Lerp(r.deep[s], r.deep[s + 1], t); byte how = deep > 0.9f ? Shut : Wade;
                    for (float o = -half; ; o = Mathf.Min(o + 3f, half)) { int k = At(r.x[s] + dx * t + side.x * o, r.z[s] + dz * t + side.y * o); if (k >= 0 && go[k] != Isle && go[k] != Shut && go[k] != Steep) go[k] = how; if (o >= half) break; }
                }
            }
            // and roads open it, over their bridges too
            foreach (var r in BigLand.Roads) for (int s = 0; s + 1 < r.x.Length; s++)
            {
                float dx = r.x[s + 1] - r.x[s], dz = r.z[s + 1] - r.z[s]; int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(dx * dx + dz * dz) / 1f));
                for (int q = 0; q <= n; q++)
                {
                    var p = new Vector2(r.x[s] + dx * q / n, r.z[s] + dz * q / n); int k = At(p.x, p.y); if (k < 0 || go[k] == Isle) continue; go[k] = Road; y[k] = Mathf.Lerp(r.y[s], r.y[s + 1], q / (float)n);
                    if (!via.TryGetValue(k, out var had) || (p - Mid(k)).sqrMagnitude < (had - Mid(k)).sqrMagnitude) via[k] = p;
                }
            }
            // (and out along the ferries' piers)
            foreach (var l in SeaLines.All) foreach (var p in l.piers)
            {
                var e = p.head - p.foot; int n = Mathf.CeilToInt(e.magnitude); for (int q = -4; q <= n; q++) { var w = p.foot + e * q / Mathf.Max(1, n); int k = At(w.x, w.y); if (k < 0) continue; go[k] = Road; if (q >= 0) y[k] = TownPlan.Street; if (!via.TryGetValue(k, out var had) || (w - Mid(k)).sqrMagnitude < (had - Mid(k)).sqrMagnitude) via[k] = w; }
            }
            foreach (var (foot, head, ya, yb) in Together.Ships.IslesHarbor.Ways())
            {
                var e = head - foot; int n = Mathf.CeilToInt(e.magnitude), was = -1; for (int q = -4; q <= n; q++) { var w = foot + e * q / Mathf.Max(1, n); int k = At(w.x, w.y); if (k < 0) continue; if (was >= 0 && k % M != was % M && k / M != was / M) { int c = was / M * M + k % M; go[c] = Road; if (q >= 0) y[c] = yb; } was = k; go[k] = Road; if (q >= 0) y[k] = q > 9 ? yb : Mathf.Lerp(ya, yb, q / 9f); if (!via.TryGetValue(k, out var had) || (w - Mid(k)).sqrMagnitude < (had - Mid(k)).sqrMagnitude) via[k] = w; }
            }
            // which land each square is part of (an isle is one of its own: over the sea goes a ferry)
            var part = new int[M * M]; int lands = 0; var q0 = new int[M * M]; for (int s = 0; s < part.Length; s++) { if (part[s] != 0 || go[s] == Shut || go[s] == Steep) continue; lands++; int head = 0, tail = 0; q0[tail++] = s; part[s] = lands; while (head < tail) { int k = q0[head++], i = k % M, j = k / M; if (i > 0) Go(k - 1); if (i < M - 1) Go(k + 1); if (j > 0) Go(k - M); if (j < M - 1) Go(k + M); void Go(int e) { if (part[e] == 0 && go[e] != Shut && go[e] != Steep) { part[e] = lands; q0[tail++] = e; } } } }
            _part = part; _y = y; _via = via; _go = go; MadeIn = sw.ElapsedMilliseconds;
        }

        static int[] _part;
        /// <summary>The number of the land a spot is part of (world x, z): two spots with the same one have dry ground between them, or shallows. 0: open water.</summary>
        public static int Land(float x, float z)
        {
            if (!Ready()) return 0; int k = At(x, z); if (k < 0) return 0; if (_part[k] != 0) return _part[k]; for (int r = 1; r < 5; r++) for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) { int i = k % M + a, j = k / M + b; if (i >= 0 && j >= 0 && i < M && j < M && _part[j * M + i] != 0) return _part[j * M + i]; } return 0;
        }

        /// <summary>Good ground to go straight over: no water to speak of, no cliff, no bridge (map: a spot of the plan).</summary>
        public static bool Plain(TownLand isle, Vector2 map)
        {
            if (!Lie.Wild(map)) return isle.Plain(map); if (!Ready()) return false; int k = At(-map.x, -map.y); return k >= 0 && (_go[k] == Open || _go[k] == Road && BigLand.RiverOut(-map.x, -map.y) > 2f);
        }
        static bool Ready() { var w = Warm(); if (w == null) return false; w.Wait(); return _go != null; }

        [ThreadStatic] static float[] _cost; [ThreadStatic] static int[] _came;

        /// <summary>The way from one spot of the plan to another when either is on the big land: corners, or null if there is
        /// none. around: land the way keeps out of (see TownLand.Route).</summary>
        public static List<Vector2> Route(TownLand isle, Vector2 from, Vector2 to, PlanDoc.Rect4? around)
        {
            if (!Ready()) return null; var sw = System.Diagnostics.Stopwatch.StartNew(); var shut = new List<Vector3>();
            for (int go = 0; go < 4; go++)
            {
                var cells = Find(isle, new Vector2(-from.x, -from.y), new Vector2(-to.x, -to.y), around, shut); if (cells == null) break;
                var way = Corners(isle, cells, from, to, around, out var bad); if (way != null) { Took = sw.ElapsedMilliseconds; return way; }
                shut.Add(new Vector3(bad.x, bad.y, 24f));      // (the island's own map knows no way to that spot of its edge: over another)
            }
            Took = sw.ElapsedMilliseconds; return null;
        }

        static List<int> Find(TownLand isle, Vector2 a, Vector2 b, PlanDoc.Rect4? around, List<Vector3> not)
        {
            var go = _go; var y = _y; var r = around ?? default;
            bool Pass(int k)
            {
                byte g = go[k]; if (g == Shut) return false; if (g != Isle) return true; var m = Mid(k);
                if (around.HasValue && -m.x > r.x0 && -m.x < r.x1 && -m.y > r.y0 && -m.y < r.y1) return false;
                foreach (var n in not) if ((m.x - n.x) * (m.x - n.x) + (m.y - n.y) * (m.y - n.y) < n.z * n.z) return false;
                for (int q = 0; q < 4; q++) if (isle.Walkable(new Vector2(-m.x + ((q & 1) * 2 - 1) * 2f, -m.y + ((q >> 1) * 2 - 1) * 2f))) return true; return false;
            }
            int Near(Vector2 p, bool steep)
            {
                int i = Mathf.FloorToInt((p.x - BigLand.X0) / C), j = Mathf.FloorToInt((p.y - BigLand.Z0) / C);
                for (int o = 0; o < 7; o++) { int best = -1; float bd = 1e9f; for (int q = -o; q <= o; q++) for (int w = -o; w <= o; w++) { if (Mathf.Max(Mathf.Abs(q), Mathf.Abs(w)) != o) continue; int ii = i + q, jj = j + w; if (ii < 0 || jj < 0 || ii >= M || jj >= M || !Pass(jj * M + ii) || go[jj * M + ii] == Steep && !steep) continue; float d = (Mid(jj * M + ii) - p).sqrMagnitude; if (d < bd) { bd = d; best = jj * M + ii; } } if (best >= 0) return best; }
                return -1;
            }
            int s = Near(a, !NoScramble), g = Near(b, false); if (s < 0 || g < 0) return null; if (s == g) return new List<int> { s };
            var cost = _cost ??= new float[M * M]; var came = _came ??= new int[M * M]; Array.Fill(cost, float.MaxValue);
            var hf = new float[4096]; var hk = new int[4096]; int hn = 0;
            void Push(float f, int k) { if (hn == hf.Length) { Array.Resize(ref hf, hn * 2); Array.Resize(ref hk, hn * 2); } int c = hn++; while (c > 0) { int q = (c - 1) / 2; if (hf[q] <= f) break; hf[c] = hf[q]; hk[c] = hk[q]; c = q; } hf[c] = f; hk[c] = k; }
            int Pop() { int top = hk[0]; float f = hf[--hn]; int k = hk[hn], c = 0; while (true) { int l = c * 2 + 1; if (l >= hn) break; if (l + 1 < hn && hf[l + 1] < hf[l]) l++; if (f <= hf[l]) break; hf[c] = hf[l]; hk[c] = hk[l]; c = l; } hf[c] = f; hk[c] = k; return top; }
            int gi = g % M, gj = g / M; float H(int k) { int p = Mathf.Abs(k % M - gi), q = Mathf.Abs(k / M - gj); return (Mathf.Max(p, q) + 0.414f * Mathf.Min(p, q)) * C * 0.72f; }      // (a little eager: a cross-country way is found in a fraction of the looking)
            var done = new System.Collections.BitArray(M * M); cost[s] = 0; came[s] = s; Push(H(s), s); int looked = 0;
            while (hn > 0)
            {
                int k = Pop(); if (k == g) break; if (done[k]) continue; done[k] = true; looked++; int i = k % M, j = k / M; byte here = go[k];
                for (int q = -1; q <= 1; q++) for (int w = -1; w <= 1; w++)
                {
                    if (q == 0 && w == 0) continue; int ii = i + q, jj = j + w; if (ii < 0 || jj < 0 || ii >= M || jj >= M) continue; int n = jj * M + ii; if (done[n] || !Pass(n)) continue; byte there = go[n];
                    // down a steep slope one can scramble; up it there is no going
                    bool steep = there == Steep || here == Steep, down = !NoScramble && y[n] < y[k] - 0.05f; if (steep && !down) continue;
                    bool road = here == Road && there == Road; if (q != 0 && w != 0 && !road && (!Pass(j * M + ii) || !Pass(jj * M + i))) continue;
                    float len = (q != 0 && w != 0 ? 1.414f : 1f) * C, up = Mathf.Abs(y[n] - y[k]) / len; if (!road && here != Isle && there != Isle && up > 0.95f && !(down && up < 2f)) continue;
                    float by = road ? 0.55f : there == Isle ? 0.8f : there == Wade ? 2.6f : steep || up > 0.95f ? 4f : 1f; float c = cost[k] + len * by * (road ? 1f + up * 2f : there == Isle ? 1f : steep || up > 0.95f ? 1f + 2f * up : 1f + 9f * up * up);
                    if (c < cost[n]) { cost[n] = c; came[n] = k; Push(c + H(n), n); }
                }
            }
            Looked = looked; if (cost[g] == float.MaxValue) return null; var path = new List<int>(); for (int k = g; k != s; k = came[k]) path.Add(k); path.Add(s); path.Reverse(); return path;
        }

        static Vector2 Spot(int k) => _go[k] == Road && _via.TryGetValue(k, out var v) ? v : Mid(k);

        /// <summary>The squares of a way made into corners to walk by: along the middle of a road, straight over open ground, and on
        /// the island by its own map. Null: the island has no way to a spot of its edge the squares went over (bad).</summary>
        static List<Vector2> Corners(TownLand isle, List<int> cells, Vector2 from, Vector2 to, PlanDoc.Rect4? around, out Vector2 bad)
        {
            bad = default; var o = new List<Vector2> { from }; int n = cells.Count, at = 0; Vector2 Map(Vector2 w) => new Vector2(-w.x, -w.y);
            void Put(Vector2 p) { if ((o[o.Count - 1] - p).sqrMagnitude > 0.04f) o.Add(p); }
            while (at < n)
            {
                if (_go[cells[at]] == Isle)
                {
                    int end = at; while (end + 1 < n && _go[cells[end + 1]] == Isle) end++;
                    Vector2 a = at == 0 ? from : o[o.Count - 1], b = end == n - 1 ? to : Map(Mid(cells[end]));
                    if (end - at >= 2) { var r = isle.RouteHere(a, b, around); if (r == null) { bad = Mid(cells[at == 0 ? end : at]); return null; } foreach (var p in r) Put(p); if ((r[r.Count - 1] - b).magnitude > 14f) { bad = Mid(cells[at == 0 ? end : at]); return null; } }
                    else for (int k = at; k <= end; k++) if (k > 0) Put(Map(Mid(cells[k])));
                    at = end + 1; continue;
                }
                // as far on as can be gone straight
                var p0 = at == 0 ? Map2(from) : Spot(cells[at]); if (at > 0) Put(Map(p0)); int far = at + 1;
                for (int k = at + 2; k < n && k < at + 48 && _go[cells[k]] != Isle; k++) { if (Straight(p0, Spot(cells[k]), cells, at, k)) far = k; else if (k > far + 3) break; }
                at = far;
            }
            if ((o[o.Count - 1] - to).magnitude < 40f) Put(to); return o;
        }
        static Vector2 Map2(Vector2 m) => new Vector2(-m.x, -m.y);

        static bool Straight(Vector2 p, Vector2 q, List<int> cells, int a, int b)
        {
            bool road = true, any = false; for (int k = a; k <= b; k++) { if (_go[cells[k]] != Road) road = false; else any = true; } var d = q - p; float l = d.magnitude; if (l < 0.1f) return true; d /= l;
            if (road) { for (int k = a + 1; k < b; k++) { var m = Spot(cells[k]) - p; if (Mathf.Abs(m.x * d.y - m.y * d.x) > 0.8f) return false; } return true; }      // (within a step of the road's middle)
            if (any && b - a > 3) return false;
            for (float s = 0; s <= l; s += 3f) { var m = p + d * s; int k = At(m.x, m.y); if (k < 0 || _go[k] == Shut || _go[k] == Steep || _go[k] == Isle || _go[k] == Wade && _go[cells[a]] != Wade) return false; }
            // (not over a hill the way went round)
            float up = 0, was = _y[cells[a]]; for (float s = C; s <= l; s += C) { var m = p + d * s; float h = _y[At(m.x, m.y)]; up += Mathf.Abs(h - was); was = h; } float went = 0; for (int k = a + 1; k <= b; k++) went += Mathf.Abs(_y[cells[k]] - _y[cells[k - 1]]);
            return up < went * 1.25f + 1.5f;
        }
    }
}
