using System;
using System.Collections.Generic;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>What runs between the houses of a lake town: picket fences and rails, walls of field stones, the quay and its jetties,
    /// a stair to the water, lines of flags over the market. Written in the town's own measures (east, north, how high over the water),
    /// a square of the town at a time (TownYards sets them out).</summary>
    public sealed partial class ShoreHouse
    {
        /// <summary>One length of something, between two places (east, north, height over the water).</summary>
        public struct Run { public byte what; public Vector3 a, b; public float w, at; public int seed; public Vector2 na, nb; public Vector3 Mid => (a + b) / 2; public const byte Picket = 0, Rail = 1, Wall = 2, Jetty = 3, Quay = 4, Steps = 5, Flags = 6, Wire = 7, Pole = 8; }

        /// <summary>Every length of them in a town (away from the game's own thread).</summary>
        public static List<Run> Runs(TownLay l)
        {
            var o = new List<Run>(); float H(float x, float y) => BigLand.At(l.at.x + x, l.at.y + y) - l.water; int no = 0;
            foreach (var f in l.fences)
            {
                no++; var p = Soft(f.pts); byte what = f.kind == "picket" ? Run.Picket : f.kind == "rail" ? Run.Rail : Run.Wall; float gap = what == Run.Picket ? 1.75f : what == Run.Rail ? 2.1f : 1.5f, len = 0; for (int i = 1; i < p.Count; i++) len += (p[i] - p[i - 1]).magnitude; if (len < 0.8f) continue;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / gap)), at = 0; float gone = 0; Vector3 Spot(float s) { while (at + 2 < p.Count && gone + (p[at + 1] - p[at]).magnitude < s) { gone += (p[at + 1] - p[at]).magnitude; at++; } float e = (p[at + 1] - p[at]).magnitude; var q = Vector2.Lerp(p[at], p[at + 1], e < 1e-4f ? 0 : (s - gone) / e); return new Vector3(q.x, q.y, H(q.x, q.y)); }
                var s = new Vector3[n + 1]; for (int i = 0; i <= n; i++) s[i] = Spot(len * i / n);
                for (int i = 1; i <= n; i++) o.Add(new Run { what = what, a = s[i - 1], b = s[i], w = i == n ? 1 : 0, at = len * (i - 1) / n, seed = no * 101 + i, na = Miter(i > 1 ? s[i - 2] : s[i - 1], s[i - 1], s[i]), nb = Miter(s[i - 1], s[i], i < n ? s[i + 1] : s[i]) });
            }
            foreach (var j in l.jetties) { no++; o.Add(new Run { what = Run.Jetty, a = new Vector3(j.a.x, j.a.y, 0.95f), b = new Vector3(j.b.x, j.b.y, 0.95f), w = j.w, seed = no }); }
            foreach (var s in l.steps) { no++; o.Add(new Run { what = Run.Steps, a = s.a, b = s.b, w = s.w, seed = no }); }
            for (int i = 0; i < l.flags.Length; i++) { var s = l.flags[i]; no++; o.Add(new Run { what = Run.Flags, a = s.a, b = s.b, w = s.w, seed = no, na = new Vector2(l.feet[i].x, 0), nb = new Vector2(l.feet[i].y, 0) }); }
            foreach (var w in l.wires) { no++; o.Add(new Run { what = Run.Wire, a = w.a, b = w.b, w = w.sag, at = w.thick, seed = no }); }
            foreach (var p in l.poles) { no++; o.Add(new Run { what = Run.Pole, a = p.at, b = p.hold, w = p.tall, at = p.kind, seed = no, na = new Vector2(p.yaw, 0) }); }
            foreach (var q in l.quays)
            {
                float high = q.high - l.water; int n = q.pts.Length, c = 0; Vector2 mid = Vector2.zero; foreach (var v in q.pts) mid += v / n; for (int i = 0; i < n; i++)
                {
                    Vector2 a = q.pts[i] - l.at, b = q.pts[(i + 1) % n] - l.at, d = (b - a).normalized, u = new Vector2(d.y, -d.x); int k = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 1.6f)); if (TownLay.Inside(q.pts, (a.x + b.x) / 2 + l.at.x + u.x, (a.y + b.y) / 2 + l.at.y + u.y) > 0) u = -u;
                    for (int j = 0; j < k; j++) { Vector2 p = Vector2.Lerp(a, b, j / (float)k), e = Vector2.Lerp(a, b, (j + 1f) / k), m = (p + e) / 2 + u * 1.6f; if (H(m.x, m.y) > 0.75f) continue; if (Vector2.Dot(new Vector2((e - p).y, -(e - p).x), u) < 0) (p, e) = (e, p); o.Add(new Run { what = Run.Quay, a = new Vector3(p.x, p.y, high), b = new Vector3(e.x, e.y, high), w = 0.7f, seed = c++ }); }
                }
            }
            return o;
        }
        /// <summary>Which way the side of a run goes at a joint, so that two lengths meet there in one edge and leave no slit on the outside of a bend.</summary>
        static Vector2 Miter(Vector3 a, Vector3 m, Vector3 b)
        {
            Vector2 d = new Vector2(m.x - a.x, m.y - a.y).normalized, e = new Vector2(b.x - m.x, b.y - m.y).normalized; if (d == Vector2.zero) d = e; if (e == Vector2.zero) e = d;
            var s = new Vector2(d.y + e.y, -d.x - e.x); float l = s.magnitude; if (l < 0.3f) return new Vector2(d.y, -d.x); s /= l; return s / Mathf.Max(0.5f, s.x * d.y - s.y * d.x);
        }
        /// <summary>A line drawn soft: no corner is a kink.</summary>
        static List<Vector2> Soft(Vector2[] p) { var l = new List<Vector2>(p); for (int k = 0; k < 2 && l.Count > 2; k++) { var q = new List<Vector2> { l[0] }; for (int i = 0; i + 1 < l.Count; i++) { if (i > 0) q.Add(Vector2.Lerp(l[i], l[i + 1], 0.25f)); if (i + 2 < l.Count) q.Add(Vector2.Lerp(l[i], l[i + 1], 0.75f)); } q.Add(l[l.Count - 1]); l = q; } return l; }

        /// <summary>Some of them as one shape, about a middle. solid: only what one bumps into.</summary>
        public static Mason Yard(IEnumerable<Run> runs, Vector2 mid, int det, bool solid)
        {
            var m = new Mason(); var h = new ShoreHouse(new TownPlan.Building { style = TownPlan.Style.shore, kind = "yard", l = 6, t = 6, seed = 5 }, det, null, m); var o = new Vector3(mid.x, mid.y, 0);
            foreach (var q in runs) { h.Home(); var r = new Dice(q.seed * 7 + 3); Vector3 a = q.a - o, b = q.b - o; switch (q.what) { case Run.Picket: h.Pickets(a, b, q, r); break; case Run.Rail: h.Rails(a, b, q, r); break; case Run.Wall: h.Fieldwall(a, b, q, r); break; case Run.Jetty: h.Jetty(a, b, q.w, r); break; case Run.Quay: h.Quaywall(a, b, q.seed, r); break; case Run.Steps: h.Stair(a, b, q.w, r); break; case Run.Flags: if (!solid && det > 0) { h.Flagline(a, b, q.w); if (q.na.x > -90) h.Flagpole(a, q.na.x - o.z, b); if (q.nb.x > -90) h.Flagpole(b, q.nb.x - o.z, a); } break; case Run.Wire: if (!solid && det > 1) h.Wire(a, b, q.w, q.at); break; case Run.Pole: h.Pole(a, b, q.w, q.na.x, (int)q.at, r, solid); break; } }
            return m;
        }
        static Vector3 P(Vector3 v) => P(v.x, v.y, v.z);
        /// <summary>A block standing at a place (its foot's middle), turned.</summary>
        void Block(Vector3 c, float l, float w, float h, float yaw, in Stuff s, float e, int sides = Mason.All | Mason.Bk) { var was = m.Here; float a = yaw * Mathf.Deg2Rad; m.Onto(P(c), P(Mathf.Cos(a), Mathf.Sin(a), 0), Upw); m.Box(-l / 2, l / 2, 0, h, -w / 2, w / 2, s, det == 3 ? e : 0, sides); m.Here = was; }
        static float Yaw(Vector3 a, Vector3 b) => Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;

        static readonly Stuff[] Pickets_ = { S("F4EFE4", Stuff.Wood), S("DCC8A2", Stuff.Wood), S("EDE6D8", Stuff.Wood), S("B7C9C0", Stuff.Wood), S("D9CDB8", Stuff.Wood) };
        void Pickets(Vector3 a, Vector3 b, in Run q, Dice r)
        {
            var s = Pickets_[q.seed / 101 % Pickets_.Length]; var d = b - a; float len = new Vector2(d.x, d.y).magnitude; if (len < 0.1f) return; const float h = 0.88f; var up = Vector3.forward; void Post(Vector3 p) { Beam(P(p - up * 0.35f), P(p + new Vector3(r.R(-0.02f, 0.02f), r.R(-0.02f, 0.02f), h + 0.10f)), 0.095f, 0.095f, s, 0.012f); if (det == 3) Block(p + up * (h + 0.10f), 0.125f, 0.125f, 0.025f, Yaw(a, b), s, 0.008f); }
            Post(a); if (q.w > 0) Post(b); foreach (float z in new[] { 0.24f, 0.64f }) Beam(P(a + up * z), P(b + up * z), 0.035f, 0.07f, s, 0.008f);
            var n = new Vector3(d.y, -d.x, 0).normalized; int k = Mathf.Max(2, Mathf.RoundToInt(len / 0.165f)); var was = m.Here; for (int i = 0; i < k; i++)
            {
                var p = Vector3.Lerp(a, b, (i + 0.5f) / k) + up * 0.06f - n * 0.03f; float hh = h * r.R(0.93f, 1.03f) - 0.06f, w = 0.042f; m.Onto(P(p), P(new Vector3(d.x, d.y, 0).normalized), Upw);
                if (det == 3) m.Plate(new[] { new Vector2(-w, 0), new Vector2(-w, hh - 0.055f), new Vector2(0, hh), new Vector2(w, hh - 0.055f), new Vector2(w, 0) }, -0.011f, 0.011f, s, -1, true);
                else { m.Quad(new Vector3(-w, 0, 0), new Vector3(-w, hh, 0), new Vector3(w, hh, 0), new Vector3(w, 0, 0), Vector3.forward, s); m.Quad(new Vector3(-w, 0, -0.01f), new Vector3(-w, hh, -0.01f), new Vector3(w, hh, -0.01f), new Vector3(w, 0, -0.01f), Vector3.back, s); }
                m.Here = was;
            }
        }
        void Rails(Vector3 a, Vector3 b, in Run q, Dice r)
        {
            var up = Vector3.forward; var s = Ship.As(Stuff.Wood); void Post(Vector3 p) => Beam(P(p - up * 0.4f), P(p + new Vector3(r.R(-0.04f, 0.04f), r.R(-0.04f, 0.04f), 1.04f + r.R(-0.04f, 0.06f))), 0.12f, 0.11f, s, 0.02f); Post(a); if (q.w > 0) Post(b); var d = (b - a).normalized;
            foreach (float z in new[] { 0.40f, 0.80f }) { Vector3 x = a - d * 0.12f + up * (z + r.R(-0.04f, 0.04f)), y = b + d * 0.12f + up * (z + r.R(-0.04f, 0.04f)); Rib(0.042f, s, P(x), P(Vector3.Lerp(x, y, 0.35f) + up * r.R(-0.03f, 0.03f)), P(Vector3.Lerp(x, y, 0.7f) + up * r.R(-0.03f, 0.03f)), P(y)); }
        }
        void Fieldwall(Vector3 a, Vector3 b, in Run q, Dice r)
        {
            var d = b - a; d.z = 0; float len = d.magnitude; if (len < 0.1f) return; d /= len; var n = new Vector3(d.y, -d.x, 0); var up = Vector3.forward; const float h = 0.74f, lo = 0.27f, hi = 0.19f; Vector3 x = a, y = b, nx = new Vector3(q.na.x, q.na.y, 0), ny = new Vector3(q.nb.x, q.nb.y, 0);
            for (int e = -1; e <= 1; e += 2) { var to = P(n * e); float u0 = q.at, u1 = q.at + len, z0 = a.z, z1 = b.z; m.Quad(P(x + nx * (e * lo) - up * 0.45f), P(x + nx * (e * hi) + up * h), P(y + ny * (e * hi) + up * h), P(y + ny * (e * lo) - up * 0.45f), to, to, to, to, new Vector2(u0, z0 - 0.45f), new Vector2(u0, z0 + h), new Vector2(u1, z1 + h), new Vector2(u1, z1 - 0.45f), Fields); }
            if (det < 2) { m.Free(P(x - nx * hi + up * h), P(x + nx * hi + up * h), P(y + ny * hi + up * h), P(y - ny * hi + up * h), Upw, Fields); if (q.w > 0 || q.seed % 101 == 1) foreach (var (v, k) in new[] { (x, -1f), (y, 1f) }) m.Free(P(v - n * lo - up * 0.45f), P(v - n * hi + up * h), P(v + n * hi + up * h), P(v + n * lo - up * 0.45f), P(d * k), Fields); }
            if (det == 0) return; float s = 0; float yaw = Yaw(a, b); if (det == 1) { Block(Vector3.Lerp(a, b, 0.5f) + up * (h - 0.01f), len, 0.42f, 0.15f, yaw, Fields, 0); return; }
            while (s < len - 0.05f) { float l = Mathf.Min(r.R(0.20f, 0.36f), len - s), w = r.R(0.36f, 0.47f), t = r.R(0.12f, 0.20f); Block(Vector3.Lerp(a, b, (s + l / 2) / len) + up * (h - 0.03f) + n * r.R(-0.02f, 0.02f), l - 0.018f, w, t, yaw + r.R(-7, 7), r.P(0.5f) ? Fields.Dark(r.R(0.9f, 1f)) : Slab, 0.035f); s += l; }
            for (int e = -1; e <= 1; e += 2) if (q.w > 0 && e > 0 || q.seed % 101 == 1 && e < 0) { var c = e > 0 ? b : a; for (int k = 0; k < 3; k++) Block(c + up * (-0.2f + k * 0.32f), 0.46f - k * 0.05f, 0.58f - k * 0.05f, 0.31f, yaw + r.R(-5, 5), k % 2 == 0 ? Slab : Fields, 0.04f); }
        }
        void Jetty(Vector3 a, Vector3 b, float w, Dice r)
        {
            var d = b - a; float len = d.magnitude; d /= len; var n = new Vector3(-d.y, d.x, 0); var up = Vector3.forward; float yaw = Yaw(a, b), z = a.z; var post = Ship.As(Stuff.Wood);
            if (det < 2) Block((a + b) / 2 - up * 0.10f, len, w, 0.10f, yaw, Ship, 0); else { int k = Mathf.RoundToInt(len / 0.24f); for (int i = 0; i < k; i++) { var c = a + d * ((i + 0.5f) * len / k) + n * (0.05f * Mathf.Sin(i * 0.23f)); Block(c - up * (0.065f + r.R(-0.008f, 0.010f)), len / k - 0.018f, w + r.R(-0.08f, 0.10f), 0.062f, yaw + r.R(-1.2f, 1.2f), i % 7 == 3 ? Plank : i % 3 == 0 ? Ship.Dark(0.94f) : Ship, 0.010f); } }
            for (int e = -1; e <= 1; e += 2) Beam(P(a + n * (e * w * 0.38f) - up * 0.15f), P(b + n * (e * w * 0.38f) - up * 0.15f), 0.13f, 0.16f, Oak);
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 2.5f)); for (int i = 0; i <= posts; i++) for (int e = -1; e <= 1; e += 2) { var c = a + d * Mathf.Min(len - 0.12f, len * i / posts + 0.1f) + n * (e * (w * 0.5f + 0.02f)); float t = i == posts ? 0.85f : (i + (e > 0 ? 1 : 0)) % 3 == 0 ? r.R(0.55f, 0.8f) : r.R(0.02f, 0.10f); m.Bar(P(c - up * (z + 3.4f)), P(c + up * t), 0.10f, det == 3 ? 10 : det == 2 ? 7 : 5, post, true); if (det == 3 && t > 0.4f) for (int k = 0; k < 3; k++) Ringed(c + up * (t - 0.28f + k * 0.035f), 0.108f, 0.014f); }
            for (int i = 0; i <= posts; i++) { var c = a + d * Mathf.Min(len - 0.12f, len * i / posts + 0.1f); Beam(P(c - n * (w * 0.5f) - up * 0.26f), P(c + n * (w * 0.5f) - up * 0.26f), 0.12f, 0.12f, Oak); }
            // a ladder at its end, and a coil of rope
            if (det < 2) return; var f = b + d * 0.06f; for (int e = -1; e <= 1; e += 2) Beam(P(f + n * (e * 0.22f) - up * 2.1f), P(f + n * (e * 0.22f) + up * 0.55f), 0.06f, 0.05f, post); for (int i = 0; i < 9; i++) m.Bar(P(f - n * 0.22f + up * (-1.95f + i * 0.28f)), P(f + n * 0.22f + up * (-1.95f + i * 0.28f)), 0.018f, 5, Pale); if (det == 3) for (int k = 0; k < 4; k++) Ringed(b - d * 0.8f + n * (w * 0.26f) + up * (0.012f + k * 0.03f), 0.20f - 0.018f * k, 0.018f);
        }
        static readonly Stuff Hemp = S("D8C39A", Stuff.Cloth);
        void Ringed(Vector3 c, float r, float t) { var l = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float a = i / 14f * 6.2832f; l.Add(P(c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0))); } m.Bar(l, t, 5, Hemp, false); }
        void Quaywall(Vector3 a, Vector3 b, int no, Dice r)
        {
            var d = (b - a).normalized; var n = new Vector3(d.y, -d.x, 0); var up = Vector3.forward; float len = (b - a).magnitude, yaw = Yaw(a, b); Vector3 A = a + n * 0.12f, B = b + n * 0.12f; const float lean = 0.10f; m.Free(P(A + n * lean - up * (a.z + 3.6f)), P(A - up * 0.16f), P(B - up * 0.16f), P(B + n * lean - up * (a.z + 3.6f)), P(n), Fields);
            var c = (a + b) / 2 - n * 0.16f; if (det < 2) Block(c - up * 0.20f, len, 0.72f, 0.225f, yaw, Slab, 0); else { int k = r.P(0.4f) ? 1 : 2; for (int i = 0; i < k; i++) { float l = len / k; Block(a + d * (l * (i + 0.5f)) - n * (0.16f + r.R(-0.02f, 0.02f)) - up * 0.20f, l - 0.02f, 0.72f + r.R(-0.05f, 0.05f), 0.225f + r.R(-0.008f, 0.012f), yaw + r.R(-0.6f, 0.6f), r.P(0.3f) ? Slab.Dark(0.94f) : Slab, 0.025f); } }
            if (det == 0) return; if (no % 3 == 1) Beam(P(c + n * 0.42f - up * (a.z + 0.9f)), P(c + n * 0.36f + up * 0.02f), 0.17f, 0.15f, Ship.As(Stuff.Wood), 0.02f);
            if (no % 5 == 2) { m.Turned(P(c + up * 0.02f - n * 0.12f), Mason.Cut(0.15f, 0, 0.15f, 0.06f, 0.10f, 0.12f, 0.095f, 0.38f, 0.16f, 0.46f, 0.17f, 0.52f, 0.10f, 0.58f, 0, 0.60f), det == 3 ? 16 : 8, Iron); if (det == 3) for (int k = 0; k < 3; k++) Ringed(c + up * (0.17f + k * 0.034f) - n * 0.12f, 0.115f, 0.016f); }
            if (no % 4 == 3 && det > 1) { var l = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float t = i / 14f * 6.2832f; l.Add(P(c + n * (0.36f + 0.03f) + d * (Mathf.Sin(t) * 0.11f) + up * (-0.42f - 0.11f + Mathf.Cos(t) * 0.11f))); } m.Bar(l, 0.014f, 5, Iron, false); }
        }
        void Stair(Vector3 a, Vector3 b, float w, Dice r)
        {
            if (a.z < b.z) (a, b) = (b, a); int n = Mathf.Max(2, Mathf.CeilToInt((a.z - b.z) / 0.17f)); var d = b - a; d.z = 0; float len = d.magnitude, yaw = Yaw(a, b); for (int i = 0; i < n; i++) { float z = Mathf.Lerp(a.z, b.z, i / (float)n), t = (i + 0.5f) / n; Block(new Vector3(a.x + d.x * t, a.y + d.y * t, z - 0.9f), len / n + 0.05f, w + r.R(-0.07f, 0.07f), 0.9f, yaw + r.R(-0.6f, 0.6f), i % 3 == 1 ? Slab.Dark(0.95f) : Slab, 0.022f); }
        }
        static readonly Stuff[] Flags = { S("DB6A58", Stuff.Cloth), S("F3D483", Stuff.Cloth), S("8FBAD2", Stuff.Cloth), S("F7EFDD", Stuff.Cloth), S("A5C294", Stuff.Cloth) };
        /// <summary>A pole where a line of flags has no wall to be tied to: leaning a little away from the pull, a ring for the rope, a gilt ball on top.</summary>
        void Flagpole(Vector3 top, float foot, Vector3 other)
        {
            var away = top - other; away.z = 0; away = away.normalized * 0.16f; Vector3 f = new Vector3(top.x, top.y, foot - 0.4f) + away * -1f, e = top + away * 0.12f + Vector3.forward * 0.42f; var l = new List<Vector3>(); for (int i = 0; i <= 5; i++) l.Add(P(Vector3.Lerp(f, e, i / 5f))); m.Bar(l, 0.055f, det == 3 ? 10 : 5, Ship.As(Stuff.Wood), true);
            m.Onto(P(e), Rt, Upw); m.Ball(Vector3.zero, 0.075f, Gold, det == 3 ? 10 : 5); Home(); var g = Vector3.Lerp(f, e, 0.06f + 0.4f / Mathf.Max(1, (e - f).magnitude)); if (det == 3) Block(new Vector3(g.x, g.y, foot - 0.05f), 0.34f, 0.34f, 0.16f, 20, Fields.As(Stuff.Stone), 0.03f);
        }
        static readonly Stuff Tarred = S("6A5342", Stuff.Wood), Crossarm = S("8F755C", Stuff.Wood), Whiteware = S("F4F0E6", Stuff.Smooth, 90), Bellware = S("6E4330", Stuff.Smooth, 90), Canned = S("A8B4B4", Stuff.Smooth, 50), Numbered = S("F2D65A", Stuff.Smooth, 50), Strand = S("3A3A42", Stuff.Smooth, 20), Rodware = S("9CA3A8", Stuff.Smooth, 70);
        /// <summary>One wire, hanging.</summary>
        void Wire(Vector3 a, Vector3 b, float sag, float thick) { int k = det == 3 ? 22 : 10; var l = new List<Vector3>(); for (int i = 0; i <= k; i++) { float t = i / (float)k; l.Add(P(Vector3.Lerp(a, b, t) - Vector3.forward * (sag * 4 * t * (1 - t)))); } m.thin = true; m.Bar(l, det == 3 ? thick : Mathf.Max(thick, 0.016f), det == 3 ? 5 : 3, Strand, false); m.thin = false; }
        /// <summary>A pole the wires go along, once a tree and not quite straight up. kind 0: as the first ones were, two short arms with white china; 1: one long arm on
        /// iron braces, the houses' line and the telephone's lower down; 2: the same with the can that makes the current tame enough for a house. yaw: which way its arms
        /// point; hold: where a wire holds it to the ground against the pull (its own foot: nowhere). (Art/world/towns/streets.py knows where the wires sit on it: hooks.)</summary>
        void Pole(Vector3 foot, Vector3 hold, float tall, float yaw, int kind, Dice r, bool solid)
        {
            float a = yaw * Mathf.Deg2Rad, b = r.R(0, 360) * Mathf.Deg2Rad, thick = kind == 0 ? 0.105f : 0.14f; Vector3 along = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0), across = new Vector3(-along.y, along.x, 0), up = Vector3.forward, top = foot + up * tall, root = foot + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * r.R(0.02f, 0.07f) - up * 0.5f;
            if (solid) { m.Bar(new[] { P(root), P(top) }, thick, 6, Tarred, true); return; } var home = m.Here; var rise = (top - root).normalized; float len = (top - root).magnitude; bool fine = det == 3;
            m.Onto(P(root), P((along - rise * Vector3.Dot(along, rise)).normalized), P(rise)); m.Turned(Vector3.zero, Mason.Cut(thick * 1.12f, 0, thick * 1.10f, 0.55f, thick, len * 0.3f, thick * 0.88f, len * 0.65f, thick * 0.74f, len - 0.05f, thick * 0.62f, len, 0, len + 0.03f), fine ? 18 : det == 2 ? 9 : 5, Tarred); m.Here = home;
            void Bell(Vector3 at, in Stuff glaze, float s = 1) { if (det == 1) return; m.Bar(new[] { P(at), P(at + up * 0.08f * s) }, 0.009f, 5, Rodware, false); m.Onto(P(at + up * 0.06f * s), Rt, Upw); m.Turned(Vector3.zero, Mason.Cut(0.020f * s, 0, 0.052f * s, 0.002f, 0.055f * s, 0.022f * s, 0.036f * s, 0.040f * s, 0.048f * s, 0.056f * s, 0.046f * s, 0.072f * s, 0.028f * s, 0.086f * s, 0.037f * s, 0.104f * s, 0.024f * s, 0.126f * s, 0, 0.132f * s), fine ? 14 : 6, glaze); m.Here = home; }
            Vector3 Beam(float z, float l)      // (let into the pole's side, with a bolt through and two braces)
            {
                var c = top - up * z + across * (thick * 0.9f); Block(c, l, 0.09f, 0.11f, yaw, Crossarm, 0.012f); if (det == 1) return c + up * 0.11f; if (l > 1.4f) for (int s = -1; s < 2; s += 2) m.Bar(new[] { P(c + along * (s * l * 0.30f) + up * 0.03f + across * 0.05f), P(c + along * (s * 0.05f) - up * 0.50f + across * 0.012f) }, 0.012f, fine ? 6 : 3, Rodware, false);
                if (fine) m.Bar(new[] { P(c + up * 0.055f + across * 0.062f), P(c + up * 0.055f - across * (thick * 1.9f)) }, 0.011f, 6, Rodware, true); return c + up * 0.11f;
            }
            if (kind == 0) { for (int i = 0; i < 2; i++) { var c = Beam(0.43f + i * 0.5f, 1.1f); for (int s = -1; s < 2; s += 2) { Bell(c + along * (s * 0.42f), Whiteware); if (i == 0 && fine) Bell(c + along * (s * 0.20f), Whiteware); } } }
            else
            {
                var c = Beam(0.45f, 2.05f); Bell(c - along * 0.9f, Bellware); Bell(c + along * 0.32f, Bellware); Bell(c + along * 0.9f, Bellware);
                if (det > 1) { Block(top - up * 2.05f + along * 0.10f, 0.14f, 0.05f, 0.04f, yaw, Rodware, 0.004f); Bell(top - up * 2.03f + along * 0.16f, Whiteware, 0.8f); Block(top - up * 2.50f - along * 0.10f, 0.12f, 0.05f, 0.08f, yaw, Rodware, 0.006f); }
            }
            if (kind == 2)
            {
                var c = top - up * 1.72f - across * (thick + 0.24f); m.Onto(P(c), P(along), Upw); m.Turned(Vector3.zero, Mason.Cut(0, 0, 0.17f, 0, 0.205f, 0.03f, 0.21f, 0.06f, 0.21f, 0.74f, 0.235f, 0.745f, 0.235f, 0.78f, 0.20f, 0.80f, 0, 0.85f), fine ? 24 : det == 2 ? 12 : 6, Canned); m.Here = home;
                if (det > 1) for (int i = 0; i < 2; i++) Block(c + across * 0.24f + up * (0.12f + i * 0.46f), 0.07f, 0.12f, 0.05f, yaw, Rodware, fine ? 0.004f : 0);
                if (fine) for (int i = 0; i < 11; i++) { float t = yaw + 100f + i * 16f + 180f; if (i == 5) continue; var d = new Vector3(Mathf.Cos(t * Mathf.Deg2Rad), Mathf.Sin(t * Mathf.Deg2Rad), 0); Block(c + d * 0.226f + up * 0.13f, 0.045f, 0.009f, 0.5f, t, Canned, 0.002f); }
                if (det > 1) for (int s = -1; s < 2; s += 2) { var q = c + along * (s * 0.095f) + up * 0.79f; Bell(q, Bellware, 1.15f); var e = top - up * 0.2f + across * (thick * 0.9f) + along * (s < 0 ? -0.9f : 0.32f); var l = new List<Vector3>(); for (int i = 0; i <= 8; i++) { float t = i / 8f; l.Add(P(Vector3.Lerp(q + up * 0.15f, e, t) + up * (Mathf.Sin(t * Mathf.PI) * 0.12f))); } m.Bar(l, 0.007f, fine ? 5 : 3, Strand, false); }
            }
            if (fine)
            {
                Block(foot + up * 1.72f + across * (thick * 1.02f), 0.11f, 0.006f, 0.15f, yaw, Numbered, 0.002f); m.Bar(new[] { P(foot - up * 0.1f + along * (thick * 1.08f)), P(foot + up * (tall * 0.45f) + along * (thick * 0.95f)), P(top - up * 1.3f + along * (thick * 0.82f)) }, 0.006f, 4, Rodware, false);
                if (kind > 0) for (int i = 0; i < 9; i++) { float z = 2.7f + i * 0.4f, w = thick * Mathf.Lerp(0.98f, 0.8f, z / tall); if (z > tall - 2.7f) break; var d = across * (i % 2 == 0 ? 1 : -1); m.Bar(new[] { P(foot + up * z + d * (w - 0.02f)), P(foot + up * z + d * (w + 0.13f)), P(foot + up * (z + 0.035f) + d * (w + 0.14f)) }, 0.009f, 5, Rodware, true); }
            }
            if (det > 1 && (hold - foot).sqrMagnitude > 1f) { var d = hold - foot; d.z = 0; d.Normalize(); Vector3 e = top - up * 0.95f + d * (thick * 0.8f), n = (e - hold).normalized; m.Bar(new[] { P(e), P(hold - n * 0.2f) }, fine ? 0.007f : 0.014f, fine ? 5 : 3, Rodware, false); m.Bar(new[] { P(hold + n * 0.12f), P(hold + n * 1.9f) }, 0.024f, fine ? 10 : 4, Numbered, true); }
        }
        void Flagline(Vector3 a, Vector3 b, float sag)
        {
            Vector3 At(float t) => Vector3.Lerp(a, b, t) - Vector3.forward * (sag * 4 * t * (1 - t)); var l = new List<Vector3>(); int k = det == 3 ? 24 : 10; for (int i = 0; i <= k; i++) l.Add(P(At(i / (float)k))); m.Bar(l, 0.012f, det == 3 ? 5 : 3, Hemp, false);
            var d = b - a; var side = new Vector3(-d.y, d.x, 0).normalized; int n = Mathf.RoundToInt(d.magnitude / 0.52f); for (int i = 0; i < n; i++) { Vector3 p = At((i + 0.10f) / n), q = At((i + 0.90f) / n), z = (p + q) / 2 - Vector3.forward * 0.44f + side * (0.05f * Mathf.Sin(i * 1.7f)); var s = Flags[i % Flags.Length]; m.Tri(P(p), P(q), P(z), P(side), s); m.Tri(P(p), P(q), P(z), P(-side), s, 0.9f); }
        }
    }
}
