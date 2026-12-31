using System.Collections.Generic;
using UnityEngine;

namespace Together.UI
{
    /// <summary>The little pictures on toasts and the centre pointer, drawn in code (white on clear, tinted where used).</summary>
    public static class ToastArt
    {
        static readonly Dictionary<string, Sprite> _made = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (_made.TryGetValue(name, out var s) && s != null) return s;
            const int S = 96;
            _ahead.TryRemove(name, out var px); px ??= Dots(name, S);
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100);
            _made[name] = s;
            return s;
        }

        /// <summary>These will be wanted: worked out on another thread meanwhile.</summary>
        public static void Ahead(params string[] names) => System.Threading.Tasks.Task.Run(() => { foreach (var n in names) _ahead[n] = Dots(n, 96); });
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Color32[]> _ahead = new System.Collections.Concurrent.ConcurrentDictionary<string, Color32[]>();
        static Color32[] Dots(string name, int S)
        {
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    // four samples a pixel: soft edges at any size
                    float a = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = ((x + 0.25f + 0.5f * (k & 1)) / S) * 2f - 1f, v = ((y + 0.25f + 0.5f * (k >> 1)) / S) * 2f - 1f;
                        a += Mathf.Clamp01(0.5f - Shape(name, u, v) * S * 0.5f);
                    }
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 0.25f * 255));
                }
            return px;
        }

        // ---- distances (negative inside), in a square from -1 to 1, y up
        static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        static float Box(float x, float y, float cx, float cy, float hx, float hy, float r)
        {
            float dx = Mathf.Abs(x - cx) - (hx - r), dy = Mathf.Abs(y - cy) - (hy - r);
            float ox = Mathf.Max(dx, 0), oy = Mathf.Max(dy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0) - r;
        }
        static float Line(float x, float y, float ax, float ay, float bx, float by, float th)
        {
            float px = x - ax, py = y - ay, bxx = bx - ax, byy = by - ay;
            float h = Mathf.Clamp01((px * bxx + py * byy) / (bxx * bxx + byy * byy));
            float dx = px - bxx * h, dy = py - byy * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - th;
        }
        static float Ring(float x, float y, float cx, float cy, float r, float th) => Mathf.Abs(Circle(x, y, cx, cy, r)) - th;
        static float Or(float a, float b) => Mathf.Min(a, b);
        static float Cut(float a, float b) => Mathf.Max(a, -b);
        static float And(float a, float b) => Mathf.Max(a, b);

        static float Heart(float x, float y)
        {
            x = Mathf.Abs(x) / 0.9f; y = (-y + 0.1f) / 0.9f + 0.5f;
            y = 1f - y;      // (the formula has its point at the bottom, at y = 0)
            if (y + x > 1f) return (Mathf.Sqrt((x - 0.25f) * (x - 0.25f) + (y - 0.75f) * (y - 0.75f)) - 0.3536f) * 0.9f;
            float a = x * x + (y - 1f) * (y - 1f);
            float m = Mathf.Max(x + y, 0) * 0.5f;
            float b = (x - m) * (x - m) + (y - m) * (y - m);
            return Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(x - y) * 0.9f;
        }

        /// <summary>A triangle (its corners in either order): under 0 inside.</summary>
        static float Tri(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float E(float px, float py, float qx, float qy) { float ex = qx - px, ey = qy - py, l = Mathf.Sqrt(ex * ex + ey * ey); return ((x - px) * ey - (y - py) * ex) / Mathf.Max(l, 1e-5f); }
            float turn = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax) > 0 ? -1 : 1;
            return Mathf.Max(E(ax, ay, bx, by) * -turn, Mathf.Max(E(bx, by, cx, cy) * -turn, E(cx, cy, ax, ay) * -turn));
        }

        static float Star(float x, float y, int points, float inner)
        {
            float ang = Mathf.Atan2(x, y), rad = Mathf.Sqrt(x * x + y * y);
            float seg = Mathf.PI * 2f / points;
            float a = Mathf.Abs(Mathf.Repeat(ang + seg / 2f, seg) - seg / 2f) / (seg / 2f);      // 0 at a point, 1 between two
            return rad - Mathf.Lerp(0.92f, inner, Mathf.Pow(a, 0.8f));
        }

        static float Shape(string name, float x, float y)
        {
            switch (name)
            {
                case "disc": return Circle(x, y, 0, 0, 0.96f);
                case "ring": return Ring(x, y, 0, 0, 0.8f, 0.13f);
                case "dot": return Circle(x, y, 0, 0, 0.55f);
                case "heart": return Heart(x, y);
                case "star": return Star(x, y, 5, 0.42f);
                case "sparkle": return Star(x, y, 4, 0.22f);
                case "message":
                {
                    float d = Box(x, y, 0, 0.12f, 0.86f, 0.62f, 0.3f);
                    // the tail, bottom left
                    d = Or(d, Line(x, y, -0.4f, -0.4f, -0.66f, -0.84f, 0.15f));
                    d = Cut(d, Circle(x, y, -0.4f, 0.12f, 0.12f));
                    d = Cut(d, Circle(x, y, 0f, 0.12f, 0.12f));
                    d = Cut(d, Circle(x, y, 0.4f, 0.12f, 0.12f));
                    return d;
                }
                case "call":
                {
                    // a handset: a thick curve with a round piece at each end, tilted
                    float c = Mathf.Cos(-0.75f), s = Mathf.Sin(-0.75f);
                    float u = x * c - y * s, v = x * s + y * c;
                    float d = And(Ring(u, v, 0, 0.75f, 0.95f, 0.15f), v + 0.02f);
                    d = Or(d, Box(u, v, -0.62f, -0.02f, 0.27f, 0.2f, 0.12f));
                    d = Or(d, Box(u, v, 0.62f, -0.02f, 0.27f, 0.2f, 0.12f));
                    return d;
                }
                case "photo":
                {
                    float d = Or(Box(x, y, 0, -0.08f, 0.88f, 0.6f, 0.2f), Box(x, y, -0.1f, 0.55f, 0.34f, 0.2f, 0.1f));
                    d = Cut(d, Ring(x, y, 0, -0.1f, 0.3f, 0.09f));
                    d = Cut(d, Circle(x, y, 0.62f, 0.28f, 0.08f));
                    return d;
                }
                case "video":
                {
                    float d = Box(x, y, -0.18f, 0, 0.66f, 0.56f, 0.2f);
                    // the lens horn at the right
                    float horn = Mathf.Max(Mathf.Abs(y) - (0.2f + (x - 0.48f) * 0.75f), Mathf.Max(0.48f - x, x - 0.92f));
                    return Or(d, horn);
                }
                case "voice":
                {
                    float d = Box(x, y, 0, 0.3f, 0.3f, 0.58f, 0.3f);
                    float cup = And(Ring(x, y, 0, 0.22f, 0.56f, 0.08f), y - 0.22f);
                    d = Or(d, cup);
                    d = Or(d, Line(x, y, 0, -0.38f, 0, -0.72f, 0.08f));
                    d = Or(d, Line(x, y, -0.32f, -0.8f, 0.32f, -0.8f, 0.08f));
                    return d;
                }
                case "person":
                {
                    float d = Circle(x, y, 0, 0.42f, 0.36f);
                    float body = And(Circle(x, y / 1.25f, 0, -0.72f, 0.74f), -(y + 0.82f));
                    return Or(d, body);
                }
                case "door":
                {
                    // a padlock
                    float d = Box(x, y, 0, -0.26f, 0.62f, 0.5f, 0.16f);
                    float arch = And(Ring(x, y, 0, 0.26f, 0.4f, 0.1f), -(y - 0.2f));
                    d = Or(d, arch);
                    d = Cut(d, Or(Circle(x, y, 0, -0.18f, 0.13f), Line(x, y, 0, -0.2f, 0, -0.46f, 0.06f)));
                    return d;
                }
                case "tv":
                {
                    float d = Cut(Box(x, y, 0, 0.08f, 0.9f, 0.62f, 0.18f), Box(x, y, 0, 0.08f, 0.72f, 0.44f, 0.1f));
                    d = Or(d, Line(x, y, -0.34f, -0.82f, 0.34f, -0.82f, 0.08f));
                    d = Or(d, Line(x, y, 0, -0.56f, 0, -0.8f, 0.08f));
                    // (a small play mark on the glass)
                    d = Or(d, Mathf.Max(Mathf.Abs(y - 0.08f) - (0.2f - (x + 0.12f) * 0.7f), -(x + 0.12f)));
                    return d;
                }
                case "music":
                {
                    float d = Or(Circle(x, y, -0.42f, -0.52f, 0.3f), Circle(x, y, 0.42f, -0.32f, 0.3f));
                    d = Or(d, Line(x, y, -0.2f, -0.5f, -0.2f, 0.56f, 0.08f));
                    d = Or(d, Line(x, y, 0.64f, -0.3f, 0.64f, 0.76f, 0.08f));
                    d = Or(d, Line(x, y, -0.2f, 0.56f, 0.64f, 0.76f, 0.14f));
                    return d;
                }
                case "coin": return Or(Ring(x, y, 0, 0, 0.82f, 0.12f), Box(x, y, 0, 0, 0.1f, 0.4f, 0.05f));      // a coin, edge and stamp
                case "game":
                {
                    // a die, showing five
                    float d = Box(x, y, 0, 0, 0.78f, 0.78f, 0.24f);
                    foreach (var (px, py) in new[] { (-0.4f, 0.4f), (0.4f, 0.4f), (0f, 0f), (-0.4f, -0.4f), (0.4f, -0.4f) }) d = Cut(d, Circle(x, y, px, py, 0.13f));
                    return d;
                }
                case "home":
                {
                    float roof = Mathf.Max(Mathf.Abs(x) * 0.85f + (y - 0.06f) - 0.82f, -(y - 0.06f));
                    float d = Or(roof, Box(x, y, 0, -0.4f, 0.6f, 0.48f, 0.08f));
                    d = Cut(d, Box(x, y, 0, -0.56f, 0.17f, 0.32f, 0.06f));
                    return d;
                }
                case "hand":
                {
                    // an open hand: a palm and four fingers, a thumb to the side
                    float d = Box(x, y, 0.02f, -0.36f, 0.46f, 0.44f, 0.22f);
                    d = Or(d, Line(x, y, -0.32f, -0.1f, -0.36f, 0.5f, 0.11f));
                    d = Or(d, Line(x, y, -0.08f, -0.1f, -0.1f, 0.72f, 0.11f));
                    d = Or(d, Line(x, y, 0.16f, -0.1f, 0.17f, 0.66f, 0.11f));
                    d = Or(d, Line(x, y, 0.38f, -0.1f, 0.42f, 0.42f, 0.1f));
                    d = Or(d, Line(x, y, -0.4f, -0.4f, -0.74f, -0.06f, 0.12f));
                    return d;
                }
                // ---- the map's marks
                case "arrow": return Or(Tri(x, y, 0, 0.92f, -0.7f, -0.8f, 0, -0.38f), Tri(x, y, 0, 0.92f, 0, -0.38f, 0.7f, -0.8f));      // (me: an arrowhead, its point the way I face)
                case "diamond": return (Mathf.Abs(x) + Mathf.Abs(y) - 0.9f) * 0.7071f;
                case "square": return Box(x, y, 0, 0, 0.66f, 0.66f, 0.2f);
                case "paw":
                {
                    float d = Circle(x, y, 0, -0.3f, 0.44f);
                    d = Or(d, Circle(x, y, -0.62f, 0.06f, 0.2f)); d = Or(d, Circle(x, y, -0.24f, 0.5f, 0.22f)); d = Or(d, Circle(x, y, 0.24f, 0.5f, 0.22f)); d = Or(d, Circle(x, y, 0.62f, 0.06f, 0.2f));
                    return d;
                }
                case "pin": return Cut(Or(Circle(x, y, 0, 0.3f, 0.58f), Tri(x, y, -0.5f, 0.02f, 0, -0.95f, 0.5f, 0.02f)), Circle(x, y, 0, 0.3f, 0.22f));      // (a waypoint: a pin, its point on the spot)
                case "station":      // (the underground's way down: a big round hood and a small one beside it, a doorway in each)
                {
                    float big = Mathf.Max(Circle(x, y, -0.3f, -0.42f, 0.62f), -0.5f - y), small = Mathf.Max(Circle(x, y, 0.58f, -0.42f, 0.36f), -0.5f - y);
                    big = Cut(big, Or(Circle(x, y, -0.3f, -0.3f, 0.26f), Box(x, y, -0.3f, -0.55f, 0.26f, 0.25f, 0f))); small = Cut(small, Or(Circle(x, y, 0.58f, -0.34f, 0.14f), Box(x, y, 0.58f, -0.55f, 0.14f, 0.21f, 0f)));
                    return Or(big, small);
                }
                case "anchor":      // (a harbor: the ring, the stock, the shank, and the arms curving up)
                {
                    float d = Or(Ring(x, y, 0, 0.68f, 0.17f, 0.1f), Or(Box(x, y, 0, -0.14f, 0.09f, 0.68f, 0.03f), Box(x, y, 0, 0.3f, 0.42f, 0.085f, 0.05f)));
                    d = Or(d, Mathf.Max(Ring(x, y, 0, -0.12f, 0.64f, 0.1f), y + 0.24f)); return Or(d, Or(Tri(x, y, -0.92f, -0.3f, -0.64f, 0.06f, -0.4f, -0.3f), Tri(x, y, 0.4f, -0.3f, 0.64f, 0.06f, 0.92f, -0.3f)));
                }
                case "stop": return Ring(x, y, 0, 0, 0.6f, 0.2f);
                case "cloud": return Mathf.Max(Or(Or(Circle(x, y, -0.46f, -0.16f, 0.42f), Circle(x, y, 0.02f, 0.18f, 0.52f)), Or(Circle(x, y, 0.54f, -0.18f, 0.38f), Box(x, y, 0.02f, -0.4f, 0.6f, 0.2f, 0.1f))), -0.56f - y);      // (heaped on top, flat underneath)
                case "shell":      // (a scallop: a fan of five ribs, narrow at the hinge)
                {
                    float a = Mathf.Atan2(x, y + 0.80f), r = Mathf.Sqrt(x * x + (y + 0.80f) * (y + 0.80f)), rib = Mathf.Abs(Mathf.Cos(a * 10.1f)), fan = Mathf.Max(r - 1.50f - 0.10f * rib, (Mathf.Abs(a) - 0.62f) * r), groove = Mathf.Max(r * rib / 10.1f - 0.035f, 0.55f - r);
                    return Or(Cut(fan, groove), Box(x, y, 0, -0.72f, 0.36f, 0.12f, 0.06f));
                }
                default: return Star(x, y, 4, 0.22f);
            }
        }
    }
}
