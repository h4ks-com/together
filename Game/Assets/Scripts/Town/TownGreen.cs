using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The city as a garden: what grows and stands on the ground between its houses. Old trees and blossom along the lanes, back gardens with their
    /// beds, vegetable rows, sheds, fruit trees and washing lines, hedgerows where one field ends and the next begins (the very fields the grass is
    /// mown and colored by: Grass.cs, Fields), orchards, copses, a few parks, low field walls along the lanes with a way through every few steps, trees
    /// down to the shore. All of it follows from the lanes, the houses, the slopes and the water, the same on every computer, so nothing is sent or saved.
    /// Here are only the rules, sums that any thread may do; World/Vistas.City.cs asks for them, draws it all and takes away what stands where somebody builds.
    /// (Places are the map's, as in TownPlan: the world's x and z turned about.)
    /// </summary>
    public static class TownGreen
    {
        public enum What : byte { Shed, Bed, Rows, Line, Bench, Heap, Wall, Gate, Hives, Logs, Hay }
        /// <summary>A tree or a bush: which (Sorts), where, turned how, how big.</summary>
        public struct Tree { public byte sort; public Vector2 p; public float turn, size; }
        /// <summary>A thing that is built or dug: its middle, the way its front looks (degrees on the map), how long it is across that way, how deep along it.</summary>
        public struct Thing { public What what; public Vector2 p; public float ang, l, w; public int seed; public float Reach => Mathf.Sqrt(l * l + w * w) / 2; }
        public struct House { public Vector2 c; public float ang, l, t; public int seed; public bool shop, plain; }
        public struct Strip { public Vector2 a, b; public float w; }
        public sealed class Ask
        {
            public float x0, y0, x1, y1; public List<House> houses = new List<House>(); public List<Strip> strips = new List<Strip>();
            /// <summary>Kept clear, a round each: lamps, benches, doors, playgrounds, stations, ponds, places people come to.</summary>
            public List<Vector3> keep = new List<Vector3>();
            /// <summary>Ponds (the third number: how far from the middle their banks end).</summary>
            public List<Vector3> ponds = new List<Vector3>();
            /// <summary>The home street's own land (rounds too): the rules for lanes, houses and fields leave it alone, it is laid out by itself (HomeLand).</summary>
            public List<Vector3> mine = new List<Vector3>(); public bool home;
            public Func<Vector2, float> shore, hill, beach;
        }
        public sealed class Plan { public readonly List<Tree> trees = new List<Tree>(); public readonly List<Thing> things = new List<Thing>(); }

        public static readonly string[] Sorts = { "wild_oak_a", "wild_oak_b", "wild_beech_a", "wild_beech_b", "wild_birch", "wild_hawthorn", "wild_poplar", "wild_rowan", "wild_cherry", "wild_apple", "wild_pear", "wild_plum", "wild_willow", "wild_alder", "wild_scotspine", "wild_isle_pine", "wild_greatoak", "wild_hazel", "wild_bramble", "wild_gorse" };
        /// <summary>How far each one's boughs reach (meters, at its own size).</summary>
        static readonly float[] Wide = { 6.2f, 6.0f, 6.0f, 7.4f, 2.6f, 2.6f, 2.2f, 2.4f, 3.3f, 2.4f, 1.9f, 1.9f, 4.4f, 3.0f, 4.1f, 3.4f, 9f, 1.8f, 1.4f, 1.1f };
        const int OakA = 0, OakB = 1, BeechA = 2, BeechB = 3, Birch = 4, Hawthorn = 5, Poplar = 6, Rowan = 7, Cherry = 8, Apple = 9, Pear = 10, Plum = 11, Willow = 12, Alder = 13, Scots = 14, Isle = 15, Great = 16, Hazel = 17, Bramble = 18, Gorse = 19;

        // ------------------------------------------------------------------ the fields (as the grass has them)

        public struct Field { public int i, j, i2, j2; public float edge, kind, turn; }
        /// <summary>Which field a spot is in, which is the next one, and how far it is to the line between them.</summary>
        public static Field FieldAt(Vector2 p)
        {
            const float Size = 96; float x = -p.x, z = -p.y, a = x + 17 * BigLand.Noise(x / 58f, z / 58f, 971) + 4 * BigLand.Noise(x / 15f, z / 15f, 972), b = z + 17 * BigLand.Noise(x / 58f, z / 58f, 973) + 4 * BigLand.Noise(x / 15f, z / 15f, 974), one = 1e9f, two = 1e9f;
            int ci = Mathf.FloorToInt(a / Size), cj = Mathf.FloorToInt(b / Size); var f = new Field();
            for (int j = cj - 1; j <= cj + 1; j++) for (int i = ci - 1; i <= ci + 1; i++)
            {
                float u = (i + 0.10f + 0.80f * Flora.Rnd(i, j, 981)) * Size - a, v = (j + 0.10f + 0.80f * Flora.Rnd(i, j, 982)) * Size - b, d = Mathf.Sqrt(u * u + v * v);
                if (d < one) { two = one; f.i2 = f.i; f.j2 = f.j; one = d; f.i = i; f.j = j; } else if (d < two) { two = d; f.i2 = i; f.j2 = j; }
            }
            f.edge = (two - one) * 0.5f; f.kind = Flora.Rnd(f.i, f.j, 983); f.turn = Flora.Rnd(f.i, f.j, 984) * 3.1416f; return f;
        }
        public enum Use : byte { Meadow, Orchard, Park, Pasture, Hay, Copse }
        /// <summary>What a field is for. Mown ones (as the grass has it) are orchards, parks and pasture, the dark ones are copses.</summary>
        public static Use UseOf(in Field f)
        {
            float r = Flora.Rnd(f.i, f.j, 9001); if (f.kind < 0.34f) return r < 0.26f ? Use.Orchard : r < 0.62f ? Use.Park : Use.Pasture; if (f.kind < 0.50f) return Use.Hay; if (f.kind < 0.66f) return Use.Copse; return r < 0.20f ? Use.Copse : Use.Meadow;
        }

        // ------------------------------------------------------------------ the land round the home street

        public static bool OnHome(Vector2 p, float more = 0) { var k = TownPlan.Keep; return p.x > k.x0 - more && p.x < k.x1 + more && p.y > k.y0 - more && p.y < k.y1 + more; }
        /// <summary>How far it is out of the middle, where the street has its plots (under 0: in it).</summary>
        public static float Core(Vector2 p) => Mathf.Max(Mathf.Max(-36 - p.x, p.x - 114), Mathf.Max(-58 - p.y, p.y - 48));
        /// <summary>Left open: the view west to the mountain, the view east to the sea, and the wide meadow in the southeast, where one can come down with anything that flies.</summary>
        static bool Vista(Vector2 p)
        {
            float x = -14 - p.x, y = p.y - 12; if (x > 0 && Mathf.Abs(y - 0.02f * x) < 11 + 0.12f * x) return true; x = p.x - 100; y = p.y + 10; if (x > 0 && Mathf.Abs(y + 0.25f * x) < 9 + 0.20f * x) return true; float u = (p.x - 142) / 48f, v = (p.y + 95) / 50f; return u * u + v * v < 1;
        }
        /// <summary>Paths nobody laid: the grass is only trodden short there.</summary>
        static readonly float[][] Paths =
        {
            new float[] { 104, -26, 112, -50, 104, -78, 80, -92, 52, -88, 22, -97, -8, -90, -40, -102, -74, -92, -92, -66, -84, -40, -72, -21 },
            new float[] { 86, 84, 62, 78, 36, 86, 8, 79, -22, 88, -52, 78, -78, 86, -100, 70, -104, 44, -90, 14, -78, -15 },
            new float[] { 104, -78, 132, -92, 160, -88, 196, -104 }
        };
        const int TrodN = 386; static readonly float[] _trod = Tread();
        static float[] Tread()
        {
            var g = new float[TrodN * TrodN]; Array.Fill(g, 9f); foreach (var q in Paths)
            {
                int n = q.Length / 2; Vector2 P(int i) { i = Mathf.Clamp(i, 0, n - 1); return new Vector2(q[i * 2], q[i * 2 + 1]); }
                for (int i = 0; i + 1 < n; i++) for (float t = 0; t < 1; t += 0.015f)
                {
                    Vector2 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2); float t2 = t * t, t3 = t2 * t; var p = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3); p += new Vector2(BigLand.Noise(p.x / 9f, p.y / 9f, 9420), BigLand.Noise(p.x / 9f, p.y / 9f, 9421)) * 1.6f;
                    float fx = p.x - TownPlan.Keep.x0 + 18, fy = p.y - TownPlan.Keep.y0 + 18; for (int y = Mathf.Max(0, (int)fy - 8); y <= Mathf.Min(TrodN - 1, (int)fy + 9); y++) for (int x = Mathf.Max(0, (int)fx - 8); x <= Mathf.Min(TrodN - 1, (int)fx + 9); x++) { float u = x - fx, v = y - fy, m = Mathf.Sqrt(u * u + v * v); if (m < g[y * TrodN + x]) g[y * TrodN + x] = m; }
                }
            }
            return g;
        }
        /// <summary>How far it is to the middle of the nearest trodden path (meters, up to 9).</summary>
        public static float TrodAt(Vector2 p)
        {
            float x = p.x - TownPlan.Keep.x0 + 18, y = p.y - TownPlan.Keep.y0 + 18; if (x < 0 || y < 0 || x >= TrodN - 1 || y >= TrodN - 1) return 9; int i = (int)x, j = (int)y; x -= i; y -= j; int k = j * TrodN + i; float a = _trod[k] + (_trod[k + 1] - _trod[k]) * x, b = _trod[k + TrodN] + (_trod[k + TrodN + 1] - _trod[k + TrodN]) * x; return a + (b - a) * y;
        }
        // (banks of wildflowers: where, how long, how wide, turned how, of which kind)
        static readonly float[] Banks = { -92, -88, 26, 9, 0.5f, 2,   58, -124, 30, 9, -0.2f, 4,   158, -132, 28, 11, 0.3f, 1,   -34, 68, 24, 8, 0.1f, 3,   106, 86, 9, 22, 0.2f, 0,   98, -68, 22, 9, 1.0f, 5,   -122, 28, 22, 10, 1.3f, 1,   -10, -112, 24, 8, 0.1f, 0,   168, -52, 26, 9, -0.3f, 3,   -120, -20, 18, 7, 0.1f, 2,   30, 98, 26, 8, -0.2f, 5,   148, 52, 18, 8, 0.7f, 4,   -60, -120, 22, 8, 0.4f, 3 };
        /// <summary>How thick the flowers stand on the home street's land (0 to 1), and which (0 daisies, 1 buttercups, 2 poppies, 3 cornflowers, 4 and 5 lupins): in banks, and along the trodden paths.</summary>
        public static float HomeBloom(Vector2 p, out int kind)
        {
            kind = 0; if (!OnHome(p, 10)) return 0; float free = Mathf.Clamp01((Core(p) + 2) / 10f); if (free <= 0) return 0; float best = 0, n = BigLand.Noise(p.x / 8f, p.y / 8f, 9430), f = BigLand.Noise(p.x / 2.9f, p.y / 2.9f, 9431);
            for (int k = 0; k < Banks.Length; k += 6) { float dx = p.x - Banks[k], dy = p.y - Banks[k + 1]; if (dx * dx + dy * dy > 1400) continue; float c = Mathf.Cos(Banks[k + 4]), s = Mathf.Sin(Banks[k + 4]), u = (dx * c + dy * s) / Banks[k + 2], v = (-dx * s + dy * c) / Banks[k + 3], m = Mathf.Clamp01((1 - Mathf.Sqrt(u * u + v * v) + 0.7f * n + 0.4f * f) * 1.3f); if (m > best) { best = m; kind = (int)Banks[k + 5]; if (f > 0.30f) kind = (kind + 1) % 4; } }
            float t = TrodAt(p); if (t > 0.7f && t < 5f) { float m = 0.42f * Mathf.Clamp01(0.5f + 1.3f * n) * Mathf.Clamp01((5 - t) / 3f); if (m > best) { best = m; kind = f > 0.12f ? 1 : f < -0.22f ? 3 : 0; } } return best * free;
        }

        // ------------------------------------------------------------------ how far it is to the next lane, wall, thing

        /// <summary>The map in squares of a meter: how far each is from what was marked (in quarter meters, up to some sixty meters).</summary>
        sealed class Far
        {
            readonly float x0, y0; readonly int W, H; readonly byte[] d;
            public Far(Ask q) { x0 = q.x0; y0 = q.y0; W = Mathf.CeilToInt(q.x1 - q.x0) + 1; H = Mathf.CeilToInt(q.y1 - q.y0) + 1; d = new byte[W * H]; Array.Fill(d, (byte)255); }
            public void Line(Vector2 a, Vector2 b, float r)
            {
                int i0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - x0)), i1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r - x0)), j0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - y0)), j1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r - y0)); var e = b - a; float l2 = Mathf.Max(1e-6f, e.sqrMagnitude);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { var p = new Vector2(x0 + i, y0 + j) - a; float t = Mathf.Clamp01((p.x * e.x + p.y * e.y) / l2), u = p.x - e.x * t, v = p.y - e.y * t; Mark(j * W + i, Mathf.Sqrt(u * u + v * v) - r); }
            }
            public void Box(in House h)
            {
                float r = Mathf.Sqrt(h.l * h.l + h.t * h.t) / 2 + 1.5f, c = Mathf.Cos(h.ang * Mathf.Deg2Rad), s = Mathf.Sin(h.ang * Mathf.Deg2Rad); int i0 = Mathf.Max(0, Mathf.FloorToInt(h.c.x - r - x0)), i1 = Mathf.Min(W - 1, Mathf.CeilToInt(h.c.x + r - x0)), j0 = Mathf.Max(0, Mathf.FloorToInt(h.c.y - r - y0)), j1 = Mathf.Min(H - 1, Mathf.CeilToInt(h.c.y + r - y0));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float x = x0 + i - h.c.x, y = y0 + j - h.c.y, u = Mathf.Abs(-x * s + y * c) - h.l / 2, v = Mathf.Abs(x * c + y * s) - h.t / 2; Mark(j * W + i, u > 0 && v > 0 ? Mathf.Sqrt(u * u + v * v) : Mathf.Max(u, v)); }
            }
            void Mark(int k, float m) { if (m > 1.5f) return; byte b = m <= 0 ? (byte)0 : (byte)(m * 4); if (b < d[k]) d[k] = b; }
            /// <summary>From what was marked outward, there and back.</summary>
            public void Spread()
            {
                for (int j = 0; j < H; j++) for (int i = 0; i < W; i++) { int k = j * W + i, v = d[k]; if (i > 0) v = Mathf.Min(v, d[k - 1] + 4); if (j > 0) { v = Mathf.Min(v, d[k - W] + 4); if (i > 0) v = Mathf.Min(v, d[k - W - 1] + 6); if (i < W - 1) v = Mathf.Min(v, d[k - W + 1] + 6); } d[k] = (byte)v; }
                for (int j = H - 1; j >= 0; j--) for (int i = W - 1; i >= 0; i--) { int k = j * W + i, v = d[k]; if (i < W - 1) v = Mathf.Min(v, d[k + 1] + 4); if (j < H - 1) { v = Mathf.Min(v, d[k + W] + 4); if (i < W - 1) v = Mathf.Min(v, d[k + W + 1] + 6); if (i > 0) v = Mathf.Min(v, d[k + W - 1] + 6); } d[k] = (byte)v; }
            }
            public float At(Vector2 p) { int i = Mathf.RoundToInt(p.x - x0), j = Mathf.RoundToInt(p.y - y0); return i < 0 || j < 0 || i >= W || j >= H ? 0 : d[j * W + i] * 0.25f; }
        }
        /// <summary>Rounds that keep off one another.</summary>
        sealed class Rounds
        {
            const float S = 10f; readonly Dictionary<long, List<Vector3>> at = new Dictionary<long, List<Vector3>>(); static long Key(int i, int j) => (long)i << 32 ^ (uint)j;
            public bool Free(Vector2 p, float r) { int i = Mathf.FloorToInt(p.x / S), j = Mathf.FloorToInt(p.y / S); for (int b = j - 2; b <= j + 2; b++) for (int a = i - 2; a <= i + 2; a++) if (at.TryGetValue(Key(a, b), out var l)) foreach (var q in l) { float x = q.x - p.x, y = q.y - p.y, m = q.z + r; if (x * x + y * y < m * m) return false; } return true; }
            public void Add(Vector2 p, float r) { long k = Key(Mathf.FloorToInt(p.x / S), Mathf.FloorToInt(p.y / S)); if (!at.TryGetValue(k, out var l)) at[k] = l = new List<Vector3>(); l.Add(new Vector3(p.x, p.y, Mathf.Min(r, 9f))); }
        }

        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
        static float Ang(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        // ------------------------------------------------------------------ laying it out

        public static Plan Think(Ask q) => new Work(q).All();

        sealed class Work
        {
            readonly Ask q; readonly Plan o = new Plan(); Far way, wall, keep; readonly Rounds crowns = new Rounds(), feet = new Rounds(); readonly List<(List<Vector2> p, float w)> ways = new List<(List<Vector2>, float)>(); int no;
            public Work(Ask ask) { q = ask; }
            // (chance: by a running number, so that the same rules give the same city)
            float R(uint w) => Flora.Rnd(no, 77, 9100 + w); float R(uint w, float a, float b) => a + (b - a) * R(w);

            public Plan All()
            {
                way = new Far(q); wall = new Far(q); keep = new Far(q);
                Parallel.Invoke(() => { foreach (var s in q.strips) way.Line(s.a, s.b, s.w / 2); way.Spread(); }, () => { foreach (var h in q.houses) wall.Box(h); wall.Spread(); }, () => { foreach (var k in q.keep) keep.Line(new Vector2(k.x, k.y), new Vector2(k.x, k.y), k.z); foreach (var k in q.mine) keep.Line(new Vector2(k.x, k.y), new Vector2(k.x, k.y), k.z); foreach (var h in q.houses) { Vector2 f = Dir(h.ang), a = h.c + f * (h.t / 2); keep.Line(a, a + f * 5f, 0.7f); a = h.c - f * (h.t / 2); keep.Line(a, a - f * 2.4f, 0.4f); } foreach (var k in q.ponds) keep.Line(new Vector2(k.x, k.y), new Vector2(k.x, k.y), k.z + 1.5f); keep.Spread(); });
                Join(); if (q.home) HomeLand(); Ponds(); LaneTrees(); Gardens(); Walls(); Orchards(); Open(); Rows(); return o;
            }

            /// <summary>The lanes again as lines, out of their single lengths.</summary>
            void Join()
            {
                List<Vector2> now = null; float w = 0; foreach (var s in q.strips)
                {
                    if (s.w < 1.5f || s.w > 8.2f || (s.b - s.a).sqrMagnitude < 0.3f) continue; if (now != null && Mathf.Abs(w - s.w) < 0.01f && (now[now.Count - 1] - s.a).sqrMagnitude < 0.01f) { now.Add(s.b); continue; }
                    if (now != null) ways.Add((now, w)); now = new List<Vector2> { s.a, s.b }; w = s.w;
                }
                if (now != null) ways.Add((now, w));
            }

            bool Plant(int sort, Vector2 p, float size, float apart, float near = 1.1f, float room = 0.6f)
            {
                if (q.shore(p) < 12f || way.At(p) < near || keep.At(p) < 1f || wall.At(p) < 1.6f) return false; float r = Wide[sort] * size; bool bush = sort >= Hazel;
                if (!bush && !crowns.Free(p, r * apart) || !feet.Free(p, room)) return false; if (!bush) crowns.Add(p, r * apart); feet.Add(p, room); o.trees.Add(new Tree { sort = (byte)sort, p = p, turn = R(1) * 360f, size = size }); return true;
            }
            /// <summary>Puts a thing down if all of it lies on free ground.</summary>
            bool Put(What what, Vector2 p, float ang, float l, float w, float house = 0.35f, float lane = 0.5f)
            {
                Vector2 f = Dir(ang), s = new Vector2(-f.y, f.x); if (q.shore(p) < 11f) return false;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { var c = p + s * (a * l / 2) + f * (b * w / 2); if (way.At(c) < lane || wall.At(c) < house || keep.At(c) < 0.5f) return false; }
                float r = Mathf.Min(l, w) / 2, more = what == What.Wall ? 0.02f : 0.1f; int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(l, w) / Mathf.Max(0.8f, r * 2))); var along = l > w ? s : f; float len = Mathf.Max(l, w); for (int i = 0; i < n; i++) if (!feet.Free(p + along * (((i + 0.5f) / n - 0.5f) * len), r + more)) return false;
                for (int i = 0; i < n; i++) feet.Add(p + along * (((i + 0.5f) / n - 0.5f) * len), r + more); o.things.Add(new Thing { what = what, p = p, ang = ang, l = l, w = w, seed = no }); return true;
            }

            static readonly int[] Old = { OakA, OakB, BeechA, OakA, BeechB }, Bloom = { Cherry, Cherry, Plum, Cherry, Apple }, Light = { Birch, Birch, Hawthorn, Birch, Alder }, Small = { Cherry, Birch, Plum, Hawthorn, Cherry }, Fruit = { Apple, Apple, Plum, Pear, Cherry }, Edge = { Hawthorn, Plum, Birch, Hawthorn, Cherry };

            /// <summary>Along every lane on both sides, at uneven steps: old trees where there is room for their crowns, blossom and birches where the houses stand near. Each lane has a liking of its own.</summary>
            void LaneTrees()
            {
                for (int k = 0; k < ways.Count; k++)
                {
                    var (p, w) = ways[k]; if (w < 1.7f) continue; float liking = Flora.Rnd(k, 3, 9050); int mood = liking < 0.34f ? 0 : liking < 0.60f ? 1 : liking < 0.76f ? 2 : liking < 0.95f ? 3 : 4;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float at = 4 + 9 * Flora.Rnd(k, side, 9051), run = 0; for (int i = 0; i + 1 < p.Count; i++)
                        {
                            Vector2 a = p[i], d = p[i + 1] - a; float len = d.magnitude; if (len < 0.05f) continue; d /= len; var u = new Vector2(-d.y, d.x) * side; while (at < run + len)
                            {
                                no++; var c = a + d * (at - run); bool bare = BigLand.Noise(c.x / 46f, c.y / 46f, 9052 + (uint)(side + 1)) < -0.30f; float grown = 0; if (!bare) for (int go = 0; go < 3 && grown == 0; go++)
                                {
                                    var t = c + u * (w / 2 + 1.5f + 1.6f * R(2) + go * 1.3f); float house = wall.At(t); int m = mood == 3 ? (int)(R(3) * 3f) : mood; if (house < 2.7f) continue;
                                    bool big = house > 5.4f; int s = !big || m == 1 && R(4) < 0.8f ? m == 1 ? Bloom[(int)(R(5) * 5)] : Small[(int)(R(5) * 5)] : m == 0 ? Old[(int)(R(5) * 5)] : m == 2 ? Light[(int)(R(5) * 5)] : m == 4 ? Poplar : Old[(int)(R(5) * 5)];
                                    float size = s == Cherry ? R(6, 0.95f, 1.4f) : s <= BeechB ? R(6, 0.72f, 1.12f) * (s == BeechB ? 0.75f : 1f) : s == Poplar ? R(6, 0.7f, 1f) : R(6, 0.85f, 1.25f); if (!big) size = Mathf.Min(size, (house + 0.9f) / Wide[s]); if (Plant(s, t, size, 0.62f)) grown = Wide[s] * size;
                                }
                                at += grown > 0 ? grown * R(7, 1.35f, 2.5f) + 1.5f : R(7, 5f, 10f);
                            }
                            run += len;
                        }
                    }
                }
            }

            /// <summary>What a house has round it: flowers under its front windows; behind it, as deep as its garden is, vegetable rows, a shed, washing, a bench, a border, fruit trees, and soft bushes where the neighbors' begins.</summary>
            void Gardens()
            {
                foreach (var h in q.houses)
                {
                    no += 40; if (h.plain) continue; Vector2 f = Dir(h.ang), s = new Vector2(-f.y, f.x); float hw = h.l / 2, hd = h.t / 2, deep = 0; for (float b = 1; b <= 17; b += 0.5f) { var p = h.c - f * (hd + b); if (way.At(p) < 1f || wall.At(p) < b - 1.1f || keep.At(p) < 0.3f && b > 4 || q.shore(p) < 12f) break; deep = b; }
                    Vector2 In(float u, float v) => h.c - f * (hd + v) + s * u; float hand = R(1) < 0.5f ? 1 : -1;
                    // under the front windows, either side of the door, and round one corner
                    if (R(2) < 0.72f) for (int e = -1; e <= 1; e += 2) { no++; if (R(3) < 0.88f) Put(What.Bed, h.c + f * (hd + 0.62f) + s * (e * (hw * 0.55f + 0.35f)), h.ang, Mathf.Max(1.4f, hw * 0.66f), 0.75f, 0.12f, 0.35f); }
                    if (R(4) < 0.34f) Put(What.Bed, h.c + s * (hand * (hw + 0.7f)) - f * (hd * 0.15f), h.ang + 90 * hand, h.t * 0.6f, 0.75f, 0.12f, 0.35f);
                    if (h.shop || deep < 3f) continue;
                    if (deep > 6.5f)
                    {
                        if (R(5) < 0.46f) { float l = R(6, 3.4f, 5.6f), w = R(7, 2.4f, 4.4f); Put(What.Rows, In(hand * (hw * 0.42f + 0.4f), deep * 0.60f), h.ang + R(8, -7, 7) + (R(9) < 0.5f ? 0 : 90), l, w); }
                        if (R(10) < 0.40f) { float l = R(11, 1.9f, 2.7f); if (Put(What.Shed, In(-hand * (hw + 0.2f - l / 2), deep - 1.5f), h.ang + R(12, -5, 5), l, R(13, 1.6f, 2.1f), 1.2f)) { if (R(14) < 0.4f) Put(What.Logs, In(-hand * (hw - l - 0.8f), deep - 1.3f), h.ang, 1.5f, 0.6f); else if (R(14) < 0.65f) Put(What.Heap, In(-hand * (hw - l - 0.9f), deep - 1.3f), h.ang, 1.2f, 1.2f); } }
                        if (R(15) < 0.26f) Put(What.Line, In(-hand * hw * 0.25f, 3.4f), h.ang + R(16, -12, 12), R(17, 3.8f, 5.6f), 1.0f, 0.8f);
                    }
                    if (R(18) < 0.45f) Put(What.Bed, In(hand * hw * 0.1f, deep - 0.7f), h.ang + R(19, -3, 3), hw * 1.1f, R(20, 0.8f, 1.2f)); if (R(21) < 0.20f) Put(What.Bench, In(hand * hw * R(22, 0.3f, 0.8f), 2.6f), h.ang + 180, 1.5f, 0.6f, 0.2f); if (R(23) < 0.03f) Put(What.Hives, In(-hand * hw * 0.6f, deep - 1.6f), h.ang, 2.2f, 0.7f);
                    for (int k = 0; k < 3; k++) { no++; if (R(24) > (k == 0 ? 0.72f : 0.36f)) continue; bool old = k == 2 && deep > 8.5f && R(25) < 0.55f; int t = old ? Old[(int)(R(26) * 5)] : k == 1 ? Small[(int)(R(26) * 5)] : Fruit[(int)(R(26) * 5)]; Plant(t, In(hw * R(27, -1.05f, 1.05f), deep * R(28, 0.42f, 0.95f)), old ? R(29, 0.62f, 0.9f) : R(29, 0.75f, 1.1f), old ? 0.6f : 0.75f, 1.3f); }
                    if (R(30) < 0.6f) for (float u = -hw - 1.2f; u < hw + 1.4f; u += R(31, 1.3f, 2.2f)) { no++; if (R(32) < 0.2f) continue; Plant(R(33) < 0.86f ? Hazel : Hawthorn, In(u, deep + 0.35f + 0.5f * R(34)), R(35, 0.36f, 0.62f), 0.5f, 1f, 0.45f); }
                    if (R(36) < 0.35f) Plant(R(37) < 0.7f ? Hazel : Hawthorn, h.c + s * (-hand * (hw + 1.9f)) + f * (hd * R(38, -0.8f, 0.5f)), R(39, 0.42f, 0.66f), 0.6f, 1.1f, 0.5f);
                }
            }

            /// <summary>Low walls of field stones along the lanes and paths where there are no houses: some ten to eighteen meters, then a way through, often with a gate standing open.</summary>
            void Walls()
            {
                for (int k = 0; k < ways.Count; k++)
                {
                    var (p, w) = ways[k]; if (w > 4.5f || Flora.Rnd(k, 5, 9060) > 0.62f) continue; float len = 0; for (int i = 1; i < p.Count; i++) len += (p[i] - p[i - 1]).magnitude; int at = 0; float gone = 0;
                    Vector2 On(float s, out Vector2 d) { if (s < gone) { at = 0; gone = 0; } while (at + 2 < p.Count && gone + (p[at + 1] - p[at]).magnitude < s) { gone += (p[at + 1] - p[at]).magnitude; at++; } var e = p[at + 1] - p[at]; float m = Mathf.Max(1e-4f, e.magnitude); d = e / m; return p[at] + d * Mathf.Clamp(s - gone, 0, m); }
                    float from = 6 + 20 * Flora.Rnd(k, 6, 9061); while (from < len - 8)
                    {
                        no++; float run = R(1, 10f, 18f), side = R(2) < 0.5f ? 1 : -1; int laid = 0; for (float s = from; s < from + run && s < len - 2; s += 2f)
                        {
                            var c = On(s, out var d); var u = new Vector2(-d.y, d.x) * side; var c2 = On(s + 2f, out var d2); var u2 = new Vector2(-d2.y, d2.x) * side; Vector2 a = c + u * (w / 2 + 0.95f), b = c2 + u2 * (w / 2 + 0.95f), m = (a + b) / 2; if (wall.At(m) < 6f) continue; var e = b - a; if (e.magnitude < 1.2f || e.magnitude > 3f) continue; e.Normalize(); if (Put(What.Wall, m, Ang(new Vector2(e.y, -e.x)), (b - a).magnitude + 0.06f, 0.5f, 5f, 0.3f)) laid++;
                        }
                        if (laid > 2 && R(3) < 0.4f) { var c = On(Mathf.Min(len - 2, from + run + 1.3f), out var d); var u = new Vector2(-d.y, d.x) * side; Put(What.Gate, c + u * (w / 2 + 1.15f), Ang(u), 1.5f, 0.5f, 2f, 0.3f); }
                        from += run + R(4, 4f, 7f) + (R(5) < 0.45f ? R(6, 14f, 60f) : 0);
                    }
                    // a bench by the way, looking over it
                    if (w > 3.5f) continue; for (float s = 30 + 60 * Flora.Rnd(k, 7, 9062); s < len - 6; s += R(8, 70f, 150f)) { no++; var c = On(s, out var d); var u = new Vector2(-d.y, d.x) * (R(7) < 0.5f ? 1 : -1); Put(What.Bench, c + u * (w / 2 + 0.9f), Ang(-u), 1.6f, 0.6f, 3f, 0.3f); }
                }
            }

            /// <summary>Fruit trees in rows that bend a little, each orchard's its own way round.</summary>
            void Orchards()
            {
                var had = new HashSet<long>(); for (float y = q.y0; y < q.y1; y += 3f) for (float x = q.x0; x < q.x1; x += 3f)
                {
                    var p = new Vector2(x, y); if (wall.At(p) < 5f || way.At(p) < 2f) continue; var f = FieldAt(p); if (f.edge < 3.5f || UseOf(f) != Use.Orchard) continue;
                    const float Row = 6.4f, Gap = 5.2f; float c = Mathf.Cos(f.turn), s = Mathf.Sin(f.turn), bend = 6f * BigLand.Noise(x / 41f, y / 41f, 9071); int i = Mathf.RoundToInt((x * c + y * s + bend) / Row), j = Mathf.RoundToInt((-x * s + y * c) / Gap + (i & 1) * 0.5f); long key = ((long)(i + 9000) << 40) ^ ((long)(j + 9000) << 20) ^ (uint)((f.i & 1023) << 10 | f.j & 1023); if (!had.Add(key)) continue; no++;
                    float u = i * Row - bend, v = (j - (i & 1) * 0.5f) * Gap; var t = new Vector2(u * c - v * s, u * s + v * c) + new Vector2(R(2) - 0.5f, R(3) - 0.5f) * 2.4f; if (wall.At(t) < 4f || R(4) < 0.14f) continue; int sort = Flora.Rnd(f.i, f.j, 9072) < 0.4f ? Cherry : Flora.Rnd(f.i, f.j, 9072) < 0.8f ? Apple : Plum; if (R(5) < 0.12f) sort = Pear; Plant(sort, t, R(6, 0.8f, 1.12f), 0.7f, 1.8f);
                    if (R(7) < 0.012f) Put(What.Hives, t + new Vector2(2.6f, 0), R(8) * 360, 2.2f, 0.7f, 6f, 2f);
                }
            }

            struct Try { public Vector2 p; public int sort; public float size, apart; public What what; public bool thing; }
            /// <summary>The open ground: copses, parks with old trees, single oaks in the pasture, groves in the meadows, pines and thorns by the shore, birches and gorse on the slopes.</summary>
            void Open()
            {
                const float Step = 4.6f; int n = Mathf.CeilToInt((q.y1 - q.y0) / Step); var got = new List<Try>[n]; Parallel.For(0, n, j =>
                {
                    var l = got[j] = new List<Try>(); for (int i = 0; q.x0 + i * Step < q.x1; i++)
                    {
                        float C(uint w) => Flora.Rnd(i, j, 9200 + w); var p = new Vector2(q.x0 + (i + C(1)) * Step, q.y0 + (j + C(2)) * Step); float house = wall.At(p), lane = way.At(p); if (house < 4.5f || lane < 1.8f || keep.At(p) < 1.5f) continue; float shore = q.shore(p); if (shore < 13f) continue;
                        bool sand = q.beach(p) > 0.5f; if (sand && shore < 48f) continue; var f = FieldAt(p); var use = UseOf(f); float grove = 0.5f + 0.5f * BigLand.Noise(p.x / 34f, p.y / 34f, 9081) + 0.2f * BigLand.Noise(p.x / 11f, p.y / 11f, 9082); float up = (Mathf.Abs(q.hill(p + new Vector2(3, 0)) - q.hill(p - new Vector2(3, 0))) + Mathf.Abs(q.hill(p + new Vector2(0, 3)) - q.hill(p - new Vector2(0, 3)))) / 6f;
                        int s = -1; float size = 1, apart = 0.6f, roll = C(3), pick = C(4); int P(int[] a) => a[Mathf.Min(a.Length - 1, (int)(pick * a.Length))];
                        if (shore < (sand ? 86f : 46f) && grove > 0.44f) { if (roll < 0.62f) { s = pick < 0.34f ? Isle : pick < 0.60f ? Scots : pick < 0.76f ? Hawthorn : pick < 0.90f ? Birch : Gorse; size = Mathf.Lerp(0.7f, 1.1f, C(5)); if (shore < 22f) size *= 0.8f; } }
                        else if (up > 0.10f && grove > 0.46f) { if (roll < 0.5f) { s = pick < 0.40f ? Birch : pick < 0.58f ? Hawthorn : pick < 0.70f ? Scots : pick < 0.82f ? Cherry : Gorse; size = Mathf.Lerp(0.75f, 1.15f, C(5)); } }
                        else if (house < 7f) { if (roll < 0.16f) { s = P(Small); size = Mathf.Lerp(0.7f, 1f, C(5)); } }
                        else switch (use)
                        {
                            case Use.Copse: if (f.edge < 2f || roll > 0.85f) break; s = pick < 0.24f ? OakA : pick < 0.36f ? OakB : pick < 0.56f ? BeechA : pick < 0.74f ? Birch : pick < 0.84f ? Hawthorn : Hazel; size = Mathf.Lerp(0.72f, 1.08f, C(5)); apart = 0.46f; break;
                            case Use.Park: if (roll < 0.40f) { s = pick < 0.10f ? Great : pick < 0.62f ? P(Old) : pick < 0.86f ? Cherry : Birch; size = s == Great ? 0.8f : Mathf.Lerp(0.85f, 1.25f, C(5)); apart = 0.98f; } else if (roll < 0.425f && lane < 16f) l.Add(new Try { p = p, thing = true, what = What.Bench }); else if (roll < 0.445f) l.Add(new Try { p = p, thing = true, what = What.Bed }); break;
                            case Use.Pasture: if (roll < 0.035f) { s = pick < 0.7f ? P(Old) : Hawthorn; size = Mathf.Lerp(0.95f, 1.25f, C(5)); apart = 1.3f; } break;
                            case Use.Hay: if (roll < 0.012f) { s = P(Old); apart = 1.2f; } else if (roll < 0.03f && f.edge > 8) l.Add(new Try { p = p, thing = true, what = What.Hay }); break;
                            case Use.Meadow: if (grove > 0.66f ? roll < 0.6f : roll < 0.03f) { s = pick < 0.34f ? Birch : pick < 0.52f ? P(Edge) : pick < 0.70f ? OakA : pick < 0.88f ? Hazel : Cherry; size = Mathf.Lerp(0.75f, 1.15f, C(5)); } break;
                        }
                        if (s >= 0) l.Add(new Try { p = p, sort = s, size = size, apart = apart });
                    }
                });
                foreach (var l in got) foreach (var t in l) { no++; if (!t.thing) Plant(t.sort, t.p, t.size, t.apart, 1.8f); else if (t.what == What.Bench) Put(What.Bench, t.p, R(2) * 360, 1.6f, 0.6f, 4f, 2f); else if (t.what == What.Bed) Put(What.Bed, t.p, R(2) * 360, R(3, 3f, 6f), R(4, 1.4f, 2.4f), 4f, 1.5f); else Put(What.Hay, t.p, R(2) * 360, 1.9f, 1.9f, 6f, 2.5f); }
            }

            /// <summary>Hedgerows on the lines between the fields, of hazel and thorn with a tree here and there: soft to walk through, open every so often, and wherever a path goes.</summary>
            void Rows()
            {
                const float Step = 1.75f; int n = Mathf.CeilToInt((q.y1 - q.y0) / Step); var got = new List<Try>[n]; Parallel.For(0, n, j =>
                {
                    var l = got[j] = new List<Try>(); for (int i = 0; q.x0 + i * Step < q.x1; i++)
                    {
                        float C(uint w) => Flora.Rnd(i, j, 9300 + w); var p = new Vector2(q.x0 + (i + C(1)) * Step, q.y0 + (j + C(2)) * Step); if (wall.At(p) < 5f || way.At(p) < 1.7f || keep.At(p) < 1.2f) continue; var f = FieldAt(p); if (f.edge > 0.85f) continue; int a = f.i * 911 + f.j, b = f.i2 * 911 + f.j2; if (Flora.Rnd(Mathf.Min(a, b), Mathf.Max(a, b), 9301) > 0.70f) continue; if (BigLand.Noise(p.x / 10f, p.y / 10f, 9302) < -0.34f || q.shore(p) < (q.beach(p) > 0.5f ? 50f : 15f)) continue;
                        float pick = C(4); int s = pick < 0.66f ? Hazel : pick < 0.80f ? Bramble : pick < 0.93f ? Hawthorn : pick < 0.955f ? OakA : pick < 0.975f ? Birch : Cherry; l.Add(new Try { p = p, sort = s, size = s == Hazel ? Mathf.Lerp(0.5f, 0.85f, C(5)) : s == Bramble ? Mathf.Lerp(0.7f, 1f, C(5)) : Mathf.Lerp(0.72f, 1f, C(5)), apart = 0.4f });
                    }
                });
                foreach (var l in got) foreach (var t in l) { no++; Plant(t.sort, t.p, t.size, t.apart, 1.6f, 0.62f); }
            }

            // ---- round the home street

            /// <summary>Groups of trees out on the home street's land: where, how many, how far apart they stand, of which sort (0 old ones, 1 beeches, 2 birches and blossom, 3 pines).</summary>
            static readonly float[] Groups =
            {
                -118, -62, 7, 14, 0,   -112, -128, 9, 18, 1,   -66, -142, 6, 13, 0,   -20, -132, 5, 12, 2,   28, -150, 8, 16, 0,   76, -148, 5, 12, 2,   -132, -96, 4, 9, 2,   -136, 54, 4, 9, 2,
                -56, 112, 8, 16, 1,   -12, 118, 6, 13, 0,   34, 116, 7, 14, 0,   62, 100, 3, 8, 2,   -62, 58, 4, 9, 2,   124, 66, 6, 12, 0,   118, 112, 8, 15, 1,   160, 118, 7, 14, 0,
                156, 30, 5, 10, 2,   184, 8, 3, 7, 0,   122, -160, 6, 12, 0,   180, -158, 7, 13, 3,   -42, -122, 3, 8, 2,   100, 60, 3, 8, 2,   8, -72, 3, 8, 2,   62, -72, 3, 8, 2,   -54, -58, 4, 9, 0
            };
            static readonly float[] Lone = { 8, 66, -96, -36, 126, 24, 50, -116, -86, 38, -88, -112, 150, 78, -30, 92 };
            bool Room(Vector2 p, float lane, float trod) { if (!OnHome(p, 14) || Core(p) < 0 || Vista(p) || q.shore(p) < 16f || way.At(p) < lane || wall.At(p) < 5f || TrodAt(p) < trod) return false; foreach (var k in q.keep) if ((new Vector2(k.x, k.y) - p).sqrMagnitude < (k.z + 1.5f) * (k.z + 1.5f)) return false; foreach (var k in q.ponds) if ((new Vector2(k.x, k.y) - p).sqrMagnitude < (k.z + 3f) * (k.z + 3f)) return false; return true; }
            void Tree(int sort, Vector2 p, float size, float apart, float trod = 2f, float room = 0.6f)
            {
                no++; bool bush = sort >= Hazel; float r = Wide[sort] * size; if (!Room(p, bush ? 1.4f : 2.2f, trod) || !bush && !crowns.Free(p, r * apart) || !feet.Free(p, room)) return; if (!bush) crowns.Add(p, r * apart); feet.Add(p, room); o.trees.Add(new Tree { sort = (byte)sort, p = p, turn = R(1) * 360f, size = size });
            }
            /// <summary>A park of old trees standing in groups on open grass, an orchard behind a low wall, a hedgerow along the trail to Valeyard Cross; the views to the mountain in the west and the sea in the east left open, and a wide meadow to land on. The same for everybody: what the players' own things stand in the way of is taken away afterwards.</summary>
            void HomeLand()
            {
                no = 900000; for (int k = 0; k + 1 < Lone.Length; k += 2) Tree(k % 6 == 0 ? Great : Old[k / 2 % 5], new Vector2(Lone[k], Lone[k + 1]), k % 6 == 0 ? 0.92f : 1.25f, 0.8f);
                for (int k = 0; k + 4 < Groups.Length; k += 5)
                {
                    var c = new Vector2(Groups[k], Groups[k + 1]); int many = (int)Groups[k + 2], kind = (int)Groups[k + 4]; float wide = Groups[k + 3], turn = Flora.Rnd(k, 1, 9400) * 3.14f; Vector2 At(float a, float r) { float u = Mathf.Cos(a) * r * 1.25f, v = Mathf.Sin(a) * r * 0.75f; return c + new Vector2(u * Mathf.Cos(turn) - v * Mathf.Sin(turn), u * Mathf.Sin(turn) + v * Mathf.Cos(turn)); }
                    for (int i = 0; i < many; i++) { no++; float a = i * 2.4f + R(2) * 1.1f, r = wide * Mathf.Sqrt((i + 0.3f) / many) * R(3, 0.85f, 1.15f), pick = R(4); int s = kind == 0 ? Old[(int)(pick * 5)] : kind == 1 ? pick < 0.75f ? BeechA : OakB : kind == 2 ? pick < 0.45f ? Birch : pick < 0.88f ? Cherry : Plum : pick < 0.6f ? Scots : Isle; Tree(s, At(a, r), kind == 2 ? R(5, 0.9f, 1.3f) : R(5, 0.85f, 1.22f), 0.62f); }
                    for (int i = 0; i < many; i++) { no++; float pick = R(6); Tree(pick < 0.5f ? Hazel : pick < 0.75f ? Hawthorn : Bramble, At(R(7) * 6.28f, wide * R(8, 0.7f, 1.25f)), pick >= 0.5f && pick < 0.75f ? R(9, 0.7f, 1f) : R(9, 0.45f, 0.85f), 0.4f); }
                }
                // the orchard, in rows that bend a little
                for (int i = -2; i <= 3; i++) for (int j = -4; j <= 4; j++) { no++; if (R(2) < 0.10f) continue; float u = i * 6.8f, v = j * 5.7f + (i & 1) * 2.8f, b = 0.0042f * v * v, c = Mathf.Cos(0.35f), s = Mathf.Sin(0.35f); var p = new Vector2(-114 + (u + b) * c - v * s + R(3) - 0.5f, 106 + (u + b) * s + v * c + R(4) - 0.5f); Tree(R(5) < 0.12f ? Pear : (i & 3) == 1 ? Cherry : (i & 3) == 2 ? Plum : Apple, p, R(6, 0.92f, 1.25f), 0.66f); }
                // its wall, with a gate standing open; a bee stand among the trees
                Vector2[] line = { new Vector2(-146, 82), new Vector2(-124, 77), new Vector2(-103, 81), new Vector2(-88, 92), new Vector2(-82, 112) }; float run = 0; for (int k = 0; k + 1 < line.Length; k++) { var d = line[k + 1] - line[k]; float len = d.magnitude; d /= len; int m = Mathf.RoundToInt(len / 2f); for (int i = 0; i < m; i++) { run += 2; if (run > 40 && run < 44 || run > 66 && run < 71) continue; var p = line[k] + d * ((i + 0.5f) * len / m); Lay(What.Wall, p, Ang(new Vector2(d.y, -d.x)), len / m + 0.06f, 0.5f); } }
                Lay(What.Gate, new Vector2(-104.6f, 80.7f), Ang(new Vector2(0.19f, -0.98f)), 1.7f, 0.5f); Lay(What.Hives, new Vector2(-121, 96), -70, 2.2f, 0.7f);
                // the hedgerow by the trail, with a tree in it now and then and a way through
                for (float y = 50; y < 139; y += 1.15f) { no++; var p = new Vector2(91.5f + 2.2f * BigLand.Noise(y / 17f, 3.3f, 9410) + 1.3f * (R(2) - 0.5f), y + R(3) - 0.5f); if (BigLand.Noise(y / 8f, 7.7f, 9411) < -0.36f) continue; float pick = R(4); Tree(pick < 0.62f ? Hazel : pick < 0.76f ? Bramble : pick < 0.93f ? Hawthorn : pick < 0.97f ? OakA : Cherry, p, pick < 0.62f ? R(5, 0.5f, 0.85f) : R(5, 0.75f, 1f), 0.4f, 1.5f, 0.55f); }
                // benches where there is something to look at: the sea, the mountain, the orchard
                Lay(What.Bench, new Vector2(133.6f, -89.6f), -14, 1.6f, 0.6f); Lay(What.Bench, new Vector2(-93f, 26f), 178, 1.6f, 0.6f); Lay(What.Bench, new Vector2(-99f, 72.6f), 130, 1.6f, 0.6f); Lay(What.Bench, new Vector2(22f, -99.3f), 90, 1.6f, 0.6f);
            }
            void Lay(What what, Vector2 p, float ang, float l, float w) { no++; if (q.shore(p) < 14f || way.At(p) < 1.2f || wall.At(p) < 3f) return; if (what != What.Bench && TrodAt(p) < 0.9f) return; feet.Add(p, 0.5f * Mathf.Max(l, w)); o.things.Add(new Thing { what = what, p = p, ang = ang, l = l, w = w, seed = no }); }

            /// <summary>Willows and alders with their feet by the ponds.</summary>
            void Ponds()
            {
                foreach (var k in q.ponds) for (int i = 0; i < 5; i++) { no++; float a = i * 1.257f + R(2) * 0.9f; if (i > 1 && R(3) < 0.35f) continue; Plant(i % 2 == 0 ? Willow : Alder, new Vector2(k.x, k.y) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k.z + R(4, 2.6f, 4.8f)), R(5, 0.8f, 1.15f), 0.6f, 1.3f); }
            }
        }
    }
}
