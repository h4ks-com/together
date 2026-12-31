using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The drawings behind the wallpapers, panelling and floors: each is one repeating tile, drawn here in code at
    /// first use. A tile says, for every point, how much of the first ink is there (red), how much of the second
    /// (green), and how light or shaded it is (blue: half is "as it is"). The painted shader colours it in, so one
    /// drawing serves every colourway. Sizes are in metres.
    /// </summary>
    public static class CoverPatterns
    {
        public struct M { public float a, b, s; public M(float a, float b = 0, float s = 0.5f) { this.a = a; this.b = b; this.s = s; } }
        public delegate M Draw(float x, float y, float px);

        public class Pattern
        {
            public string id;
            public float w, h;          // one repeat, in metres
            public Draw draw;
            Texture2D _tex; Color32[] _px; int _tw, _th; readonly object _gate = new object();

            /// <summary>Draws it, on whichever thread asks (a big one takes over a second: whoever knows it will be wanted asks ahead).</summary>
            public void Drawn()
            {
                lock (_gate)
                {
                    if (_px != null || _done) return;
                    // about a millimetre to the pixel, within reason (a wall is looked at from arm's length)
                    int tw = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(w * 900f)), 64, 1024), th = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(h * 900f)), 64, 1024);
                    if (h > 2.5f) { th = 2048; tw = Mathf.Min(tw, 512); }
                    var px = new Color32[tw * th];
                    float sx = w / tw, sy = h / th, soft = Mathf.Max(sx, sy) * 1.2f;
                    for (int j = 0; j < th; j++)
                        for (int i = 0; i < tw; i++)
                        {
                            var m = draw((i + 0.5f) * sx, (j + 0.5f) * sy, soft);
                            px[j * tw + i] = new Color32((byte)(Mathf.Clamp01(m.a) * 255f), (byte)(Mathf.Clamp01(m.b) * 255f), (byte)(Mathf.Clamp01(m.s) * 255f), 255);
                        }
                    _tw = tw; _th = th; _px = px;
                }
            }
            bool _done;

            public Texture2D Texture
            {
                get
                {
                    if (_tex != null) return _tex;
                    _done = false; Drawn();
                    _tex = new Texture2D(_tw, _th, TextureFormat.RGBA32, true, true) { name = "cover " + id, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 };
                    _tex.SetPixels32(_px); _px = null; _done = true;
                    _tex.Apply(true, false);
                    return _tex;
                }
            }
        }

        static volatile Dictionary<string, Pattern> _all; static Dictionary<string, Pattern> _new; static readonly object _making = new object();
        public static Pattern Get(string id) { if (_all == null) lock (_making) if (_all == null) Make(); return id != null && _all.TryGetValue(id, out var p) ? p : null; }

        // ------------------------------------------------------------------ shapes (signed distances: below 0 is inside)

        static float Wrap(float d, float period) => d - period * Mathf.Round(d / period);
        static float Cov(float d, float px) => Mathf.Clamp01(0.5f - d / px);
        static float Line(float d, float half, float px) => Cov(Mathf.Abs(d) - half, px);
        static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);
        static float Circle(float x, float y, float r) => Len(x, y) - r;
        static float Ellipse(float x, float y, float rx, float ry)
        {
            float k = Len(x / rx, y / ry);
            return (k - 1f) * Mathf.Min(rx, ry);
        }
        static void Rot(ref float x, ref float y, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r), nx = x * c + y * s, ny = -x * s + y * c;
            x = nx; y = ny;
        }
        static float EllipseAt(float x, float y, float cx, float cy, float rx, float ry, float deg)
        {
            x -= cx; y -= cy; Rot(ref x, ref y, deg);
            return Ellipse(x, y, rx, ry);
        }
        static float Box(float x, float y, float hx, float hy)
        {
            float dx = Mathf.Abs(x) - hx, dy = Mathf.Abs(y) - hy;
            return Len(Mathf.Max(dx, 0), Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0);
        }
        static float Seg(float x, float y, float ax, float ay, float bx, float by)
        {
            float px = x - ax, py = y - ay, bax = bx - ax, bay = by - ay;
            float t = Mathf.Clamp01((px * bax + py * bay) / (bax * bax + bay * bay));
            return Len(px - bax * t, py - bay * t);
        }
        /// <summary>A heart of this height, its point at the bottom, centred.</summary>
        static float Heart(float x, float y, float size)
        {
            x = Mathf.Abs(x) / size; y = y / size + 0.5f;
            float d;
            if (y + x > 1f) d = Len(x - 0.25f, y - 0.75f) - 0.35355f;
            else
            {
                float m = 0.5f * Mathf.Max(x + y, 0f);
                d = Mathf.Sqrt(Mathf.Min(x * x + (y - 1f) * (y - 1f), (x - m) * (x - m) + (y - m) * (y - m))) * Mathf.Sign(x - y);
            }
            return d * size;
        }
        /// <summary>A five-pointed star of this outer radius, one point up.</summary>
        static float Star(float x, float y, float r, float inner = 0.45f)
        {
            // (Inigo Quilez's five-pointed star)
            const float k1x = 0.809016994f, k1y = -0.587785252f, k2x = -0.809016994f, k2y = -0.587785252f;
            x = Mathf.Abs(x);
            float d1 = Mathf.Max(k1x * x + k1y * y, 0f); x -= 2f * d1 * k1x; y -= 2f * d1 * k1y;
            float d2 = Mathf.Max(k2x * x + k2y * y, 0f); x -= 2f * d2 * k2x; y -= 2f * d2 * k2y;
            x = Mathf.Abs(x); y -= r;
            float bax = inner * r * -k1y, bay = inner * r * k1x - r;      // rf * (-k1.y, k1.x) - (0, 1), scaled
            bax = inner * r * 0.587785252f; bay = inner * r * 0.809016994f - r;
            float h = Mathf.Clamp((x * bax + y * bay) / (bax * bax + bay * bay), 0f, 1f);
            float ex = x - bax * h, ey = y - bay * h;
            return Len(ex, ey) * Mathf.Sign(y * bax - x * bay);
        }
        static float Hash(int i, int j, int k = 0)
        {
            unchecked
            {
                uint n = (uint)(i * 374761393 + j * 668265263 + k * 2147483647);
                n = (n ^ (n >> 13)) * 1274126177u;
                return ((n ^ (n >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }
        /// <summary>Soft blotchy noise that repeats every `period` cells.</summary>
        static float Noise(float x, float y, int period, int seed = 0)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float fx = x - i, fy = y - j;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int W(int v) => ((v % period) + period) % period;
            float a = Hash(W(i), W(j), seed), b = Hash(W(i + 1), W(j), seed), c = Hash(W(i), W(j + 1), seed), d = Hash(W(i + 1), W(j + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>A motif repeated half-drop: one in the lower-left quarter of the tile and one in the upper-right.
        /// The shape gets the point measured from its own middle, and which of the two it is.</summary>
        static Draw HalfDrop(float w, float h, Func<float, float, int, float, M> shape) => (x, y, px) =>
        {
            var m1 = shape(Wrap(x - w * 0.25f, w), Wrap(y - h * 0.25f, h), 0, px);
            var m2 = shape(Wrap(x - w * 0.75f, w), Wrap(y - h * 0.75f, h), 1, px);
            return new M(Mathf.Max(m1.a, m2.a), Mathf.Max(m1.b, m2.b), 0.5f);
        };

        static void Add(string id, float w, float h, Draw d) => _new[id] = new Pattern { id = id, w = w, h = h, draw = d };

        /// <summary>Bricks, tiles or blocks laid in courses, each course half a brick along from the one below: how far
        /// the point is inside its own brick's edge, and which brick it is.</summary>
        static float Bond(float x, float y, float bw, float bh, out int bi, out int bj, bool running = true)
        {
            bj = Mathf.FloorToInt(y / bh);
            float off = running && (bj & 1) == 1 ? bw * 0.5f : 0f;
            bi = Mathf.FloorToInt((x + off) / bw);
            float fx = (x + off) - bi * bw, fy = y - bj * bh;
            return Mathf.Min(Mathf.Min(fx, bw - fx), Mathf.Min(fy, bh - fy));
        }

        // ------------------------------------------------------------------ the drawings

        static void Make()
        {
            _new = new Dictionary<string, Pattern>();

            // ---- paints with something to them
            Add("two_tone", 0.5f, 3.4f, (x, y, px) =>
            {
                float low = Cov(y - 0.95f, px);                          // the lower colour, up to the rail
                float rail = Line(y - 0.975f, 0.025f, px);
                float lip = Line(y - 0.998f, 0.004f, px) * 0.12f - Line(y - 0.952f, 0.004f, px) * 0.14f;
                return new M(low, rail, 0.5f + lip);
            });
            Add("ombre", 0.5f, 3.4f, (x, y, px) => new M(Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(y / 2.6f)), 0, 0.5f));
            Add("wash", 1.6f, 1.6f, (x, y, px) =>
            {
                float n = Noise(x / 1.6f * 6, y / 1.6f * 6, 6, 1) * 0.6f + Noise(x / 1.6f * 14, y / 1.6f * 14, 14, 2) * 0.4f;
                return new M(Mathf.SmoothStep(0.35f, 0.75f, n), 0, 0.5f);
            });

            // ---- cute
            Add("dots", 0.16f, 0.16f, HalfDrop(0.16f, 0.16f, (x, y, k, px) => new M(Cov(Circle(x, y, 0.024f), px))));
            Add("hearts", 0.22f, 0.22f, HalfDrop(0.22f, 0.22f, (x, y, k, px) => new M(Cov(Heart(x, y, 0.07f), px))));
            Add("stars", 0.26f, 0.26f, (x, y, px) =>
            {
                var m = HalfDrop(0.26f, 0.26f, (u, v, k, p) => { Rot(ref u, ref v, k == 0 ? 0 : 18); return new M(Cov(Star(u, v, 0.04f), p)); })(x, y, px);
                float small = Mathf.Min(Circle(Wrap(x - 0.195f, 0.26f), Wrap(y - 0.065f, 0.26f), 0.008f), Circle(Wrap(x - 0.065f, 0.26f), Wrap(y - 0.195f, 0.26f), 0.008f));
                return new M(m.a, Cov(small, px));
            });
            Add("moons", 0.32f, 0.32f, HalfDrop(0.32f, 0.32f, (x, y, k, px) =>
            {
                if (k == 0)
                {
                    float moon = Mathf.Max(Circle(x, y, 0.045f), -Circle(x - 0.022f, y - 0.012f, 0.038f));
                    return new M(Cov(moon, px), Cov(Star(x - 0.07f, y + 0.05f, 0.014f), px));
                }
                return new M(Cov(Circle(x + 0.08f, y - 0.06f, 0.006f), px), Cov(Star(x, y, 0.03f), px));
            }));
            Add("bows", 0.26f, 0.26f, HalfDrop(0.26f, 0.26f, (x, y, k, px) =>
            {
                float ax = Mathf.Abs(x);
                // two loops, pinched at the knot, rounded at their ends; two tails; a knot in the second ink
                float loop = Mathf.Max(Mathf.Abs(y) - (0.006f + 0.5f * ax), ax - 0.05f) - 0.004f;
                loop = Mathf.Max(loop, Circle(ax - 0.03f, y, 0.034f));
                float tails = Mathf.Min(Seg(x, y, 0, 0, -0.022f, -0.045f), Seg(x, y, 0, 0, 0.022f, -0.045f)) - 0.0065f;
                float bow = Mathf.Min(loop, tails);
                return new M(Cov(bow, px), Cov(Circle(x, y, 0.011f), px));
            }));
            Add("strawberries", 0.24f, 0.24f, HalfDrop(0.24f, 0.24f, (x, y, k, px) =>
            {
                Rot(ref x, ref y, k == 0 ? -10 : 12);
                float body = Len(x * (1f + Mathf.Max(0f, -y) * 9f), y * (y < 0 ? 0.72f : 1.15f)) - 0.03f;
                float seeds = 1f;
                foreach (var (sx, sy) in new[] { (-0.012f, 0.004f), (0.012f, 0.004f), (0f, -0.008f), (-0.008f, -0.02f), (0.008f, -0.02f), (0f, 0.014f) })
                    seeds = Mathf.Min(seeds, Ellipse(x - sx, y - sy, 0.0022f, 0.0036f));
                float cap = Mathf.Min(Star(x, y - 0.024f, 0.02f, 0.5f), Seg(x, y, 0, 0.028f, 0.004f, 0.042f) - 0.003f);
                float c = Cov(cap, px);
                return new M(Cov(body, px) * (1f - Cov(seeds, px)) * (1f - c), c);
            }));
            Add("cherries", 0.24f, 0.24f, HalfDrop(0.24f, 0.24f, (x, y, k, px) =>
            {
                if (k == 1) x = -x;
                float fruit = Mathf.Min(Circle(x + 0.022f, y + 0.022f, 0.019f), Circle(x - 0.02f, y + 0.03f, 0.019f));
                float shine = Mathf.Min(Circle(x + 0.028f, y + 0.016f, 0.005f), Circle(x - 0.014f, y + 0.024f, 0.005f));
                float stems = Mathf.Min(Seg(x, y, -0.02f, -0.004f, 0.006f, 0.04f), Seg(x, y, 0.02f, -0.012f, 0.006f, 0.04f)) - 0.0028f;
                float leaf = EllipseAt(x, y, 0.024f, 0.044f, 0.02f, 0.009f, -20f);
                float green = Mathf.Min(stems, leaf);
                float f = Cov(fruit, px) * (1f - Cov(shine, px));
                return new M(f, Cov(green, px) * (1f - Cov(fruit, px)));
            }));
            Add("paws", 0.24f, 0.24f, HalfDrop(0.24f, 0.24f, (x, y, k, px) =>
            {
                Rot(ref x, ref y, k == 0 ? 18 : -22);
                float d = Ellipse(x, y + 0.01f, 0.021f, 0.017f);
                foreach (var (tx, ty) in new[] { (-0.024f, 0.012f), (-0.009f, 0.026f), (0.009f, 0.026f), (0.024f, 0.012f) })
                    d = Mathf.Min(d, Ellipse(x - tx, y - ty, 0.0075f, 0.0095f));
                return new M(Cov(d, px));
            }));
            Add("clouds", 0.4f, 0.3f, HalfDrop(0.4f, 0.3f, (x, y, k, px) =>
            {
                if (k == 1) { x = -x; x *= 1.2f; y *= 1.2f; }
                float d = Mathf.Min(Mathf.Min(Circle(x + 0.04f, y, 0.022f), Circle(x + 0.012f, y - 0.014f, 0.03f)), Mathf.Min(Circle(x - 0.022f, y - 0.006f, 0.025f), Circle(x - 0.047f, y + 0.002f, 0.017f)));
                d = Mathf.Min(d, Box(x + 0.002f, y + 0.008f, 0.046f, 0.011f) - 0.004f);
                d = Mathf.Max(d, -(y + 0.021f));
                return new M(Cov(d, px));
            }));
            Add("rainbows", 0.3f, 0.3f, HalfDrop(0.3f, 0.3f, (x, y, k, px) =>
            {
                y += 0.025f;
                float r = Len(x, y), up = Cov(-y, px);
                float outer = Line(r - 0.052f, 0.0065f, px), mid = Line(r - 0.037f, 0.0065f, px), inner = Line(r - 0.022f, 0.0065f, px);
                float puffs = Mathf.Min(Circle(Mathf.Abs(x) - 0.045f, y + 0.002f, 0.014f), Circle(Mathf.Abs(x) - 0.03f, y - 0.002f, 0.011f));
                return new M(Mathf.Max(outer, inner) * up * (1f - Cov(puffs, px)), Mathf.Max(mid * up, 0) * (1f - Cov(puffs, px)));
            }));
            Add("daisies", 0.2f, 0.2f, HalfDrop(0.2f, 0.2f, (x, y, k, px) =>
            {
                Rot(ref x, ref y, k * 22);
                float petals = 1f;
                for (int i = 0; i < 8; i++) petals = Mathf.Min(petals, EllipseAt(x, y, Mathf.Cos(i * Mathf.PI / 4) * 0.021f, Mathf.Sin(i * Mathf.PI / 4) * 0.021f, 0.014f, 0.0068f, -i * 45f));
                float c = Cov(Circle(x, y, 0.0095f), px);
                return new M(Cov(petals, px) * (1f - c), c);
            }));
            Add("gingham", 0.1f, 0.1f, (x, y, px) =>
            {
                float sx = Line(Wrap(x - 0.025f, 0.1f), 0.025f, px), sy = Line(Wrap(y - 0.025f, 0.1f), 0.025f, px);
                return new M(0.48f * (sx + sy), 0, 0.5f);
            });
            Add("candy", 0.14f, 0.14f, (x, y, px) => new M(Line(Wrap(x - 0.035f, 0.14f), 0.028f, px), Line(Wrap(x - 0.105f, 0.14f), 0.004f, px)));
            Add("scallops", 0.16f, 0.16f, (x, y, px) => Scales(x, y, px, 0.08f, false));
            Add("sprinkles", 0.3f, 0.3f, (x, y, px) =>
            {
                float a = 0, b = 0;
                for (int i = 0; i < 16; i++)
                {
                    float cx = Hash(i, 1) * 0.3f, cy = Hash(i, 2) * 0.3f, ang = Hash(i, 3) * Mathf.PI, len = 0.011f;
                    // (kept on a loose grid so none overlap much)
                    cx = (i % 4 + 0.25f + 0.5f * Hash(i, 4)) * 0.075f; cy = (i / 4 + 0.25f + 0.5f * Hash(i, 5)) * 0.075f;
                    float u = Wrap(x - cx, 0.3f), v = Wrap(y - cy, 0.3f);
                    float d = Seg(u, v, -Mathf.Cos(ang) * len, -Mathf.Sin(ang) * len, Mathf.Cos(ang) * len, Mathf.Sin(ang) * len) - 0.0042f;
                    if (i % 2 == 0) a = Mathf.Max(a, Cov(d, px)); else b = Mathf.Max(b, Cov(d, px));
                }
                return new M(a, b);
            });
            Add("bunnies", 0.26f, 0.26f, HalfDrop(0.26f, 0.26f, (x, y, k, px) =>
            {
                if (k == 1) Rot(ref x, ref y, -8); else Rot(ref x, ref y, 6);
                y += 0.012f;
                float ax = Mathf.Abs(x);
                float head = Ellipse(x, y, 0.027f, 0.023f);
                float ears = EllipseAt(ax, y, 0.013f, 0.04f, 0.0085f, 0.024f, 12f);
                float inner = EllipseAt(ax, y, 0.013f, 0.04f, 0.004f, 0.016f, 12f);
                float eyes = Circle(ax - 0.0105f, y - 0.003f, 0.0032f);
                float cheeks = Ellipse(ax - 0.017f, y + 0.007f, 0.0055f, 0.0035f);
                float nose = Ellipse(x, y + 0.005f, 0.003f, 0.0022f);
                float pink = Mathf.Min(Mathf.Min(inner, cheeks), nose);
                float body = Cov(Mathf.Min(head, ears), px);
                return new M(body * (1f - Cov(eyes, px)) * (1f - Cov(pink, px)), Cov(pink, px));
            }));
            Add("kitties", 0.26f, 0.26f, HalfDrop(0.26f, 0.26f, (x, y, k, px) =>
            {
                if (k == 1) Rot(ref x, ref y, 7); else Rot(ref x, ref y, -5);
                float ax = Mathf.Abs(x);
                float head = Ellipse(x, y, 0.03f, 0.024f);
                // ears: a triangle each side, by three edges
                float ex = ax - 0.019f, ey = y - 0.026f;
                float ear = Mathf.Max(Mathf.Max(-ey - 0.012f, ey * 0.55f + ex * 1.0f - 0.006f), ey * 0.55f - ex * 1.0f - 0.008f);
                float eyes = Ellipse(ax - 0.012f, y - 0.002f, 0.0032f, 0.0045f);
                float nose = Ellipse(x, y + 0.006f, 0.0034f, 0.0024f);
                float inner = Mathf.Max(Mathf.Max(-ey - 0.008f, ey * 0.55f + ex * 1.0f - 0.0015f), ey * 0.55f - ex * 1.0f - 0.0035f);
                float pink = Mathf.Min(nose, inner);
                float whiskers = Mathf.Min(Seg(ax, y, 0.02f, 0.004f, 0.04f, 0.008f), Seg(ax, y, 0.02f, -0.002f, 0.04f, -0.006f)) - 0.0012f;
                float body = Cov(Mathf.Min(Mathf.Min(head, ear), whiskers), px);
                return new M(body * (1f - Cov(eyes, px)) * (1f - Cov(pink, px)), Cov(pink, px));
            }));

            // ---- florals and classics
            Add("damask", 0.3f, 0.44f, HalfDrop(0.3f, 0.44f, (x, y, k, px) =>
            {
                float ax = Mathf.Abs(x);
                float d = Ellipse(x, y, 0.016f, 0.052f);                                         // the middle leaf
                d = Mathf.Min(d, EllipseAt(ax, y, 0.034f, 0.022f, 0.011f, 0.036f, -34f));        // upper pair, sweeping out
                d = Mathf.Min(d, EllipseAt(ax, y, 0.03f, -0.034f, 0.009f, 0.03f, 40f));          // lower pair
                d = Mathf.Min(d, Mathf.Abs(Circle(ax - 0.052f, y + 0.004f, 0.013f)) - 0.0042f);  // a curl each side
                d = Mathf.Min(d, Ellipse(x, y - 0.078f, 0.008f, 0.018f));                        // bud above
                d = Mathf.Min(d, Ellipse(x, y + 0.078f, 0.008f, 0.018f));                        // and below
                d = Mathf.Min(d, EllipseAt(ax, y, 0.02f, 0.076f, 0.005f, 0.014f, -30f));
                d = Mathf.Min(d, EllipseAt(ax, y, 0.02f, -0.076f, 0.005f, 0.014f, 30f));
                float veins = Mathf.Min(Seg(x, y, 0, -0.04f, 0, 0.04f), Seg(ax, y, 0.026f, 0.008f, 0.042f, 0.036f)) - 0.0016f;
                float diamond = (Mathf.Abs(Wrap(x - 0.15f, 0.3f)) / 0.012f + Mathf.Abs(Wrap(y - 0.22f, 0.44f)) / 0.02f - 1f) * 0.01f;
                return new M(Mathf.Max(Cov(d, px) * (1f - Cov(veins, px)), Cov(diamond, px)));
            }));
            Add("trellis", 0.2f, 0.2f, (x, y, px) =>
            {
                float d1 = Wrap((x + y) * 0.70710678f, 0.14142136f), d2 = Wrap((x - y) * 0.70710678f, 0.14142136f);
                float lines = Mathf.Max(Line(d1, 0.004f, px), Line(d2, 0.004f, px));
                float knot = Cov(Len(d1, d2) - 0.011f, px);
                return new M(lines * (1f - knot), knot);
            });
            Add("quatrefoil", 0.14f, 0.14f, (x, y, px) =>
            {
                float u = Wrap(x - 0.07f, 0.14f), v = Wrap(y - 0.07f, 0.14f);
                float d = Mathf.Min(Mathf.Min(Circle(u - 0.03f, v, 0.034f), Circle(u + 0.03f, v, 0.034f)), Mathf.Min(Circle(u, v - 0.03f, 0.034f), Circle(u, v + 0.03f, 0.034f)));
                return new M(Line(d, 0.0045f, px));
            });
            Add("ditsy", 0.3f, 0.3f, (x, y, px) =>
            {
                float a = 0, b = 0;
                for (int i = 0; i < 9; i++)
                {
                    float cx = (i % 3 + 0.2f + 0.6f * Hash(i, 11)) * 0.1f, cy = (i / 3 + 0.2f + 0.6f * Hash(i, 12)) * 0.1f;
                    float u = Wrap(x - cx, 0.3f), v = Wrap(y - cy, 0.3f);
                    Rot(ref u, ref v, Hash(i, 13) * 72f);
                    float s = 0.8f + 0.5f * Hash(i, 14);
                    float petals = 1f;
                    for (int p = 0; p < 5; p++) petals = Mathf.Min(petals, Circle(u - Mathf.Cos(p * 1.2566f) * 0.0095f * s, v - Mathf.Sin(p * 1.2566f) * 0.0095f * s, 0.0062f * s));
                    float centre = Circle(u, v, 0.0042f * s);
                    float leaf = EllipseAt(u, v, 0.02f * s, -0.012f * s, 0.009f * s, 0.004f * s, 30f);
                    a = Mathf.Max(a, Cov(petals, px) * (1f - Cov(centre, px)));
                    b = Mathf.Max(b, Mathf.Max(Cov(centre, px), Cov(leaf, px) * (1f - Cov(petals, px))));
                }
                return new M(a, b);
            });
            Add("rosebuds", 0.22f, 0.22f, HalfDrop(0.22f, 0.22f, (x, y, k, px) =>
            {
                if (k == 1) x = -x;
                float rose = Circle(x, y - 0.006f, 0.02f);
                // the petals' edges: a ring and a comma inside the bloom, left as the paper showing through
                float ring = Mathf.Abs(Circle(x - 0.002f, y - 0.005f, 0.011f)) - 0.0016f;
                ring = Mathf.Max(ring, -(x + y * 0.6f + 0.004f));
                float comma = Mathf.Abs(Circle(x + 0.001f, y - 0.007f, 0.0045f)) - 0.0015f;
                float cut = Mathf.Min(ring, comma);
                float stem = Seg(x, y, 0, -0.024f, 0.006f, -0.06f) - 0.0022f;
                float leaves = Mathf.Min(EllipseAt(x, y, -0.02f, -0.034f, 0.017f, 0.0075f, -28f), EllipseAt(x, y, 0.024f, -0.04f, 0.015f, 0.007f, 32f));
                float r = Cov(rose, px);
                return new M(r * (1f - Cov(cut, px)), Cov(Mathf.Min(stem, leaves), px) * (1f - r));
            }));
            Add("vines", 0.24f, 0.48f, (x, y, px) =>
            {
                float a = 0, b = 0;
                for (int col = 0; col < 2; col++)
                {
                    float cx = 0.06f + col * 0.12f, phase = col * Mathf.PI;
                    float u = Wrap(x - cx, 0.24f);
                    float sway = 0.018f * Mathf.Sin(y / 0.48f * 2 * Mathf.PI * 2 + phase);
                    b = Mathf.Max(b, Line((u - sway) * 0.93f, 0.0026f, px));
                    for (int i = 0; i < 8; i++)
                    {
                        float ly = (i + 0.5f) * 0.06f, side = i % 2 == 0 ? 1f : -1f;
                        float lsway = 0.018f * Mathf.Sin(ly / 0.48f * 2 * Mathf.PI * 2 + phase);
                        float v = Wrap(y - ly, 0.48f);
                        float d = EllipseAt(u, v, lsway + side * 0.02f, 0.01f, 0.019f, 0.0085f, side * -35f);
                        float vein = Seg(u, v, lsway, 0, lsway + side * 0.034f, 0.022f) - 0.0012f;
                        a = Mathf.Max(a, Cov(d, px) * (1f - Cov(vein, px)));
                    }
                }
                return new M(a, b * (1f - a));
            });
            Add("pinstripe", 0.06f, 0.06f, (x, y, px) => new M(Line(Wrap(x - 0.03f, 0.06f), 0.0022f, px)));
            Add("regency", 0.24f, 0.24f, (x, y, px) =>
            {
                float u = Wrap(x - 0.12f, 0.24f);
                return new M(Line(u, 0.04f, px), Mathf.Max(Line(Mathf.Abs(u) - 0.058f, 0.0035f, px), Line(Mathf.Abs(u) - 0.07f, 0.0015f, px)));
            });
            Add("harlequin", 0.2f, 0.32f, (x, y, px) =>
            {
                // diamonds, every other one inked; a bead where four meet
                float u = x / 0.2f + y / 0.32f, v = x / 0.2f - y / 0.32f;
                int iu = Mathf.FloorToInt(u), iv = Mathf.FloorToInt(v);
                float fu = u - iu, fv = v - iv, edge = Mathf.Min(Mathf.Min(fu, 1 - fu), Mathf.Min(fv, 1 - fv)) * 0.085f;
                float ink = ((iu + iv) & 1) == 0 ? Cov(-edge + 0.001f, px) : 0f;
                float bead = Mathf.Min(Mathf.Min(Circle(Wrap(x, 0.2f), Wrap(y, 0.32f), 0.007f), Circle(Wrap(x - 0.1f, 0.2f), Wrap(y - 0.16f, 0.32f), 0.007f)),
                                       Mathf.Min(Circle(Wrap(x - 0.1f, 0.2f), Wrap(y, 0.32f), 0.007f), Circle(Wrap(x, 0.2f), Wrap(y - 0.16f, 0.32f), 0.007f)));
                float bd = Cov(bead, px);
                return new M(ink * (1f - bd), bd);
            });
            Add("fans", 0.2f, 0.2f, (x, y, px) => Scales(x, y, px, 0.1f, true));
            Add("tartan", 0.32f, 0.32f, (x, y, px) =>
            {
                float bx = Line(Wrap(x - 0.08f, 0.32f), 0.055f, px), by = Line(Wrap(y - 0.08f, 0.32f), 0.055f, px);
                float lx = Mathf.Max(Line(Wrap(x - 0.24f, 0.32f), 0.004f, px), Line(Wrap(x - 0.08f, 0.32f), 0.0025f, px));
                float ly = Mathf.Max(Line(Wrap(y - 0.24f, 0.32f), 0.004f, px), Line(Wrap(y - 0.08f, 0.32f), 0.0025f, px));
                float weave = 0.5f + 0.02f * Mathf.Sin((x + y) * 1400f);
                return new M(0.46f * (bx + by), Mathf.Max(lx, ly), weave);
            });
            Add("fleur", 0.22f, 0.26f, HalfDrop(0.22f, 0.26f, (x, y, k, px) =>
            {
                float ax = Mathf.Abs(x);
                float d = Ellipse(x, y - 0.012f, 0.0085f, 0.03f);
                d = Mathf.Min(d, EllipseAt(ax, y, 0.019f, 0.008f, 0.0068f, 0.023f, -38f));
                d = Mathf.Min(d, Mathf.Abs(Circle(ax - 0.027f, y - 0.012f, 0.008f)) - 0.003f);
                d = Mathf.Min(d, Box(x, y + 0.014f, 0.017f, 0.0035f) - 0.001f);
                d = Mathf.Min(d, Ellipse(x, y + 0.03f, 0.0055f, 0.013f));
                d = Mathf.Min(d, EllipseAt(ax, y, 0.012f, -0.027f, 0.004f, 0.011f, 30f));
                return new M(Cov(d, px));
            }));

            // ---- panels and materials
            Add("wainscot", 0.7f, 3.4f, (x, y, px) =>
            {
                float low = Cov(y - 0.92f, px);
                float shade = 0.5f;
                // a raised panel in each repeat: light along its top and left edges, shade along the bottom and right
                float u = Wrap(x - 0.35f, 0.7f), v = y - 0.5f;
                float d = Box(u, v, 0.27f, 0.3f);
                if (y < 0.92f)
                {
                    float groove = Line(d, 0.006f, px);
                    float lit = (v > 0 && Mathf.Abs(u) < 0.27f) || u < -0.26f ? 1f : -1f;
                    shade += groove * -0.09f + Line(d + 0.012f, 0.005f, px) * 0.05f * lit + Line(Box(u, v, 0.2f, 0.23f), 0.004f, px) * -0.05f;
                    shade += Line(Wrap(x, 0.7f), 0.0018f, px) * -0.05f;      // where the stiles meet
                }
                float rail = Line(y - 0.945f, 0.03f, px);
                shade += Line(y - 0.972f, 0.004f, px) * 0.1f - Line(y - 0.917f, 0.004f, px) * 0.12f - Line(y - 0.905f, 0.01f, px) * 0.05f;
                return new M(Mathf.Max(low, rail), 0, shade);
            });
            Add("beadboard", 0.36f, 3.4f, (x, y, px) =>
            {
                float low = Cov(y - 1.02f, px);
                float shade = 0.5f;
                if (y < 1.02f)
                {
                    float u = Wrap(x, 0.09f);
                    shade += -0.11f * Line(u, 0.0024f, px) + 0.05f * Line(u - 0.006f, 0.003f, px) - 0.03f * Line(Wrap(x - 0.045f, 0.09f), 0.0012f, px);
                }
                float cap = Line(y - 1.04f, 0.024f, px);
                shade += Line(y - 1.061f, 0.004f, px) * 0.1f - Line(y - 1.018f, 0.004f, px) * 0.12f;
                return new M(Mathf.Max(low, cap), 0, shade);
            });
            Add("wood_panel", 0.84f, 0.84f, (x, y, px) =>
            {
                int board = Mathf.FloorToInt(x / 0.14f);
                float u = x - board * 0.14f;
                float tone = (Hash(board, 7) - 0.5f) * 0.09f;
                float grain = (Noise(x / 0.84f * 60, y / 0.84f * 6 + board * 3.1f, 6, 3) - 0.5f) * 0.05f;
                float groove = -0.14f * Line(u, 0.003f, px) - 0.14f * Line(u - 0.14f, 0.003f, px) + 0.04f * Line(u - 0.008f, 0.003f, px);
                return new M(0, 0, 0.5f + tone + grain + groove);
            });
            Add("shiplap", 0.96f, 0.96f, (x, y, px) =>
            {
                int board = Mathf.FloorToInt(y / 0.16f);
                float v = y - board * 0.16f;
                float tone = (Hash(board, 9) - 0.5f) * 0.035f;
                float gap = -0.16f * Line(v, 0.0035f, px) - 0.16f * Line(v - 0.16f, 0.0035f, px) + 0.045f * Line(v - 0.152f, 0.003f, px);
                float grain = (Noise(x / 0.96f * 6, y / 0.96f * 70, 6, 4) - 0.5f) * 0.025f;
                return new M(0, 0, 0.5f + tone + gap + grain);
            });
            Add("brick", 0.9f, 0.6f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.225f, 0.075f, out int bi, out int bj);
                float mortar = Cov(edge - 0.006f, px);
                float tone = (Hash(((bi % 4) + 4) % 4, ((bj % 8) + 8) % 8, 21) - 0.5f) * 0.2f;
                float rough = (Noise(x / 0.9f * 40, y / 0.6f * 28, 40, 5) - 0.5f) * 0.07f;
                float lip = Cov(edge - 0.012f, px) * (1f - mortar) * -0.04f;
                return new M(mortar, 0, 0.5f + (1f - mortar) * (tone + rough) + lip);
            });
            Add("subway", 0.3f, 0.15f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.15f, 0.075f, out int bi, out int bj);
                float grout = Cov(edge - 0.003f, px);
                float fy = y - bj * 0.075f;
                float glaze = Mathf.SmoothStep(0.03f, 0.07f, fy) * 0.05f - Mathf.SmoothStep(0.02f, 0.0f, fy) * 0.03f;
                return new M(grout, 0, 0.5f + (1f - grout) * glaze);
            });
            Add("square_tile", 0.3f, 0.3f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.15f, 0.15f, out int bi, out int bj, false);
                float grout = Cov(edge - 0.003f, px);
                float fy = y - bj * 0.15f;
                float tone = (Hash(bi & 1, bj & 1, 31) - 0.5f) * 0.03f;
                return new M(grout, 0, 0.5f + (1f - grout) * (Mathf.SmoothStep(0.08f, 0.145f, fy) * 0.05f + tone));
            });
            Add("mosaic", 0.24f, 0.24f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.03f, 0.03f, out int bi, out int bj, false);
                float grout = Cov(edge - 0.0022f, px);
                float pick = Hash(bi & 7, bj & 7, 41);
                return new M(grout, (1f - grout) * (pick > 0.7f ? 1f : 0f), 0.5f + (1f - grout) * (Hash(bi & 7, bj & 7, 42) - 0.5f) * 0.1f);
            });
            Add("stone", 1.0f, 0.5f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.5f, 0.25f, out int bi, out int bj);
                float joint = Cov(edge - 0.005f, px);
                float tone = (Hash(bi & 1, bj & 1, 51) - 0.5f) * 0.1f;
                float rough = (Noise(x * 14, y * 14, 14, 6) - 0.5f) * 0.09f + (Noise(x * 36, y * 36, 36, 7) - 0.5f) * 0.04f;
                float chamfer = Cov(edge - 0.014f, px) * (1f - joint) * -0.05f;
                return new M(joint, 0, 0.5f + (1f - joint) * (tone + rough) + chamfer);
            });
            Add("plaster", 1.6f, 1.6f, (x, y, px) =>
            {
                float n = (Noise(x / 1.6f * 5, y / 1.6f * 5, 5, 8) - 0.5f) * 0.09f + (Noise(x / 1.6f * 13, y / 1.6f * 13, 13, 9) - 0.5f) * 0.05f + (Noise(x / 1.6f * 40, y / 1.6f * 40, 40, 10) - 0.5f) * 0.025f;
                return new M(0, 0, 0.5f + n);
            });
            Add("quilted", 0.2f, 0.2f, (x, y, px) =>
            {
                float d1 = Wrap((x + y) * 0.70710678f, 0.14142136f), d2 = Wrap((x - y) * 0.70710678f, 0.14142136f);
                float crease = Mathf.Min(Mathf.Abs(d1), Mathf.Abs(d2));
                float pillow = Mathf.SmoothStep(0f, 0.05f, crease);
                float button = Cov(Len(d1, d2) - 0.008f, px);
                // each pillow is lighter toward its upper side, as the light falls
                float tilt = (Mathf.Abs(d1) < Mathf.Abs(d2) ? d1 : d2) * 0.5f;
                return new M(0, button, 0.5f + (pillow - 0.75f) * 0.16f + tilt * (1f - button) * 0.4f);
            });
            Add("tile_half", 0.3f, 3.4f, (x, y, px) =>
            {
                float low = Cov(y - 1.2f, px);
                float edge = Bond(x, y, 0.15f, 0.15f, out int bi, out int bj, false);
                float grout = y < 1.2f ? Cov(edge - 0.003f, px) : 0f;
                float border = Line(y - 1.225f, 0.025f, px);
                float fy = y - bj * 0.15f;
                float shade = 0.5f + (y < 1.2f ? (1f - grout) * Mathf.SmoothStep(0.08f, 0.145f, fy) * 0.05f : 0f) + Line(y - 1.248f, 0.003f, px) * 0.08f - Line(y - 1.202f, 0.003f, px) * 0.1f;
                return new M(low * (1f - grout) * (1f - border), Mathf.Max(grout, border), shade);
            });

            // ---- floors
            Add("herringbone", 0.64f, 0.64f, (x, y, px) =>
            {
                const float w = 0.08f; const int n = 4;
                int i = Mathf.FloorToInt(x / w), j = Mathf.FloorToInt(y / w);
                float fx = x / w - i, fy = y / w - j;
                int d = (((i - j) % (2 * n)) + 2 * n) % (2 * n);
                float along, across; int id;
                if (d < n) { along = (d + fx) / n; across = fy; id = j * 31 + Mathf.FloorToInt((i - j - d) / (2f * n) + 0.5f) * 7; }
                else { along = ((2 * n - 1 - d) + fy) / n; across = fx; id = i * 17 + Mathf.FloorToInt((i - j - d) / (2f * n) + 0.5f) * 13 + 5; }
                float edge = Mathf.Min(Mathf.Min(across, 1 - across) * w, Mathf.Min(along, 1 - along) * w * n);
                float seam = Cov(edge - 0.0016f, px);
                float tone = (Hash(((id % 16) + 16) % 16, 3, 61) - 0.5f) * 0.14f;
                float grain = (Noise(along * 3 + id, across * 9, 64, 11) - 0.5f) * 0.05f;
                return new M(0, 0, 0.5f + tone + grain - seam * 0.14f);
            });
            Add("chevron", 0.5f, 0.6f, (x, y, px) =>
            {
                float u = Wrap(x, 0.5f);                      // the zigzag's points are at 0 and a quarter metre either side
                float v = y + Mathf.Abs(u) * 0.8f;
                int row = Mathf.FloorToInt(v / 0.1f);
                float fv = v - row * 0.1f;
                float seam = Mathf.Max(Line(fv, 0.0016f, px), Line(fv - 0.1f, 0.0016f, px));
                seam = Mathf.Max(seam, Mathf.Max(Line(u, 0.0018f, px), Line(Mathf.Abs(u) - 0.25f, 0.0018f, px)));
                float tone = (Hash(((row % 6) + 6) % 6, u > 0 ? 1 : 0, 71) - 0.5f) * 0.13f;
                float grain = (Noise(v * 60, Mathf.Abs(u) * 8, 4, 12) - 0.5f) * 0.04f;
                return new M(0, 0, 0.5f + tone + grain - seam * 0.14f);
            });
            Add("basket", 0.64f, 0.64f, (x, y, px) =>
            {
                const float b = 0.32f;
                int bi = Mathf.FloorToInt(x / b), bj = Mathf.FloorToInt(y / b);
                float fx = x - bi * b, fy = y - bj * b;
                bool across = ((bi + bj) & 1) == 0;
                float t = across ? fy : fx;
                int plank = Mathf.FloorToInt(t / 0.08f);
                float ft = t - plank * 0.08f;
                float edge = Mathf.Min(Mathf.Min(ft, 0.08f - ft), Mathf.Min(Mathf.Min(fx, b - fx), Mathf.Min(fy, b - fy)));
                float seam = Cov(edge - 0.0016f, px);
                float tone = (Hash((bi & 1) * 4 + plank, bj & 1, 81) - 0.5f) * 0.13f;
                return new M(0, 0, 0.5f + tone - seam * 0.14f);
            });
            Add("checker", 0.6f, 0.6f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.3f, 0.3f, out int bi, out int bj, false);
                float joint = Cov(edge - 0.002f, px);
                float sheen = (Noise(x / 0.6f * 6, y / 0.6f * 6, 6, 13) - 0.5f) * 0.04f;
                return new M(((bi + bj) & 1) == 0 ? 1f : 0f, 0, 0.5f + sheen - joint * 0.1f);
            });
            Add("hex", 0.3f, 0.5196152f, (x, y, px) =>
            {
                // the nearest centre of a honeycomb whose cells are 10 cm across the flats... measured to the cell's edge
                const float s = 0.1f;                               // across the flats
                float row = 0.8660254f * s;
                float best = 1e9f; float bx = 0, by = 0;
                int j0 = Mathf.RoundToInt(y / row);
                for (int dj = -1; dj <= 1; dj++)
                {
                    int j = j0 + dj;
                    float off = (j & 1) == 0 ? 0f : s * 0.5f;
                    float cx = Mathf.Round((x - off) / s) * s + off, cy = j * row;
                    float dd = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (dd < best) { best = dd; bx = cx; by = cy; }
                }
                float u = Mathf.Abs(x - bx), v = Mathf.Abs(y - by);
                float edge = s * 0.5f - Mathf.Max(u, u * 0.5f + v * 0.8660254f);
                float grout = Cov(edge - 0.0028f, px);
                int hi = Mathf.RoundToInt(bx / (s * 0.5f)), hj = Mathf.RoundToInt(by / row);
                float pick = Hash(((hi % 6) + 6) % 6, ((hj % 6) + 6) % 6, 91);
                return new M(grout, (1f - grout) * (pick > 0.78f ? 1f : 0f), 0.5f + (1f - grout) * (pick - 0.5f) * 0.05f);
            });
            Add("penny", 0.12f, 0.2078461f, (x, y, px) =>
            {
                const float s = 0.03f; float row = 0.8660254f * s;
                float best = 1e9f;
                int j0 = Mathf.RoundToInt(y / row);
                for (int dj = -1; dj <= 1; dj++)
                {
                    int j = j0 + dj;
                    float off = (j & 1) == 0 ? 0f : s * 0.5f;
                    float cx = Mathf.Round((x - off) / s) * s + off, cy = j * row;
                    best = Mathf.Min(best, Len(x - cx, y - cy));
                }
                float tile = Cov(best - 0.0128f, px);
                return new M(1f - tile, 0, 0.5f + tile * (0.03f - best * 3f));
            });
            Add("marble", 1.2f, 1.2f, (x, y, px) =>
            {
                float u = x / 1.2f, v = y / 1.2f;
                float warp = Noise(u * 4, v * 4, 4, 14) * 2.2f + Noise(u * 9, v * 9, 9, 15) * 0.8f;
                float vein = Mathf.Abs(Mathf.Sin((u + v) * Mathf.PI * 2 + warp * 2.4f));
                float thin = Mathf.Pow(1f - vein, 14f);
                float veil = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u - v) * Mathf.PI * 2 + warp * 3.1f + 1.3f)), 22f) * 0.6f;
                float cloud = (Noise(u * 3, v * 3, 3, 16) - 0.5f) * 0.07f;
                float edge = Bond(x, y, 0.6f, 0.6f, out _, out _, false);
                return new M(Mathf.Clamp01(thin + veil) * 0.85f, 0, 0.5f + cloud - Cov(edge - 0.0012f, px) * 0.1f);
            });
            Add("terrazzo", 0.6f, 0.6f, (x, y, px) =>
            {
                float a = 0, b = 0;
                const int n = 7; float cell = 0.6f / n;
                int ci = Mathf.FloorToInt(x / cell), cj = Mathf.FloorToInt(y / cell);
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int i = ((ci + di) % n + n) % n, j = ((cj + dj) % n + n) % n;
                        float cx = (ci + di + 0.2f + 0.6f * Hash(i, j, 101)) * cell, cy = (cj + dj + 0.2f + 0.6f * Hash(i, j, 102)) * cell;
                        float u = x - cx, v = y - cy;
                        Rot(ref u, ref v, Hash(i, j, 103) * 180f);
                        float size = 0.012f + 0.02f * Hash(i, j, 104);
                        // a chip: an ellipse with two corners knocked off
                        float d = Mathf.Max(Ellipse(u, v, size, size * (0.45f + 0.4f * Hash(i, j, 105))), Mathf.Max(u * 0.8f + v * 0.6f - size * 0.62f, -u * 0.5f - v * 0.86f - size * 0.7f));
                        float c = Cov(d, px);
                        if (Hash(i, j, 106) > 0.5f) a = Mathf.Max(a, c); else b = Mathf.Max(b, c);
                    }
                return new M(a, b * (1f - a), 0.5f);
            });
            Add("flags", 1.2f, 0.8f, (x, y, px) =>
            {
                float edge = Bond(x, y, 0.6f, 0.4f, out int bi, out int bj);
                float joint = Cov(edge - 0.006f, px);
                float tone = (Hash(bi & 1, bj & 1, 111) - 0.5f) * 0.12f;
                float rough = (Noise(x / 1.2f * 16, y / 0.8f * 11, 16, 17) - 0.5f) * 0.08f;
                return new M(joint, 0, 0.5f + (1f - joint) * (tone + rough));
            });
            _all = _new;      // (whole before anybody sees it: other threads ask too)
        }

        /// <summary>Fish-scale rows (each row of rounds overlapping the one below): a plain outline to each, or (fans)
        /// three ribs inside it.</summary>
        static M Scales(float x, float y, float px, float r, bool fans)
        {
            int row = Mathf.FloorToInt(y / r);
            float best = -1f;
            for (int k = row; k >= row - 1; k--)
            {
                float off = (k & 1) == 0 ? 0f : r;
                float cx = Mathf.Round((x - off) / (2 * r)) * 2 * r + off, cy = (k + 1) * r;
                float inside = r - Len(x - cx, y - cy);
                if (inside >= 0f) { best = inside; break; }
            }
            if (best < 0f) best = 0f;
            float line = Line(best, 0.0028f, px);
            if (!fans) return new M(line, 0, 0.5f + Mathf.SmoothStep(0f, r * 0.7f, best) * 0.05f);
            float ribs = Mathf.Max(Line(best - r * 0.3f, 0.0016f, px), Line(best - r * 0.6f, 0.0016f, px));
            return new M(line, ribs * (1f - line), 0.5f);
        }
    }
}
