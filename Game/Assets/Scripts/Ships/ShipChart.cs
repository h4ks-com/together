using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using Together.Town;
using Together.World;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The sea as a pilot knows it: how deep it is everywhere, what stands in it (bridges, piers, the railway), and ways over deep water from one place to another
    /// round all the land. Worked out once, off the game's own thread.</summary>
    public static partial class ShipChart
    {
        public const float Cell = 32f; static int[] _out; static Task _job;
        /// <summary>It is drawn: ways can be asked for.</summary>
        public static bool Ready => _job != null && _job.IsCompleted && _deep != null;
        static float Sea => TownPlan.Sea;
        static TownLand _land;

        /// <summary>How deep the water is at a spot (below 0: dry land, that much over the sea). The ground alone, not what stands on it.</summary>
        public static float Depth(float x, float z)
        {
            var t = Town.Town.One; if (t != null && t.Land != null) return Sea - t.Land.At(new Vector2(-x, -z)); return BigLand.There ? Sea - BigLand.At(x, z) : 40f;
        }

        /// <summary>Asked for again and again till it is there.</summary>
        public static bool Draw()
        {
            if (_job != null) { if (_job.IsFaulted && _deep == null) { Debug.LogError("[Ships] the chart: " + _job.Exception.InnerException); _deep = new float[0]; } return Ready && _deep.Length > 0; }
            if (BigLand.There && !Town.Town.Ready) return false; var here = System.Diagnostics.Stopwatch.StartNew(); _land = Town.Town.One != null ? Town.Town.One.Land : null;
            var bars = new List<(Vector2 a, Vector2 b, float r)>(); var plan = Town.Town.One != null ? Town.Town.One.Plan : null;
            if (plan != null) { foreach (var b in plan.bridges) bars.Add((-b.a, -b.b, 14f)); foreach (var p in plan.props) if (p.afloat) bars.Add((-p.P, -p.P, 10f)); }
            foreach (var l in SeaLines.All) foreach (var p in l.piers) bars.Add((p.foot, p.head, 12f));
            foreach (var (foot, head, _, _) in IslesHarbor.Ways()) { var side = (head - foot).normalized * 9f; side = new Vector2(side.y, -side.x); bars.Add((foot, head, 4f)); bars.Add((head - side, head + side, 4f)); }
            foreach (var loop in Rail.Loops) { Vector2? was = null; for (float s = 0; s < loop.length; s += 12f) { var q = loop.At(s); var at = new Vector2(q.x, q.z); if (was.HasValue && loop.Ground(s) < Sea + 0.4f) bars.Add((was.Value, at, 10f)); was = at; } } bars.AddRange(World.Vistas.Bars());
            _x0 = BigLand.X0 - 1024f; _z0 = BigLand.Z0 - 1024f; _n = Mathf.CeilToInt((BigLand.Size + 2048f) / Cell); BigLand.Warm(); _job = Task.Run(() => Make(bars)); Debug.Log($"[Ships] the chart is begun: {here.Elapsed.TotalMilliseconds:0.0} ms of the game's own time, the rest beside it"); return false;
        }

        static void Make(List<(Vector2 a, Vector2 b, float r)> bars)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); int n = _n; var deep = new float[n * n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 2 }, j => { for (int i = 0; i < n; i++) { float least = 99; for (int b = 0; b < 4; b++) for (int a = 0; a < 4; a++) { float x = _x0 + (i + (a + 0.5f) / 4f) * Cell, z = _z0 + (j + (b + 0.5f) / 4f) * Cell, h = _land != null ? _land.At(new Vector2(-x, -z)) : BigLand.At(x, z); least = Mathf.Min(least, Sea - h); } deep[j * n + i] = least; } });
            foreach (var (a, b, r) in bars) { int k = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 10f)); for (int q = 0; q <= k; q++) { var p = Vector2.Lerp(a, b, q / (float)k); for (int s = 0; s < 5; s++) { var o = p + (s == 0 ? Vector2.zero : new Vector2(s < 3 ? r : -r, s % 2 == 0 ? r : -r)); int c = At(o.x, o.y); if (c >= 0) deep[c] = Mathf.Min(deep[c], -1f); } } }
            // the open sea: all the water that hangs together with the edge of the map (a ship can go there); and from everywhere else the way out to it
            var sea = new bool[n * n]; var line = new Queue<int>(); void Try(int k) { if (!sea[k] && deep[k] > 5f) { sea[k] = true; line.Enqueue(k); } }
            for (int i = 0; i < n; i++) { Try(i); Try((n - 1) * n + i); Try(i * n); Try(i * n + n - 1); }
            while (line.Count > 0) { int k = line.Dequeue(), i = k % n, j = k / n; if (i > 0) Try(k - 1); if (i < n - 1) Try(k + 1); if (j > 0) Try(k - n); if (j < n - 1) Try(k + n); }
            var way = new int[n * n]; for (int k = 0; k < way.Length; k++) { way[k] = sea[k] && deep[k] > 7f ? k : -1; if (way[k] >= 0) line.Enqueue(k); }
            while (line.Count > 0) { int k = line.Dequeue(), i = k % n, j = k / n; for (int d = 0; d < 8; d++) { int a = i + Dx[d], b = j + Dz[d]; if (a < 0 || b < 0 || a >= n || b >= n) continue; int q = b * n + a; if (way[q] < 0) { way[q] = way[k]; line.Enqueue(q); } } }
            _sea = sea; _out = way; Rooms(deep); _deep = deep; Debug.Log($"[Ships] the chart of the sea in {clock.ElapsedMilliseconds} ms beside the game, {n} by {n}");
        }
        /// <summary>The nearest open deep water to a spot over land (for a ship in the air that must come down).</summary>
        public static Vector3 Out(Vector3 p) { if (!Ready || _deep.Length == 0) return p; int k = At(p.x, p.z); if (k < 0 || _out[k] < 0) return p; return _out[k] == k ? p : Mid(_out[k]); }
    }
}
