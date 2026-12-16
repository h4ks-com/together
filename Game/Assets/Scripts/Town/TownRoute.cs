using System;
using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// One way round: every metre of it in the world, and the timetable on it. Where each vehicle is comes out of the
    /// room's clock alone, so everybody sees the same tram at the same corner without a word being sent.
    /// </summary>
    public class TownRoute
    {
        public string id, kind, name;
        public readonly List<(string name, float s)> stops = new List<(string, float)>();
        public float length, speed, pull, wait; Vector3[] _p; float _step; float[] _d, _ride; double _period;
        public double Period => _period;

        void Lay(List<Vector3> pts)
        {
            // even steps of about a metre
            float total = 0; for (int i = 0; i < pts.Count; i++) total += (pts[(i + 1) % pts.Count] - pts[i]).magnitude;
            int n = Mathf.Max(8, Mathf.RoundToInt(total)); _step = total / n; length = total; _p = new Vector3[n]; int k = 0; float at = 0, seg = (pts[1] - pts[0]).magnitude;
            for (int i = 0; i < n; i++) { float s = i * _step; while (s > at + seg && k < pts.Count - 1) { at += seg; k++; seg = (pts[(k + 1) % pts.Count] - pts[k]).magnitude; } _p[i] = Vector3.Lerp(pts[k], pts[(k + 1) % pts.Count], seg < 1e-5f ? 0 : (s - at) / seg); }
        }
        public Vector3 At(float s) { s = Mathf.Repeat(s, length) / _step; int i = Mathf.FloorToInt(s); return Vector3.Lerp(_p[i % _p.Length], _p[(i + 1) % _p.Length], s - i); }
        public float Near(Vector3 w) { float b = 1e9f; int at = 0; for (int i = 0; i < _p.Length; i++) { float d = (_p[i] - w).sqrMagnitude; if (d < b) { b = d; at = i; } } return at * _step; }

        void Times()
        {
            stops.Sort((a, b) => a.s.CompareTo(b.s)); int n = stops.Count; _d = new float[n]; _ride = new float[n]; _period = 0;
            for (int i = 0; i < n; i++)
            {
                float d = stops[(i + 1) % n].s - stops[i].s; if (d <= 0) d += length; _d[i] = d;
                float up = speed * speed / pull; _ride[i] = d < up ? 2 * Mathf.Sqrt(d / pull) : 2 * speed / pull + (d - up) / speed; _period += wait + _ride[i];
            }
        }
        /// <summary>Where the timetable has it at a time: how far round; the stop it stands at (or -1), the next stop, and how long till it leaves or gets there.</summary>
        public float S(double t, out int at, out int next, out float left)
        {
            t %= _period; if (t < 0) t += _period;
            for (int i = 0; ; i = (i + 1) % stops.Count)
            {
                next = (i + 1) % stops.Count;
                if (t < wait) { at = i; left = wait - (float)t; return stops[i].s; }
                t -= wait; if (t >= _ride[i]) { t -= _ride[i]; if (i == stops.Count - 1) { at = 0; left = wait; next = 1 % stops.Count; return stops[0].s; } continue; }
                at = -1; left = _ride[i] - (float)t; return stops[i].s + Gone(i, (float)t);
            }
        }
        float Gone(int i, float t)
        {
            float d = _d[i], T = _ride[i], up = Mathf.Min(speed / pull, T / 2);
            if (t < up) return pull * t * t / 2; if (t > T - up) return d - pull * (T - t) * (T - t) / 2; return pull * up * up / 2 + pull * up * (t - up);
        }
        /// <summary>When (in its round) it comes to a stop.</summary>
        public double Arrives(int stop) { double t = 0; for (int i = 0; i < stop; i++) t += wait + _ride[i]; return t; }
        /// <summary>When (in its round) the timetable has it here.</summary>
        public double When(float s)
        {
            s = Mathf.Repeat(s, length); double t = 0;
            for (int i = 0; i < stops.Count; i++)
            {
                t += wait; float x = s - stops[i].s; if (x < 0) x += length;
                if (x <= _d[i] + 1e-3f) { float lo = 0, hi = _ride[i]; for (int k = 0; k < 30; k++) { float m = (lo + hi) / 2; if (Gone(i, m) < x) lo = m; else hi = m; } return t + lo; }
                t += _ride[i];
            }
            return 0;
        }
        public int NextStop(float s) { s = Mathf.Repeat(s, length); int b = 0; float bd = 1e9f; for (int i = 0; i < stops.Count; i++) { float d = Mathf.Repeat(stops[i].s - s, length); if (d > 1f && d < bd) { bd = d; b = i; } } return b; }
        public int StopHere(float s, float within) { for (int i = 0; i < stops.Count; i++) { float d = Mathf.Repeat(stops[i].s - s, length); if (Mathf.Min(d, length - d) < within) return i; } return -1; }

        // ------------------------------------------------------------------ the island's

        public const float RailTop = 0.05f;
        public static TownRoute Make(TownPlan plan, TownLand land, TownPlan.Line l)
        {
            var r = new TownRoute { id = l.id, kind = l.kind, name = l.name }; var pts = new List<Vector3>();
            if (l.kind == "cable")
            {
                r.speed = l.id == "cable" ? 4f : 6f; r.pull = 0.7f; r.wait = 14f; Vector2 a = l.pts[0], b = l.pts[1], d = (b - a).normalized, o = new Vector2(d.y, -d.x); float len = (b - a).magnitude;
                var rope = Rope(plan, land, l);
                void Bend(Vector2 c, Vector2 outwards, float y, int from, int to) { for (int k = from; k <= to; k++) { float t = k / 12f * Mathf.PI; var p = c + (o * Mathf.Cos(t) * (outwards == d ? 1 : -1) + outwards * Mathf.Sin(t)) * RopeSide; pts.Add(PlanDoc.World(p.x, p.y, y)); } }
                // out along one rope, round the far wheel, back along the other, round the near one
                Bend(a, -d, rope(0), 6, 12); float n = Mathf.Ceil(len / 2); for (int i = 1; i < n; i++) { float s = len * i / n; var p = a + d * s + o * RopeSide; pts.Add(PlanDoc.World(p.x, p.y, rope(s))); }
                int mid = pts.Count + 6; Bend(b, d, rope(len), 0, 12); for (int i = (int)n - 1; i > 0; i--) { float s = len * i / n; var p = a + d * s - o * RopeSide; pts.Add(PlanDoc.World(p.x, p.y, rope(s))); }
                Bend(a, -d, rope(0), 0, 5); float at = 0; for (int i = 1; i <= mid; i++) at += (pts[i] - pts[i - 1]).magnitude;
                r.Lay(pts); r.stops.Add((l.id == "cable" ? "the old town station" : "the hilltop", 0)); r.stops.Add((l.id == "cable" ? "the hilltop" : "the beach station", at)); r.Times(); return r;
            }
            float all = 0; for (int i = 0; i < l.pts.Count; i++) all += (l.pts[(i + 1) % l.pts.Count] - l.pts[i]).magnitude; int m = Mathf.RoundToInt(all);
            bool tram = l.kind == "tram"; var hi = new float[m]; var flat = new Vector2[m];
            for (int i = 0; i < m; i++)
            {
                float s = all * i / m; flat[i] = TownPlan.At(l, s, out _);
                for (int k = 0; k < l.quays.Count; k++) { float ds = Mathf.Abs(Mathf.DeltaAngle(s * 360 / all, l.stops[k].s * 360 / all)) * all / 360; float w = Mathf.SmoothStep(0, 1, 1 - Mathf.Max(0, ds - 3) / l.quays[k].len); flat[i] += l.quays[k].side * l.quays[k].off * w; }
                hi[i] = tram ? land.At(flat[i]) + RailTop : TownPlan.Sea;
            }
            for (int i = 0; i < m; i++) { float y = 0; for (int k = -5; k <= 5; k++) y += hi[((i + k) % m + m) % m]; pts.Add(PlanDoc.World(flat[i].x, flat[i].y, y / 11)); }
            r.Lay(pts); (r.speed, r.pull, r.wait) = tram ? (7f, 0.8f, 16f) : l.id == "ferry" ? (5.5f, 0.45f, 22f) : (2.6f, 0.35f, 18f);
            foreach (var (n, s) in l.stops) { var p = TownPlan.At(l, s, out _); for (int k = 0; k < l.stops.Count; k++) if (l.stops[k].name == n && k < l.quays.Count) p += l.quays[k].side * l.quays[k].off; r.stops.Add((n, r.Near(PlanDoc.World(p.x, p.y, TownPlan.Sea)))); }
            r.Times(); return r;
        }

        public const float RopeSide = 1.8f, RopeAtStation = 4.15f, RopeAtPylon = 12.02f;
        /// <summary>The rope's height along a cable car line, hanging a little between what holds it up.</summary>
        public static Func<float, float> Rope(TownPlan plan, TownLand land, TownPlan.Line l)
        {
            Vector2 a = l.pts[0], b = l.pts[1], d = (b - a).normalized; float len = (b - a).magnitude; var up = new List<(float s, float y)> { (0, land.At(a) + RopeAtStation), (5, land.At(a) + RopeAtStation) };
            foreach (var (p, _, id) in plan.pylons) if (id == l.id) up.Add((Vector2.Dot(p - a, d), land.At(p) + RopeAtPylon));
            up.Add((len - 5, land.At(b) + RopeAtStation)); up.Add((len, land.At(b) + RopeAtStation));
            return s => { int i = 0; while (i < up.Count - 2 && s > up[i + 1].s) i++; var (s0, y0) = up[i]; var (s1, y1) = up[i + 1]; float t = Mathf.Clamp01((s - s0) / Mathf.Max(0.01f, s1 - s0)), span = s1 - s0; return Mathf.Lerp(y0, y1, t) - 4 * t * (1 - t) * (span < 12 ? 0 : span * span * 0.00012f + span * 0.004f); };
        }
    }
}
