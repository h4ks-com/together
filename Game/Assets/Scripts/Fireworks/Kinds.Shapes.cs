using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>Draws in dots: lines, arcs, curves and fields, all dotted evenly. For flat shapes x is across and y up, from -1 to 1; for creatures
    /// x is how far behind the nose, y up, z sideways, in meters.</summary>
    internal sealed class Pen
    {
        public struct Dot { public Vector3 p; public Color c; public float size; /* how far the pen had come; a short tail, in seconds; a creature's: how far apart the rows it is one of (meters) */ public float when, tail, row; }
        public readonly List<Dot> dots = new List<Dot>(); public float step = 0.06f, big = 1f, way; public Color ink = Color.white;
        public Pen(float step, Color ink, float big = 1f) { this.step = step; this.ink = ink; this.big = big; }
        public Pen With(Color c, float big = 1f, float step = 0f) { ink = c; this.big = big; if (step > 0) this.step = step; return this; }
        /// <summary>The dot just put stands in rows so many meters apart, for what goes along (see Flow).</summary>
        public Pen Row(float gap) { var d = dots[dots.Count - 1]; d.row = gap; dots[dots.Count - 1] = d; return this; }
        public Pen Put(Vector3 p) { if (dots.Count > 0) way += Mathf.Min(3f * step, Vector3.Distance(dots[dots.Count - 1].p, p)); dots.Add(new Dot { p = p, c = ink, size = big, when = way }); return this; }
        /// <summary>From point to point; closed: and back to the first.</summary>
        public Pen Path(bool closed, params Vector3[] v) { int n = closed ? v.Length : v.Length - 1; float over = 0; for (int i = 0; i < n; i++) { var a = v[i]; var b = v[(i + 1) % v.Length]; float l = Vector3.Distance(a, b); if (l < 1e-5f) continue; float at = over; for (; at < l - step * 0.02f; at += step) Put(a + (b - a) * (at / l)); over = at - l; } if (!closed && over < step * 0.6f) Put(v[v.Length - 1]); return this; }
        public Pen Line(Vector3 a, Vector3 b) => Path(false, a, b);
        /// <summary>Along any curve (f of 0 to 1), evenly however unevenly it runs.</summary>
        public Pen Curve(Func<float, Vector3> f, bool closed = false, int fine = 160) { var v = new Vector3[closed ? fine : fine + 1]; for (int i = 0; i < v.Length; i++) v[i] = f((float)i / fine); return Path(closed, v); }
        public Pen Arc(float x, float y, float r, float from, float to) => Curve(t => { float a = Mathf.Lerp(from, to, t) * Mathf.Deg2Rad; return new Vector3(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, 0); }, Mathf.Abs(to - from) > 359f, 72);
        public Pen Oval(float x, float y, float rx, float ry, float turn = 0) { float c = Mathf.Cos(turn * Mathf.Deg2Rad), s = Mathf.Sin(turn * Mathf.Deg2Rad); return Curve(t => { float a = t * Mathf.PI * 2, u = Mathf.Cos(a) * rx, v = Mathf.Sin(a) * ry; return new Vector3(x + u * c - v * s, y + u * s + v * c, 0); }, true, 72); }
        /// <summary>A field of dots inside an outline (x and y of it), in rows that are shaken a little so that no grid shows; z is taken from the first point.</summary>
        public Pen Fill(IReadOnlyList<Vector3> edge, float gap, Func<float> rnd, Func<Vector3, Color> paint = null)
        {
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; foreach (var p in edge) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); } int row = 0;
            for (float y = y0 + gap * 0.5f; y < y1; y += gap * 0.87f, row++) for (float x = x0 + (row % 2) * gap * 0.5f; x < x1; x += gap) { var p = new Vector3(x + (rnd() - 0.5f) * gap * 0.55f, y + (rnd() - 0.5f) * gap * 0.55f, edge[0].z); if (!Inside(edge, p) || Near(edge, p) < gap * 0.42f) continue; var was = ink; if (paint != null) ink = paint(p); Put(p); ink = was; }
            return this;
        }
        public static bool Inside(IReadOnlyList<Vector3> e, Vector3 p) { bool on = false; for (int i = 0, j = e.Count - 1; i < e.Count; j = i++) if (e[i].y > p.y != e[j].y > p.y && p.x < (e[j].x - e[i].x) * (p.y - e[i].y) / (e[j].y - e[i].y) + e[i].x) on = !on; return on; }
        static float Near(IReadOnlyList<Vector3> e, Vector3 p) { float m = 1e9f; for (int i = 0, j = e.Count - 1; i < e.Count; j = i++) { var d = e[j] - e[i]; d.z = 0; var q = p - e[i]; q.z = 0; float t = Mathf.Clamp01(Vector3.Dot(q, d) / Mathf.Max(1e-9f, d.sqrMagnitude)); m = Mathf.Min(m, (q - d * t).sqrMagnitude); } return Mathf.Sqrt(m); }
        /// <summary>A smooth line through points, as a list to draw or to fill.</summary>
        public static Vector3[] Smooth(bool closed, int fine, params Vector3[] v)
        {
            int n = v.Length, m = closed ? n : n - 1; var o = new List<Vector3>(); Vector3 P(int i) => closed ? v[(i % n + n) % n] : v[Mathf.Clamp(i, 0, n - 1)];
            for (int i = 0; i < m; i++) for (int j = 0; j < fine; j++) { float f = (float)j / fine; var a = P(i - 1); var b = P(i); var c = P(i + 1); var d = P(i + 2); o.Add(0.5f * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * (f * f) + (3 * b - a - 3 * c + d) * (f * f * f))); }
            if (!closed) o.Add(v[n - 1]); return o.ToArray();
        }
        /// <summary>What was drawn from dot "from" on, moved about.</summary>
        public Pen Move(int from, Func<Vector3, Vector3> f) { for (int i = from; i < dots.Count; i++) { var d = dots[i]; d.p = f(d.p); dots[i] = d; } return this; }
        /// <summary>The same again, mirrored in z (the other side of a creature) or in x (the other wing of a picture).</summary>
        public Pen Mirror(int from, bool inX = false) { int n = dots.Count; for (int i = from; i < n; i++) { var d = dots[i]; if (inX) d.p.x = -d.p.x; else d.p.z = -d.p.z; dots.Add(d); } return this; }
    }

    // Shapes: flat ones turn their face to whoever looks; solid ones turn slowly in the air.
    public static partial class Kinds
    {
        /// <summary>Climbs, and opens into what the pen drew: the stars fly out of the middle, hang as the shape, then sink and go out.</summary>
        static Burst Shape(Shot s, Pen pen, float R = 40f, float hold = 3.2f, float light = 0.75f, bool faces = true)
        {
            var b = Round(s, light, 0.85f, 1f); b.faces = faces; b.hang = 1.4f + hold; b.keep = 0.62f; b.drawn = 0.06f; if (!faces) b.turn = Facing(s); R *= s.size; const float k = 2.7f;
            foreach (var d in pen.dots) { var p = d.p * R; b.stars.Add(new Star { way = p * k + (faces ? Vector3.forward * s.Any(-2f, 2f) : Vector3.zero), drag = k, fall = 0.2f, life = 1.4f + hold + s.Any(1.9f, 3f), size = 0.8f * d.size * s.size, tail = d.size > 0.75f ? 0.12f : 0f, a = d.c, b = Mix(d.c, s.B, 0.3f) }); }
            return b;
        }
        static Vector3 V(float x, float y) => new Vector3(x, y, 0);
        static Vector3 Heart(float t, float r = 1f) { float a = t * Tau, x = Mathf.Pow(Mathf.Sin(a), 3), y = (13 * Mathf.Cos(a) - 5 * Mathf.Cos(2 * a) - 2 * Mathf.Cos(3 * a) - Mathf.Cos(4 * a)) / 16f; return V(x * r, (y + 0.12f) * r); }

        static void AddShapes(List<Kind> to)
        {
            const string G = "Shapes"; Func<float> Rnd(Shot s) => () => s.Any(0, 1);
            Make(to, G, "heart", "Heart", "A heart that swells and sinks gently, as if it were beating very calmly.", "#FF4F7E", "#FF9AB8", "#FFD3DE", 8f, s =>
            {
                var p = new Pen(0.052f, s.A, 1.15f); p.Curve(t => Heart(t), true); p.With(s.B, 0.85f, 0.07f).Curve(t => Heart(t, 0.8f), true); var edge = new Vector3[60]; for (int i = 0; i < 60; i++) edge[i] = Heart(i / 60f, 0.66f); p.With(Mix(s.A, s.C, 0.35f), 0.62f).Fill(edge, 0.13f, Rnd(s)); var b = Shape(s, p); b.pulse = new Vector2(0.045f, 2.6f);
            });
            Make(to, G, "star", "Star", "A big five-pointed star with a second one inside it.", "#FFE07A", "#FFA64D", "#FFF4C8", 8f, s =>
            {
                Vector3[] Five(float R, float r) { var v = new Vector3[10]; for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5, q = i % 2 == 0 ? R : r; v[i] = V(Mathf.Cos(a) * q, Mathf.Sin(a) * q); } return v; }
                var p = new Pen(0.055f, s.A, 1.15f); p.Path(true, Five(1f, 0.42f)); p.With(s.B, 0.85f, 0.065f).Path(true, Five(0.68f, 0.285f)); p.With(s.C, 0.7f).Fill(Five(0.45f, 0.2f), 0.1f, Rnd(s)); Shape(s, p);
            });
            Make(to, G, "flower", "Flower", "Six round petals, a golden heart and a stem with two leaves.", "#FF8AC4", "#FFD35E", "#6FD67A", 8f, s =>
            {
                var p = new Pen(0.05f, s.A, 1.05f); for (int i = 0; i < 6; i++) { float a = 90 + i * 60, c = Mathf.Cos(a * Mathf.Deg2Rad), q = Mathf.Sin(a * Mathf.Deg2Rad); var e = new Vector3[40]; for (int j = 0; j < 40; j++) { float t = j / 40f * Tau, u = 0.43f + Mathf.Cos(t) * 0.25f, w = Mathf.Sin(t) * 0.185f * (1.05f + 0.25f * Mathf.Cos(t)); e[j] = V(u * c - w * q, u * q + w * c + 0.3f); } p.With(s.A, 1.05f, 0.05f).Path(true, e); p.With(Mix(s.A, Color.white, 0.25f), 0.6f).Fill(e, 0.1f, Rnd(s)); }
                p.With(s.B, 1.05f, 0.05f).Arc(0, 0.3f, 0.15f, 0, 360).Arc(0, 0.3f, 0.07f, 0, 360); p.With(s.C, 0.95f, 0.055f).Curve(t => V(0.05f * Mathf.Sin(t * 3f), -0.42f - t * 0.6f)); foreach (int m in new[] { -1, 1 }) p.Path(true, Pen.Smooth(true, 8, V(0.04f * m, -0.82f), V(0.2f * m, -0.58f), V(0.46f * m, -0.5f), V(0.3f * m, -0.75f))); Shape(s, p, 44f);
            });
            Make(to, G, "butterfly", "Butterfly", "Four painted wings, open to you.", "#FFA84A", "#7FD0FF", "#FFF0C8", 8f, s =>
            {
                var p = new Pen(0.045f, s.A, 1f); var up = Pen.Smooth(true, 10, V(0.05f, 0.08f), V(0.18f, 0.42f), V(0.5f, 0.76f), V(0.86f, 0.82f), V(0.98f, 0.62f), V(0.86f, 0.32f), V(0.58f, 0.08f), V(0.24f, -0.02f)); var low = Pen.Smooth(true, 10, V(0.05f, -0.04f), V(0.34f, -0.06f), V(0.62f, -0.14f), V(0.74f, -0.4f), V(0.58f, -0.66f), V(0.42f, -0.84f), V(0.3f, -0.62f), V(0.14f, -0.34f));
                p.Path(true, up); p.Path(true, low); p.With(s.B, 0.8f, 0.05f).Oval(0.74f, 0.58f, 0.1f, 0.12f, -30).Oval(0.46f, 0.42f, 0.08f, 0.13f, -40).Oval(0.5f, -0.42f, 0.09f, 0.12f, 20); Color Fade(Vector3 q) => Mix(s.A, s.B, Mathf.Clamp01(q.magnitude * 0.7f)); p.With(s.A, 0.55f).Fill(up, 0.1f, Rnd(s), Fade).Fill(low, 0.1f, Rnd(s), Fade); p.Mirror(0, true);
                p.With(s.C, 0.95f, 0.05f).Path(true, Pen.Smooth(true, 8, V(0, 0.28f), V(0.045f, 0.1f), V(0.04f, -0.2f), V(0, -0.48f), V(-0.04f, -0.2f), V(-0.045f, 0.1f))); foreach (int m in new[] { -1, 1 }) p.With(s.C, 0.7f, 0.045f).Curve(t => V(m * (0.02f + 0.26f * t * t + 0.05f * t), 0.3f + 0.42f * t - 0.06f * t * t)); Shape(s, p, 46f);
            });
            Make(to, G, "smile", "Smiling face", "A round, friendly face as big as a hill.", "#FFD84D", "#FF9F43", "#FF7F9F", 8f, s =>
            {
                var p = new Pen(0.05f, s.A, 1.15f); p.Arc(0, 0, 1f, 0, 360); p.With(Mix(s.A, s.B, 0.4f), 0.5f); var e = new Vector3[50]; for (int i = 0; i < 50; i++) e[i] = V(Mathf.Cos(i / 50f * Tau) * 0.93f, Mathf.Sin(i / 50f * Tau) * 0.93f);
                bool Free(Vector3 q) => (Mathf.Abs(Mathf.Abs(q.x) - 0.34f) / 0.2f) * (Mathf.Abs(Mathf.Abs(q.x) - 0.34f) / 0.2f) + ((q.y - 0.28f) / 0.28f) * ((q.y - 0.28f) / 0.28f) > 1 && !(q.y < 0.02f && Mathf.Abs(q.magnitude - 0.6f) < 0.14f); var f = new Pen(0.05f, p.ink, 0.5f).Fill(e, 0.12f, Rnd(s)); foreach (var d in f.dots) if (Free(d.p)) p.dots.Add(d);
                foreach (int m in new[] { -1, 1 }) { p.With(s.B, 1.15f, 0.045f).Oval(0.34f * m, 0.28f, 0.085f, 0.16f).Oval(0.34f * m, 0.28f, 0.03f, 0.08f); p.With(s.C, 0.8f, 0.06f).Oval(0.66f * m, -0.12f, 0.1f, 0.06f); } p.With(s.B, 1.2f, 0.045f).Arc(0, 0.02f, 0.62f, 205, 335); p.Arc(0, 0.02f, 0.555f, 208, 332); Shape(s, p, 40f);
            });
            Make(to, G, "spiral", "Spiral", "One long line that winds outward and turns slowly.", "#7CF0FF", "#B48CFF", "#FFC2E2", 8f, s =>
            {
                var p = new Pen(0.05f, s.A, 1.1f); for (int m = 0; m < 2; m++) { float o = m * Mathf.PI; int n = p.dots.Count; p.Curve(t => { float a = o + t * Tau * 2.1f, r = 0.04f + 0.96f * t; return V(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }, false, 200); for (int i = n; i < p.dots.Count; i++) { var d = p.dots[i]; float r = d.p.magnitude; d.c = r < 0.5f ? Mix(s.C, s.A, r * 2) : Mix(s.A, s.B, r * 2 - 1); d.size = 0.75f + 0.5f * r; p.dots[i] = d; } }
                var b = Shape(s, p, 42f); b.spin = new Vector3(0, 0, -0.55f); b.drawn = 0.1f; foreach (int i in new[] { 0 }) for (int j = 0; j < b.stars.Count; j++) { var q = b.stars[j]; q.fall = 0.05f; q.tail = 0.5f; b.stars[j] = q; }
            });
            Make(to, G, "moon", "Crescent moon", "A thin moon lying back, with three small stars beside it.", "#FFEDB8", "#FFC46B", "#BFD4FF", 8.4f, s =>
            {
                var e = new List<Vector3>(); for (int i = 0; i <= 40; i++) { float a = Mathf.Lerp(50, 310, i / 40f) * Mathf.Deg2Rad; e.Add(V(Mathf.Cos(a) * 0.95f, Mathf.Sin(a) * 0.95f)); } var end = e[40]; for (int i = 1; i < 36; i++) { float a = Mathf.Lerp(-69.5f, -290.5f, i / 36f) * Mathf.Deg2Rad; e.Add(V(0.34f + Mathf.Cos(a) * 0.777f, Mathf.Sin(a) * 0.777f)); }
                var p = new Pen(0.05f, s.A, 1.1f); p.Path(true, e.ToArray()); p.With(Mix(s.A, s.B, 0.5f), 0.65f).Fill(e, 0.09f, Rnd(s)); p.Move(0, q => { float c = Mathf.Cos(-0.35f), n = Mathf.Sin(-0.35f); return V(q.x * c - q.y * n, q.x * n + q.y * c); }); foreach (var (x, y, r) in new[] { (0.38f, 0.32f, 0.15f), (0.72f, -0.05f, 0.1f), (0.36f, -0.28f, 0.08f) }) { var v = new Vector3[8]; for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4 + Mathf.PI / 2, q = i % 2 == 0 ? r : r * 0.4f; v[i] = V(x + Mathf.Cos(a) * q, y + Mathf.Sin(a) * q); } p.With(s.C, 0.9f, 0.045f).Path(true, v); } Shape(s, p, 42f, 3.6f);
            });
            Make(to, G, "snowflake", "Snowflake", "Six frosted arms, each the same as the next, turning a little.", "#CFE6FF", "#7FB6FF", "#EEF6FF", 8.4f, s =>
            {
                var p = new Pen(0.05f, s.A, 1f); for (int i = 0; i < 6; i++) { int n = p.dots.Count; p.With(s.A, 1f, 0.05f).Line(V(0, 0.21f), V(0, 1f)); foreach (var (h, l) in new[] { (0.4f, 0.2f), (0.62f, 0.27f), (0.82f, 0.16f) }) foreach (int m in new[] { -1, 1 }) p.With(h > 0.6f && h < 0.7f ? s.C : s.B, 0.85f, 0.05f).Line(V(0.035f * m, h + 0.02f), V(l * 0.87f * m, h + l * 0.55f)); float a = i * Tau / 6; p.Move(n, q => V(q.x * Mathf.Cos(a) - q.y * Mathf.Sin(a), q.x * Mathf.Sin(a) + q.y * Mathf.Cos(a))); }
                var v = new Vector3[6]; for (int i = 0; i < 6; i++) v[i] = V(Mathf.Cos(i * Tau / 6 + Tau / 12) * 0.2f, Mathf.Sin(i * Tau / 6 + Tau / 12) * 0.2f); p.With(s.C, 0.95f).Path(true, v); var b = Shape(s, p, 42f, 3.6f); b.spin = new Vector3(0, 0, 0.16f);
            });
            Make(to, G, "clover", "Four-leaf clover", "For luck.", "#5FE07A", "#B6F27A", "#E8FFC4", 8f, s =>
            {
                var p = new Pen(0.052f, s.A, 1.05f); for (int i = 0; i < 4; i++) { float a = i * Tau / 4 + Tau / 8; Vector3 T(Vector3 q) => V(q.x * Mathf.Cos(a) - q.y * Mathf.Sin(a), q.x * Mathf.Sin(a) + q.y * Mathf.Cos(a) + 0.18f); var e = new Vector3[44]; for (int j = 0; j < 44; j++) { var h = Heart(j / 44f, 0.4f); e[j] = T(V(h.x, h.y + 0.42f)); } p.With(s.A, 1.05f, 0.052f).Path(true, e); p.With(Mix(s.A, s.B, 0.5f), 0.6f).Fill(e, 0.1f, Rnd(s)); p.With(s.C, 0.7f, 0.06f).Line(T(V(0, 0.08f)), T(V(0, 0.42f))); }
                p.With(s.B, 0.95f, 0.05f).Curve(t => V(0.32f * t * t, 0.1f - 1.05f * t)); Shape(s, p, 44f);
            });
            Make(to, G, "note", "Music", "Two notes joined by a beam, and a wave of sound under them.", "#8FB8FF", "#FF9AD8", "#FFE08A", 8f, s =>
            {
                var p = new Pen(0.05f, s.A, 1.1f); foreach (float x in new[] { -0.55f, 0.35f }) { float up = x < 0 ? 0.62f : 0.78f; var e = new Vector3[30]; for (int i = 0; i < 30; i++) { float a = i / 30f * Tau, u = Mathf.Cos(a) * 0.2f, v = Mathf.Sin(a) * 0.14f; e[i] = V(x - 0.17f + u * 0.92f - v * 0.38f, up - 0.95f + u * 0.38f + v * 0.92f); } p.With(s.A, 1.05f, 0.05f).Path(true, e); p.With(s.A, 0.8f).Fill(e, 0.085f, Rnd(s)); p.With(s.A, 1.05f, 0.05f).Line(V(x + 0.015f, up - 0.88f), V(x + 0.015f, up)); }
                p.Line(V(-0.535f, 0.62f), V(0.365f, 0.78f)).Line(V(-0.535f, 0.52f), V(0.365f, 0.68f)).Line(V(-0.535f, 0.42f), V(0.365f, 0.58f)); p.With(s.B, 0.85f, 0.055f).Curve(t => V(-0.95f + 1.9f * t, -0.62f + 0.1f * Mathf.Sin(t * Tau * 2.5f))); p.With(s.C, 0.75f, 0.06f).Curve(t => V(-0.95f + 1.9f * t, -0.8f + 0.1f * Mathf.Sin(t * Tau * 2.5f + 0.7f))); Shape(s, p, 42f);
            });
            Make(to, G, "crownshape", "Crown", "A golden crown with colored stones.", "#FFD15C", "#FF5F86", "#6FD8FF", 8f, s =>
            {
                var e = new[] { V(-0.8f, -0.45f), V(-0.95f, 0.38f), V(-0.48f, 0.02f), V(0, 0.62f), V(0.48f, 0.02f), V(0.95f, 0.38f), V(0.8f, -0.45f) }; var p = new Pen(0.05f, s.A, 1.1f); p.Path(true, e); p.With(Mix(s.A, new Color(1f, 0.45f, 0.1f), 0.4f), 0.55f).Fill(e, 0.11f, Rnd(s)); p.With(s.A, 1f, 0.05f).Line(V(-0.8f, -0.58f), V(0.8f, -0.58f)).Line(V(-0.8f, -0.68f), V(0.8f, -0.68f)); foreach (var (x, y) in new[] { (-0.95f, 0.47f), (0f, 0.72f), (0.95f, 0.47f) }) p.With(s.B, 1.1f, 0.05f).Arc(x, y, 0.075f, 0, 360); for (int i = -2; i <= 2; i++) p.With(i % 2 == 0 ? s.C : s.B, 1f, 0.05f).Path(true, V(i * 0.3f, -0.19f), V(i * 0.3f + 0.07f, -0.28f), V(i * 0.3f, -0.37f), V(i * 0.3f - 0.07f, -0.28f)); Shape(s, p, 42f);
            });
            Make(to, G, "cat", "Cat", "A cat's face: ears, whiskers, and a knowing look.", "#FFC07A", "#8FF0C0", "#FF9DB8", 8.4f, s =>
            {
                var e = Pen.Smooth(true, 8, V(0, 0.5f), V(-0.34f, 0.54f), V(-0.62f, 0.94f), V(-0.8f, 0.42f), V(-0.86f, 0.02f), V(-0.66f, -0.46f), V(-0.3f, -0.72f), V(0, -0.77f), V(0.3f, -0.72f), V(0.66f, -0.46f), V(0.86f, 0.02f), V(0.8f, 0.42f), V(0.62f, 0.94f), V(0.34f, 0.54f)); var p = new Pen(0.05f, s.A, 1.1f); p.Path(true, e); int n = p.dots.Count;
                p.With(s.C, 0.7f, 0.055f).Path(false, V(0.44f, 0.56f), V(0.6f, 0.78f), V(0.69f, 0.46f)); p.With(s.B, 1.05f, 0.045f).Path(true, Pen.Smooth(true, 8, V(0.16f, 0.06f), V(0.32f, 0.21f), V(0.54f, 0.16f), V(0.36f, -0.01f))); p.With(s.B, 0.9f, 0.045f).Line(V(0.35f, 0.17f), V(0.35f, 0.04f)); foreach (float a in new[] { 0.09f, -0.02f, -0.13f }) p.With(Mix(s.A, Color.white, 0.4f), 0.65f, 0.055f).Curve(t => V(0.4f + 0.75f * t, -0.27f + a * (1 + 2f * t) - 0.08f * t * t)); p.With(s.A, 0.95f, 0.045f).Curve(t => V(0.24f * t + 0.02f, -0.36f - 0.12f * Mathf.Sin(t * Mathf.PI))); p.With(Mix(s.A, new Color(1f, 0.4f, 0.1f), 0.5f), 0.8f, 0.05f).Line(V(0.1f, 0.46f), V(0.08f, 0.3f)).Line(V(0.76f, -0.1f), V(0.62f, -0.06f)); p.Mirror(n, true);
                p.With(s.C, 1.1f, 0.045f).Path(true, V(-0.08f, -0.2f), V(0.08f, -0.2f), V(0, -0.29f)).Line(V(0, -0.29f), V(0, -0.36f)); Shape(s, p, 42f, 3.6f);
            });
            Make(to, G, "paw", "Paw print", "Somebody has walked across the sky.", "#FFB38A", "#FF7FA0", "#FFE2C8", 8f, s =>
            {
                var p = new Pen(0.05f, s.A, 1.05f); void Pad(Vector3[] e) { p.With(s.A, 1.05f, 0.05f).Path(true, e); p.With(s.B, 0.7f).Fill(e, 0.095f, Rnd(s)); } Pad(Pen.Smooth(true, 8, V(0, 0.08f), V(0.32f, -0.12f), V(0.52f, -0.5f), V(0.3f, -0.74f), V(0, -0.64f), V(-0.3f, -0.74f), V(-0.52f, -0.5f), V(-0.32f, -0.12f)));
                foreach (var (x, y, t) in new[] { (-0.72f, 0.12f, 28f), (-0.28f, 0.56f, 8f), (0.28f, 0.56f, -8f), (0.72f, 0.12f, -28f) }) { var e = new Vector3[28]; for (int i = 0; i < 28; i++) { float a = i / 28f * Tau, u = Mathf.Cos(a) * 0.17f, v = Mathf.Sin(a) * 0.26f, c = Mathf.Cos(t * Mathf.Deg2Rad), q = Mathf.Sin(t * Mathf.Deg2Rad); e[i] = V(x + u * c - v * q, y + u * q + v * c); } Pad(e); } Shape(s, p, 40f);
            });
            Make(to, G, "sun", "Sun", "A round sun with long waving rays that turn about it.", "#FFC94A", "#FF8A3C", "#FFF0B8", 8f, s =>
            {
                var p = new Pen(0.05f, s.A, 1.1f); p.Arc(0, 0, 0.42f, 0, 360); var e = new Vector3[40]; for (int i = 0; i < 40; i++) e[i] = V(Mathf.Cos(i / 40f * Tau) * 0.4f, Mathf.Sin(i / 40f * Tau) * 0.4f); p.With(s.C, 0.65f).Fill(e, 0.095f, Rnd(s)); for (int i = 0; i < 12; i++) { float a = i * Tau / 12; bool l = i % 2 == 0; p.With(l ? s.A : s.B, l ? 1f : 0.85f, 0.05f).Curve(t => { float r = 0.52f + (l ? 0.48f : 0.3f) * t, w = (l ? 0.055f : 0.03f) * Mathf.Sin(t * Tau) * (1.2f - t); return V(Mathf.Cos(a) * r - Mathf.Sin(a) * w, Mathf.Sin(a) * r + Mathf.Cos(a) * w); }); } var b = Shape(s, p, 44f); b.spin = new Vector3(0, 0, -0.22f);
            });

            // ---- solid ones: they turn
            Make(to, G, "cube", "Cube", "A cube of light, edge by edge, turning in the air.", "#6FD6FF", "#A88CFF", "#FFD98A", 9f, s =>
            {
                var p = new Pen(0.075f, s.A, 1.05f); void Box(float r) { for (int i = 0; i < 4; i++) { float x = i == 0 || i == 3 ? -r : r, z = i < 2 ? -r : r, x2 = i == 0 || i == 1 ? r : -r, z2 = i == 1 || i == 2 ? r : -r; if (i == 3) { x2 = -r; z2 = -r; } p.Line(new Vector3(x, -r, z), new Vector3(x2, -r, z2)); p.Line(new Vector3(x, r, z), new Vector3(x2, r, z2)); p.Line(new Vector3(x, -r, z), new Vector3(x, r, z)); } }
                Box(0.72f); p.With(s.C, 0.75f, 0.08f); Box(0.34f); p.With(s.B, 0.55f, 0.1f); foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) p.Line(new Vector3(x, y, z) * 0.4f, new Vector3(x, y, z) * 0.68f); Solid(s, p, 40f, 0.5f, 14f);
            });
            Make(to, G, "gem", "Diamond", "A cut stone, clear in the middle, turning.", "#A8E8FF", "#FF9AE0", "#FFFFFF", 9f, s =>
            {
                var p = new Pen(0.07f, s.A, 1f); Vector3 At(int n, float i, float r, float y) => Round(i * Tau / n, r) + Vector3.up * y; for (int i = 0; i < 8; i++) { p.With(s.A, 1f).Line(At(8, i, 0.82f, 0.22f), At(8, i + 1, 0.82f, 0.22f)); p.Line(At(8, i, 0.5f, 0.56f), At(8, i + 1, 0.5f, 0.56f)); p.With(s.B, 0.85f).Line(At(8, i, 0.82f, 0.22f), At(8, i, 0.5f, 0.56f)); p.With(Mix(s.A, s.B, 0.4f), 0.85f).Line(At(8, i, 0.82f, 0.22f), Vector3.down * 0.85f); } Solid(s, p, 42f, 0.45f, 0);
            });
            Make(to, G, "atom", "Atom", "Four rings about a small bright heart, with a bead running on each.", "#7FE8FF", "#FFB65C", "#FF7FB8", 10f, s =>
            {
                var p = new Pen(0.06f, s.A, 0.85f); var heart = new Pen(0.05f, s.C, 0.95f); for (int i = 0; i < 46; i++) heart.Put(s.Even(i, 46) * 0.13f); foreach (var d in heart.dots) p.dots.Add(d);
                for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0, 0, i * 45f + 10) * Quaternion.Euler(17, 0, 0); p.With(i % 2 == 0 ? s.A : Mix(s.A, s.C, 0.5f), 0.8f, 0.06f).Curve(t => q * Round(t * Tau), true); } Shape(s, p, 42f, 4f);
                // (the beads: each on its ring, in a turning of its own)
                for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0, 0, i * 45f + 10) * Quaternion.Euler(17, 0, 0); var b = s.Add(s.top, s.rise + 0.5f); b.faces = true; b.light = 0; b.open = 1.2f; b.keep = 0.7f; b.spin = q * new Vector3(0, i % 2 == 0 ? 0.95f : -0.95f, 0); b.drawn = 0.2f; b.stars.Add(new Star { from = q * Round(i * 1.3f) * 42f * s.size, life = 6.6f, size = 2.6f * s.size, tail = 0.9f, a = s.B, b = s.B }); }
            });
            Make(to, G, "helix", "Double spiral", "Two threads that wind round each other, with rungs between.", "#6FF0D0", "#FF8AC8", "#FFE6A0", 9.4f, s =>
            {
                var p = new Pen(0.065f, s.A, 1f); foreach (int m in new[] { 0, 1 }) p.With(m == 0 ? s.A : s.B, 1f, 0.065f).Curve(t => Round(t * Tau * 2.2f + m * Mathf.PI, 0.36f) + Vector3.up * (t * 2 - 1)); for (int i = 0; i <= 20; i++) { float t = i / 20f; var r = Round(t * Tau * 2.2f, 0.32f); p.With(s.C, 0.6f, 0.085f).Line(r + Vector3.up * (t * 2 - 1), -r + Vector3.up * (t * 2 - 1)); } Solid(s, p, 46f, 0.7f, 12f);
            });
            Make(to, G, "knot", "Endless knot", "One closed line that goes through itself three times.", "#FF9A6B", "#C78CFF", "#7FD8FF", 9.4f, s =>
            {
                var p = new Pen(0.055f, s.A, 1.05f); foreach (float o in new[] { -0.05f, 0.05f }) p.Curve(t => { float a = t * Tau, r = 0.62f + (0.3f + o) * Mathf.Cos(3 * a); return new Vector3(r * Mathf.Cos(2 * a), r * Mathf.Sin(2 * a), (0.34f + o) * Mathf.Sin(3 * a)); }, true, 260); for (int i = 0; i < p.dots.Count; i++) { var d = p.dots[i]; float h = 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(d.p.y, d.p.x) + d.p.z * 2); d.c = h < 0.5f ? Mix(s.A, s.B, h * 2) : Mix(s.B, s.C, h * 2 - 1); p.dots[i] = d; } Solid(s, p, 42f, 0.45f, 0);
            });
            Make(to, G, "globe", "Globe", "The round Earth with its lines, turning from west to east.", "#6FB8FF", "#7FE8A0", "#FFE6A0", 10f, s =>
            {
                var p = new Pen(0.075f, s.A, 0.8f); for (int i = 0; i < 6; i++) { var q = Quaternion.Euler(0, i * 30, 0); p.Curve(t => q * V(Mathf.Cos(t * Tau) * 0.95f, Mathf.Sin(t * Tau) * 0.95f), true); } foreach (float h in new[] { -0.6f, -0.3f, 0f, 0.3f, 0.6f }) p.With(h == 0 ? s.C : s.A, h == 0 ? 1f : 0.75f, 0.075f).Curve(t => Round(t * Tau, Mathf.Sqrt(0.9025f - h * h)) + Vector3.up * h, true); Solid(s, p, 40f, -0.42f, 16f, 4.6f);
            });
            Make(to, G, "galaxy", "Galaxy", "Thousands of suns in two long arms, wheeling slowly about a golden middle.", "#8FB4FF", "#D08CFF", "#FFDFA0", 14f, s =>
            {
                var b = Round(s, 0.9f, 0.8f, 0.7f); b.turn = Facing(s) * Quaternion.Euler(14, 0, 12); b.open = 1.6f; b.keep = 0.6f; b.spin = new Vector3(0, -0.32f, 0); b.drawn = 0.2f; float R = 56f * s.size; const float k = 1.7f;
                void At(Vector3 p, Color c, float z) => b.stars.Add(new Star { way = p * k, drag = k, life = s.Any(9.5f, 13.6f), size = z * s.size, a = c, b = Mix(c, s.B, 0.3f) });
                for (int i = 0; i < 1500; i++) { float t = Mathf.Pow(s.Any(0, 1), 0.75f), a = (i % 2) * Mathf.PI + t * 5.4f, r = R * (0.1f + 0.9f * t), w = (0.045f + 0.11f * t) * R; var g = new Vector3(s.Any(-1, 1) + s.Any(-1, 1), (s.Any(-1, 1) + s.Any(-1, 1)) * 0.35f, s.Any(-1, 1) + s.Any(-1, 1)) * w * 0.7f; var c = t < 0.25f ? Mix(s.C, s.A, t * 4) : i % 9 == 0 ? new Color(1f, 0.35f, 0.5f) : i % 4 == 0 ? s.B : s.A; At(Round(a, r) + g, c, s.Any(0.35f, 0.8f)); }
                for (int i = 0; i < 330; i++) { var w = s.Way() * R * 0.17f * Mathf.Pow(s.Any(0, 1), 0.7f); w.y *= 0.6f; At(w, s.C, s.Any(0.6f, 1.1f)); } for (int i = 0; i < 160; i++) At(Round(s.Any(0, Tau), R * Mathf.Sqrt(s.Any(0.05f, 1.15f))) + Vector3.up * s.Any(-3, 3), s.A * 0.7f, 0.4f);
            }, 175f);
            Make(to, G, "clock", "Clock at midnight", "A clock face whose hands go round to twelve; then it rings out in gold.", "#FFE3A0", "#FF9F5C", "#BFD4FF", 13f, s =>
            {
                const float turns = 6.5f; float R = 40f * s.size; var p = new Pen(0.05f, s.A, 1.05f); p.Arc(0, 0, 1f, 0, 360); p.With(s.A, 0.7f, 0.06f).Arc(0, 0, 0.93f, 0, 360); for (int i = 0; i < 60; i++) { float a = i * Tau / 60; if (i % 5 == 0) { bool q = i % 15 == 0; p.With(q ? s.B : s.C, q ? 1.15f : 0.95f, 0.05f).Line(V(Mathf.Sin(a), Mathf.Cos(a)) * (q ? 0.7f : 0.77f), V(Mathf.Sin(a), Mathf.Cos(a)) * 0.87f); } } p.With(s.B, 1f, 0.04f).Arc(0, 0, 0.05f, 0, 360); Shape(s, p, 40f, turns + 1.6f, 0.75f);
                // the hands, each a turning of its own that eases to rest on the twelve
                foreach (var (len, back, deg, wide, c) in new[] { (0.62f, 0.12f, 330f * 2f, 0.03f, s.C), (0.42f, 0.1f, 55f, 0.045f, s.B) })
                {
                    var b = s.Add(s.top, s.rise + 0.4f); b.faces = true; b.light = 0; b.open = 1.2f; b.keep = 0.8f; b.spin = new Vector3(0, 0, -deg * Mathf.Deg2Rad / turns); b.spinFor = turns; var h = new Pen(0.035f, c, 1.1f); h.Path(true, V(-wide, -back), V(-wide * 0.8f, len * 0.86f), V(0, len), V(wide * 0.8f, len * 0.86f), V(wide, -back)); float a = deg * Mathf.Deg2Rad; foreach (var d in h.dots) { var q = V(d.p.x * Mathf.Cos(a) - d.p.y * Mathf.Sin(a), d.p.x * Mathf.Sin(a) + d.p.y * Mathf.Cos(a)) * R; b.stars.Add(new Star { from = q, life = turns + 4f, size = d.size * 0.85f * s.size, a = d.c, b = d.c }); }
                }
                float ring = s.rise + 0.4f + turns; var g = s.Add(s.top, ring); g.faces = true; g.light = 0.35f; g.open = 1.1f; g.joints = 7; for (int i = 0; i < 96; i++) { float a = i * Tau / 96; g.stars.Add(new Star { from = V(Mathf.Cos(a), Mathf.Sin(a)) * R, way = V(Mathf.Cos(a), Mathf.Sin(a)) * 46f * s.size, drag = 1.5f, fall = 0.4f, life = s.Any(4.2f, 5.6f), size = 0.75f * s.size, tail = 1f, a = s.A, b = s.B }); }
                for (int i = 0; i < 4; i++) s.Sound("chime", ring - 0.2f + i * 1.2f, s.top, 0.6f, 0.5f);
            });
        }

        /// <summary>A solid shape: it turns about the upright (radians a second), leaning over a little.</summary>
        static Burst Solid(Shot s, Pen pen, float R, float turning, float lean, float hold = 4f) { if (lean != 0) { var q = Quaternion.Euler(lean, 0, lean * 0.5f); pen.Move(0, p => q * p); } var b = Shape(s, pen, R, hold, 0.75f, false); b.spin = new Vector3(0, turning, 0); b.drawn = 0.26f; return b; }
    }
}
