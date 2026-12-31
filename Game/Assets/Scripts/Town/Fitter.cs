using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>A place at a house for something that isn't masonry: goods in a shop window, a sign's words, a light, a solid step.</summary>
    public struct Spot
    {
        public enum Is : byte { Goods, Words, Light, Solid, Clock, Thing }
        public Is what; public Vector3 at, size; public float yaw; public string text; public int n; public Color32 c;
    }

    /// <summary>Everything a house front is dressed with: windows, doors, steps, railings, lanterns, plants, shop fronts. Shared by
    /// every quarter. det: 3 everything, 2 what still shows sixty metres off, 1 the plain version, 0 the far shape.</summary>
    public abstract partial class Fitter
    {
        protected Mason m; protected int det; protected Dice dice; public readonly List<Spot> spots = new List<Spot>();
        /// <summary>A house where nobody lives: its lanterns are out.</summary>
        protected bool dark;
        /// <summary>Which way what is being made looks, in the house's own space (degrees).</summary>
        protected float Facing { get { var d = m.At(Out) - m.At(Vector3.zero); return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; } }
        protected static readonly Vector3 Out = Vector3.forward, Rt = Vector3.right, Upw = Vector3.up;
        protected static Stuff S(string hex, byte skin, byte par = 0) => new Stuff(Stuff.Hex(hex), skin, par);
        protected static readonly Stuff White = S("F5F0E4", Stuff.Wood), Cream = S("E9DCC0", Stuff.Stone), Sand = S("DCC9A2", Stuff.Stone), Blue = S("98A2A8", Stuff.Stone), Iron = S("1E2628", Stuff.Metal), Brass = S("E0B04E", Stuff.Metal),
            Lead = S("8A949A", Stuff.Metal), Clay = S("C06A48", Stuff.Plaster), Soil = S("4A3628", Stuff.Plaster), Inner = S("EFE7D6", Stuff.Plaster), Green = S("5F9048", Stuff.Leaf), Rope = S("C9A877", Stuff.Cloth), Gold = S("E8BE5C", Stuff.Metal);
        protected int Seg => det == 3 ? 12 : 8;
        /// <summary>What the wall's thickness is lined with, inside a window or a door.</summary>
        protected Stuff inside = Inner;

        // ------------------------------------------------------------------ windows

        /// <summary>vent: 1 a narrow light beside the big pane that opens, 2 one over it, 3 the whole of it one leaf (0: sashes as they always were). slim: a frame of thin metal.</summary>
        public struct Look { public int cols, up, down; public float meet; public Stuff frame, sash, wall, sill, head; public int top, vent; public bool casement, slim; }
        /// <summary>How crooked the panes are (old glass was never flat), and what cloth the curtains are cut from.</summary>
        protected float warp = 0.028f; protected Color32[] cloths = Cloths;
        /// <summary>How far behind the wall a window's room begins.</summary>
        protected float deep = 0.32f;
        /// <summary>What is being made looks into a real room: no painted room behind the glass, bars and curtains with a back to them, a doorway with nothing in it.</summary>
        protected byte honey;      // (a home in the city, whose rooms stand bare: what its lit windows show instead, 4 a lamp, 5 a plant, 6 a shelf of books, 7 a lamp that hangs, 8 its curtains; 0 not such a one. TownPane.shader draws it)
        protected bool through, livelyCats, leaded;      // (leaded: its panes are small ones held in lead, drawn by TownPane.shader)
        /// <summary>The same thing as seen from the room: worked from a plane z behind the wall's face, x to the right as one looks out.</summary>
        protected Mason.Frame Behind(float z) { var was = m.Here; m.Onto(new Vector3(0, 0, z), -Rt, Upw); m.lean = -was.lean; return was; }
        static readonly Vector2[] FrameCut = Mason.Cut(0.085f, 0.055f, 0.018f, 0.055f, 0.012f, 0.049f, 0.004f, 0.049f, 0, 0.043f, 0, -0.05f), SashCut = Mason.Cut(0.045f, 0.03f, 0.010f, 0.03f, 0, 0.020f, 0, -0.012f);
        static readonly Vector2[] FrameSlim = Mason.Cut(0.05f, 0.022f, 0.003f, 0.022f, 0, 0.019f, 0, -0.05f), FrameCut2 = Mason.Cut(0.085f, 0.055f, 0, 0.055f, 0, -0.05f), SashCut2 = Mason.Cut(0.045f, 0.03f, 0, 0.03f, 0, -0.012f);

        /// <summary>A window in its opening: brick turned in, frame, sashes with their bars, old glass, what hangs and stands behind it
        /// and the room it looks into. room: the whole room as seen from the street, of which this window shows a part.</summary>
        protected void Window(Hole h, in Look k, byte id, Hole room, byte pic, int veil, int onSill)
        {
            Head(h, k); if (det > 0) m.Box(h.x0 - 0.06f, h.x1 + 0.06f, h.y0 - 0.085f, h.y0, det > 1 ? -0.10f : 0, 0.06f, k.sill, det == 3 ? 0.012f : 0, det == 1 ? Mason.Up : Mason.All);
            if (det >= 2 && !dark) m.Spill(h, det == 2 ? 0.078f : 0.098f, 0.06f, det == 3 ? 0.156f : 0, id, through && honey > 0 ? honey : (byte)3, honey > 0);
            if (det <= 2) { Pane(h, k, id); return; }
            float fw = k.slim ? 0.05f : 0.085f; int seg = Seg; var i = new Hole(h.x0 + fw, h.x1 - fw, h.y0 + fw, h.y1 - fw, h.rise > 0.001f ? Mathf.Max(0.015f, h.rise - fw) : 0);
            m.Reveal(h, 0, 0.10f, k.wall, seg, false); m.Run(h.Edge(seg, -fw, -0.10f, true), Out, k.slim ? FrameSlim : det == 3 ? FrameCut : FrameCut2, k.frame, false, true);
            if (k.vent > 0) Lights(i, k, id, false);
            else if (k.casement) { float c = i.Cx; Sash(new Hole(i.x0, i.x0 + i.W / 2, i.y0, i.y1 - i.rise), -0.085f, Mathf.Max(1, k.cols / 2), k.up, k.sash, seg); Sash(new Hole(c, i.x1, i.y0, i.y1 - i.rise), -0.085f, Mathf.Max(1, k.cols / 2), k.up, k.sash, seg); if (i.rise > 0) Sash(new Hole(i.x0, i.x1, i.Spring, i.y1, i.rise), -0.085f, k.cols, 1, k.sash, seg); if (det == 3) m.Ball(new Vector3(c - 0.02f, i.y0 + i.H * 0.45f, -0.045f), 0.014f, Brass, 6, 4); }
            else if (k.down > 0) { float mid = Mathf.Lerp(i.y0, i.y1, k.meet); Sash(new Hole(i.x0, i.x1, mid - 0.02f, i.y1, i.rise), -0.080f, k.cols, k.up, k.sash, seg); Sash(new Hole(i.x0, i.x1, i.y0, mid + 0.025f), -0.116f, k.cols, k.down, k.sash, seg); }
            else Sash(i, -0.085f, k.cols, k.up, k.sash, seg);
            m.Reveal(i, -0.15f, deep - 0.15f, inside, seg); if (!through) Portal(i, -deep, room, pic, id);      // (from where the frame's own side ends)
            else { var was = Behind(-0.10f); if (k.vent > 0) Lights(i, k, id, true); else if (k.casement) { Sash(new Hole(-i.Cx, -i.x0, i.y0, i.y1 - i.rise), 0.039f, Mathf.Max(1, k.cols / 2), k.up, k.sash, seg); Sash(new Hole(-i.x1, -i.Cx, i.y0, i.y1 - i.rise), 0.039f, Mathf.Max(1, k.cols / 2), k.up, k.sash, seg); if (i.rise > 0) Sash(new Hole(-i.x1, -i.x0, i.Spring, i.y1, i.rise), 0.039f, k.cols, 1, k.sash, seg); m.Box(-i.Cx - 0.011f, -i.Cx + 0.011f, i.y0, i.y1 - i.rise, 0, 0.044f, k.sash, 0.003f); if (det == 3) { float c = -i.Cx; m.Box(c + 0.015f, c + 0.035f, i.y0 + i.H * 0.42f, i.y0 + i.H * 0.50f, 0.039f, 0.045f, Iron, 0.002f); m.Bar(new Vector3(c + 0.025f, i.y0 + i.H * 0.46f, 0.056f), new Vector3(c - 0.06f, i.y0 + i.H * 0.445f, 0.056f), 0.006f, 6, Iron, true); } } else Sash(new Hole(-i.x1, -i.x0, i.y0, i.y1, i.rise), 0.039f, k.cols, k.up + k.down, k.sash, seg); m.Here = was; }
            Veils(i, veil, id); if (det == 3 && onSill > 0) OnSill(onSill, i, id);
        }
        /// <summary>A window's lights where it isn't sashes: a pane that is fixed, one beside or over it that opens, the bar between them. back: its other side, seen from the room (x mirrored).</summary>
        void Lights(Hole i, in Look k, byte id, bool back)
        {
            float b = k.slim ? 0.020f : 0.030f; bool left = (id & 1) == 0; var fix = i; var leaf = i; if (k.vent == 1) { float w = Mathf.Clamp(i.W * 0.30f, 0.27f, 0.50f), x = left ? i.x0 + w : i.x1 - w; leaf = left ? new Hole(i.x0, x - b, i.y0, i.y1) : new Hole(x + b, i.x1, i.y0, i.y1); fix = left ? new Hole(x + b, i.x1, i.y0, i.y1) : new Hole(i.x0, x - b, i.y0, i.y1); Bar_(new Hole(x - b, x + b, i.y0, i.y1), k); } else if (k.vent == 2) { float y = i.y1 - Mathf.Clamp(i.H * 0.27f, 0.22f, 0.42f); leaf = new Hole(i.x0, i.x1, i.y0, y - b); fix = new Hole(i.x0, i.x1, y + b, i.y1); Bar_(new Hole(i.x0, i.x1, y - b, y + b), k); }
            void Bar_(Hole q, in Look l) { if (back) m.Box(-q.x1, -q.x0, q.y0, q.y1, 0, 0.044f, l.frame, 0.004f); else m.Box(q.x0, q.x1, q.y0, q.y1, -0.138f, k_(l), l.frame, 0.006f); /* (it ends inside the bar on the room's side, which goes to -0.144) */ } float k_(in Look l) => l.slim ? -0.078f : -0.052f;
            Hole M(Hole q) => back ? new Hole(-q.x1, -q.x0, q.y0, q.y1) : q; float z = back ? 0.039f : -0.085f; if (k.vent < 3) { if (k.slim) { if (!back) Clear(fix, -0.119f, 1, 1); } else Sash(M(fix), z, 1, 1, k.frame, Seg); } Sash(M(leaf), z, 1, 1, k.sash, Seg);
            if (back && det == 3) { var q = M(leaf); float x = k.vent == 1 ? left ? q.x0 + 0.022f : q.x1 - 0.022f : left ? q.x1 - 0.022f : q.x0 + 0.022f, y = q.y0 + q.H * 0.46f, to = x > q.Cx ? -1 : 1; var s = k.slim ? Iron : k.sash; m.Box(x - 0.012f, x + 0.012f, y - 0.035f, y + 0.035f, 0.036f, 0.046f, s, 0.003f); m.Bar(new Vector3(x, y + 0.012f, 0.058f), new Vector3(x + to * 0.004f, y - 0.105f, 0.060f), 0.008f, 6, s, true); }
        }
        /// <summary>The same window further off: one pane with its bars (and at the furthest its frame) drawn on.</summary>
        void Pane(Hole h, in Look k, byte id)
        {
            int rows = Mathf.Clamp(k.up + k.down, 1, 7), cols = Mathf.Clamp(k.cols, 1, 7); float z = det == 2 ? -0.075f : det == 1 ? 0.02f : 0.03f, g = det == 2 ? k.slim ? 0.055f : 0.085f : det == 1 ? k.slim ? 0.065f : 0.10f : 0; var s = new Stuff(k.sash.c, Stuff.Glass, (byte)(cols | rows << 3 | (det == 0 ? 64 : 0)), id);
            if (det == 2) { m.Reveal(h, 0, 0.08f, k.wall, 6, false); m.Run(h.Edge(6, -g, -0.08f, true), Out, Mason.Cut(g, 0.04f, 0, 0.04f, 0, 0), k.frame, false, true); } else if (det == 1) Shape(h, 0, 0.012f, k.frame, 1, 1);
            if (!(through && det == 2)) Shape(h, g, z, s, cols, rows);
        }
        /// <summary>A window's shape filled in, flat: g inside its edge, with the pattern counted in panes.</summary>
        protected void Shape(Hole h, float g, float z, in Stuff s, int cols, int rows)
        {
            float x0 = h.x0 + g, x1 = h.x1 - g, y0 = h.y0 + g, y1 = h.y1 - g; int n = h.rise > 0.05f && det > 0 ? 6 : 1; var i = new Hole(x0, x1, y0, y1, n > 1 ? Mathf.Max(0.02f, h.rise - g) : 0);
            for (int j = 0; j < n; j++) { float u = j / (float)n, w = (j + 1f) / n, a = Mathf.Lerp(x0, x1, u), b = Mathf.Lerp(x0, x1, w), ta = i.TopAt(a), tb = i.TopAt(b); float V(float y) => (y - y0) / (y1 - y0) * rows; m.Quad(new Vector3(a, y0, z), new Vector3(a, ta, z), new Vector3(b, tb, z), new Vector3(b, y0, z), Out, Out, Out, Out, new Vector2(u * cols, 0), new Vector2(u * cols, V(ta)), new Vector2(w * cols, V(tb)), new Vector2(w * cols, 0), s); }
        }
        /// <summary>One sash: its wood, bars and panes (each pane of old glass sits a hair differently, so each mirrors its own bit of sky).</summary>
        protected void Sash(Hole h, float z, int cols, int rows, in Stuff s, int seg)
        {
            const float sw = 0.045f; if (h.W < 0.12f || h.H < 0.1f) return; m.Run(h.Edge(seg, -sw, z - 0.03f, true), Out, det == 3 ? SashCut : SashCut2, s, false, true);
            var g = new Hole(h.x0 + sw, h.x1 - sw, h.y0 + sw, h.y1 - sw, h.rise > 0.001f ? Mathf.Max(0.01f, h.rise - sw) : 0); float zg = z - 0.034f, b = 0.0105f;
            if (det == 3 || g.W / cols > 0.3f)
            {
                for (int c = 1; c < cols; c++) { float x = Mathf.Lerp(g.x0, g.x1, c / (float)cols); m.Box(x - b, x + b, g.y0, g.TopAt(x), zg, z - 0.005f, s, 0, Mason.L | Mason.R); }
                for (int r = 1; r < rows; r++) { float y = Mathf.Lerp(g.y0, g.rise > 0 ? g.Spring + g.rise * 0.3f : g.y1, r / (float)rows); m.Box(g.x0, g.x1, y - b, y + b, zg, z - 0.0056f, s, 0, Mason.Up | Mason.Dn); }
            }
            if (z < 0) Clear(g, zg, det == 3 ? cols : 1, det == 3 ? rows : 1);      // (its back, to the room, has no glass of its own)
        }
        protected void Clear(Hole g, float z, int cols, int rows)
        {
            var s = new Stuff(new Color32(255, 255, 255, 255), Stuff.Clear); m.clear = true; float top = g.rise > 0.001f ? g.Spring : g.y1;
            for (int c = 0; c < cols; c++)
            {
                float a = Mathf.Lerp(g.x0, g.x1, c / (float)cols), b = Mathf.Lerp(g.x0, g.x1, (c + 1f) / cols); Vector3 N() => new Vector3(dice.R(-warp, warp), dice.R(-warp, warp), 1).normalized;
                if (top > g.y0 + 0.01f) for (int r = 0; r < rows; r++) { float p = Mathf.Lerp(g.y0, top, r / (float)rows), q = Mathf.Lerp(g.y0, top, (r + 1f) / rows); { s.par = (byte)((cols * rows > 1 || det == 3 ? 1 + dice0(c, r) : 0) | (leaded ? 128 : 0)); var n = N(); m.Quad(new Vector3(a, p, z), new Vector3(a, q, z), new Vector3(b, q, z), new Vector3(b, p, z), n, n, n, n, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), s); } }
                if (g.rise > 0.001f) { var n = N(); int k = Mathf.Max(2, 12 / cols); for (int i = 0; i < k; i++) { float u = Mathf.Lerp(a, b, i / (float)k), w = Mathf.Lerp(a, b, (i + 1f) / k); m.Quad(new Vector3(u, top, z), new Vector3(u, g.TopAt(u), z), new Vector3(w, g.TopAt(w), z), new Vector3(w, top, z), n, s); } }
            }
            m.clear = false; int dice0(int c, int r) => (Mathf.Abs(Mathf.RoundToInt(g.x0 * 37 + g.y0 * 91)) + c * 29 + r * 53) % 126;      // (which pane it is: how its glass came out of the fire)
        }
        /// <summary>The room behind, painted in depth by the shader on this one flat piece.</summary>
        protected void Portal(Hole i, float z, Hole room, byte pic, byte id)
        {
            var s = new Stuff(new Color32(255, 255, 255, 255), Stuff.Room, pic, id); Vector2 U(float x, float y) => new Vector2((x - room.x0) / room.W, (y - room.y0) / room.H);
            m.Quad(new Vector3(i.x0, i.y0, z), new Vector3(i.x0, i.y1, z), new Vector3(i.x1, i.y1, z), new Vector3(i.x1, i.y0, z), Out, Out, Out, Out, U(i.x0, i.y0), U(i.x0, i.y1), U(i.x1, i.y1), U(i.x1, i.y0), s);
        }
        static readonly Color32[] Cloths = Stuff.Hexes("B8564A 4F6F8C E8D9B8 6E8B62 C98F4E 8A5A78 D9B7A6 3F6A66 E9E3D4 A9483E");
        /// <summary>What hangs in a window: 1 curtains tied back, 2 a net across the lower half, 3 a roller blind, 4 both curtains and nets.</summary>
        void Veils(Hole i, int kind, byte id)
        {
            if (kind <= 0) return; float top = i.y1 - i.rise * 0.4f - 0.02f; var c = new Stuff(cloths[id % cloths.Length], Stuff.Veil, 0, id); var net = new Stuff(new Color32(250, 246, 238, 255), Stuff.Veil, 1, id);
            if (kind == 1 || kind == 4) { Drape(i.x0, i.W * 0.36f, i.y0 + 0.02f, top, -0.20f, 1, c); Drape(i.x1, i.W * 0.36f, i.y0 + 0.02f, top, -0.20f, -1, c); if (det == 3) m.Bar(new Vector3(i.x0, top, -0.2f), new Vector3(i.x1, top, -0.2f), 0.011f, 6, Brass); }
            if (kind == 2 || kind == 4) { float y = Mathf.Lerp(i.y0, i.y1, 0.46f); Folds(i.x0 + 0.01f, i.x1 - 0.01f, i.y0 + 0.02f, y, -0.235f, net); if (det == 3) m.Bar(new Vector3(i.x0, y, -0.228f), new Vector3(i.x1, y, -0.228f), 0.007f, 5, Brass); }
            if (kind == 3) { float y = Mathf.Lerp(i.y0, i.y1, dice.R(0.45f, 0.8f)); if (through) m.Quad(new Vector3(i.x0 + 0.01f, y, -0.203f), new Vector3(i.x0 + 0.01f, i.y1, -0.203f), new Vector3(i.x1 - 0.01f, i.y1, -0.203f), new Vector3(i.x1 - 0.01f, y, -0.203f), -Out, new Stuff(Stuff.Hex("EFE4CC"), Stuff.Veil, 2, id)); m.Quad(new Vector3(i.x0 + 0.01f, y, -0.2f), new Vector3(i.x0 + 0.01f, i.y1, -0.2f), new Vector3(i.x1 - 0.01f, i.y1, -0.2f), new Vector3(i.x1 - 0.01f, y, -0.2f), Out, new Stuff(Stuff.Hex("EFE4CC"), Stuff.Veil, 2, id)); if (det == 3) { m.Box(i.x0 + 0.01f, i.x1 - 0.01f, y - 0.02f, y + 0.012f, -0.206f, -0.188f, White, 0.004f, through ? Mason.All | Mason.Bk : Mason.All); m.Bar(new Vector3(i.Cx, y - 0.02f, -0.196f), new Vector3(i.Cx, y - 0.11f, -0.196f), 0.002f, 3, White); m.Ball(new Vector3(i.Cx, y - 0.12f, -0.196f), 0.012f, White, 6, 4); } }
        }
        static readonly float[] DrapeY = { 1, 0.66f, 0.44f, 0.38f, 0.18f, 0 }, DrapeW = { 1, 0.80f, 0.46f, 0.44f, 0.58f, 0.64f };
        void Drape(float x, float w, float y0, float y1, float z, int dir, in Stuff c)
        {
            int K = det == 3 ? 9 : 4; Vector3 P(int j, int r) { float u = j / (float)K; return new Vector3(x + dir * u * w * DrapeW[r], Mathf.Lerp(y0, y1, DrapeY[r]), z + ((j & 1) == 0 ? 0.017f : -0.017f) * (r == 2 || r == 3 ? 0.6f : 1)); }
            for (int j = 0; j < K; j++) for (int r = 0; r < 5; r++) { m.Free(P(j, r), P(j, r + 1), P(j + 1, r + 1), P(j + 1, r), Out, c, (j & 1) == 0 ? 1f : 0.86f); if (through) m.Free(P(j, r), P(j, r + 1), P(j + 1, r + 1), P(j + 1, r), -Out, c, (j & 1) == 0 ? 0.86f : 1f); }
        }
        void Folds(float x0, float x1, float y0, float y1, float z, in Stuff c)
        {
            int K = det == 3 ? Mathf.Clamp((int)((x1 - x0) / 0.07f), 4, 18) : 4; for (int j = 0; j < K; j++) { float a = Mathf.Lerp(x0, x1, j / (float)K), b = Mathf.Lerp(x0, x1, (j + 1f) / K), za = z + ((j & 1) == 0 ? 0.011f : -0.011f), zb = z * 2 - za; m.Free(new Vector3(a, y0, za), new Vector3(a, y1, za), new Vector3(b, y1, zb), new Vector3(b, y0, zb), Out, c, (j & 1) == 0 ? 1f : 0.9f); if (through) m.Free(new Vector3(a, y0, za), new Vector3(a, y1, za), new Vector3(b, y1, zb), new Vector3(b, y0, zb), -Out, c, (j & 1) == 0 ? 0.9f : 1f); }
        }
        /// <summary>On the inside sill: 1 a plant, 2 a little lamp, 3 a vase of tulips, 4 a cat, 5 two candlesticks, 6 a row of pots.</summary>
        void OnSill(int kind, Hole i, byte id)
        {
            float y = i.y0 + 0.001f, z = -0.235f, x = Mathf.Lerp(i.x0 + 0.14f, i.x1 - 0.14f, dice.F()); var at = new Vector3(x, y, z);
            if (kind == 1) Pot(at, 0.062f, 0.11f, dice.I(3), 16); else if (kind == 6) for (int k = 0; k < 3; k++) Pot(new Vector3(Mathf.Lerp(i.x0 + 0.1f, i.x1 - 0.1f, k / 2f), y, z), 0.048f, 0.085f, dice.I(3), 9);
            else if (kind == 2) { m.Turned(at, Mason.Cut(0.05f, 0, 0.05f, 0.012f, 0.02f, 0.03f, 0.028f, 0.08f, 0.012f, 0.12f, 0.01f, 0.17f), 8, Brass); m.Turned(at, Mason.Cut(0.085f, 0.15f, 0.05f, 0.27f, 0, 0.262f), 12, new Stuff(Stuff.Hex("F3D9A4"), Stuff.Veil, 2, id)); }
            else if (kind == 3) { m.Turned(at, Mason.Cut(0.028f, 0, 0.045f, 0.05f, 0.036f, 0.11f, 0.022f, 0.14f, 0.03f, 0.16f), 10, S("5E86A8", Stuff.Plaster)); Tulips(at + Upw * 0.15f, 6, 0.16f); }
            else if (kind == 5) for (int k = -1; k <= 1; k += 2) { var p = new Vector3(i.Cx + k * i.W * 0.28f, y, z); m.Turned(p, Mason.Cut(0.04f, 0, 0.036f, 0.012f, 0.01f, 0.03f, 0.014f, 0.07f, 0.008f, 0.11f, 0.02f, 0.125f), 8, Brass); m.Turned(p, Mason.Cut(0.010f, 0.125f, 0.010f, 0.23f, 0, 0.235f), 6, S("F6EEDC", Stuff.Plaster)); }
            else if (kind == 4) { int way = dice.P(0.5f) ? 1 : -1; var fur = dice.Of(Cats); if (!livelyCats) Cat(at, way, fur); }      // (where one can go in, a cat in the window is a cat, not a carving of one)
        }
        static readonly Color32[] Cats = Stuff.Hexes("3A3432 C9803E 8F8578 EFE6D8 5A5048");
        void Cat(Vector3 p, int dir, Color32 fur)
        {
            var c = new Stuff(fur, Stuff.Cloth); m.Turned(p, Mason.Cut(0.075f, 0, 0.082f, 0.03f, 0.074f, 0.08f, 0.052f, 0.14f, 0.038f, 0.18f, 0, 0.2f), 10, c); var h = p + new Vector3(dir * 0.012f, 0.215f, 0.02f); m.Ball(h, 0.047f, c, 9, 6); m.Ball(h + new Vector3(0, -0.012f, 0.036f), 0.02f, c, 6, 4);
            for (int k = -1; k <= 1; k += 2) { m.Turned(h + new Vector3(k * 0.026f, 0.03f, 0), Mason.Cut(0.017f, 0, 0, 0.036f), 4, c); m.Ball(h + new Vector3(k * 0.017f, 0.006f, 0.042f), 0.0065f, S("E6C14E", Stuff.Metal), 5, 3); m.Ball(p + new Vector3(k * 0.025f, 0.015f, 0.07f), 0.02f, c, 6, 4); }
            var t = new List<Vector3>(); for (int k = 0; k <= 7; k++) { float a = k / 7f; t.Add(p + new Vector3(dir * (0.07f + 0.05f * Mathf.Sin(a * 2.6f)), 0.02f + 0.005f * k, 0.02f + a * 0.06f)); } m.Bar(t, 0.013f, 6, c);
        }

        /// <summary>What is over a window: 0 bricks on end, 1 a stone with its keystone, 2 a hood on brackets, 3 a moulded band all round, 5 nothing.</summary>
        protected void Head(Hole h, in Look k)
        {
            if (det == 0 || k.top == 5) return; bool arch = h.rise > 0.001f;
            if (k.top == 0)
            {
                m.swap = true; var b = k.wall.Dark(0.93f);
                if (!arch) m.Quad(new Vector3(h.x0 - 0.02f, h.y1, 0.007f), new Vector3(h.x0 - 0.10f, h.y1 + 0.23f, 0.007f), new Vector3(h.x1 + 0.10f, h.y1 + 0.23f, 0.007f), new Vector3(h.x1 + 0.02f, h.y1, 0.007f), Out, b);
                else { var e = h.Edge(det == 3 ? 12 : 6); e.RemoveAt(0); e.RemoveAt(e.Count - 1); m.Run(e, Out, det == 3 ? Mason.Cut(0.22f, 0, 0.22f, 0.012f, 0, 0.012f, 0, 0) : Mason.Cut(0.22f, 0.016f, 0, 0.016f), b, false); }
                m.swap = false; if (arch && det > 1) m.Box(h.Cx - 0.07f, h.Cx + 0.07f, h.y1 - 0.02f, h.y1 + 0.27f, 0, 0.04f, k.head, 0.008f);
            }
            else if (k.top == 1)
            {
                if (arch) { var e = h.Edge(Seg); e.RemoveAt(0); e.RemoveAt(e.Count - 1); m.Band(e, 0.17f, 0.03f, k.head); } else m.Box(h.x0 - 0.12f, h.x1 + 0.12f, h.y1, h.y1 + 0.20f, 0, 0.022f, k.head, det == 3 ? 0.008f : 0);
                if (det > 1) { float y = h.y1 - 0.015f; m.Plate(new[] { new Vector2(h.Cx - 0.075f, y), new Vector2(h.Cx - 0.11f, y + 0.27f), new Vector2(h.Cx + 0.11f, y + 0.27f), new Vector2(h.Cx + 0.075f, y) }, 0, 0.05f, k.head); }
            }
            else if (k.top == 2)
            {
                float y = h.y1 + 0.17f; if (det > 1) { m.Band(h.Edge(Seg), 0.13f, 0.03f, k.head); for (int s = -1; s <= 1; s += 2) Console(h.Cx + s * (h.W / 2 + 0.065f), y, 0.10f, 0.20f, 0.10f, k.head); }
                m.Cornice(h.x0 - 0.17f, h.x1 + 0.17f, y, 0, det == 3 ? Mason.Crown(0.13f, 0.15f) : Mason.Cut(0, 0, 0.13f, 0.05f, 0.15f, 0.13f, 0, 0.14f), k.head, 0.01f, 0.01f);
            }
            else if (det > 1) m.Band(h.Edge(Seg, 0, 0), 0.12f, 0.035f, k.head, 0.012f);
            else m.Box(h.x0 - 0.12f, h.x1 + 0.12f, h.y1, h.y1 + 0.12f, 0, 0.035f, k.head);
        }
        /// <summary>A scrolled bracket under a cornice, hanging from y: w wide, h high, out by o.</summary>
        protected void Console(float x, float y, float w, float h, float o, in Stuff s)
        {
            if (det < 2) { if (det == 1 && h > 0.4f) m.Box(x - w / 2, x + w / 2, y - h, y, 0, o * 0.8f, s, 0, Mason.L | Mason.R | Mason.Dn); return; }
            int n = det == 3 ? 10 : 3; Vector3 P(float u, float side, float lift = 0) { float z = o * (0.28f + 0.72f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(u * Mathf.PI * 0.5f)), 1.6f)) + o * 0.12f * Mathf.Sin(u * Mathf.PI * 2f); return new Vector3(x + side * w / 2, y - u * h, z + lift); }
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n, b = (i + 1f) / n; m.Free(P(a, -1), P(a, 1), P(b, 1), P(b, -1), new Vector3(0, -0.4f, 1), s); for (int e = -1; e <= 1; e += 2) m.Quad(P(a, e), P(b, e), new Vector3(x + e * w / 2, y - b * h, 0), new Vector3(x + e * w / 2, y - a * h, 0), new Vector3(e, 0, 0), s);
                if (det == 3) m.Free(P(a, -0.3f, 0.012f), P(a, 0.3f, 0.012f), P(b, 0.3f, 0.012f), P(b, -0.3f, 0.012f), new Vector3(0, -0.4f, 1), s);
            }
            var q = P(1, 0); m.Quad(new Vector3(x - w / 2, y - h, 0), new Vector3(x + w / 2, y - h, 0), new Vector3(x + w / 2, y - h, q.z), new Vector3(x - w / 2, y - h, q.z), Vector3.down, s);
            if (det == 3) { var was = m.Here; for (int e = -1; e <= 1; e += 2) { m.Onto(new Vector3(x + e * w / 2, y - h * 0.16f, o * 0.62f), new Vector3(0, 0, 1), new Vector3(e, 0, 0)); m.Turned(Vector3.zero, Mason.Cut(h * 0.13f, 0, h * 0.13f, 0.008f, h * 0.08f, 0.012f, h * 0.05f, 0.006f, 0, 0.012f), 12, s); m.Here = was; } }
        }

        // ------------------------------------------------------------------ doors

        /// <summary>A front door with the light over it. h: the whole opening. kind: 0 six panels, 1 two leaves, 2 glass in the upper half, 3 planks.</summary>
        protected void Door(Hole h, int kind, in Stuff paint, in Look k, byte id, float leafHigh = 2.18f)
        {
            float yt = Mathf.Min(h.y1 - h.rise - 0.02f, h.y0 + leafHigh); bool fan = h.y1 - yt > 0.28f; if (!fan) yt = h.y1 - 0.085f;
            if (det <= 1)
            {
                if (through) return; if (det == 1) m.Quad(new Vector3(h.x0, h.y0, 0.012f), new Vector3(h.x0, h.y1, 0.012f), new Vector3(h.x1, h.y1, 0.012f), new Vector3(h.x1, h.y0, 0.012f), Out, k.frame);
                m.Quad(new Vector3(h.x0 + 0.1f, h.y0, 0.02f), new Vector3(h.x0 + 0.1f, yt, 0.02f), new Vector3(h.x1 - 0.1f, yt, 0.02f), new Vector3(h.x1 - 0.1f, h.y0, 0.02f), Out, paint);
                if (fan) m.Quad(new Vector3(h.x0 + 0.1f, yt + 0.08f, 0.02f), new Vector3(h.x0 + 0.1f, h.y1 - 0.08f, 0.02f), new Vector3(h.x1 - 0.1f, h.y1 - 0.08f, 0.02f), new Vector3(h.x1 - 0.1f, yt + 0.08f, 0.02f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 1), new Vector2(3, 1), new Vector2(3, 0), new Stuff(k.sash.c, Stuff.Glass, 3 | 1 << 3, id)); return;
            }
            const float fw = 0.085f; int seg = Seg; m.Reveal(h, 0, 0.12f, k.wall, seg, false); m.Run(h.Edge(seg, -fw, -0.12f), Out, det == 3 ? FrameCut : FrameCut2, k.frame, false); float x0 = h.x0 + fw, x1 = h.x1 - fw, z = -0.13f;
            m.Box(h.x0 - 0.03f, h.x1 + 0.03f, h.y0 - 0.06f, h.y0 + 0.025f, through ? -deep : -0.18f, 0.057f, Blue, 0.01f, Mason.All);      // (a little further out than the foot of the wall)
            if (through) { m.Reveal(new Hole(x0, x1, h.y0, yt), -0.174f, deep - 0.174f, inside, seg, false); var was = Behind(-0.17f); m.Box(-h.x1, -x1, h.y0, h.y1, 0, 0.004f, k.frame); m.Box(-x0, -h.x0, h.y0, h.y1, 0, 0.004f, k.frame); m.Here = was; }
            if (fan) { m.Box(x0, x1, yt, yt + 0.085f, -0.17f, -0.055f, k.frame, 0.008f, Mason.Up | Mason.Dn); if (det == 3) m.Cornice(x0, x1, yt + 0.02f, -0.055f, Mason.Ledge(0.05f, 0.035f), k.frame); Fanlight(new Hole(x0, x1, yt + 0.085f, h.y1 - fw, h.rise > 0.001f ? Mathf.Max(0.015f, h.rise - fw) : 0), k, id); }
            float y0 = h.y0 + 0.025f; if (through) return; if (kind == 1 ? Leafed(x0, (x0 + x1) / 2 - 0.002f, y0, yt, z, paint, false) & Leafed((x0 + x1) / 2 + 0.002f, x1, y0, yt, z, paint, true) : Leafed(x0, x1, y0, yt, z, paint, true)) return;
            if (kind == 1) { float c = (x0 + x1) / 2; Leaf(x0, c, y0, yt, z, 1, paint, false, id); Leaf(c, x1, y0, yt, z, 1, paint, true, id); m.Box(c - 0.022f, c + 0.022f, y0, yt, z, z + 0.022f, paint, 0.008f, Mason.L | Mason.R); }
            else Leaf(x0, x1, y0, yt, z, kind == 3 ? 0 : kind == 2 ? -2 : 2, paint, true, id);
        }
        /// <summary>A builder with doors of its own kind draws the leaf himself (its face at z, its knob on the left or not).</summary>
        protected virtual bool Leafed(float x0, float x1, float y0, float y1, float z, in Stuff paint, bool knob) => false;
        static readonly Vector2[] PanelCut = Mason.Cut(0.036f, 0, 0.032f, 0.013f, 0.022f, 0.017f, 0.010f, 0.010f, 0, 0.001f);
        /// <summary>cols: panels side by side (0: planks; -2: glass above).</summary>
        protected void Leaf(float x0, float x1, float y0, float y1, float z, int cols, in Stuff p, bool knob, byte id)
        {
            float w = x1 - x0, h = y1 - y0; bool wasLeaf = m.leaf; m.leaf = m.edges; m.leafX = knob ? x0 + 0.062f : x1 - 0.062f; m.leafY = y0;
            if (cols == 0)
            {
                var b = p.As(Stuff.Boards); m.Quad(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Out, b); for (int i = 0; i < 2; i++) { float y = y0 + h * (0.16f + 0.64f * i); m.Box(x0 + 0.03f, x1 - 0.16f, y - 0.028f, y + 0.028f, z, z + 0.008f, Iron, 0.004f); if (det == 3) for (int q = 0; q < 4; q++) m.Ball(new Vector3(x0 + 0.1f + q * (w - 0.32f) / 3, y, z + 0.009f), 0.011f, Iron, 6, 3); }
            }
            else
            {
                m.Quad(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Out, p); int n = Mathf.Abs(cols); float st = 0.11f, pw = (w - st * (n + 1)) / n; var rows = cols == -2 ? new[] { (0.10f, 0.40f), (0.50f, 0.95f) } : new[] { (0.10f, 0.36f), (0.485f, 0.60f), (0.655f, 0.95f) };
                for (int r = 0; r < rows.Length; r++) for (int c = 0; c < n; c++)
                {
                    var a = new Hole(x0 + st + c * (pw + st), x0 + st + c * (pw + st) + pw, y0 + h * rows[r].Item1, y0 + h * rows[r].Item2); bool glass = cols == -2 && r == 1; var e = a.Edge(2, -0.034f, z, true);
                    if (glass) { a = new Hole(x0 + st, x1 - st, a.y0, a.y1); if (c > 0) continue; e = a.Edge(2, -0.034f, z, true); }
                    m.Run(e, Out, det == 3 ? PanelCut : Mason.Cut(0.036f, 0, 0.024f, 0.016f, 0, 0.001f), p, false, true);
                    if (glass) { m.Quad(new Vector3(a.x0 + 0.03f, a.y0 + 0.03f, z + 0.002f), new Vector3(a.x0 + 0.03f, a.y1 - 0.03f, z + 0.002f), new Vector3(a.x1 - 0.03f, a.y1 - 0.03f, z + 0.002f), new Vector3(a.x1 - 0.03f, a.y0 + 0.03f, z + 0.002f), Out, Out, Out, Out, new Vector2(0.02f, 0.02f), new Vector2(0.02f, 0.98f), new Vector2(0.98f, 0.98f), new Vector2(0.98f, 0.02f), new Stuff(k0, Stuff.Glass, 1 | 1 << 3, id)); Grille(a, z + 0.016f); }
                    else if (det == 3) m.Box(a.x0 + 0.055f, a.x1 - 0.055f, a.y0 + 0.055f, a.y1 - 0.055f, z, z + 0.009f, p, 0.02f);
                }
            }
            m.leaf = wasLeaf; if (det < 3) return; float ky = y0 + 1.02f, kx = knob ? x0 + 0.062f : x1 - 0.062f; var was = m.Here;
            m.Onto(new Vector3(kx, ky, z), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.032f, 0, 0.030f, 0.006f, 0.010f, 0.010f, 0.009f, 0.028f, 0.024f, 0.036f, 0.029f, 0.050f, 0.020f, 0.064f, 0, 0.067f), 10, Brass); m.Here = was;
            m.Box(kx - 0.016f, kx + 0.016f, ky - 0.16f, ky - 0.07f, z, z + 0.004f, Brass, 0.002f); if (!knob || cols == 0) return;
            float cx = (x0 + x1) / 2; m.Box(cx - 0.125f, cx + 0.125f, y0 + h * 0.425f - 0.033f, y0 + h * 0.425f + 0.033f, z, z + 0.007f, Brass, 0.004f); m.Box(cx - 0.10f, cx + 0.10f, y0 + h * 0.425f - 0.018f, y0 + h * 0.425f + 0.016f, z, z + 0.012f, Brass, 0.004f);
            if (cols > 0) { float y = y0 + h * 0.80f; m.Onto(new Vector3(cx, y, z), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.036f, 0, 0.034f, 0.010f, 0.018f, 0.022f, 0, 0.026f), 10, Brass); m.Here = was; var ring = new List<Vector3>(); for (int i = 0; i <= 12; i++) { float a = i / 12f * Mathf.PI * 2; ring.Add(new Vector3(cx + Mathf.Sin(a) * 0.044f, y - 0.052f + Mathf.Cos(a) * 0.044f, z + 0.026f)); } m.Bar(ring, 0.0065f, 6, Brass, false); }
        }
        static readonly Color32 k0 = new Color32(240, 236, 226, 255);
        void Grille(Hole a, float z)
        {
            if (det < 3) return; int n = 5; for (int i = 1; i < n; i++) { float x = Mathf.Lerp(a.x0, a.x1, i / (float)n); m.Bar(new Vector3(x, a.y0 + 0.02f, z), new Vector3(x, a.y1 - 0.02f, z), 0.006f, 5, Iron); }
            foreach (float f in new[] { 0.28f, 0.72f }) { float y = Mathf.Lerp(a.y0, a.y1, f); for (int i = 0; i < n; i++) Ring(new Vector3((Mathf.Lerp(a.x0, a.x1, (i + 0.5f) / n)), y, z), a.W / n * 0.46f, 0.005f, Iron, 10); }
        }
        protected void Ring(Vector3 c, float r, float t, in Stuff s, int n = 10) { var p = new List<Vector3>(); for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2; p.Add(c + new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0)); } m.Bar(p, t, 3, s, false); }
        /// <summary>The light over a door: carved tracery, and a lantern burning behind it.</summary>
        void Fanlight(Hole g, in Look k, byte id)
        {
            m.Run(g.Edge(Seg, -0.04f, -0.12f, true), Out, det == 3 ? SashCut : SashCut2, k.sash, false, true); var i = new Hole(g.x0 + 0.04f, g.x1 - 0.04f, g.y0 + 0.04f, g.y1 - 0.04f, g.rise > 0.001f ? Mathf.Max(0.01f, g.rise - 0.04f) : 0); Clear(i, -0.128f, 1, 1); m.Reveal(i, -0.133f, 0.197f, Inner, Seg);
            Portal(i, through ? 0.01f - deep : -0.33f, new Hole(i.x0 - 0.25f, i.x1 + 0.25f, i.y0 - 2.4f, i.y1 + 0.35f), Hall, id); if (det < 3) return; float z = -0.112f; int kind = dice.I(4); var s = k.sash; Vector3 c = new Vector3(i.Cx, i.y0, z);
            if (kind == 0) for (int q = 0; q <= 6; q++) { float a = Mathf.PI * q / 6; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); float far = Mathf.Min(Mathf.Abs(d.x) > 0.01f ? i.W / 2 / Mathf.Abs(d.x) : 9, d.y > 0.01f ? i.H / d.y : 9); if (q > 0 && q < 6) m.Bar(c + d * 0.12f, c + d * far, 0.008f, 5, s); if (q < 6) { float b = Mathf.PI * (q + 1) / 6; m.Bar(c + d * 0.12f, c + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * 0.12f, 0.009f, 5, s); } }
            else if (kind == 1) { float r = i.H * 0.42f; int n = Mathf.Max(2, Mathf.RoundToInt(i.W / (r * 1.5f))); for (int q = 0; q < n; q++) Ring(new Vector3(Mathf.Lerp(i.x0 + r, i.x1 - r, n == 1 ? 0.5f : q / (n - 1f)), i.y0 + i.H / 2, z), r, 0.009f, s, 18); }
            else if (kind == 2) { for (int e = -1; e <= 1; e += 2) { var p = new List<Vector3>(); for (int q = 0; q <= 14; q++) { float a = q / 14f; p.Add(new Vector3(Mathf.Lerp(i.x0, i.x1, a), i.y0 + i.H * (0.5f + e * 0.40f * Mathf.Cos(a * Mathf.PI * 2)), z)); } m.Bar(p, 0.009f, 5, s); } Ring(new Vector3(i.Cx, i.y0 + i.H / 2, z), i.H * 0.2f, 0.009f, s, 14); }
            else { for (int q = 1; q < 4; q++) { float x = Mathf.Lerp(i.x0, i.x1, q / 4f); m.Bar(new Vector3(x, i.y0, z), new Vector3(x, i.TopAt(x), z), 0.009f, 5, s); } }
            if (dice.P(0.55f) && i.H > 0.4f) Lantern(new Vector3(i.Cx, i.y0 + i.H * 0.24f, -0.225f), 0.8f, false);
        }
        public const byte Hall = 7;

        /// <summary>The figures of a house's number on its little enamel plate.</summary>
        protected void Number(Vector3 at, int n, float h = 0.075f)
        {
            if (det < 3) return; string s = n.ToString(); float w = h * 0.62f, all = s.Length * w; m.Box(at.x - all / 2 - 0.03f, at.x + all / 2 + 0.03f, at.y - h * 0.5f - 0.025f, at.y + h * 0.5f + 0.025f, at.z, at.z + 0.008f, S("27496D", Stuff.Metal), 0.006f);
            for (int i = 0; i < s.Length; i++) foreach (var p in Digits[s[i] - '0']) { var q = new Vector2[p.Length]; for (int j = 0; j < p.Length; j++) q[j] = new Vector2(at.x - all / 2 + (i + 0.5f) * w + p[j].x * h * 0.25f, at.y + p[j].y * h * 0.5f); m.Stroke(q, h * 0.14f, at.z + 0.0105f, White.As(Stuff.Plaster)); }
        }
        static Vector2[] Arc(float cx, float cy, float rx, float ry, float a0, float a1, int n) { var r = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad; r[i] = new Vector2(cx + Mathf.Sin(a) * rx, cy + Mathf.Cos(a) * ry); } return r; }
        static Vector2[] Pts(params float[] a) => Mason.Cut(a);
        static readonly Vector2[][][] Digits =
        {
            new[] { Arc(0, 0, 0.85f, 1, 0, 360, 16) }, new[] { Pts(-0.5f, 0.6f, 0.1f, 1, 0.1f, -1) }, new[] { Arc(0, 0.45f, 0.8f, 0.55f, -80, 130, 9), Pts(0.6f, 0.1f, -0.85f, -0.9f, 0.9f, -0.9f) }, new[] { Arc(0, 0.5f, 0.75f, 0.5f, -70, 180, 9), Arc(0, -0.48f, 0.85f, 0.52f, 0, 250, 10) }, new[] { Pts(0.35f, -1, 0.35f, 1, -0.9f, -0.35f, 0.95f, -0.35f) },
            new[] { Pts(0.75f, 0.9f, -0.6f, 0.9f, -0.7f, 0.05f), Arc(0, -0.35f, 0.85f, 0.62f, -55, 235, 10) }, new[] { Arc(0, -0.4f, 0.8f, 0.58f, 0, 360, 12), Arc(0.5f, -0.35f, 1.28f, 1.35f, -88, -5, 7) }, new[] { Pts(-0.85f, 0.9f, 0.85f, 0.9f, -0.15f, -1) }, new[] { Arc(0, 0.5f, 0.68f, 0.48f, 0, 360, 12), Arc(0, -0.5f, 0.85f, 0.5f, 0, 360, 12) }, new[] { Arc(0, 0.4f, 0.8f, 0.58f, 0, 360, 12), Arc(-0.5f, 0.35f, 1.28f, 1.35f, 92, 175, 7) },
        };

        // ------------------------------------------------------------------ iron and light

        /// <summary>A six-sided lantern standing at a place (s: its size), with its bracket from the wall.</summary>
        protected void Lantern(Vector3 p, float s, bool bracket, float reach = 0.24f)
        {
            if (det < 2) return; var glow = dark ? new Stuff(Stuff.Hex("6E6A60"), Stuff.Metal) : new Stuff(Stuff.Hex("FFE9BE"), Stuff.Lamp); m.Turned(p, Mason.Cut(0.052f * s, 0, 0.088f * s, 0.20f * s), 6, glow); m.Turned(p, Mason.Cut(0, -0.035f * s, 0.02f * s, -0.02f * s, 0.058f * s, -0.012f * s, 0.058f * s, 0.004f * s), 6, Iron); m.Turned(p + Upw * (0.2f * s), Mason.Cut(0, -0.004f * s, 0.106f * s, -0.004f * s, 0.106f * s, 0.006f * s, 0.062f * s, 0.065f * s, 0.024f * s, 0.09f * s, 0.03f * s, 0.11f * s, 0.008f * s, 0.125f * s, 0, 0.16f * s), 6, Iron);
            if (det == 3) for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); m.Bar(p + d * 0.053f * s, p + d * 0.09f * s + Upw * 0.2f * s, 0.006f * s, 4, Iron); }
            if (!bracket) return; float z0 = p.z - reach; var c = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float a = i / 10f; c.Add(new Vector3(p.x, p.y + 0.36f * s + 0.17f * s * Mathf.Sin(a * Mathf.PI) - 0.02f * a, Mathf.Lerp(z0, p.z, a))); } m.Bar(c, 0.011f, 5, Iron);
            m.Box(p.x - 0.03f, p.x + 0.03f, p.y + 0.14f * s, p.y + 0.5f * s, z0, z0 + 0.012f, Iron, 0.004f); if (det == 3) { var q = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float a = i / 14f * 4.2f, r = reach * 0.30f * (1 - i / 22f); q.Add(new Vector3(p.x, p.y + 0.30f * s - r * Mathf.Cos(a) * 0.9f, z0 + reach * 0.34f + r * Mathf.Sin(a))); } m.Bar(q, 0.008f, 5, Iron); }
            spots.Add(new Spot { what = Spot.Is.Light, at = m.At(p + Upw * 0.1f * s), c = glow.c, n = 1, yaw = Facing }); if (!dark) m.Halo(p + Upw * 0.1f * s, 0.95f, glow.c);
        }

        /// <summary>An iron railing along some steps or a landing. foot: where it stands, in order. style 0 plain, 1 rings, 2 knops, 3 scrolls.</summary>
        protected void Rail(IList<Vector3> foot, float high, int style, in Stuff knob)
        {
            if (det == 0) return; int seg = det == 3 ? 6 : 4; Vector3 H = Upw * high;
            for (int i = 0; i + 1 < foot.Count; i++)
            {
                Vector3 a = foot[i], b = foot[i + 1]; float len = (b - a).magnitude; if (len < 0.05f) continue; m.Bar(new[] { a + H, b + H }, 0.021f, det == 1 ? 3 : seg, Iron, det > 1, -1, 0.55f); if (det < 2) continue; m.Bar(a + Upw * 0.09f, b + Upw * 0.09f, 0.011f, 4, Iron); if (style == 1 || style == 3) m.Bar(a + H - Upw * 0.13f, b + H - Upw * 0.13f, 0.009f, 4, Iron);
                float flat = new Vector2(b.x - a.x, b.z - a.z).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(flat / (det == 3 ? 0.115f : 0.23f))); var d = new Vector3(b.x - a.x, 0, b.z - a.z).normalized;
                for (int q = 1; q < n; q++) { var p = Vector3.Lerp(a, b, q / (float)n); m.Bar(p + Upw * 0.09f, p + H, 0.0075f, 4, Iron); if (det == 3 && style == 2 && q % 2 == 0) m.Turned(p + Upw * (high * 0.5f), Mason.Cut(0.008f, -0.035f, 0.02f, -0.012f, 0.02f, 0.012f, 0.008f, 0.035f), 6, knob); }
                if (det == 3 && style == 1) { var was = m.Here; for (int q = 0; q < n; q++) { var p = Vector3.Lerp(a, b, (q + 0.5f) / n) + H - Upw * 0.065f; m.Onto(p, d, Upw); Ring(Vector3.zero, 0.048f, 0.006f, Iron, 8); m.Here = was; } }
                if (det == 3 && style == 3) { var was = m.Here; for (int q = 1; q < n; q += 3) { var p = Vector3.Lerp(a, b, q / (float)n) + Upw * (high * 0.48f); m.Onto(p, d, Upw); foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) { var c = new List<Vector3>(); for (int j = 0; j <= 7; j++) { float t = j / 7f * 4.4f, r = 0.052f * (1 - j / 11f); c.Add(new Vector3(e * (0.056f - r * Mathf.Cos(t)), f * (0.072f + r * Mathf.Sin(t)), 0)); } m.Bar(c, 0.0055f, 3, Iron, false); } m.Here = was; } }
            }
            for (int i = 0; i < foot.Count; i++) { var p = foot[i]; m.Bar(p, p + H + Upw * 0.04f, 0.023f, det == 1 ? 3 : seg, Iron); if (det > 1) m.Turned(p, Mason.Cut(0.045f, 0, 0.042f, 0.03f, 0.024f, 0.05f), 8, Iron); if (det > 1) m.Turned(p + H, Mason.Cut(0.026f, 0.02f, 0.034f, 0.035f, 0.018f, 0.05f, 0.03f, 0.07f, 0.042f, 0.10f, 0.03f, 0.128f, 0.008f, 0.142f, 0, 0.155f), 10, knob); }
        }

        /// <summary>An iron tie that holds a floor to the wall. kind: 0 curled at both ends, 1 a cross, 2 an S, 3 a fleur.</summary>
        protected void Anchor(float x, float y, int kind, float s = 1)
        {
            if (det == 0) return; if (det == 1) { m.Box(x - 0.025f * s, x + 0.025f * s, y - 0.3f * s, y + 0.3f * s, 0, 0.03f, Iron, 0, 0); return; }
            float z = 0.026f, r = 0.014f * s; int seg = det == 3 ? 4 : 3; m.Box(x - 0.028f * s, x + 0.028f * s, y - 0.028f * s, y + 0.028f * s, 0, 0.045f, Iron, 0.006f);
            void Curly(float cx, float cy, float rr, float a0, float turn, int dir) { var c = new List<Vector3>(); int n = det == 3 ? 8 : 4; for (int j = 0; j <= n; j++) { float q = j / (float)n, a = a0 + dir * q * turn, k = rr * (1 - q * 0.55f); c.Add(new Vector3(cx + Mathf.Cos(a) * k, cy + Mathf.Sin(a) * k, z)); } m.Bar(c, r * 0.85f, seg, Iron); }
            if (kind == 1) { for (int e = -1; e <= 1; e += 2) m.Bar(new[] { new Vector3(x - 0.2f * s, y - e * 0.24f * s, z), new Vector3(x, y, z), new Vector3(x + 0.2f * s, y + e * 0.24f * s, z) }, r, seg, Iron); }
            else if (kind == 2) { var c = new List<Vector3>(); for (int j = 0; j <= 16; j++) { float a = j / 16f * 2 - 1; c.Add(new Vector3(x + Mathf.Sin(a * Mathf.PI) * 0.13f * s, y + a * 0.30f * s, z)); } m.Bar(c, r, seg, Iron); }
            else { m.Bar(new Vector3(x, y - 0.26f * s, z), new Vector3(x, y + 0.26f * s, z), r, seg, Iron, true); for (int e = -1; e <= 1; e += 2) for (int f = -1; f <= 1; f += 2) if (kind == 0 || f > 0) Curly(x + e * 0.075f * s, y + f * 0.27f * s, 0.075f * s, e > 0 ? Mathf.PI : 0, 3.9f, -e * f); if (kind == 3) m.Turned(new Vector3(x, y + 0.25f * s, z), Mason.Cut(0.012f * s, 0, 0.034f * s, 0.05f * s, 0, 0.13f * s), 6, Iron); }
        }

        // ------------------------------------------------------------------ steps

        /// <summary>Steps straight up to a landing in front of a door at height y: w wide, landing deep, going out from the wall.</summary>
        protected void Steps(float cx, float w, float y, float land, in Stuff st, float go = 0.27f)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(y / 0.175f)); float rh = y / n, x0 = cx - w / 2, x1 = cx + w / 2;
            for (int i = 1; i <= n; i++) { float z1 = land + (n - i) * go, z0 = i == n ? 0 : z1 - go; Step(x0, x1, 0, i * rh, z0, z1, st, Mason.L | Mason.R); }
        }
        protected void Step(float x0, float x1, float y0, float y1, float z0, float z1, in Stuff st, int sides)
        {
            float t = Mathf.Min(0.055f, (y1 - y0) * 0.45f); if (det < 2) m.Box(x0, x1, y0, y1, z0, z1, st, 0, sides | Mason.Up);
            else { m.Box(x0 + ((sides & Mason.L) != 0 ? 0.02f : 0), x1 - ((sides & Mason.R) != 0 ? 0.02f : 0), y0, y1 - t, z0, z1 - 0.022f, st.Dark(0.94f), 0, sides); m.Box(x0, x1, y1 - t, y1, z0, z1, st, det == 3 ? 0.014f : 0, sides | Mason.Up | Mason.Dn); }
            Solid(x0, x1, y0 - 0.2f, y1, z0, z1);
        }
        protected void Solid(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            if (!solids) return; Vector3 a = m.At(new Vector3(x0, y0, z0)), b = m.At(new Vector3(x1, y1, z1)); spots.Add(new Spot { what = Spot.Is.Solid, at = (a + b) / 2, size = new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)) });
        }
        protected bool solids;

        // ------------------------------------------------------------------ plants

        static readonly Color32[] Blooms = Stuff.Hexes("E2484F F27BA5 FFFFFF F2C641 B06AC9 F08A3C 7A8FE0");
        protected Stuff Bloom(int i) => new Stuff(Blooms[i % Blooms.Length], Stuff.Leaf);
        static readonly Stuff Eye = S("F0C23C", Stuff.Leaf);
        Vector3 Any() { for (int i = 0; i < 8; i++) { var v = new Vector3(dice.R(-1, 1), dice.R(-1, 1), dice.R(-1, 1)); float q = v.sqrMagnitude; if (q < 1 && q > 0.02f) return v / Mathf.Sqrt(q); } return Upw; }
        /// <summary>A bush of leaves round a place (r: half its size each way), with flowers on its outside.</summary>
        protected void Bush(Vector3 c, Vector3 r, int leaves, int flowers, int bloom, float leaf = 0.055f, bool open = true)
        {
            for (int i = 0; i < leaves; i++) { var d = Any(); if (d.y < -0.3f && !open) d.y = -d.y; var p = c + Vector3.Scale(d, r) * dice.R(0.35f, 0.95f); var to = (d + Upw * 0.6f + Any() * 0.5f).normalized; float k = dice.R(0.72f, 1.12f); m.Leaf(p, to, (d + Any() * 0.6f).normalized, leaf * dice.R(0.8f, 1.3f), leaf * 0.36f, Green.Dark(Mathf.Min(1, k)), Mathf.Lerp(0.55f, 1, (p - c).magnitude / r.magnitude * 1.3f)); }
            for (int i = 0; i < flowers; i++) { var d = Any(); d.y = Mathf.Abs(d.y) * 0.9f; d.z = Mathf.Abs(d.z) * 0.8f + 0.15f; d = d.normalized; m.Flower(c + Vector3.Scale(d, r) * 1.02f, (d + Out * 0.3f).normalized, leaf * dice.R(0.42f, 0.62f), Bloom(bloom), Eye, dice.F() * 6); }
        }
        protected void Tulips(Vector3 p, int n, float h)
        {
            int c = dice.I(6); for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + dice.F(); var top = p + new Vector3(Mathf.Cos(a) * 0.05f * (0.4f + i / (float)n), h * dice.R(0.75f, 1.05f), Mathf.Sin(a) * 0.035f); m.Bar(p + new Vector3(Mathf.Cos(a) * 0.012f, -0.04f, Mathf.Sin(a) * 0.012f), top, 0.003f, 4, Green); m.Turned(top, Mason.Cut(0, 0, 0.014f, 0.006f, 0.0175f, 0.02f, 0.0135f, 0.036f, 0.005f, 0.043f), 6, Bloom(c)); if (i % 2 == 0) m.Leaf(p, (top - p + Any() * 0.05f).normalized, Out, h * 0.8f, 0.012f, Green);
            }
        }
        Dice Own(Vector3 p, int salt) { var w = m.At(p); return new Dice(Mathf.RoundToInt(w.x * 100) * 7919 ^ Mathf.RoundToInt(w.y * 100) * 104729 ^ Mathf.RoundToInt(w.z * 100) * 1299709 ^ salt); }
        /// <summary>A pot full of flowers, from the earth at its rim: a cushion of round leaves, close enough that no gap shows, and over it on stems of their own the flowers in heads,
        /// some still in bud; one kind stands up, one hangs over the rim all round.</summary>
        void Potful(Vector3 p, float r, int leaves)
        {
            int bloom = dice.I(7); bool hangs = dice.P(0.45f), near = det == 3, small = r < 0.10f; float wide = r * (hangs ? 1.62f : 1.42f), high = r * (hangs ? 1.05f : 1.45f); var c = p + Upw * (high * 0.42f); var green = Green.Dark(hangs ? 0.95f : 1f);
            float iw = wide * (near ? 0.66f : 0.56f), ih = high * (near ? 0.47f : 0.40f); m.Turned(c, Mason.Cut(0, -ih, iw * 0.72f, -ih * 0.70f, iw, 0, iw * 0.74f, ih * 0.68f, 0, ih), near ? 9 : 6, green.Dark(0.50f)); int n = near ? small ? 28 : leaves * 7 / 2 : small ? 12 : Mathf.Max(30, leaves * 5 / 4); float l = r * (near ? small ? 0.52f : 0.36f : small ? 0.90f : 0.62f);
            for (int i = 0; i < n; i++)
            {
                // (evenly round it, each a little out of its place)
                float up = 1 - 1.42f * (i + dice.F()) / n, a = i * 2.4f + dice.R(-0.35f, 0.35f), flat = Mathf.Sqrt(Mathf.Max(0, 1 - up * up)); var d = new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat); var at = c + new Vector3(d.x * wide, d.y * high * 0.72f, d.z * wide) * dice.R(0.62f, 0.93f);
                if (up < 0 && !hangs) at.y = Mathf.Max(at.y, p.y + r * 0.02f); if (hangs && up < 0.15f) at.y -= r * dice.R(0.1f, 0.75f) * (0.15f - up);
                var way = (new Vector3(d.x, hangs ? -0.35f : 0.25f, d.z) + Any() * 0.45f).normalized; m.Leaf(at, way, (d + Upw * 0.45f + Any() * 0.25f).normalized, l * dice.R(0.78f, 1.18f), l * 0.47f, green.Dark(dice.R(0.76f, 1.06f)), Mathf.Lerp(0.62f, 1, (up + 0.42f) / 1.1f));
            }
            int heads = small ? 4 : near ? hangs ? 26 : 9 : hangs ? 12 : 7; float f = Mathf.Clamp(r * 0.15f, 0.012f, 0.026f); var petal = Bloom(bloom); var other = dice.P(0.3f) ? Bloom(bloom + 2) : petal.Dark(0.92f);
            for (int i = 0; i < heads; i++)
            {
                float up = 1 - (hangs ? 1.15f : 0.80f) * (i + dice.R(0.2f, 0.8f)) / heads, a = i * 2.4f + dice.R(-0.3f, 0.3f), flat = Mathf.Sqrt(Mathf.Max(0, 1 - up * up)); var d = new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat); var on = c + new Vector3(d.x * wide * 0.92f, d.y * high * 0.74f, d.z * wide * 0.92f); if (hangs && up < 0.15f) on.y -= r * 0.5f * (0.15f - up); var ink = i % 4 == 3 ? other : petal;
                if (hangs) { var face = (d + Upw * 0.25f + Any() * 0.25f).normalized; if (near) m.Flower(on + d * f * 0.8f, face, f * 1.45f * dice.R(0.85f, 1.1f), ink, Eye, a); else m.Flower(on + d * f, face, Mathf.Max(0.051f, r * 0.33f), ink, Eye, a); continue; }
                // (a head: a handful of flowers close together on one stem, looking out all ways)
                var stem = (d + Upw * 1.1f).normalized; var top = on + stem * (r * dice.R(0.32f, 0.62f)); if (near) m.Bar(on - stem * r * 0.3f, top, f * 0.11f, 4, Green.Dark(0.9f)); if (!near) { m.Flower(top, (stem + Out * 0.3f).normalized, Mathf.Max(0.052f, r * 0.42f), ink, ink.Dark(0.8f), a); continue; }
                m.Ball(top - stem * f * 0.4f, f * 0.95f, ink.Dark(0.62f), 6, 4); int k = small ? 4 : 8; for (int j = 0; j < k; j++) { float v = 1 - 1.25f * (j + 0.5f) / k, w = Mathf.Sqrt(Mathf.Max(0, 1 - v * v)); var x = Vector3.Cross(stem, Out).normalized; var y = Vector3.Cross(stem, x); var o = (stem * v + (x * Mathf.Cos(j * 2.4f) + y * Mathf.Sin(j * 2.4f)) * w).normalized; m.Flower(top + o * f * 1.25f - stem * f * 0.4f, o, f * dice.R(0.86f, 1.05f), ink, Eye, j); }
            }
            if (near && !small && !hangs) for (int i = 0; i < 3; i++) { float a = dice.R(0, 6.28f); var on = c + new Vector3(Mathf.Cos(a) * wide * 0.5f, high * 0.62f, Mathf.Sin(a) * wide * 0.5f); var top = on + new Vector3(Mathf.Cos(a) * r * 0.2f, r * 0.62f, Mathf.Sin(a) * r * 0.2f); m.Bar(on, top, f * 0.09f, 4, Green.Dark(0.9f)); for (int j = 0; j < 4; j++) m.Ball(top + Any() * f * 0.55f, f * 0.36f, petal.Dark(0.80f), 5, 3); }
        }
        /// <summary>A pot of leaves: long ones that rise and arch over on all sides, short broad ones round their foot.</summary>
        void Fountain(Vector3 p, float r, int leaves)
        {
            bool near = det == 3, small = r < 0.10f; int n = near ? small ? 18 : 34 : small ? 8 : 14; float tone = dice.R(0.82f, 1.05f); for (int i = 0; i < n; i++)
            {
                float q = (i + 0.5f) / n, a = i * 2.4f + dice.R(-0.3f, 0.3f), rise = Mathf.Lerp(1.35f, 0.30f, q) + dice.R(-0.1f, 0.1f), len = r * Mathf.Lerp(2.9f, 1.9f, q) * dice.R(0.85f, 1.1f), broad = len * (near ? 0.052f : 0.085f); var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var at = p + o * (r * 0.30f * q);
                // (each in three lengths that lean further and further over)
                var ink = Green.Dark(tone * dice.R(0.84f, 1.08f)); var side = Vector3.Cross(o, Upw); int parts = near ? 5 : 3; Vector3 was = at; float half = broad * 0.55f; for (int j = 1; j <= parts; j++) { float t = j / (float)parts, e = rise - 1.75f * t * t; var next = was + (o * Mathf.Cos(e) + Upw * Mathf.Sin(e)) * (len / parts); float w = j == parts ? broad * 0.05f : broad * Mathf.Sin(3.1416f * (0.22f + 0.70f * t)); var face = Vector3.Cross(next - was, side); if (face.y < 0) face = -face; Blade(was, next, side, half, w, face.normalized, ink.Dark(0.80f + 0.22f * t)); was = next; half = w; }
            }
            int low = near ? small ? 8 : 26 : small ? 4 : 10; for (int i = 0; i < low; i++) { float a = i * 2.4f + dice.R(-0.3f, 0.3f); var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); m.Leaf(p + o * r * dice.R(0.25f, 0.75f) + Upw * r * dice.R(0f, 0.25f), (o + Upw * dice.R(0.1f, 0.7f)).normalized, (Upw + o * 0.3f).normalized, r * dice.R(0.42f, 0.62f), r * 0.22f, Green.Dark(tone * dice.R(0.7f, 0.92f)), 0.85f); }
        }
        /// <summary>A length of a long leaf, folded a little along its middle, seen from both its sides.</summary>
        void Blade(Vector3 a, Vector3 b, Vector3 side, float wa, float wb, Vector3 face, in Stuff ink)
        {
            if (m.dry) return; var la = a + side * wa + face * wa * 0.35f; var ra = a - side * wa + face * wa * 0.35f; var lb = b + side * wb + face * wb * 0.35f; var rb = b - side * wb + face * wb * 0.35f; var nl = (face - side * 0.35f).normalized; var nr = (face + side * 0.35f).normalized;
            m.Quad(a, b, lb, la, nl, ink); m.Quad(a, b, rb, ra, nr, ink); m.Quad(a, b, lb, la, -nl, ink.Dark(0.86f)); m.Quad(a, b, rb, ra, -nr, ink.Dark(0.86f));
        }
        /// <summary>A pot with something growing in it: 0 leaves, 1 flowers, 2 a clipped ball.</summary>
        protected void Pot(Vector3 p, float r, float h, int kind, int leaves, Stuff? of = null)
        {
            var s = of ?? Clay; m.Turned(p, Mason.Cut(r * 0.68f, 0, r * 0.92f, h * 0.78f, r * 1.06f, h * 0.80f, r * 1.06f, h, r * 0.9f, h, r * 0.88f, h * 0.88f), det == 3 ? 12 : 8, s); m.Turned(p + Upw * (h * 0.88f), Mason.Cut(r * 0.9f, 0, 0, 0.004f), 8, Soil);
            if (kind == 2) { var c = p + Upw * (h + r * 1.1f); m.Bar(p + Upw * h * 0.8f, c + Upw * r, 0.012f, 5, S("7A5A40", Stuff.Wood)); Ballbush(c + Upw * r * 1.6f, r * 1.5f); return; }
            // (its own throws: the same plant however near one is, and nobody else's are used up)
            var was = dice; dice = Own(p, 311); if (kind == 1) Potful(p + Upw * h, r, leaves); else Fountain(p + Upw * h, r, leaves); dice = was;
        }
        protected void Ballbush(Vector3 c, float r) { m.Ball(c, r * 0.86f, Green.Dark(0.62f), det == 3 ? 10 : 7, det == 3 ? 7 : 5); int n = det == 3 ? 110 : 34; float l = det == 3 ? 0.3f : 0.5f; for (int i = 0; i < n; i++) { var d = Any(); m.Leaf(c + d * r * 0.82f, (d + Any() * 0.9f).normalized, d, r * l, r * l * 0.38f, Green.Dark(dice.R(0.72f, 1f)), 0.75f + 0.25f * d.y); } }
        /// <summary>A trough of flowers on a windowsill or a railing, some hanging over its edge.</summary>
        protected void FlowerBox(float x0, float x1, float y, float z, in Stuff box, int bloom)
        {
            float d = 0.19f, h = 0.16f; if (det < 2) { m.Box(x0, x1, y, y + h, z, z + d, box); m.Box(x0 + 0.02f, x1 - 0.02f, y + h * 0.7f, y + h + 0.14f, z - 0.02f, z + d + 0.05f, new Stuff(Color32.Lerp(Green.c, Blooms[bloom % 7], 0.4f), Stuff.Leaf), 0.03f); return; }
            m.Box(x0, x1, y, y + h - 0.012f, z, z + d, box, 0.01f); m.Box(x0 - 0.008f, x1 + 0.008f, y + h - 0.025f, y + h, z, z + d + 0.01f, box, 0.005f); m.Box(x0 + 0.012f, x1 - 0.012f, y + h - 0.004f, y + h + 0.007f, z, z + d - 0.012f, Soil, 0.005f);      // (the earth lies a little heaped inside its rim)
            for (float x = x0 + 0.14f; x < x1 - 0.05f && det == 3; x += (x1 - x0 - 0.28f) / 1.0001f) { var q = new List<Vector3>(); for (int i = 0; i <= 5; i++) { float a = i / 5f * 1.57f; q.Add(new Vector3(x, y - 0.14f + 0.14f * Mathf.Sin(a), z + (d - 0.03f) * (1 - Mathf.Cos(a)))); } m.Bar(q, 0.007f, 4, Iron); }
            int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.19f)); for (int i = 0; i < n; i++) { float x = Mathf.Lerp(x0 + 0.08f, x1 - 0.08f, (i + dice.R(0.2f, 0.8f)) / n); bool hang = dice.P(0.4f); int c = dice.P(0.8f) ? bloom : bloom + 2; if (det == 2 && i % 2 == 1) continue; if (det == 3) Bush(new Vector3(x, y + h + (hang ? 0 : 0.09f), z + d * (hang ? 0.95f : 0.5f)), hang ? new Vector3(0.11f, 0.17f, 0.07f) : new Vector3(0.12f, 0.12f, 0.1f), 28, 8, c, 0.06f); else Bush(new Vector3(x, y + h + 0.07f, z + d * 0.6f), new Vector3(0.2f, 0.14f, 0.11f), 8, 4, c, 0.13f); }
        }
        /// <summary>Something climbing up the wall from a place at its foot: 0 ivy, 1 a rose, 2 wisteria.</summary>
        protected void Climber(float x, float y0, float high, float spread, int kind, List<Hole> keep)
        {
            bool Free(float px, float py) { if (keep != null) foreach (var h in keep) if (px > h.x0 - 0.06f && px < h.x1 + 0.06f && py > h.y0 - 0.02f && py < h.y1 + 0.02f) return false; return true; }
            var was = dice; dice = Own(new Vector3(x, y0, 0), 577 + kind); int stems = kind == 0 ? 7 : kind == 1 ? 5 : 4, bloom = dice.I(3); var bark = S("7A6450", Stuff.Wood); var young = new Stuff(Color32.Lerp(bark.c, Green.c, 0.55f), Stuff.Leaf);
            for (int s = 0; s < stems; s++)
            {
                // (of a few ways up the wall the one that gets furthest: it goes round a window, and where it can't it ends below it, thin, in leaves)
                float to = (s / (stems - 1f) * 2 - 1) * spread, top = high * dice.R(0.7f, 1f) * (1 - 0.25f * Mathf.Abs(to) / Mathf.Max(spread, 0.01f)); List<Vector3> p = null; const int n = 18; var throws = new Dice(dice.I(1 << 20));
                for (int go = 0; go < 6 && (p == null || p.Count <= n); go++)
                {
                    float wob = throws.R(0, 6), off = go == 0 ? to : Mathf.Clamp(to + throws.R(-0.6f, 0.6f) * spread, -spread, spread), bend = throws.R(0.45f, 1.1f); var way = new List<Vector3>(); for (int i = 0; i <= n; i++) { float q = i / (float)n; var c = new Vector3(x + off * Mathf.Pow(q, bend) + (0.05f * Mathf.Sin(q * 8 + wob) + 0.025f * Mathf.Sin(q * 19 + wob * 2)) * Mathf.Min(1, q * 4), y0 + top * q, 0.020f + 0.008f * Mathf.Sin(q * 14 + wob)); if (i > 1 && !Free(c.x, c.y)) break; way.Add(c); }
                    if (p == null || way.Count > p.Count) p = way;
                }
                int last = p.Count - 1; if (last < 2) continue; float full = top / n, thick = kind == 0 ? 0.008f : kind == 1 ? 0.0115f : 0.017f; Vector3 On(float q) { float f = Mathf.Clamp(q, 0, 0.9999f) * last; int i = (int)f; return Vector3.Lerp(p[i], p[i + 1], f - i); }
                if (det >= 2) { int mid = Mathf.Max(1, last / 2); m.Bar(p.GetRange(0, mid + 1), thick, det == 3 ? 6 : 3, bark, false, -1, 1, thick * 0.58f); m.Bar(p.GetRange(mid, last - mid + 1), thick * 0.58f, det == 3 ? 5 : 3, young, false, -1, 1, 0.0016f); }
                if (det < 2) { for (int i = 1; i <= last; i += 2) { var c = p[i]; if (!Free(c.x, c.y)) continue; float r = 0.24f + 0.1f * Mathf.Sin(i + s * 2.1f); m.Quad(c + new Vector3(-r, -r * 0.9f, 0.04f), c + new Vector3(-r * 0.7f, r, 0.05f), c + new Vector3(r, r * 0.8f, 0.04f), c + new Vector3(r * 0.8f, -r, 0.05f), Out, kind == 2 && i % 4 == 1 ? new Stuff(Stuff.Hex("A988D8"), Stuff.Leaf) : Green.Dark(0.85f)); if (kind == 1) for (int k = 0; k < 2; k++) m.Flower(c + new Vector3(dice.R(-r, r) * 0.8f, dice.R(-r, r) * 0.8f, 0.075f), Out, 0.085f, Bloom(bloom), Eye, i + k); } continue; }
                if (kind == 1) { Rose(On, last * full, Free, bloom); continue; }
                float tall = last * full; int leaves = (int)(tall * (det == 3 ? 24 : 7)); for (int i = 0; i < leaves; i++)
                {
                    float q = dice.F(); var c = On(q) + new Vector3(dice.R(-0.13f, 0.13f), dice.R(-0.1f, 0.1f), dice.R(0.0f, 0.05f)); if (i < 5) c = On(1 - 0.04f * i) + new Vector3(dice.R(-0.03f, 0.03f), dice.R(0, 0.05f), 0.02f); if (!Free(c.x, c.y)) continue; float big = det == 3 ? 1.12f : 2.1f; var nn = new Vector3(dice.R(-0.5f, 0.5f), dice.R(0, 0.6f), 1).normalized;
                    m.Leaf(c, new Vector3(dice.R(-0.7f, 0.7f), -0.7f, 0.25f).normalized, nn, 0.085f * big * dice.R(0.7f, 1.2f), 0.034f * big, Green.Dark(dice.R(0.66f, 1f)), dice.R(0.75f, 1));
                    if (kind == 2 && i % (det == 3 ? 7 : 4) == 0) { var f = new Stuff(Stuff.Hex("AE8CDD"), Stuff.Leaf); int k = det == 3 ? 11 : 4; for (int j = 0; j < k; j++) { float u = j / (float)k, w = 0.05f * (1 - u); var e = c + new Vector3(Mathf.Cos(j * 2.4f) * w, -u * 0.30f, 0.05f + Mathf.Sin(j * 2.4f) * w * 0.7f); m.Leaf(e, new Vector3(Mathf.Cos(j * 2.4f), -0.5f, 0.6f).normalized, Out, 0.036f * big, 0.017f * big, f.Dark(1 - u * 0.25f)); } }
                }
            }
            dice = was;
        }
        /// <summary>What a climbing rose has on one of its canes: side shoots thin as wire that fork off to both sides and lie on the wall, leaves all along them, and at their ends
        /// the roses, three to six close together with a bud or two; an end without roses ends in leaves.</summary>
        void Rose(Func<float, Vector3> on, float tall, Func<float, float, bool> free, int bloom)
        {
            bool near = det == 3; var ink = Bloom(bloom); var wood = new Stuff(Color32.Lerp(Stuff.Hex("7A6450"), Green.c, 0.7f), Stuff.Leaf); float big = near ? 1 : 1.9f;
            void Leafy(Vector3 c, Vector3 way) { if (!free(c.x, c.y)) return; var nn = new Vector3(dice.R(-0.45f, 0.45f), dice.R(-0.1f, 0.55f), 1).normalized; m.Leaf(c, way.normalized, nn, 0.064f * big * dice.R(0.8f, 1.2f), 0.027f * big, Green.Dark(dice.R(0.68f, 1.02f)), dice.R(0.78f, 1)); }
            void Roses(Vector3 c, int n)
            {
                if (!free(c.x, c.y)) return; for (int i = 0; i < n; i++)
                {
                    float a = i * 2.4f + dice.F(), w = i == 0 ? 0 : 0.050f * Mathf.Sqrt(i) * dice.R(0.85f, 1.15f), r = (near ? 0.034f : 0.056f) * dice.R(0.80f, 1.12f); var at = c + new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w * 0.8f, 0.055f - 0.010f * i * 0.5f); var face = new Vector3(Mathf.Cos(a) * w * 9, Mathf.Sin(a) * w * 9 + 0.15f, 1).normalized; float tone = dice.R(0.90f, 1.05f);
                    m.Flower(at, face, r, ink.Dark(tone), Eye, a); if (near) m.Flower(at + face * r * 0.20f, face, r * 0.62f, ink.Dark(tone * 0.90f), Eye, a + 0.63f);      // (a full one: a second ring of petals within the first)
                }
                if (near) for (int i = dice.I(3); i > 0; i--) { float a = dice.R(0.4f, 2.7f); var b = c + new Vector3(Mathf.Cos(a) * 0.095f, Mathf.Sin(a) * 0.095f, 0.05f); m.Bar(c + Out * 0.02f, b, 0.0014f, 3, Green); m.Ball(b, 0.0105f, ink.Dark(0.82f), 6, 4); m.Ball(b - (b - c).normalized * 0.008f, 0.0085f, Green.Dark(0.8f), 5, 3); }
            }
            int along = Mathf.Max(3, (int)(tall * (near ? 12 : 7))); for (int i = 0; i < along; i++) { var c = on((i + dice.F()) / along) + new Vector3(dice.R(-0.05f, 0.05f), dice.R(-0.03f, 0.03f), dice.R(0.005f, 0.03f)); Leafy(c, new Vector3(i % 2 == 0 ? 0.8f : -0.8f, dice.R(-0.6f, 0.35f), 0.3f)); }
            int shoots = Mathf.Max(2, (int)(tall * 2.6f)); for (int i = 0; i < shoots; i++)
            {
                float q = 0.14f + 0.84f * (i + dice.R(0.2f, 0.8f)) / shoots, side = i % 2 == 0 ? 1 : -1, len = dice.R(0.22f, 0.50f) * (1 - 0.35f * q), up = dice.R(0.25f, 0.95f); var a = on(q); var d = new Vector3(side, up, 0).normalized; bool roses = dice.P(0.68f); int many = 3 + dice.I(4); var pts = new List<Vector3>(); for (int k = 0; k <= 5; k++) { float t = k / 5f; var c = a + d * (len * t) + new Vector3(0, -len * 0.42f * t * t, 0.010f + 0.030f * t * t); if (k > 0 && !free(c.x, c.y)) break; pts.Add(c); }
                if (pts.Count < 3) { Leafy(a, new Vector3(side, -0.2f, 0.3f)); continue; } var end = pts[pts.Count - 1]; if (near) m.Bar(pts, 0.0042f, 4, wood, false, -1, 1, 0.0013f); int leaves = near ? 7 : 4; for (int k = 0; k < leaves; k++) { float t = (k + 0.6f) / leaves * (pts.Count - 1.001f); int j = (int)t; Leafy(Vector3.Lerp(pts[j], pts[j + 1], t - j), new Vector3(side * 0.6f, k % 2 == 0 ? 0.7f : -0.8f, 0.3f)); }
                if (roses) Roses(end, near ? many : 2); else for (int k = -1; k <= 1; k++) Leafy(end, new Vector3(side * 0.8f, k * 0.6f, 0.25f));
            }
            var tip = on(1); Roses(tip, near ? 4 : 2); for (int k = 0; k < 4; k++) Leafy(tip + Vector3.down * 0.02f * k, new Vector3(k % 2 == 0 ? 0.6f : -0.6f, 0.7f - 0.3f * k, 0.3f));
        }
    }
}
