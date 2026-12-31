using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The ways over the chart. (Nothing of the game itself in here, so that it is tried by itself with the pilot on the real chart: Art/ships/sailtry, run.sh pilot.)</summary>
    public static partial class ShipChart
    {
        static int _n; static float _x0, _z0; static float[] _deep; static bool[] _sea; static byte[] _room;
        /// <summary>How much room there is round every square: so many squares to the nearest that a ship can't go over (16 at the most).</summary>
        static void Rooms(float[] deep)
        {
            int n = _n; var room = new byte[n * n]; var line = new Queue<int>(); for (int k = 0; k < room.Length; k++) if (_sea[k] && deep[k] > 7f) room[k] = 16; else { room[k] = 0; line.Enqueue(k); }
            while (line.Count > 0) { int k = line.Dequeue(), i = k % n, j = k / n, r = room[k] + 1; if (r >= 16) continue; for (int d = 0; d < 8; d++) { int a = i + Dx[d], b = j + Dz[d]; if (a < 0 || b < 0 || a >= n || b >= n) continue; int q = b * n + a; if (room[q] > r) { room[q] = (byte)r; line.Enqueue(q); } } } _room = room;
        }
        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        static int At(float x, float z) { int i = Mathf.FloorToInt((x - _x0) / Cell), j = Mathf.FloorToInt((z - _z0) / Cell); return i < 0 || j < 0 || i >= _n || j >= _n ? -1 : j * _n + i; }
        static Vector3 Mid(int k) => new Vector3(_x0 + (k % _n + 0.5f) * Cell, 0, _z0 + (k / _n + 0.5f) * Cell);

        /// <summary>Is it open sea hereabouts, this deep in the whole square of the chart? (No chart yet: the ground itself is asked.) Beyond the map all is deep.</summary>
        public static bool Open(float x, float z, float need) { if (!Ready || _deep.Length == 0) return Depth(x, z) > need; int k = At(x, z); return k < 0 || _sea[k] && _deep[k] > need; }
        /// <summary>The least depth in this square of the chart (no chart yet: at the spot).</summary>
        public static float Deep(float x, float z) { if (!Ready || _deep.Length == 0) return Depth(x, z); int k = At(x, z); return k < 0 ? 99 : _deep[k]; }
        /// <summary>The shallowest it gets within a square or so (quick: is there any need to look closer?).</summary>
        public static float Least(float x, float z)
        {
            if (!Ready || _deep.Length == 0) return -1; int i = Mathf.FloorToInt((x - _x0) / Cell), j = Mathf.FloorToInt((z - _z0) / Cell); float l = 99; for (int b = j - 1; b <= j + 1; b++) for (int a = i - 1; a <= i + 1; a++) if (a >= 0 && b >= 0 && a < _n && b < _n) l = Mathf.Min(l, _deep[b * _n + a]); return l;
        }
        /// <summary>Is a straight line clear, this deep all along?</summary>
        public static bool Clear(Vector3 a, Vector3 b, float need) { var d = b - a; d.y = 0; int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / 12f)); for (int i = 0; i <= n; i++) { var p = a + d * (i / (float)n); if (!Open(p.x, p.z, need)) return false; } return true; }

        /// <summary>A way over water at least this deep, the shortest, keeping well off the land where there is room (its corners; empty: there is none).</summary>
        public static Task<List<Vector3>> Way(Vector3 from, Vector3 to, float need) => Task.Run(() => Find(from, to, need));
        static int Near(Vector3 p, float need) { int k = At(p.x, p.z); if (k < 0) { k = At(Mathf.Clamp(p.x, _x0 + 1, _x0 + _n * Cell - 1), Mathf.Clamp(p.z, _z0 + 1, _z0 + _n * Cell - 1)); } if (_sea[k] && _deep[k] > need) return k; int i = k % _n, j = k / _n; for (int r = 1; r < 40; r++) { int best = -1; float bd = 1e9f; for (int b = -r; b <= r; b++) for (int a = -r; a <= r; a++) { if (Mathf.Abs(a) != r && Mathf.Abs(b) != r) continue; int x = i + a, z = j + b; if (x < 0 || z < 0 || x >= _n || z >= _n) continue; int q = z * _n + x; if (_sea[q] && _deep[q] > need && a * a + b * b < bd) { bd = a * a + b * b; best = q; } } if (best >= 0) return best; } return -1; }
        static List<Vector3> Find(Vector3 from, Vector3 to, float need)
        {
            var o = new List<Vector3>(); if (_deep.Length == 0) return o; int n = _n, s = Near(from, need), e = Near(to, need); if (s < 0 || e < 0) return o; var cost = new float[n * n]; var by = new int[n * n]; for (int k = 0; k < cost.Length; k++) { cost[k] = float.MaxValue; by[k] = -1; }
            var open = new Heap(); cost[s] = 0; open.Push(s, 0); int ex = e % n, ez = e / n; bool got = false;
            while (open.Count > 0)
            {
                int k = open.Pop(out float f); if (k == e) { got = true; break; } int i = k % n, j = k / n; if (f > cost[k] + Far(i - ex, j - ez) + 0.01f) continue;
                for (int d = 0; d < 8; d++)
                {
                    int a = i + Dx[d], b = j + Dz[d]; if (a < 1 || b < 1 || a >= n - 1 || b >= n - 1) continue; int q = b * n + a; if (!_sea[q] || _deep[q] <= need) continue; if (d > 3 && (!(_deep[j * n + a] > need) || !(_deep[b * n + i] > need))) continue;
                    int tight = 0; for (int y = 0; y < 8; y++) { int r = (b + Dz[y]) * n + a + Dx[y]; if (_deep[r] <= need + 1) tight++; } float c = cost[k] + (d > 3 ? 1.4142f : 1f) * (1 + 0.45f * tight + (_deep[q] < need + 5 ? 0.5f : 0)); if (c < cost[q] - 1e-4f) { cost[q] = c; by[q] = k; open.Push(q, c + Far(a - ex, b - ez)); }
                }
            }
            if (!got) return o; var l = new List<Vector3>(); for (int k = e; k >= 0; k = by[k]) l.Add(Mid(k)); l.Reverse();
            // (pulled straight wherever there is nothing in between, with room to spare if there is any)
            int at = 0; o.Add(l[0]); while (at < l.Count - 1) { int far = at + 1; for (int k = Mathf.Min(l.Count - 1, at + 220); k > at + 1; k--) if (Clear(l[at], l[k], need + 2f) && Roomy(l[at], l[k], need)) { far = k; break; } if (far == at + 1) for (int k = Mathf.Min(l.Count - 1, at + 12); k > at + 1; k--) if (Clear(l[at], l[k], need)) { far = k; break; } at = far; o.Add(l[at]); } return o;
        }
        // the ways an edge can go from a square: thirty-two directions
        static readonly int[] Ex = new int[32], Ez = new int[32];
        static ShipChart() { int[] x = { 1, 3, 2, 3, 1, 2, 1, 1 }, z = { 0, 1, 1, 2, 1, 3, 2, 3 }; for (int q = 0; q < 4; q++) for (int k = 0; k < 8; k++) { int a = x[k], b = z[k]; for (int t = 0; t < q; t++) (a, b) = (-b, a); Ex[q * 8 + k] = a; Ez[q * 8 + k] = b; } }
        /// <summary>A way under sail: its corners, and for each of its legs whether she is towed along it by her boats (tow[i]: from corner i - 1 to i).</summary>
        public sealed class Course { public List<Vector3> at = new List<Vector3>(); public List<bool> tow = new List<bool>(); internal void Add(Vector3 p, bool towed) { at.Add(p); tow.Add(towed); } }
        /// <summary>The way under sail with this wind: only legs she can sail, there and back across the wind where it is against her, going about only where there is room for it and as
        /// seldom as pays; and where it is too narrow for all that, behind her own boats. Its corners are where she has to turn. Beside the game, some tenths of a second.</summary>
        public static Task<Course> Sail(Vector3 from, Vector3 to, float need, Vector3 wind, float yaw, float speed, int fear = 0) { lock (Table) { var t = _queue.ContinueWith(_ => Boards(from, to, need, wind.x * wind.x + wind.z * wind.z < 1 ? yaw + 180 : Mathf.Atan2(-wind.x, -wind.z) * Mathf.Rad2Deg, yaw, speed, fear), System.Threading.CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default); _queue = t; return t; } }
        // (one after another is found, always in the same tables, and nobody waits for them meanwhile: nothing is left lying about for the game to clear away)
        static readonly object Table = new object(); static Task _queue = Task.CompletedTask; static float[] _cost; static int[] _by; static readonly Heap _open = new Heap();
        static float Bear(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        const int Wide = 4, Narrow = 2;      // (squares to the nearest shallows: to go about; to sail at all)
        static Course Boards(Vector3 from, Vector3 to, float need, float wind, float yaw, float speed, int fear)
        {
            var o = new Course(); if (_deep.Length == 0) return o; int n = _n, s = Near(from, need), e = Near(to, need); if (s < 0 || e < 0) return o; if (s == e) { o.Add(from, true); o.Add(to, true); return o; }
            // seconds for each direction under sail (0: not to be sailed) and in tow, and which side the wind is on
            var secs = new float[32]; var tows = new float[32]; var tack = new int[32]; var free = new float[32]; for (int d = 0; d < 32; d++) { float off = Mathf.DeltaAngle(wind, Mathf.Atan2(Ex[d], Ez[d]) * Mathf.Rad2Deg), l = Mathf.Sqrt(Ex[d] * Ex[d] + Ez[d] * Ez[d]) * Cell; tack[d] = off >= 0 ? 1 : 0; free[d] = Mathf.Abs(off); secs[d] = free[d] < PilotModel.Track ? 0 : l / PilotModel.Pace(free[d]); tows[d] = l / 1.7f; }
            const int S = 3; if (_cost == null || _cost.Length != n * n * S) { _cost = new float[n * n * S]; _by = new int[n * n * S]; } var cost = _cost; var by = _by; for (int k = 0; k < cost.Length; k++) { cost[k] = float.MaxValue; by[k] = -1; } int ex = e % n, ez = e / n, last = -1; const float Per = Cell / 9.2f; float Left(int a, int b) { a -= ex; b -= ez; return Mathf.Sqrt(a * a + b * b) * Per; }
            int sx = s % n, sz = s / n; float lx = ex - sx, lz = ez - sz, ll = Mathf.Max(1, Mathf.Sqrt(lx * lx + lz * lz)); lx /= ll; lz /= ll;
            var open = _open; open.Clear(); int now = Mathf.DeltaAngle(wind, yaw) >= 0 ? 1 : 0, first = s * S + now, second = s * S + 2; if (_room[s] >= Narrow) { cost[first] = speed < 2 && _room[s] < 6 ? 15 : 0; open.Push(first, cost[first]); } cost[second] = speed > 3 ? 25 : 8; open.Push(second, cost[second]);
            while (open.Count > 0)
            {
                int k = open.Pop(out float f), c = k / S, side = k % S, i = c % n, j = c / n; if (c == e) { last = k; break; } if (f > cost[k] + Left(i, j) + 0.01f) continue; int here = _room[c];
                for (int d = 0; d < 32; d++)
                {
                    int a = i + Ex[d], b = j + Ez[d]; if (a < 1 || b < 1 || a >= n - 1 || b >= n - 1) continue; int q = b * n + a; if (!_sea[q] || _deep[q] <= need) continue; int r = Mathf.Min(here, _room[q]), big = Mathf.Max(Mathf.Abs(Ex[d]), Mathf.Abs(Ez[d])); bool ok = true;
                    if (r < 4) for (int t = 1; t < big * 2 && ok; t++) { float u = i + 0.5f + Ex[d] * t / (big * 2f), v = j + 0.5f + Ez[d] * t / (big * 2f); int w = (int)v * n + (int)u; ok = _deep[w] > need; if (_room[w] < r) r = _room[w]; } if (!ok) continue;
                    if (r < 5) { float g = cost[k] + tows[d] * (r < 2 ? 1.3f : 1) + (side == 2 ? 0 : 20); int z = q * S + 2; if (g < cost[z] - 1e-3f) { cost[z] = g; by[z] = k; open.Push(z, g + Left(a, b)); } }
                    if (secs[d] > 0 && r >= Narrow)
                    {
                        if (side != 2 && tack[d] != side && here < Wide && free[d] < 120) continue; float aside = Mathf.Abs((a - sx) * lz - (b - sz) * lx) * Cell, g = cost[k] + secs[d] * (r < 3 ? 1.5f : r < 4 ? 1.15f : 1f) * (1 + 0.2f * Mathf.Min(1, aside / 1500) + 0.25f * Mathf.Min(1.5f, Left(a, b) / Per * Cell / (ll * Cell)) + (r < 7 ? 0.7f * fear : 0)); if (side == 2) g += 12; else if (tack[d] != side) g += free[d] > 120 ? 8 : 28;
                        if (k == first) { float by_ = Mathf.Abs(Mathf.DeltaAngle(yaw, wind + (tack[d] == 1 ? free[d] : -free[d]))); if (here < Wide && by_ > 60) continue; g += by_ * 0.15f + (tack[d] != side && speed < 2.6f ? 25 : 0); }
                        int z = q * S + tack[d]; if (g < cost[z] - 1e-3f) { cost[z] = g; by[z] = k; open.Push(z, g + Left(a, b)); }
                    }
                }
            }
            if (last < 0) return o; var ks = new List<int>(); for (int k = last; k >= 0; k = by[k]) ks.Add(k); ks.Reverse(); var p = new List<Vector3>(); foreach (int k in ks) p.Add(Mid(k / S)); p[0] = from; bool Tow(int k) => ks[k] % S == 2;
            // one board after another pulled straight, wherever the straight line can be sailed too (or towed)
            int at = 0; o.Add(p[0], Tow(Mathf.Min(1, p.Count - 1))); while (at < p.Count - 1)
            {
                int far = at + 1; bool tow = Tow(far); for (int k = Mathf.Min(p.Count - 1, at + (tow ? 60 : 300)); k > at + 1; k--)
                {
                    bool same = true; for (int m = at + 1; m <= k && same; m++) same = Tow(m) == tow; if (!same) continue; var dir = p[k] - p[at];
                    if (tow) { if (Clear(p[at], p[k], need)) { far = k; break; } continue; }
                    float off = Mathf.DeltaAngle(wind, Bear(dir)); if (Mathf.Abs(off) < PilotModel.Track - 1) continue; float sum = 0; for (int m = at; m < k; m++) { var q = p[m + 1] - p[m]; sum += q.magnitude / PilotModel.Pace(Mathf.DeltaAngle(wind, Bear(q))) + (m > at && ks[m] % S != ks[m + 1] % S ? 20 : 0); } if (dir.magnitude / PilotModel.Pace(off) > sum * 1.03f + 2) continue; if (Clear(p[at], p[k], need + 1) && Roomy(p[at], p[k], need)) { far = k; break; }
                } at = far; o.Add(p[at], tow);
            }
            return o;
        }
        internal static bool Roomy(Vector3 a, Vector3 b, float need) { var d = b - a; if (d.sqrMagnitude < 1) return true; var s = Vector3.Cross(Vector3.up, d.normalized) * 34f; return Clear(a + s, b + s, need) && Clear(a - s, b - s, need); }
        static float Far(int a, int b) { a = Math.Abs(a); b = Math.Abs(b); return Math.Max(a, b) + 0.4142f * Math.Min(a, b); }

        sealed class Heap
        {
            readonly List<(int k, float f)> _l = new List<(int, float)>(); public int Count => _l.Count; public void Clear() => _l.Clear();
            public void Push(int k, float f) { _l.Add((k, f)); int i = _l.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (_l[p].f <= _l[i].f) break; (_l[p], _l[i]) = (_l[i], _l[p]); i = p; } }
            public int Pop(out float f) { var t = _l[0]; f = t.f; int n = _l.Count - 1; _l[0] = _l[n]; _l.RemoveAt(n); int i = 0; while (true) { int a = i * 2 + 1; if (a >= n) break; if (a + 1 < n && _l[a + 1].f < _l[a].f) a++; if (_l[i].f <= _l[a].f) break; (_l[a], _l[i]) = (_l[i], _l[a]); i = a; } return t.k; }
        }
    }
}
