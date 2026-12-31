using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The railway as it was drawn (Art/world/rail_loop.py, Resources/World/railway.json): two circles of double track, one round the
    /// land's coast and one round the city's island, each a closed line of points ten meters apart with the height of its rails and of
    /// the ground under it, their stations, and the great station where the two run side by side. Everything here is in the world's
    /// own measure; a place on a circle is so many meters round it from its first point.
    /// </summary>
    public static class Rail
    {
        /// <summary>From the middle of the two tracks to the middle of either; the rails' gauge; how far under the rails' tops the bed's top
        /// (the ballast's shoulders) and the ground it is built on lie; a platform's height over the rails and its edge from a track's middle.</summary>
        public const float Apart = 2.1f, Gauge = 1.435f, Bed = 0.17f, Made = 0.62f, HalfBed = 4.4f, HalfMade = 5.0f, Platform = 1.25f, Edge = 1.55f;

        public sealed class Stop { public string name; public float s; public bool great; }
        public sealed class Loop
        {
            public string id, name; public Vector3[] p; public float[] ground; public float length, step; public readonly List<Stop> stops = new List<Stop>(); public float great;
            Vector3 P(int i) { int n = p.Length; return p[((i % n) + n) % n]; }
            /// <summary>The middle of the two tracks, at the height of the rails' tops: a smooth line through the drawn points.</summary>
            public Vector3 At(float s)
            {
                float u = Mathf.Repeat(s, length) / step; int i = Mathf.FloorToInt(u); float t = u - i; Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                return 0.5f * ((2f * b) + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
            }
            /// <summary>The way it runs there (rising or falling with it).</summary>
            public Vector3 Dir(float s) => (At(s + 0.5f) - At(s - 0.5f)).normalized;
            /// <summary>The ground under it as it was when the line was drawn (the sea where it crosses water).</summary>
            public float Ground(float s) { float u = Mathf.Repeat(s, length) / step; int i = Mathf.FloorToInt(u), n = p.Length; return Mathf.Lerp(ground[i % n], ground[(i + 1) % n], u - i); }
            /// <summary>The place on it nearest a spot, and how far off (level) that is.</summary>
            public float Near(Vector3 w, out float off)
            {
                int b = 0; float bd = 1e18f; for (int i = 0; i < p.Length; i++) { float dx = p[i].x - w.x, dz = p[i].z - w.z, d = dx * dx + dz * dz; if (d < bd) { bd = d; b = i; } }
                float best = b * step; bd = 1e18f; for (float s = (b - 1) * step; s <= (b + 1) * step; s += 0.5f) { var q = At(s); float dx = q.x - w.x, dz = q.z - w.z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } }
                off = Mathf.Sqrt(bd); return Mathf.Repeat(best, length);
            }
        }

        public static Loop[] Loops = new Loop[0];
        /// <summary>The trails from the country stations into their villages (from the station; the world's x and z).</summary>
        /// <summary>Where a road of the town crosses it on the level, for people on foot (RailCross.cs): the road's name, and how far round.</summary>
        public static (string name, float s)[] Crossings = new (string, float)[0];
        /// <summary>One more of them (the town's own promenade finds out for itself where it meets the line).</summary>
        public static void Cross(string name, float s) { foreach (var c in Crossings) if (c.name == name) return; var l = new List<(string, float)>(Crossings) { (name, s) }; Crossings = l.ToArray(); }
        public static (string name, Vector2[] way)[] Paths = new (string, Vector2[])[0];
        /// <summary>The great station: its middle (on the island circle's line, at the rails' height), the way its lines run, and on which
        /// side of that way (+1: to the left of it) the land's pair of tracks lies.</summary>
        public static Vector3 Great, Toward, GreatDir = Vector3.forward; public static float GreatLeft = 1, Pair = 17.3f; public static bool Go;

        /// <summary>Read once, on the game's own thread.</summary>
        public static void Load()
        {
            if (Go || Loops.Length > 0) return; var t = Resources.Load<TextAsset>("World/railway"); if (t == null) return;
            try
            {
                var j = JObject.Parse(t.text); var g = j["great"]; Pair = (float?)j["pair"] ?? 17.3f; var all = new List<Loop>();
                Great = new Vector3((float)g["x"], (float)g["y"], (float)g["z"]); GreatDir = new Vector3((float)g["dx"], 0, (float)g["dz"]).normalized; Toward = g["toward"] != null ? new Vector3((float)g["toward"][0], Great.y, (float)g["toward"][1]) : Great;
                foreach (var l in j["loops"])
                {
                    var pts = (JArray)l["pts"]; int n = pts.Count; var o = new Loop { id = (string)l["id"], name = (string)l["name"], p = new Vector3[n], ground = new float[n] };
                    for (int i = 0; i < n; i++) { var q = pts[i]; o.p[i] = new Vector3((float)q[0], (float)q[2], (float)q[1]); o.ground[i] = (float)q[3]; }
                    float len = 0; for (int i = 0; i < n; i++) len += (o.p[(i + 1) % n] - o.p[i]).magnitude; o.length = len; o.step = len / n; o.great = (int)l["great"] * o.step;
                    foreach (var s in l["stations"]) o.stops.Add(new Stop { name = (string)s[1], s = (int)s[0] * o.step, great = (int)s[0] == (int)l["great"] });
                    all.Add(o);
                }
                Loops = all.ToArray(); var paths = new List<(string, Vector2[])>(); foreach (var w in j["paths"] ?? new JArray()) { var ps = (JArray)w["way"]; var a = new Vector2[ps.Count]; for (int i = 0; i < a.Length; i++) a[i] = new Vector2((float)ps[i][0], (float)ps[i][1]); paths.Add(((string)w["name"], a)); } Paths = paths.ToArray(); { var cs = new List<(string, float)>(); foreach (var c in j["crossings"] ?? new JArray()) cs.Add(((string)c["name"], (float)c["s"] * Loops[0].step)); Crossings = cs.ToArray(); }
                // (the file says on which side of the land's pair the island lies, along the normal (-dz, dx); here: is the land's pair to the left of the way the lines run?)
                var left = Vector3.Cross(GreatDir, Vector3.up); var land = Of("land"); if (land != null) GreatLeft = Vector3.Dot(land.At(land.great) - Great, left) > 0 ? 1 : -1;
                Go = Loops.Length > 0;
                // what its stations stand on, beside the line: the country stations' houses, and all of the great station with its hall and forecourt
                var yards = new List<(Vector2, Vector2, float, float, float, float)>();
                foreach (var l in Loops) foreach (var s in l.stops) { if (s.great && Loops.Length > 1) continue; var c = l.At(s.s); var d = l.Dir(s.s); var f = -new Vector2(d.x, d.z).normalized; /* (the house stands on the land's side) */ yards.Add((new Vector2(c.x, c.z), f, -12f, 22f, 0f, 27f)); }
                { var f = new Vector2(GreatDir.x, GreatDir.z) * (GreatLeft > 0 ? -1 : 1); if (Loops.Length > 1) { yards.Add((new Vector2(Great.x, Great.z), f, -112f, 112f, -88f, 34f)); yards.Add((new Vector2(Great.x, Great.z), f, -470f, 470f, -9f, 9f)); } else { /* (one circle: the great station and its two lobbies, and the underground's one track either way beside the line) */ float side = Vector3.Dot(Toward - Great, Vector3.Cross(Vector3.up, new Vector3(f.x, 0, f.y))) > 0 ? 1 : -1; void Yard(float along, float from, float to) => yards.Add((new Vector2(Great.x, Great.z), f, -along, along, Mathf.Min(side * from, side * to), Mathf.Max(side * from, side * to))); Yard(116f, -17f, 34f); Yard(66f, 0f, 98f); Yard(26f, -36f, 0f); Yard(312f, 6f, 20f); } }
                _yards = yards.ToArray(); Near(0, 0, 1); Mark = 2166136261; foreach (char ch in t.text) Mark = (Mark ^ ch) * 16777619; RailTrack.Arches(); Shaped();      // (the grid of its points, made here: houses are thought out on another thread)
            }
            catch (System.Exception e) { Debug.LogError("[Rail] the railway's drawing could not be read: " + e.Message); }
            Resources.UnloadAsset(t);
        }
        /// <summary>The ground as it is drawn and stood on, anywhere: the island's own where it is the island's, else the big land.</summary>
        public static float GroundAt(float x, float z) { var t = Together.Town.Town.One; var l = t != null ? t.Land : null; return l != null ? l.At(new Vector2(-x, -z)) : BigLand.At(x, z); }
        // ------------------------------------------------------------------ the ground it lies on

        /// <summary>What the land's stamp takes in of the line (Ground's kept levels go by it).</summary>
        public static uint Mark { get; private set; }
        const float Reach = 46f, SlopeUp = 0.8f, SlopeDown = 0.5f, Room = 5.7f, Sq = 16f; const int SqN = 1024;
        struct Bit { public Vector2 a, b; public float ya, yb, ha, hb; public bool over; }      // (over: on arches; land that stands higher than the rails there is cut away, and nothing is filled up)
        static Bit[] _bits; static int[] _bitFrom, _bitList; static (Vector2 c, Vector2 f, float a0, float a1, float b0, float b1, float y)[] _flats;
        /// <summary>Where the ground is made to fit the line: every ten meters of it that isn't on arches, wider at a station, and the level places its
        /// houses stand on. Kept by squares of sixteen meters.</summary>
        static void Shaped()
        {
            var bits = new List<Bit>(); var flats = new List<(Vector2, Vector2, float, float, float, float, float)>();
            for (int l = 0; l < Loops.Length; l++)
            {
                var lp = Loops[l]; int n = lp.p.Length; float Half(int i, out float low) { low = Made; float best = Room; foreach (var st in lp.stops) { float d = Mathf.Abs(Mathf.Repeat(i * lp.step - st.s + lp.length / 2, lp.length) - lp.length / 2); if (d < (st.great ? 111f : RailTrack.StationHalf)) { low = RailTrack.Podium + 0.06f; best = st.great ? 12.5f : 11f; } } return best; }
                for (int i = 0; i < n; i++)
                {
                    bool over = RailTrack.OnArches(l, (i + 0.5f) * lp.step); int k = (i + 1) % n; var a = lp.p[i]; var b = lp.p[k]; float ha = Half(i, out float la), hb = Half(k, out float lb);
                    bits.Add(new Bit { a = new Vector2(a.x, a.z), b = new Vector2(b.x, b.z), ya = a.y - la, yb = b.y - lb, ha = ha, hb = hb, over = over });
                }
                foreach (var st in lp.stops) { if (st.great) continue; var c = lp.At(st.s); var d = lp.Dir(st.s); flats.Add((new Vector2(c.x, c.z), -new Vector2(d.x, d.z).normalized, -12f, 22f, 0f, 24.5f, c.y - RailTrack.Podium - 0.06f)); }
            }
            _flats = flats.ToArray(); var count = new int[SqN * SqN + 1]; var arr = bits.ToArray();
            void Over(in Bit s, System.Action<int> each)
            {
                float m = Reach + 12f; int i0 = Mathf.Clamp((int)((Mathf.Min(s.a.x, s.b.x) - m - BigLand.X0) / Sq), 0, SqN - 1), i1 = Mathf.Clamp((int)((Mathf.Max(s.a.x, s.b.x) + m - BigLand.X0) / Sq), 0, SqN - 1), j0 = Mathf.Clamp((int)((Mathf.Min(s.a.y, s.b.y) - m - BigLand.Z0) / Sq), 0, SqN - 1), j1 = Mathf.Clamp((int)((Mathf.Max(s.a.y, s.b.y) + m - BigLand.Z0) / Sq), 0, SqN - 1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) each(j * SqN + i);
            }
            foreach (var s in arr) Over(s, q => count[q + 1]++); for (int k = 0; k < SqN * SqN; k++) count[k + 1] += count[k]; var at = (int[])count.Clone(); var list = new int[count[SqN * SqN]];
            for (int k = 0; k < arr.Length; k++) { int n = k; Over(arr[k], q => list[at[q]++] = n); }
            _bitList = list; _bitFrom = count; _bits = arr;
        }
        /// <summary>The ground beside the line fits it: level under it a hand below its ballast, cut back into a hill beside it, sloping down from it where the
        /// land lies lower. It is the land itself that is shaped, with what grows on it. Nothing is filled up in water (there it stands on walls or arches). Any thread.</summary>
        public static float Level(float x, float z, float y)
        {
            var bits = _bits; if (bits == null) return y; int bi = (int)((x - BigLand.X0) / Sq), bj = (int)((z - BigLand.Z0) / Sq); if (x < BigLand.X0 || z < BigLand.Z0 || bi >= SqN || bj >= SqN) return y;
            int q = bj * SqN + bi, k0 = _bitFrom[q], k1 = _bitFrom[q + 1]; if (k0 == k1) return y; float was = y, best = 1e9f, f = 0; bool span = false;
            for (int k = k0; k < k1; k++)
            {
                ref var s = ref bits[_bitList[k]]; float ex = s.b.x - s.a.x, ez = s.b.y - s.a.y, t = Mathf.Clamp01(((x - s.a.x) * ex + (z - s.a.y) * ez) / Mathf.Max(1e-4f, ex * ex + ez * ez)), dx = x - s.a.x - ex * t, dz = z - s.a.y - ez * t, o = Mathf.Sqrt(dx * dx + dz * dz) - (s.ha + (s.hb - s.ha) * t);
                if (o < best) { best = o; f = s.ya + (s.yb - s.ya) * t; span = s.over; }
            }
            if (!span || y > f) y = Fit(y, was, f, best); foreach (var (c, d, a0, a1, b0, b1, h) in _flats) { float dx = x - c.x, dz = z - c.y; if (dx * dx + dz * dz > 80f * 80f) continue; float a = dx * d.x + dz * d.y, b = dx * d.y - dz * d.x, oa = Mathf.Max(a0 - a, a - a1), ob = Mathf.Max(b0 - b, b - b1), o = oa > 0 && ob > 0 ? Mathf.Sqrt(oa * oa + ob * ob) : Mathf.Max(oa, ob); y = Fit(y, was, h, o); }
            return y;
        }
        static float Fit(float y, float was, float f, float o)
        {
            if (o >= Reach) return y; o = Mathf.Max(0, o); float hi = f + o * SlopeUp, lo = f - o * SlopeDown; if (y > hi) { float far = Mathf.Clamp01((Reach - o) / 8f); return Mathf.Lerp(y, hi, far * far * (3 - 2 * far)); }
            if (y < lo) { float dry = Mathf.Clamp01((was - (BigLand.Sea - 0.6f)) / 0.7f); return Mathf.Lerp(y, lo, dry * dry * (3 - 2 * dry)); } return y;
        }

        static bool _settled;
        /// <summary>Once, when the ground stands: does it fit the line everywhere, as it was made to? (Said in the log.)</summary>
        public static void Settle()
        {
            if (_settled || !Go) return; _settled = true;
            for (int l = 0; l < Loops.Length; l++)
            {
                var lp = Loops[l]; float most = -1e9f, low = 0; int mi = 0, li = 0, over = 0; for (int i = 0; i < lp.p.Length; i++) { var p = lp.p[i]; float o = GroundAt(p.x, p.z) - p.y; if (o > most) { most = o; mi = i; } if (o > -0.4f) over++; if (!RailTrack.OnArches(l, i * lp.step) && !RailTrack.AtStation(lp, i * lp.step, 0) && o < low) { low = o; li = i; } }
                Debug.Log($"[Rail] {lp.name}: the ground under it comes no nearer the rails' tops than {-most:0.00} m (at {lp.p[mi].x:0}, {lp.p[mi].z:0}), too near at {over} of {lp.p.Length} places; off the arches it is nowhere further under them than {-low:0.0} m (at {lp.p[li].x:0}, {lp.p[li].z:0})");
            }
        }
        public static Loop Of(string id) { foreach (var l in Loops) if (l.id == id) return l; return null; }

        /// <summary>How near a spot is to either circle's middle line (level; far off: a big number). For what must keep off the line.</summary>
        public static float Off(float x, float z)
        {
            float best = 1e9f; foreach (var l in Loops) { var p = l.p; for (int i = 0; i < p.Length; i++) { float dx = p[i].x - x, dz = p[i].z - z, d = dx * dx + dz * dz; if (d < best) best = d; } }
            return best > 1e8f ? 1e9f : Mathf.Sqrt(best);
        }
        /// <summary>The same, quickly and for many spots: within r meters of a line (a grid of the lines' points is kept).</summary>
        public static bool Near(float x, float z, float r)
        {
            if (!Go) return false;
            foreach (var (c, f, a0, a1, b0, b1) in _yards) { float dx0 = x - c.x, dz0 = z - c.y, a = dx0 * f.x + dz0 * f.y, b = dx0 * f.y - dz0 * f.x; if (a > a0 - r && a < a1 + r && b > b0 - r && b < b1 + r) return true; }
            if (_cells == null) { var c = new Dictionary<long, List<Vector3>>(); foreach (var l in Loops) foreach (var q in l.p) { long k = Key(q.x, q.z); if (!c.TryGetValue(k, out var li)) c[k] = li = new List<Vector3>(); li.Add(q); } _cells = c; }
            int cx = Mathf.FloorToInt(x / 64f), cz = Mathf.FloorToInt(z / 64f); float rr = (r + 6f) * (r + 6f);
            for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (_cells.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + k), out var li)) foreach (var q in li) { float dx = q.x - x, dz = q.z - z; if (dx * dx + dz * dz < rr) return true; }
            return false;
        }
        /// <summary>Is that spot, on ground of that height, on the bed of a line: where a train passes over it or beside it? (Not under its arches, not on the hill over a tunnel.)</summary>
        public static bool OnBed(float x, float y, float z, float half = 3.1f)
        {
            if (!Go || !Near(x, z, half)) return false; float hh = half * half;
            foreach (var (c, f, a0, a1, b0, b1) in _yards) { float dx0 = x - c.x, dz0 = z - c.y, a = dx0 * f.x + dz0 * f.y, b = dx0 * f.y - dz0 * f.x; if (a > a0 && a < a1 && b > b0 && b < b1) return true; }
            int cx = Mathf.FloorToInt(x / 64f), cz = Mathf.FloorToInt(z / 64f); float best = 1e9f; Vector3 q0 = default;
            for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (_cells.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + k), out var li)) foreach (var q in li) { float dx = q.x - x, dz = q.z - z, d = dx * dx + dz * dz; if (d < best) { best = d; q0 = q; } }
            if (best > 900f) return false;
            // (between that point and whichever of its neighbors is nearer)
            float off = best, h = q0.y; for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (_cells.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + k), out var li)) foreach (var q in li)
            {
                float ex = q.x - q0.x, ez = q.z - q0.z, len = ex * ex + ez * ez; if (len < 0.01f || len > 256f) continue; float t = Mathf.Clamp01(((x - q0.x) * ex + (z - q0.z) * ez) / len), dx = x - q0.x - ex * t, dz = z - q0.z - ez * t, d = dx * dx + dz * dz; if (d < off) { off = d; h = Mathf.Lerp(q0.y, q.y, t); }
            }
            return off < hh && y > h - 3.2f && y < h + 5f;
        }
        /// <summary>Middle, the way its line runs, and from where to where along that and to the right of it.</summary>
        static (Vector2 c, Vector2 f, float a0, float a1, float b0, float b1)[] _yards = new (Vector2, Vector2, float, float, float, float)[0];
        static Dictionary<long, List<Vector3>> _cells; static long Key(float x, float z) => ((long)Mathf.FloorToInt(x / 64f) << 32) ^ (uint)Mathf.FloorToInt(z / 64f);
    }
}
