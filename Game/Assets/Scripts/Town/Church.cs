using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>The canal quarter's landmark: a brick church with tall coloured windows, and before it a tower that goes up in stages:
    /// door, sounding louvres, clock, an open stage with the bells, a copper bulb, a lantern and a gilded weathercock.</summary>
    public class Church : Fitter
    {
        readonly TownPlan.Building b; float hw, D, zt, zn, za, zb, eave, ridge; const float T = 3.3f;      // (T: half the tower's width)
        static readonly Stuff Brick = S("A5604A", Stuff.Brick, 160), Stone = S("EADFC8", Stuff.Stone), Slate = S("56616E", Stuff.Slate), Verdigris = S("6FB39B", Stuff.Copper), Bronze = S("9A7440", Stuff.Metal), Oak = S("6B3F2C", Stuff.Boards), Dial = S("22335A", Stuff.Metal), Gilt = S("F0C65A", Stuff.Metal), Leading = S("30343A", Stuff.Metal);
        static readonly Color32[] Panes = Stuff.Hexes("F6E3A8 3F6FB5 C8463E F0B546 2F8F78 8C5AA8 FBF3DC 5FA0D8");
        const byte Lit = 55;      // (the window number that is lit first of all when it gets dark)
        Church(TownPlan.Building b, int det, Mason m) { this.b = b; this.det = det; this.m = m; dice = new Dice(b.seed + 5); m.edges = true; m.coat = 0; }
        public static float Stage(TownPlan.Building b) => 18.6f + (b.floors - 4) * 2.4f;
        public static float High(TownPlan.Building b) => Stage(b) + 31f;
        public static float Nave(TownPlan.Building b) => 9f + Mathf.Min(b.W / 2 * 1.25f, 9f);
        /// <summary>Where the tower's middle is, along from the middle of the building towards its front.</summary>
        public static float TowerAt(TownPlan.Building b) => b.D / 2 - 2.1f - T;

        public static Church Make(TownPlan.Building b, int det, Mason m, bool solid = false) { var c = new Church(b, det, m) { solids = solid }; c.Build(); return c; }

        void Build()
        {
            hw = Mathf.Max(T + 0.9f, b.W / 2 - 0.9f); D = b.D; zt = TowerAt(b); zn = zt - 0.6f; float apse = Mathf.Min(hw * 0.62f, 3.4f); zb = -D / 2 + 0.6f; za = zb + apse; eave = 9f; ridge = Nave(b);
            m.shift = new Vector2(dice.R(0, 2), 0); Tower(); Body(apse);
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 Yaw(float d) => new Vector3(Mathf.Sin(d * Mathf.Deg2Rad), 0, Mathf.Cos(d * Mathf.Deg2Rad));
        static Vector3 Way(int q) => (q & 3) == 0 ? Vector3.forward : (q & 3) == 1 ? Vector3.right : (q & 3) == 2 ? Vector3.back : Vector3.left;
        void Side(Vector3 c, float half, int q) { m.Face(c + Way(q) * half, q); }
        /// <summary>A moulding right round a square (n 4) or eight-sided (n 8) thing about the middle of the tower.</summary>
        void Round(Vector3 c, float y, float half, int n, Vector2[] cut, in Stuff s) { m.Face(c, 0); var p = new List<Vector3>(); float r = half / Mathf.Cos(Mathf.PI / n); for (int i = 0; i < n; i++) { float a = (0.5f - i) * 2 * Mathf.PI / n; p.Add(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r)); } m.Run(p, Upw, cut, s, false, true, 30); }
        /// <summary>A flat lid (or with down: ceiling) over it.</summary>
        void Lid(Vector3 c, float y, float half, int n, in Stuff s, bool down = false) { m.Face(c, 0); float r = half / Mathf.Cos(Mathf.PI / n); Vector3 P(int i) { float a = (0.5f - i) * 2 * Mathf.PI / n; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); } for (int i = 1; i + 1 < n; i++) m.Tri(P(0), P(i), P(i + 1), down ? Vector3.down : Upw, s); }
        /// <summary>A roof of flat faces round a middle, following (radius, height), with ribs up its edges.</summary>
        void Facets(Vector3 c, Vector2[] cut, int n, in Stuff s, in Stuff rib, float rr)
        {
            m.Face(c, 0); float k = 1 / Mathf.Cos(Mathf.PI / n); Vector3 P(int i, Vector2 q) { float a = (i + 0.5f) * 2 * Mathf.PI / n; return new Vector3(Mathf.Sin(a) * q.x * k, q.y, Mathf.Cos(a) * q.x * k); }
            for (int i = 0; i < n; i++) { float a = i * 2 * Mathf.PI / n; var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); float run = 0; for (int j = 0; j + 1 < cut.Length; j++) { Vector2 e = cut[j + 1] - cut[j]; float len = e.magnitude; if (len < 1e-4f) continue; var nn = (o * e.y - Upw * e.x).normalized; Vector3 p0 = P(i - 1, cut[j]), p1 = P(i - 1, cut[j + 1]), p2 = P(i, cut[j + 1]), p3 = P(i, cut[j]); m.Quad(p0, p1, p2, p3, nn, nn, nn, nn, new Vector2(0, run), new Vector2(0, run + len), new Vector2((p2 - p1).magnitude, run + len), new Vector2((p3 - p0).magnitude, run), s); run += len; } if (det > 1 && rr > 0) { var q = new List<Vector3>(); foreach (var z in cut) q.Add(P(i, z)); m.Bar(q, rr, det == 3 ? 6 : 4, rib, false); } }
        }
        /// <summary>Blocks of stone up both edges of a wall, long and short by turns.</summary>
        void Quoins(float half, float y0, float y1, bool even) { if (det < 2) return; float h = 0.46f; int n = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / h)); h = (y1 - y0) / n; for (int i = 0; i < n; i++) { float w = (i & 1) == 0 ? 0.62f : 0.38f; for (int s = -1; s <= 1; s += 2) { float o = half + (even ? 0.045f : 0), a = s < 0 ? -o : half - w, e = s < 0 ? -half + w : o; m.Box(a, e, y0 + i * h + 0.008f, y0 + (i + 1) * h - 0.008f, 0, 0.045f, Stone, det == 3 ? 0.012f : 0); } } }
        static List<Vector2> Flat(List<Vector3> e) { var r = new List<Vector2>(); foreach (var p in e) r.Add(p); return r; }

        /// <summary>A tall window of coloured glass in leads: stone round it, two lights and a rose in its head.</summary>
        void Coloured(Hole h, int cols, int seed)
        {
            if (det <= 1) { if (det == 1) { Shape(h, -0.12f, 0.02f, Stone, 1, 1); Shape(h, 0.08f, 0.035f, new Stuff(Leading.c, Stuff.Glass, (byte)(3 | 7 << 3), Lit), 3, 7); } return; }
            m.Reveal(h, 0, 0.34f, Stone, Seg, false); m.Quad(new Vector3(h.x0, h.y0 + 0.16f, -0.34f), new Vector3(h.x1, h.y0 + 0.16f, -0.34f), new Vector3(h.x1, h.y0, 0), new Vector3(h.x0, h.y0, 0), new Vector3(0, 1, 0.5f).normalized, Stone); m.Band(h.Edge(Seg), 0.17f, 0.05f, Stone, 0.015f); m.Box(h.x0 - 0.22f, h.x1 + 0.22f, h.y0 - 0.16f, h.y0, 0, 0.12f, Stone, 0.02f);
            float zg = -0.27f, zl = -0.245f; int rows = Mathf.RoundToInt((h.Spring - h.y0) / 0.36f); float rh = (h.Spring - h.y0) / rows; var p = new Dice(seed); int ca = p.I(8), cb = (ca + 1 + p.I(6)) % 8; int sub = det == 3 ? 2 : 1, K = cols * sub;
            Stuff G(int c, int r) { int mir = Mathf.Min(c, cols - 1 - c); bool rim = mir == 0 || r == 0; int q = rim ? ((r & 1) == 0 ? 1 : 3) : ((mir + r) % 4 == 0 ? ca : (mir + r) % 4 == 2 ? cb : (mir * 3 + r) % 5 == 0 ? 2 : 6); var t = new Stuff(Panes[q], Stuff.Veil, 1, Lit); float k = 0.86f + 0.14f * (((c * 7 + r * 13 + seed) & 7) / 7f); return t.Dark(k); }
            for (int c = 0; c < K; c++) { float a = Mathf.Lerp(h.x0, h.x1, c / (float)K), e = Mathf.Lerp(h.x0, h.x1, (c + 1f) / K); for (int r = 0; r < rows + 4; r++) { float y0 = h.y0 + r * rh, y1 = y0 + rh, ta = h.TopAt(a), te = h.TopAt(e); if (y0 >= Mathf.Max(ta, te)) break; m.Quad(new Vector3(a, Mathf.Min(y0, ta), zg), new Vector3(a, Mathf.Min(y1, ta), zg), new Vector3(e, Mathf.Min(y1, te), zg), new Vector3(e, Mathf.Min(y0, te), zg), Out, G(c / sub, r)); } }
            float lw = det == 3 ? 0.013f : 0.018f; for (int c = 1; c < cols; c++) { float x = Mathf.Lerp(h.x0, h.x1, c / (float)cols); m.Quad(new Vector3(x - lw, h.y0, zl), new Vector3(x - lw, h.TopAt(x), zl), new Vector3(x + lw, h.TopAt(x), zl), new Vector3(x + lw, h.y0, zl), Out, Leading); }
            for (int r = 1; r < rows + 3; r++) { float y = h.y0 + r * rh, w = h.W / 2; if (y > h.Spring) { float u = (y - h.Spring) / h.rise; if (u > 0.96f) break; w *= Mathf.Sqrt(1 - u * u); } m.Quad(new Vector3(h.Cx - w, y - lw, zl + 0.002f), new Vector3(h.Cx - w, y + lw, zl + 0.002f), new Vector3(h.Cx + w, y + lw, zl + 0.002f), new Vector3(h.Cx + w, y - lw, zl + 0.002f), Out, Leading); if (det == 3 && r % 3 == 0) m.Bar(new Vector3(h.Cx - w, y, zl + 0.03f), new Vector3(h.Cx + w, y, zl + 0.03f), 0.014f, 5, Iron); }
            // the stone between the two lights, with a round eye over them
            float mw = 0.065f, sp = h.Spring - 0.15f, q0 = h.W / 4; m.Box(h.Cx - mw, h.Cx + mw, h.y0 + 0.1f, sp + q0 * 0.55f, -0.26f, -0.12f, Stone, 0.03f, Mason.L | Mason.R); foreach (int s in new[] { -1, 1 }) { var l = new Hole(s < 0 ? h.x0 : h.Cx, s < 0 ? h.Cx : h.x1, h.y0, sp + q0 * 0.9f, q0 * 0.9f); var e = l.Edge(Seg); e.RemoveAt(0); e.RemoveAt(e.Count - 1); for (int i = 0; i < e.Count; i++) e[i] = new Vector3(e[i].x, e[i].y, -0.2f); m.Bar(e, 0.055f, det == 3 ? 6 : 4, Stone, false); }
            float er = Mathf.Min(h.rise * 0.42f, h.W * 0.24f); var eye = new List<Vector3>(); for (int i = 0; i <= 16; i++) { float a = i / 16f * Mathf.PI * 2; eye.Add(new Vector3(h.Cx + Mathf.Sin(a) * er, h.y1 - er * 1.35f + Mathf.Cos(a) * er, -0.2f)); } m.Bar(eye, 0.05f, det == 3 ? 6 : 4, Stone, false);
            if (det == 3) { m.Run(h.Edge(Seg, -0.03f, -0.24f, true), Out, Mason.Cut(0.03f, 0.04f, 0, 0.04f, 0, 0), Stone, false, true); Clear(new Hole(h.x0 + 0.03f, h.x1 - 0.03f, h.y0 + 0.03f, h.y1 - 0.03f, h.rise - 0.03f), -0.225f, cols / 2, rows / 2); }
        }

        // ------------------------------------------------------------------ the tower

        void Tower()
        {
            var c = new Vector3(0, 0, zt); float a1 = 10.2f, a2 = Stage(b), a3 = a2 + 5.2f; var brick = Brick; Solid4(c, T, a3 + 0.9f);
            for (int q = 0; q < 4; q++)
            {
                Side(c, T, q); bool front = q == 0, back = q == 2; var holes = new List<Hole>(); Hole door = new Hole(-1.15f, 1.15f, 0.72f, 5.1f, 1.15f), low = new Hole(-0.85f, 0.85f, 3.2f, 8.2f, 0.85f), sound = new Hole(-1.05f, 1.05f, a1 + 1.3f, a2 - 1.5f, 1.05f);
                if (front) holes.Add(door); else if (!back) holes.Add(low); holes.Add(sound); if (back) { m.Wall(-T, T, ridge - 4, a3, 0, det > 1 && sound.y0 > ridge - 3.9f ? holes : null, brick); if (sound.y0 <= ridge - 3.9f) holes.Clear(); } else { m.Shade = (x, y) => y < 1.4f ? 0.8f + 0.2f * y / 1.4f : 1; m.Wall(-T, T, 0.7f, a3, 0, det > 1 ? holes : null, brick, 1.4f); m.Shade = null; m.Wall(-T - 0.12f, T + 0.12f, 0, 0.7f, 0.12f, null, Blue); }
                if (!back) { Quoins(T, 0.9f, a1 - 0.3f, (q & 1) == 0); } Quoins(T, back ? Mathf.Max(a1 + 0.5f, ridge + 0.2f) : a1 + 0.5f, a2 - 0.4f, (q & 1) == 0); Quoins(T, a2 + 0.5f, a3 - 0.4f, (q & 1) == 0);
                if (front) Portal(door); else if (!back) Coloured(low, 6, b.seed + q);
                if (holes.Count > 0 || !back) Louvres(sound); Clock(new Vector3(0, a2 + 2.75f, 0), 1.72f);
                if (front && det > 1) { float y = 8.35f; var was = m.Here; Round8(new Vector3(0, y, 0), 0.78f); m.Here = was; }
                if (det > 1) foreach (float y in new[] { a1 + 0.9f, a2 - 1.0f }) { if (back && y < ridge) continue; m.Box(-T + 0.7f, T - 0.7f, y - 0.11f, y + 0.11f, 0, 0.03f, Stone, 0.01f); }
            }
            // what goes round it between the stages
            Round(c, 0.7f, T + 0.12f, 4, Mason.Cut(0, 0, 0.02f, 0.03f, 0, 0.09f, -0.12f, 0.16f), Blue); Round(c, a1, T, 4, det > 1 ? Mason.Crown(0.34f, 0.32f) : Mason.Cut(0, 0, 0.3f, 0.12f, 0.3f, 0.34f, 0, 0.36f), Stone); Round(c, a2, T, 4, det > 1 ? Mason.Crown(0.40f, 0.40f) : Mason.Cut(0, 0, 0.4f, 0.14f, 0.4f, 0.4f, 0, 0.42f), Stone);
            Round(c, a3, T, 4, det > 1 ? Mason.Crown(0.62f, 0.62f) : Mason.Cut(0, 0, 0.6f, 0.2f, 0.6f, 0.62f, 0, 0.64f), Stone); Lid(c, a3 + 0.63f, T + 0.05f, 4, S("B9B2A4", Stuff.Stone));
            if (det > 1) for (int q = 0; q < 4; q++) { Side(c, T, q); for (int i = 0; i < 12; i++) { float x = Mathf.Lerp(-T + 0.35f, T - 0.35f, i / 11f); Console(x, a3 + 0.05f, 0.18f, 0.42f, 0.3f, Stone); } }
            // the gallery round the bells, an urn or spike on each corner
            float g = a3 + 0.63f, gh = T + 0.34f; m.Face(c, 0);
            for (int q = 0; q < 4; q++)
            {
                Side(c, gh, q); m.Box(-gh + 0.3f, gh - 0.3f, g, g + 0.16f, -0.14f, 0.1f, Stone, 0.02f, Mason.Up | Mason.Bk); m.Box(-gh + 0.3f, gh - 0.3f, g + 0.86f, g + 1.04f, -0.16f, 0.12f, Stone, 0.03f, Mason.Up | Mason.Dn | Mason.Bk);
                if (det == 1) m.Box(-gh + 0.3f, gh - 0.3f, g + 0.16f, g + 0.86f, -0.1f, 0.06f, Stone.Dark(0.8f), 0, Mason.Bk); else if (det > 1) { int n = 15; for (int i = 0; i < n; i++) m.Turned(new Vector3(Mathf.Lerp(-gh + 0.55f, gh - 0.55f, i / (n - 1f)), g + 0.16f, -0.02f), Mason.Cut(0.075f, 0, 0.075f, 0.06f, 0.045f, 0.1f, 0.095f, 0.28f, 0.05f, 0.46f, 0.042f, 0.56f, 0.08f, 0.62f, 0.08f, 0.7f), det == 3 ? 9 : 5, Stone); }
                m.Face(c + Way(q) * (gh - 0.02f) + Way(q + 1) * (gh - 0.02f), 0); foreach (int s in new[] { 0, 1, 2, 3 }) { var o = m.Here; m.Face(m.At(Vector3.zero) + Way(s) * 0.3f, s); m.Box(-0.3f, 0.3f, g, g + 1.12f, -0.3f, 0, Stone, det > 1 ? 0.02f : 0, Mason.Up); m.Here = o; }
                if (det > 0) { Facets(m.At(Vector3.zero), Mason.Cut(0.36f, g + 1.1f, 0.38f, g + 1.2f, 0.2f, g + 1.3f, 0.24f, g + 1.42f, 0.2f, g + 1.5f, 0.045f, g + 3.2f, 0, g + 3.24f), 4, Stone, Stone, 0); if (det > 1) { m.Ball(new Vector3(0, g + 3.34f, 0), 0.13f, Gilt, 10, 7); } }
            }
            // the open stage, eight arches, and the bells in it
            float oh = 2.35f, y0 = g, y1 = g + 6.6f; Stage8(c, oh, y0, y1, 0.34f, 1.18f, y0 + 1.25f, y1 - 1.05f); Round(c, y0, oh, 8, Mason.Cut(0.2f, 0, 0.2f, 0.5f, 0.1f, 0.62f, 0, 0.66f), Stone); Round(c, y1, oh, 8, det > 1 ? Mason.Crown(0.5f, 0.5f) : Mason.Cut(0, 0, 0.5f, 0.2f, 0.5f, 0.5f, 0, 0.5f), Stone); if (det > 1) Bells(c, y0 + 0.9f, y1 - 0.4f, oh - 0.5f);
            // bulb, lantern, little bulb, cock
            float d0 = y1 + 0.5f; Facets(c, Mason.Cut(oh + 0.42f, d0, oh + 0.30f, d0 + 0.2f, oh + 0.34f, d0 + 0.7f, oh + 0.22f, d0 + 1.4f, oh - 0.2f, d0 + 2.2f, oh - 0.85f, d0 + 2.9f, oh - 1.2f, d0 + 3.4f, oh - 1.32f, d0 + 3.9f), 8, Verdigris, Verdigris.Dark(0.86f), 0.06f); float l0 = d0 + 3.9f, lh = 1.02f, l1 = l0 + 3.2f;
            if (det > 1) for (int i = 0; i < 8; i += 2) { float a = i * 45; m.Face(c + Yaw(a) * (oh + 0.22f), a); m.Box(-0.3f, 0.3f, d0 + 0.35f, d0 + 1.25f, -0.6f, 0.12f, Verdigris, 0.02f); m.Plate(new[] { new Vector2(-0.42f, d0 + 1.25f), new Vector2(0, d0 + 1.75f), new Vector2(0.42f, d0 + 1.25f) }, -0.8f, 0.2f, Verdigris.Dark(0.9f)); m.Ball(new Vector3(0, d0 + 0.8f, 0.1f), 0.17f, Leading, 10, 6); }
            Round(c, l0, lh, 8, Mason.Cut(0.16f, -0.1f, 0.2f, 0.1f, 0.06f, 0.2f, 0, 0.3f), Stone); Stage8(c, lh, l0, l1, 0.16f, 0.52f, l0 + 0.55f, l1 - 0.4f); Round(c, l1, lh, 8, det > 1 ? Mason.Crown(0.26f, 0.28f) : Mason.Cut(0, 0, 0.28f, 0.1f, 0.28f, 0.26f, 0, 0.26f), Stone);
            float e0 = l1 + 0.26f; Facets(c, Mason.Cut(lh + 0.24f, e0, lh + 0.14f, e0 + 0.12f, lh + 0.20f, e0 + 0.4f, lh + 0.02f, e0 + 0.85f, lh - 0.45f, e0 + 1.25f, lh - 0.78f, e0 + 1.7f, 0.1f, e0 + 2.7f, 0.05f, e0 + 3.4f), 8, Verdigris, Verdigris.Dark(0.86f), 0.03f);
            m.Face(c, 0); float w0 = e0 + 3.4f; if (det > 0) { m.Ball(new Vector3(0, w0 + 0.22f, 0), 0.27f, Gilt, det == 3 ? 16 : 10, det == 3 ? 10 : 6); m.Bar(new Vector3(0, w0 + 0.4f, 0), new Vector3(0, w0 + 2.1f, 0), 0.035f, 6, Gilt, true); }
            if (det > 1) { foreach (int s in new[] { 0, 1 }) { m.Face(c, s); m.Bar(new Vector3(-0.55f, w0 + 1.0f, 0), new Vector3(0.55f, w0 + 1.0f, 0), 0.026f, 6, Gilt, true); foreach (int e in new[] { -1, 1 }) m.Ball(new Vector3(e * 0.58f, w0 + 1.0f, 0), 0.055f, Gilt, 8, 5); } m.Face(c, 24f); Cock(new Vector2(0, w0 + 2.1f)); }
        }
        void Solid4(Vector3 c, float h, float top) { m.Face(c, 0); Solid(-h, h, -2, top, -h, h); Solid(-2.3f, 2.3f, top, top + 8, -2.3f, 2.3f); }
        void Round8(Vector3 p, float r)
        {
            // a round window over the door
            m.Onto(p, Rt, Upw); var e = new List<Vector3>(); for (int i = 0; i < 24; i++) { float a = -i / 24f * Mathf.PI * 2; e.Add(new Vector3(-Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0)); } e.Reverse(); var pts = Flat(e); m.Plate(pts, -0.01f, 0.012f, Leading); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4, b1 = a + Mathf.PI / 8, b0 = a - Mathf.PI / 8; Vector3 V(float q, float s) => new Vector3(Mathf.Sin(q) * r * s, Mathf.Cos(q) * r * s, 0.02f); m.Quad(V(b0 + 0.05f, 0.42f), V(b0 + 0.03f, 0.95f), V(b1 - 0.03f, 0.95f), V(b1 - 0.05f, 0.42f), Out, new Stuff(Panes[i % 2 == 0 ? 1 : 3], Stuff.Veil, 1, Lit)); m.Tri(V(b0, 0.34f), V(b1, 0.34f), new Vector3(0, 0, 0.02f), Out, new Stuff(Panes[i % 2 == 0 ? 2 : 6], Stuff.Veil, 1, Lit)); }
            var loop = new List<Vector3>(); for (int i = 0; i < 24; i++) { float a = i / 24f * Mathf.PI * 2; loop.Add(new Vector3(-Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); } m.Run(loop, Out, Mason.Cut(0.2f, 0, 0.2f, 0.05f, 0.17f, 0.075f, 0.05f, 0.075f, 0, 0.04f, 0, 0), Stone, false, true); for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2; var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0); var was = m.Here; m.Onto(d * (r + 0.11f), new Vector3(d.y, -d.x, 0), d); m.Box(-0.1f, 0.1f, -0.14f, 0.16f, 0, 0.11f, Stone, 0.015f); m.Here = was; }
        }
        /// <summary>One eight-sided stage with an arch in each side that one sees through.</summary>
        void Stage8(Vector3 c, float half, float y0, float y1, float thick, float wide, float a0, float a1)
        {
            float side = half * Mathf.Tan(Mathf.PI / 8), inner = (half - thick) * Mathf.Tan(Mathf.PI / 8); var h = new Hole(-wide / 2, wide / 2, a0, a1, wide / 2); var hs = new List<Hole> { h };
            for (int i = 0; i < 8; i++)
            {
                float yaw = i * 45; var n = Yaw(yaw); m.Face(c + n * half, yaw); if (det < 2) { m.Wall(-side, side, y0, y1, 0, null, Stone); if (det == 1) Shape(h, 0, 0.02f, S("3B3A42", Stuff.Boards), 1, 1); continue; }
                m.Wall(-side, side, y0, y1, 0, hs, Stone); m.Reveal(h, 0, thick, Stone, Seg); m.Band(h.Edge(Seg), side * 0.14f, 0.04f, Stone, 0.012f); for (int s = -1; s <= 1; s += 2) { float x = s * (side - 0.02f); var p = new Vector3(x, a0 - (a0 - y0) * 0.3f, 0.02f); m.Turned(p, Mason.Cut(side * 0.17f, 0, side * 0.17f, 0.1f, side * 0.12f, 0.16f, side * 0.11f, a1 - p.y - 0.1f, side * 0.17f, a1 - p.y + 0.02f, side * 0.17f, a1 - p.y + 0.12f), det == 3 ? 10 : 6, Stone); }
                if (det == 3) m.Plate(new[] { new Vector2(-0.07f, a1 - 0.03f), new Vector2(-0.11f, a1 + 0.26f), new Vector2(0.11f, a1 + 0.26f), new Vector2(0.07f, a1 - 0.03f) }, 0, 0.09f, Stone); m.Face(c + n * (half - thick), yaw + 180); m.Wall(-inner, inner, y0, y1, 0, hs, Stone.Dark(0.8f));
            }
            if (det > 1) { Lid(c, a0 - 0.02f, half - thick, 8, Stone.Dark(0.75f)); Lid(c, y1 - 0.06f, half - thick, 8, Oak, true); }
        }
        static readonly float[] BellX = { -1.15f, -0.7f, -0.3f, 0.3f, 0.7f, 1.15f };
        void Bells(Vector3 c, float y0, float y1, float half)
        {
            m.Face(c, 0); void Bell(Vector3 top, float r) { m.Turned(top - Upw * (r * 1.75f), Mason.Cut(r * 0.9f, 0.02f * r, r, 0, r * 0.96f, r * 0.1f, r * 0.72f, r * 0.45f, r * 0.56f, r * 0.9f, r * 0.5f, r * 1.3f, r * 0.36f, r * 1.52f, 0, r * 1.6f), det == 3 ? 18 : 9, Bronze); m.Turned(top - Upw * (r * 1.75f), Mason.Cut(r * 0.34f, r * 1.2f, r * 0.58f, r * 0.45f, r * 0.9f, r * 0.02f), det == 3 ? 14 : 8, Bronze.Dark(0.45f)); m.Bar(top - Upw * (r * 0.16f), top + Upw * 0.1f, r * 0.09f, 5, Iron); m.Ball(top - Upw * (r * 1.62f), r * 0.15f, Iron, 8, 5); }
            Bell(new Vector3(0, y0 + 2.7f, 0), 0.82f); foreach (int s in new[] { -1, 1 }) { m.Box(-half, half, y0 + 2.75f, y0 + 2.97f, s * 0.5f - 0.09f, s * 0.5f + 0.09f, Oak, 0.02f, Mason.All | Mason.Bk); m.Box(s * 1.55f - 0.1f, s * 1.55f + 0.1f, y0 - 0.3f, y1, -0.1f, 0.1f, Oak, 0.02f, Mason.L | Mason.R | Mason.Bk); m.Box(-half, half, y0 + 4.02f, y0 + 4.16f, s * 0.85f - 0.06f, s * 0.85f + 0.06f, Oak, 0.015f, Mason.All | Mason.Bk); for (int i = 0; i < 6; i++) Bell(new Vector3(BellX[i], y0 + 4.0f, s * 0.85f), 0.23f - 0.018f * i - (s > 0 ? 0.01f : 0)); }
        }
        void Louvres(Hole h)
        {
            if (det <= 1) { if (det == 1) { Shape(h, -0.16f, 0.02f, Stone, 1, 1); Shape(h, 0, 0.035f, Oak.Dark(0.8f), 1, 1); } return; }
            m.Reveal(h, 0, 0.36f, Brick, Seg); m.Band(h.Edge(Seg), 0.2f, 0.05f, Stone, 0.015f); m.Box(h.x0 - 0.3f, h.x1 + 0.3f, h.y0 - 0.2f, h.y0, 0, 0.16f, Stone, 0.02f); foreach (int s in new[] { -1, 1 }) m.Box(h.Cx + s * (h.W / 2 + 0.1f) - 0.14f, h.Cx + s * (h.W / 2 + 0.1f) + 0.14f, h.Spring - 0.14f, h.Spring + 0.1f, 0, 0.1f, Stone, 0.015f); m.Plate(new[] { new Vector2(h.Cx - 0.12f, h.y1 - 0.03f), new Vector2(h.Cx - 0.17f, h.y1 + 0.42f), new Vector2(h.Cx + 0.17f, h.y1 + 0.42f), new Vector2(h.Cx + 0.12f, h.y1 - 0.03f) }, 0, 0.12f, Stone);
            m.Quad(new Vector3(h.x0, h.y0, -0.34f), new Vector3(h.x0, h.y1, -0.34f), new Vector3(h.x1, h.y1, -0.34f), new Vector3(h.x1, h.y0, -0.34f), Out, S("2A2622", Stuff.Boards)); float st = det == 3 ? 0.2f : 0.4f;
            for (float y = h.y0 + 0.06f; y < h.y1 - 0.08f; y += st) { float w = h.W / 2; if (y + 0.06f > h.Spring) { float u = (y + 0.06f - h.Spring) / h.rise; if (u > 0.95f) break; w *= Mathf.Sqrt(1 - u * u); } Vector3 a = new Vector3(h.Cx - w, y + st * 0.75f, -0.31f), q = new Vector3(h.Cx + w, y, -0.1f); m.Free(a, new Vector3(q.x, a.y, a.z), q, new Vector3(a.x, q.y, q.z), new Vector3(0, 1, 1), Oak); m.Box(a.x, q.x, y - 0.03f, y, -0.12f, -0.098f, Oak.Dark(0.85f), 0, Mason.Dn); }
            m.Box(h.Cx - 0.05f, h.Cx + 0.05f, h.y0, h.y1 - 0.02f, -0.12f, -0.06f, Oak, 0.01f, Mason.L | Mason.R);
        }

        static readonly string[] Hours = { "XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
        /// <summary>A clock face: blue enamel, gilded hours and a ring of minutes. Its hands go with the real time (Bells.cs).</summary>
        void Clock(Vector3 p, float r)
        {
            int n = det == 3 ? 40 : det == 2 ? 24 : 12; var was = m.Here; m.Onto(p, Rt, Upw); var e = new List<Vector2>(); for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2; e.Add(new Vector2(-Mathf.Sin(a) * r, Mathf.Cos(a) * r)); } m.Plate(e, -0.02f, 0.08f, Dial);
            var ring = new List<Vector3>(); for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2; ring.Add(new Vector3(-Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); } m.Run(ring, Out, det > 1 ? Mason.Cut(0.22f, 0, 0.22f, 0.08f, 0.18f, 0.12f, 0.1f, 0.12f, 0.06f, 0.16f, 0, 0.16f, -0.05f, 0.08f) : Mason.Cut(0.2f, 0, 0.2f, 0.13f, 0, 0.13f), det > 1 ? Stone : Gilt, false, true);
            if (det > 0) { void Thin(float q, float w) { var l = new List<Vector2>(); int k = det == 3 ? 48 : 20; for (int i = 0; i <= k; i++) { float a = i / (float)k * Mathf.PI * 2; l.Add(new Vector2(Mathf.Sin(a) * q, Mathf.Cos(a) * q)); } m.Stroke(l, w, 0.088f, Gilt); } Thin(r * 0.95f, 0.035f); if (det > 1) { Thin(r * 0.86f, 0.016f); Thin(r * 0.55f, 0.025f); } }
            for (int i = 0; i < 12 && det > 0; i++)
            {
                var f = m.Here; float a = i * 30 * Mathf.Deg2Rad; var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0); m.Onto(d * (r * 0.705f) + Out * 0.088f, new Vector3(d.y, -d.x, 0), d); string s = Hours[i]; float h = r * 0.115f, g = r * 0.062f; if (det == 1) { m.Box(-r * 0.03f, r * 0.03f, -h, h, -0.02f, 0.006f, Gilt); m.Here = f; continue; }
                float Wide(char q) => q == 'I' ? g : g * 2.1f; float all = 0; foreach (char q in s) all += Wide(q); float x = -all / 2; float t = r * 0.024f; void L(float x0, float y0, float x1, float y1, float k = 1) => m.Stroke(new[] { new Vector2(x0, y0), new Vector2(x1, y1) }, t * k, 0.003f, Gilt);
                foreach (char q in s) { float w = Wide(q), o = x + w / 2, v = w * 0.34f; if (q == 'I') L(o, -h, o, h); else if (q == 'V') { L(o - v, h, o, -h); L(o, -h, o + v, h, 0.6f); } else { L(o - v, h, o + v, -h); L(o - v, -h, o + v, h, 0.6f); } x += w; } if (det == 3) { L(-all / 2, h, all / 2, h, 0.5f); L(-all / 2, -h, all / 2, -h, 0.5f); } m.Here = f;
            }
            if (det == 3) for (int i = 0; i < 60; i++) { float a = i * 6 * Mathf.Deg2Rad; var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); m.Stroke(new[] { d * (r * 0.87f), d * (r * (i % 5 == 0 ? 0.935f : 0.915f)) }, i % 5 == 0 ? 0.045f : 0.016f, 0.086f, Gilt); }
            spots.Add(new Spot { what = Spot.Is.Clock, at = m.At(new Vector3(0, 0, 0.1f)), size = new Vector3(r, 0, 0), yaw = Mathf.Atan2(m.At(Out).x - m.At(Vector3.zero).x, m.At(Out).z - m.At(Vector3.zero).z) * Mathf.Rad2Deg }); m.Here = was;
        }
        void Cock(Vector2 at)
        {
            var e = Mason.Cut(0.34f, 0.42f, 0.42f, 0.50f, 0.36f, 0.58f, 0.30f, 0.66f, 0.22f, 0.60f, 0.16f, 0.46f, 0.02f, 0.36f, -0.16f, 0.46f, -0.30f, 0.70f, -0.44f, 0.72f, -0.52f, 0.56f, -0.46f, 0.34f, -0.30f, 0.16f, -0.08f, 0.05f, 0.04f, 0, 0.14f, 0.07f, 0.24f, 0.2f, 0.28f, 0.34f); for (int i = 0; i < e.Length; i++) e[i] = at + e[i] * 1.5f; System.Array.Reverse(e); m.Plate(e, -0.025f, 0.025f, Gilt, -1, true);
        }
        void Portal(Hole h)
        {
            var oak = S("3F5F57", Stuff.Wood); if (det > 0) Door(h, 1, oak, new Look { frame = Stone, sash = White, wall = Stone, sill = Blue, head = Stone }, Lit, 3.0f); if (det == 0 && !solids) return;
            float x = h.W / 2, top = h.y1; if (det > 0) { m.Band(h.Edge(Seg), 0.2f, 0.07f, Stone, 0.02f); foreach (int s in new[] { -1, 1 }) { float a = s * (x + 0.52f); m.Box(a - 0.3f, a + 0.3f, 0.7f, 1.35f, 0, 0.42f, Stone, 0.02f); if (det > 1) m.Turned(new Vector3(a, 1.35f, 0.24f), Mason.Cut(0.21f, 0, 0.21f, 0.08f, 0.17f, 0.15f, 0.165f, 1.5f, 0.142f, top - 1.35f - 0.1f, 0.2f, top - 1.35f, 0.23f, top - 1.35f + 0.1f), det == 3 ? 16 : 8, Stone); else m.Box(a - 0.17f, a + 0.17f, 1.35f, top + 0.1f, 0, 0.3f, Stone); }
                float w = x + 0.86f, y = top + 0.1f; m.Box(-w, w, y, y + 0.46f, 0, 0.44f, Stone, 0.015f); m.Cornice(-w, w, y + 0.46f, 0.44f, det > 1 ? Mason.Crown(0.2f, 0.22f) : Mason.Cut(0, 0, 0.22f, 0.1f, 0.22f, 0.2f, 0, 0.2f), Stone, 0.44f, 0.44f); m.Box(-w, w, y + 0.46f, y + 0.67f, 0, 0.441f, Stone, 0, Mason.Up);
                if (det > 1) { float py = y + 0.67f; m.Plate(new[] { new Vector2(-w - 0.1f, py), new Vector2(0, py + 1.05f), new Vector2(w + 0.1f, py) }, 0, 0.34f, Stone); m.Run(new List<Vector3> { new Vector3(-w - 0.16f, py, 0.3f), new Vector3(0, py + 1.06f, 0.3f), new Vector3(w + 0.16f, py, 0.3f) }, Out, Mason.Cut(0.16f, -0.3f, 0.16f, 0.2f, 0.1f, 0.24f, 0, 0.16f, 0, 0), Stone); if (det == 3) { for (int i = -7; i <= 7; i++) m.Box(i * 0.26f - 0.06f, i * 0.26f + 0.06f, y + 0.34f, y + 0.45f, 0.44f, 0.5f, Stone, 0.008f); m.Onto(new Vector3(0, py + 0.42f, 0.34f), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.24f, 0, 0.24f, 0.03f, 0.18f, 0.05f, 0.1f, 0.09f, 0, 0.1f), 16, Gilt); Side(new Vector3(0, 0, zt), T, 0); } } }
            float l = 1.0f; Steps(0, 4.6f, 0.70f, l, Blue, 0.3f); if (det > 1) foreach (int s in new[] { -1, 1 }) { Lantern(new Vector3(s * 2.35f, 2.9f, 0.42f), 1.7f, true, 0.42f); Pot(new Vector3(s * 2.0f, 0.70f, 0.72f), 0.22f, 0.42f, 2, 60, Lead); }
        }

        // ------------------------------------------------------------------ the church behind it

        void Body(float apse)
        {
            float z0 = zn, z1 = za, len = z0 - z1; int bays = Mathf.Max(2, Mathf.RoundToInt(len / 4.1f)); float bay = len / bays, rise = ridge - eave; m.lean = 0; var c = new Vector3(0, 0, 0); if (solids) { m.Face(Vector3.zero, 0); Solid(-hw, hw, -2, eave, zb, z0); Solid(-hw * 0.5f, hw * 0.5f, eave, ridge - 1, z1, z0); }
            // its long sides: windows between buttresses
            foreach (int q in new[] { 1, 3 })
            {
                m.Face(new Vector3(q == 1 ? hw : -hw, 0, (z0 + z1) / 2), q); float hl = len / 2; var hs = new List<Hole>(); float ww = Mathf.Min(1.9f, bay - 1.5f); for (int i = 0; i < bays; i++) { float x = -hl + bay * (i + 0.5f); hs.Add(new Hole(x - ww / 2, x + ww / 2, 2.3f, 7.9f, ww / 2)); }
                m.Shade = (x, y) => y > eave - 0.5f ? Mathf.Lerp(1, 0.7f, (y - eave + 0.5f) * 2) : y < 1.4f ? 0.8f + 0.2f * y / 1.4f : 1; m.Wall(-hl, hl, 0.7f, eave, 0, det > 1 ? hs : null, Brick, 1.4f, eave - 0.5f); m.Shade = null; m.Wall(-hl, hl, 0, 0.7f, 0.1f, null, Blue); if (det > 0) { m.Cornice(-hl, hl, 0.7f, 0.1f, Mason.Cut(0, 0, 0.02f, 0.03f, 0, 0.08f, -0.1f, 0.14f), Blue); m.Cornice(-hl, hl, eave - 0.36f, 0, det > 1 ? Mason.Crown(0.36f, 0.34f) : Mason.Cut(0, 0, 0.3f, 0.1f, 0.34f, 0.36f, 0, 0.37f), Stone); }
                for (int i = 0; i < bays; i++) Coloured(hs[i], 6, b.seed + i * 7 + q * 31); if (det == 0) continue;
                for (int i = 0; i <= bays; i++) { float x = Mathf.Clamp(-hl + bay * i, -hl + 0.36f, hl - 0.36f); Buttress(x, 7.4f); }
                if (det > 1) for (int i = 0; i < bays; i++) { float a = -hl + bay * i + 0.42f, e = a + bay - 0.84f; foreach (float y in new[] { 1.9f, 3.9f, 5.7f }) foreach (int s in new[] { 0, 1 }) { float x0 = s == 0 ? a : hs[i].x1 + 0.24f, x1 = s == 0 ? hs[i].x0 - 0.24f : e; if (y < 2) { if (s > 0) continue; x1 = e; } if (x1 - x0 > 0.1f) m.Box(x0, x1, y - 0.09f, y + 0.09f, 0, 0.02f, Stone, 0.006f); } }
            }
            // its front and back gables
            m.Face(new Vector3(0, 0, z0), 0); float t = T - 0.02f; var gable = new List<(float, float, float)> { (0, -hw, hw), (eave, -hw, hw), (ridge, -0.01f, 0.01f) }; m.Wall(gable, 0, null, Brick); foreach (int s in new[] { -1, 1 }) { float a = s < 0 ? -hw - 0.1f : T, e = s < 0 ? -T : hw + 0.1f; if (e - a > 0.2f) m.Box(a, e, 0, 0.7f, 0, 0.1f, Blue, 0, Mason.L | Mason.R | Mason.Up); }
            if (det > 0) { m.Run(new List<Vector3> { new Vector3(-hw - 0.12f, eave - 0.12f, 0), new Vector3(0, ridge, 0), new Vector3(hw + 0.12f, eave - 0.12f, 0) }, Out, Coping, Stone); foreach (int s in new[] { -1, 1 }) { m.Box(s * hw - 0.42f, s * hw + 0.42f, eave - 0.5f, eave + 0.3f, -0.5f, 0.16f, Stone, 0.03f, Mason.All | Mason.Bk); var f = m.Here; Facets(m.At(new Vector3(s * hw, 0, -0.17f)), Mason.Cut(0.3f, eave + 0.3f, 0.3f, eave + 0.5f, 0.05f, eave + 1.9f, 0, eave + 1.95f), 4, Stone, Stone, 0); if (det > 1) m.Ball(new Vector3(0, eave + 2.02f, 0), 0.11f, Gilt, 8, 6); m.Here = f; } }
            m.Face(new Vector3(0, 0, z1), 2); m.Wall(gable, 0, null, Brick); if (det > 0) m.Run(new List<Vector3> { new Vector3(-hw - 0.12f, eave - 0.12f, 0), new Vector3(0, ridge, 0), new Vector3(hw + 0.12f, eave - 0.12f, 0) }, Out, Coping, Stone);
            // the long roof
            m.Face(Vector3.zero, 0); float ex = hw + 0.36f, ey = eave - rise * 0.36f / hw, sl = Mathf.Sqrt(ex * ex + (ridge - ey) * (ridge - ey)); foreach (int s in new[] { -1, 1 }) { var n = new Vector3(s * (ridge - ey), ex, 0).normalized; m.Quad(new Vector3(s * ex, ey, z0 - 0.1f), new Vector3(s * ex, ey, z1 + 0.1f), new Vector3(0, ridge, z1 + 0.1f), new Vector3(0, ridge, z0 - 0.1f), n, n, n, n, new Vector2(z0, 0), new Vector2(z1, 0), new Vector2(z1, sl), new Vector2(z0, sl), Slate); if (det > 0) m.Bar(new Vector3(s * (ex + 0.04f), ey - 0.02f, z0 - 0.1f), new Vector3(s * (ex + 0.04f), ey - 0.02f, z1 + 0.1f), 0.09f, det == 3 ? 8 : 4, Lead, true); }
            if (det > 1) { m.Bar(new Vector3(0, ridge + 0.02f, z0 - 0.1f), new Vector3(0, ridge + 0.02f, z1 + 0.1f), 0.1f, 8, Lead); for (int i = 0; i < bays; i++) foreach (int q in new[] { 1, 3 }) Lucarne(q, z0 - bay * (i + 0.5f), rise); }
            Apse(apse);
        }
        static readonly Vector2[] Coping = Mason.Cut(0, -0.3f, 0.3f, -0.3f, 0.32f, -0.28f, 0.32f, 0.08f, 0.3f, 0.1f, 0.02f, 0.1f, 0, 0.08f, 0, -0.3f);
        void Buttress(float x, float high)
        {
            float w = 0.34f; if (det == 1) { m.Box(x - w, x + w, 0, high - 0.5f, 0, 0.6f, Brick); m.Free(new Vector3(x - w, high - 0.5f, 0.6f), new Vector3(x + w, high - 0.5f, 0.6f), new Vector3(x + w, high + 0.3f, 0), new Vector3(x - w, high + 0.3f, 0), new Vector3(0, 1, 1), Stone); return; }
            m.Box(x - w - 0.07f, x + w + 0.07f, 0, 0.78f, 0, 0.98f, Blue, 0.02f); void Cap(float y, float z, float back) { float p = 0.05f; m.Box(x - w - p, x + w + p, y, y + 0.1f, 0, z + p, Stone, 0.012f, Mason.All); Vector3 a = new Vector3(x - w - p, y + 0.1f, z + p), q = new Vector3(x + w + p, y + 0.1f, z + p), r = new Vector3(x + w + p, y + 0.72f, back), s = new Vector3(x - w - p, y + 0.72f, back); m.Free(a, q, r, s, new Vector3(0, 1, 1), Stone); m.Tri(a, s, new Vector3(a.x, a.y, back), Vector3.left, Stone); m.Tri(q, r, new Vector3(q.x, q.y, back), Vector3.right, Stone); }
            m.Box(x - w, x + w, 0.78f, 4.2f, 0, 0.88f, Brick, 0.01f, Mason.L | Mason.R); Cap(4.2f, 0.88f, 0.55f); m.Box(x - w, x + w, 4.3f, high, 0, 0.55f, Brick, 0.01f, Mason.L | Mason.R); Cap(high, 0.55f, 0); if (det == 3) for (float y = 1.3f; y < high - 0.4f; y += 0.9f) { if (y > 3.8f && y < 5) continue; float z = y < 4 ? 0.88f : 0.55f; m.Box(x - w - 0.02f, x + w + 0.02f, y, y + 0.22f, z - 0.2f, z + 0.02f, Stone, 0.01f); }
        }
        /// <summary>A little pointed window in the roof.</summary>
        void Lucarne(int q, float z, float rise)
        {
            float k = 0.42f, x = hw * (1 - k), y = eave + rise * k; m.Face(new Vector3(q == 1 ? x : -x, 0, z), q); float w = 0.42f, h = 0.95f, back = -(h + 0.6f) / rise * hw; m.Quad(new Vector3(-w, y - 0.3f, 0.2f), new Vector3(-w, y + h, 0.2f), new Vector3(w, y + h, 0.2f), new Vector3(w, y - 0.3f, 0.2f), Out, Oak); m.Tri(new Vector3(-w, y + h, 0.2f), new Vector3(0, y + h + 0.6f, 0.2f), new Vector3(w, y + h, 0.2f), Out, Oak);
            foreach (int s in new[] { -1, 1 }) { m.Tri(new Vector3(s * w, y - 0.3f, 0.2f), new Vector3(s * w, y + h, 0.2f), new Vector3(s * w, y + h, -h / rise * hw), new Vector3(s, 0, 0), Slate); m.Free(new Vector3(s * (w + 0.1f), y + h - 0.12f, 0.3f), new Vector3(0, y + h + 0.64f, 0.3f), new Vector3(0, y + h + 0.64f, back), new Vector3(s * (w + 0.1f), y + h - 0.12f, back), new Vector3(s, 0.8f, 0), Slate); m.Free(new Vector3(s * (w + 0.1f), y + h - 0.16f, 0.3f), new Vector3(0, y + h + 0.60f, 0.3f), new Vector3(0, y + h + 0.60f, back), new Vector3(s * (w + 0.1f), y + h - 0.16f, back), new Vector3(-s, -0.8f, 0), Oak); }
            if (det == 3) { for (int i = 0; i < 5; i++) m.Box(-w + 0.1f, w - 0.1f, y + 0.02f + i * 0.17f, y + 0.12f + i * 0.17f, 0.2f, 0.24f, Oak.Dark(0.75f), 0.01f); m.Ball(new Vector3(0, y + h + 0.76f, 0.26f), 0.07f, Gilt, 8, 5); }
        }
        void Apse(float deep)
        {
            // five sides of an eight-cornered end, under a pointed roof
            float r = hw * 0.80f; var p = new Vector2[6]; for (int i = 0; i < 6; i++) { float a = i / 5f * Mathf.PI; p[i] = new Vector2(Mathf.Cos(a) * r, za - Mathf.Sin(a) * deep); } float y = eave - 0.8f, top = ridge - 1.6f;
            for (int i = 0; i < 5; i++)
            {
                Vector2 a = p[i], e = p[i + 1]; var mid = (a + e) / 2; var d = (e - a).normalized; var n = new Vector2(d.y, -d.x); if (Vector2.Dot(n, mid - new Vector2(0, za)) < 0) n = -n; float half = (e - a).magnitude / 2; m.Face(new Vector3(mid.x, 0, mid.y), Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg); bool win = half > 1.05f; var h = new Hole(-0.7f, 0.7f, 2.6f, 7.2f, 0.7f); if (half < 1.2f) { h.x0 = -half * 0.55f; h.x1 = -h.x0; h.rise = h.W / 2; }
                m.Wall(-half, half, 0.7f, y, 0, det > 1 && win ? new List<Hole> { h } : null, Brick); m.Wall(-half, half, 0, 0.7f, 0.08f, null, Blue); if (win) Coloured(h, 4, b.seed + i * 17); if (det > 0) m.Cornice(-half, half, y - 0.3f, 0, det > 1 ? Mason.Crown(0.3f, 0.28f) : Mason.Cut(0, 0, 0.28f, 0.1f, 0.28f, 0.3f, 0, 0.3f), Stone); if (det > 1) { m.Box(-half, half, 0.7f, 0.86f, 0, 0.08f, Blue, 0.02f, Mason.Up); foreach (int s in new[] { -1, 1 }) m.Box(s * half - 0.16f, s * half + 0.16f, 0.86f, y - 0.3f, -0.1f, 0.14f, Stone, 0.02f); }
                m.Face(Vector3.zero, 0); Vector3 P(Vector2 q, float k) => new Vector3(-(q.x * k), y, za + (q.y - za) * k); Vector3 u = P(a, 1.1f), v = P(e, 1.1f), tip = new Vector3(0, top, za); var nn = Mason.Cross(v - u, tip - u).normalized; if (nn.y < 0) nn = -nn; float run = (tip - (u + v) / 2).magnitude, w = (v - u).magnitude; int i0 = m.V(u, nn, 0, 0, Slate), i1 = m.V(v, nn, w, 0, Slate), i2 = m.V(tip, nn, w / 2, run, Slate); if (Vector3.Dot(Mason.Cross(m.v[i1].p - m.v[i0].p, m.v[i2].p - m.v[i0].p), World(nn)) > 0) m.T(i0, i1, i2); else m.T(i0, i2, i1);
                if (det > 1) m.Bar(u, tip, 0.07f, 6, Lead); if (i == 4 && det > 1) m.Bar(v, tip, 0.07f, 6, Lead);
            }
        }
        Vector3 World(Vector3 n) => m.At(n) - m.At(Vector3.zero);
    }
}
