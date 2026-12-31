using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// A sheet of night to paint on with light: sums only, nothing of the screen in it. The picture is see-through where nothing is painted, its rows
    /// run from the bottom up. What a stroke covers is gathered in a mask of its own first (the strongest wins), so that a line which crosses itself
    /// has no beads, and laid over the picture as it was before the stroke.
    /// </summary>
    public sealed class Drawing
    {
        public const int N = 1024; const int T = 64, Ts = N / T;
        public enum Form { Line, Circle, Rectangle, Heart, Star }
        public enum Mirror { Off, Sides, Around }

        public struct Brush
        {
            /// <summary>How thick (across, in dots of the sheet), how much soft light round it (0 to 1), and whether it takes away instead.</summary>
            public float wide, glow; public Color32 color; public bool erase;
            public float R => Mathf.Max(0.6f, wide * 0.5f); public float Far => erase ? R + 1.5f : R + 1.5f + glow * (10f + R * 2.2f);
        }

        public readonly Color32[] px = new Color32[N * N];
        readonly Color32[] _was = new Color32[N * N]; readonly byte[] _cov = new byte[N * N];

        public Mirror mirror = Mirror.Off; public int parts = 6;
        /// <summary>A steadier hand: the line follows the pointer on a short leash.</summary>
        public bool steady;

        // ------------------------------------------------------------------ what has changed (for whoever shows it)

        public struct Area { public int x0, y0, x1, y1; public bool Empty => x1 < x0 || y1 < y0; public static Area None => new Area { x0 = N, y0 = N, x1 = -1, y1 = -1 }; public static Area All => new Area { x0 = 0, y0 = 0, x1 = N - 1, y1 = N - 1 };
            public void Add(Area a) { if (a.Empty) return; x0 = Math.Min(x0, a.x0); y0 = Math.Min(y0, a.y0); x1 = Math.Max(x1, a.x1); y1 = Math.Max(y1, a.y1); }
            public void Add(float ax, float ay, float bx, float by) { x0 = Math.Max(0, Math.Min(x0, (int)ax)); y0 = Math.Max(0, Math.Min(y0, (int)ay)); x1 = Math.Min(N - 1, Math.Max(x1, (int)bx + 1)); y1 = Math.Min(N - 1, Math.Max(y1, (int)by + 1)); } }
        Area _dirty = Area.All, _stroke = Area.None;
        /// <summary>What is to be shown anew since this was last asked.</summary>
        public Area TakeDirty() { var d = _dirty; _dirty = Area.None; return d; }
        /// <summary>Goes up by one with every change that is kept (a stroke ended, undone, filled...).</summary>
        public int Version { get; private set; }
        public bool Blank { get { for (int i = 0; i < px.Length; i++) if (px[i].a > 8) return false; return true; } }

        // ------------------------------------------------------------------ strokes

        Brush _b; bool _on; Vector2 _p1, _mid, _aim; bool _moved; readonly List<Vector4> _seg = new List<Vector4>();
        public bool Painting => _on;

        public void Begin(Brush b, Vector2 at) { if (_on) End(); _b = b; _on = true; _moved = false; _p1 = _mid = _aim = at; Seg(at, at); Lay(); }
        /// <summary>The pointer went on to here.</summary>
        public void Move(Vector2 at)
        {
            if (!_on) return; _aim = at; var p = Vector2.Lerp(_p1, at, steady ? 0.16f : 0.7f); if ((p - _p1).sqrMagnitude < 1.4f) return; Curve(p);
        }
        /// <summary>Every frame while painting: a line on a leash comes after by itself, also when the pointer stands still.</summary>
        public void Tick() { if (_on && steady && (_aim - _p1).sqrMagnitude > 4f) Move(_aim); }
        void Curve(Vector2 p)
        {
            // (from the middle of one step to the middle of the next, bending at the point between: no corners, however few points the mouse gives)
            _moved = true; var m = (_p1 + p) * 0.5f; float len = Vector2.Distance(_mid, _p1) + Vector2.Distance(_p1, m); int n = Mathf.Clamp((int)(len / 5f), 1, 40); var a = _mid;
            for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; var q = _mid * (u * u) + _p1 * (2 * u * t) + m * (t * t); Seg(a, q); a = q; }
            _mid = m; _p1 = p; Lay();
        }
        public void End()
        {
            if (!_on) return; if (_moved || (_aim - _p1).sqrMagnitude > 1f) { if (steady) for (int i = 0; i < 24 && (_aim - _p1).sqrMagnitude > 9f; i++) Curve(Vector2.Lerp(_p1, _aim, 0.3f)); Seg(_mid, _p1); Seg(_p1, _aim); Lay(); }
            _on = false; Keep();
        }
        public void Drop() { if (!_on) return; _on = false; Back(); }

        /// <summary>A form from corner a to corner b, drawn anew each time it is asked while the pointer moves; Keep it with FormEnd.</summary>
        public void FormTo(Form f, Brush b, Vector2 a, Vector2 c, bool filled, bool even)
        {
            Back(); _b = b; if (even) { var d = c - a; if (f == Form.Line) { float g = Mathf.Round(Mathf.Atan2(d.y, d.x) / (Mathf.PI / 12)) * (Mathf.PI / 12); c = a + new Vector2(Mathf.Cos(g), Mathf.Sin(g)) * d.magnitude; } else { float s = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)); c = a + new Vector2(d.x < 0 ? -s : s, d.y < 0 ? -s : s); } }
            if (f == Form.Line) { Long(a, c); Lay(); return; }
            var pts = Outline(f, a, c); if (filled) foreach (var k in Turns()) Inside(pts, k); for (int i = 0; i < pts.Length; i++) Long(pts[i], pts[(i + 1) % pts.Length]); Lay();
        }
        public void FormEnd() => Keep();

        public static Vector2[] Outline(Form f, Vector2 a, Vector2 b)
        {
            var c = (a + b) * 0.5f; var h = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) * 0.5f; var p = new List<Vector2>();
            switch (f)
            {
                case Form.Rectangle: p.Add(new Vector2(-1, -1)); p.Add(new Vector2(1, -1)); p.Add(new Vector2(1, 1)); p.Add(new Vector2(-1, 1)); break;
                case Form.Star: for (int i = 0; i < 10; i++) { float g = Mathf.PI * (0.5f + i / 5f), r = i % 2 == 0 ? 1f : 0.42f; p.Add(new Vector2(Mathf.Cos(g) * r * 1.05f, Mathf.Sin(g) * r * 1.1f - 0.1f)); } break;
                case Form.Heart: for (int i = 0; i < 90; i++) { float g = i / 90f * Mathf.PI * 2, s = Mathf.Sin(g); p.Add(new Vector2(s * s * s, (13 * Mathf.Cos(g) - 5 * Mathf.Cos(2 * g) - 2 * Mathf.Cos(3 * g) - Mathf.Cos(4 * g) + 2.6f) / 14.5f)); } break;
                default: for (int i = 0; i < 90; i++) { float g = i / 90f * Mathf.PI * 2; p.Add(new Vector2(Mathf.Cos(g), Mathf.Sin(g))); } break;
            }
            var r2 = new Vector2[p.Count]; for (int i = 0; i < r2.Length; i++) r2[i] = c + new Vector2(p[i].x * h.x, p[i].y * h.y); return r2;
        }

        void Long(Vector2 a, Vector2 b) { int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 40f)); for (int i = 0; i < n; i++) Seg(Vector2.Lerp(a, b, i / (float)n), Vector2.Lerp(a, b, (i + 1f) / n)); }

        /// <summary>The ways a point is repeated for the mirror: cos, sin, and -1 when it is turned over.</summary>
        IEnumerable<Vector3> Turns()
        {
            if (mirror == Mirror.Sides) { yield return new Vector3(1, 0, 1); yield return new Vector3(1, 0, -1); }
            else if (mirror == Mirror.Around) { int n = Mathf.Clamp(parts, 2, 12); for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; yield return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 1); } }
            else yield return new Vector3(1, 0, 1);
        }
        static Vector2 Turn(Vector2 p, Vector3 k) { const float h = N * 0.5f; float x = (p.x - h) * k.z, y = p.y - h; return new Vector2(x * k.x - y * k.y + h, x * k.y + y * k.x + h); }
        void Seg(Vector2 a, Vector2 b) { foreach (var k in Turns()) { var p = Turn(a, k); var q = Turn(b, k); _seg.Add(new Vector4(p.x, p.y, q.x, q.y)); } }

        // what the gathered pieces cover, then the picture with it
        void Lay()
        {
            var a = Area.None; float far = _b.Far; foreach (var s in _seg) a.Add(Mathf.Min(s.x, s.z) - far, Mathf.Min(s.y, s.w) - far, Mathf.Max(s.x, s.z) + far, Mathf.Max(s.y, s.w) + far);
            if (!a.Empty)
            {
                float r = _b.R, halo = far - r, g = _b.erase ? 0 : _b.glow * 0.42f; int bands = (a.x1 - a.x0) * (long)(a.y1 - a.y0) * _seg.Count > 60000 ? 8 : 1, high = (a.y1 - a.y0) / bands + 1; var seg = _seg;
                void Band(int bi)
                {
                    int by0 = a.y0 + bi * high, by1 = Math.Min(a.y1, by0 + high - 1);
                    for (int si = 0; si < seg.Count; si++)
                    {
                        var s = seg[si]; int x0 = Math.Max(0, (int)(Mathf.Min(s.x, s.z) - far)), x1 = Math.Min(N - 1, (int)(Mathf.Max(s.x, s.z) + far) + 1), y0 = Math.Max(by0, (int)(Mathf.Min(s.y, s.w) - far)), y1 = Math.Min(by1, (int)(Mathf.Max(s.y, s.w) + far) + 1); float dx = s.z - s.x, dy = s.w - s.y, l = dx * dx + dy * dy, il = l > 1e-6f ? 1f / l : 0f, far2 = far * far;
                        for (int y = y0; y <= y1; y++)
                        {
                            int o = y * N; float py = y + 0.5f - s.y;
                            for (int x = x0; x <= x1; x++)
                            {
                                float qx = x + 0.5f - s.x, t = (qx * dx + py * dy) * il; t = t < 0 ? 0 : t > 1 ? 1 : t; float ex = qx - dx * t, ey = py - dy * t, d2 = ex * ex + ey * ey; if (d2 >= far2) continue; float d = (float)Math.Sqrt(d2), v = r + 0.5f - d;
                                if (v >= 1) v = 1; else { if (v < 0) v = 0; if (g > 0 && d > r - 0.5f) { float k = 1 - (d - r) / halo; if (k > 1) k = 1; k = k * k * g; if (k > v) v = k; } }
                                byte c = (byte)(v * 255f); if (c > _cov[o + x]) _cov[o + x] = c;
                            }
                        }
                    }
                }
                if (bands == 1) Band(0); else Parallel.For(0, bands, Band); _stroke.Add(a);
            }
            _seg.Clear(); a.Add(_inside); _stroke.Add(_inside); _inside = Area.None; if (!a.Empty) Over(a);
        }

        void Over(Area a)
        {
            var c = _b.color; bool erase = _b.erase;
            for (int y = a.y0; y <= a.y1; y++) for (int i = y * N + a.x0, e = y * N + a.x1; i <= e; i++) { int v = _cov[i]; var w = _was[i]; if (v == 0) { px[i] = w; continue; } if (erase) { w.a = (byte)(w.a * (255 - v) / 255); px[i] = w; } else px[i] = Blend(w, c, v); }
            _dirty.Add(a);
        }
        /// <summary>Color c, covering v (0 to 255), over what is there.</summary>
        static Color32 Blend(Color32 w, Color32 c, int v)
        {
            if (v >= 255 || w.a == 0) return new Color32(c.r, c.g, c.b, (byte)Math.Max(v, 0)); int wa = w.a * (255 - v) / 255, a = v + wa; if (a <= 0) return default;
            return new Color32((byte)((c.r * v + w.r * wa) / a), (byte)((c.g * v + w.g * wa) / a), (byte)((c.b * v + w.b * wa) / a), (byte)a);
        }

        Area _inside = Area.None;
        /// <summary>The inside of an outline into the mask, with soft edges.</summary>
        void Inside(Vector2[] p, Vector3 turn)
        {
            var q = new Vector2[p.Length]; float y0 = N, y1 = 0; for (int i = 0; i < q.Length; i++) { q[i] = Turn(p[i], turn); y0 = Mathf.Min(y0, q[i].y); y1 = Mathf.Max(y1, q[i].y); }
            int a = Math.Max(0, (int)y0), b = Math.Min(N - 1, (int)y1 + 1); var xs = new List<float>(); var sum = new float[N + 1]; int lo = N, hi = -1; const int Sub = 4;
            for (int y = a; y <= b; y++)
            {
                Array.Clear(sum, 0, sum.Length); for (int s = 0; s < Sub; s++)
                {
                    float at = y + (s + 0.5f) / Sub; xs.Clear(); for (int i = 0; i < q.Length; i++) { var u = q[i]; var v = q[(i + 1) % q.Length]; if (u.y <= at == v.y <= at) continue; xs.Add(u.x + (at - u.y) / (v.y - u.y) * (v.x - u.x)); }
                    xs.Sort(); for (int i = 0; i + 1 < xs.Count; i += 2) { float l = Mathf.Clamp(xs[i], 0, N), r = Mathf.Clamp(xs[i + 1], 0, N); int il = (int)l, ir = Math.Min((int)r, N - 1); if (r <= l) continue; if (il == ir) sum[il] += r - l; else { sum[il] += il + 1 - l; for (int x = il + 1; x < ir; x++) sum[x] += 1; sum[ir] += r - ir; } lo = Math.Min(lo, il); hi = Math.Max(hi, ir); }
                }
                int o = y * N; for (int x = Math.Max(0, lo); x <= hi; x++) { if (sum[x] <= 0) continue; byte c = (byte)Mathf.Min(255, sum[x] * (255f / Sub)); if (c > _cov[o + x]) _cov[o + x] = c; }
            }
            if (hi >= lo && b >= a) _inside.Add(new Area { x0 = lo, y0 = a, x1 = hi, y1 = b });
        }

        void Wipe(Area a) { if (a.Empty) return; for (int y = a.y0; y <= a.y1; y++) Array.Clear(_cov, y * N + a.x0, a.x1 - a.x0 + 1); }
        /// <summary>The picture as it was before what is being drawn.</summary>
        void Back() { _seg.Clear(); if (_stroke.Empty) return; var a = _stroke; for (int y = a.y0; y <= a.y1; y++) Array.Copy(_was, y * N + a.x0, px, y * N + a.x0, a.x1 - a.x0 + 1); Wipe(a); _dirty.Add(a); _stroke = Area.None; }
        void Keep() { var a = _stroke; if (a.Empty) return; Wipe(a); _stroke = Area.None; Keep(a); }

        // ------------------------------------------------------------------ filling, clearing, pictures

        /// <summary>Light poured in: a see-through place is filled up to the lines round it (and a little under them), a painted one takes the new color.</summary>
        public void Fill(Vector2 at, Color32 color)
        {
            Drop(); var all = Area.None; foreach (var k in Turns()) { var p = Turn(at, k); a1((int)p.x, (int)p.y); } if (!all.Empty) Keep(all);
            void a1(int x, int y)
            {
                if (x < 0 || y < 0 || x >= N || y >= N) return; var from = px[y * N + x]; bool open = from.a < 110; if (!open && Math.Abs(from.r - color.r) + Math.Abs(from.g - color.g) + Math.Abs(from.b - color.b) < 6) return;
                bool Like(Color32 c) => open ? c.a < 150 : c.a >= 90 && Math.Abs(c.r - from.r) + Math.Abs(c.g - from.g) + Math.Abs(c.b - from.b) < 96;
                var a = Area.None; var todo = new Stack<int>(); todo.Push(y * N + x);
                while (todo.Count > 0)
                {
                    int i = todo.Pop(); if (_cov[i] != 0 || !Like(px[i])) continue; int row = i / N * N, l = i, r = i; while (l > row && _cov[l - 1] == 0 && Like(px[l - 1])) l--; while (r < row + N - 1 && _cov[r + 1] == 0 && Like(px[r + 1])) r++;
                    for (int j = l; j <= r; j++) _cov[j] = 255; a.Add(new Area { x0 = l - row, x1 = r - row, y0 = row / N, y1 = row / N });
                    foreach (int d in new[] { -N, N }) { int q = row + d; if (q < 0 || q >= N * N) continue; bool run = false; for (int j = l + d; j <= r + d; j++) { bool ok = _cov[j] == 0 && Like(px[j]); if (ok && !run) todo.Push(j); run = ok; } }
                }
                if (a.Empty) return; var g = new Area { x0 = Math.Max(0, a.x0 - 3), y0 = Math.Max(0, a.y0 - 3), x1 = Math.Min(N - 1, a.x1 + 3), y1 = Math.Min(N - 1, a.y1 + 3) };
                for (int t = 0; t < (open ? 3 : 2); t++) { byte mark = (byte)(200 - t); for (int yy = g.y0; yy <= g.y1; yy++) for (int xx = g.x0; xx <= g.x1; xx++) { int i = yy * N + xx; if (_cov[i] != 0) continue; if (xx > 0 && _cov[i - 1] > mark || xx < N - 1 && _cov[i + 1] > mark || yy > 0 && _cov[i - N] > mark || yy < N - 1 && _cov[i + N] > mark) _cov[i] = mark; } }
                for (int yy = g.y0; yy <= g.y1; yy++) for (int xx = g.x0; xx <= g.x1; xx++)
                {
                    int i = yy * N + xx; if (_cov[i] == 0) continue; var c = px[i];
                    if (open) { int ca = c.a, ba = 255 - ca; px[i] = new Color32((byte)((c.r * ca + color.r * ba) / 255), (byte)((c.g * ca + color.g * ba) / 255), (byte)((c.b * ca + color.b * ba) / 255), 255); }
                    else if (_cov[i] == 255) px[i] = new Color32(color.r, color.g, color.b, c.a); else px[i] = new Color32((byte)((c.r + color.r) / 2), (byte)((c.g + color.g) / 2), (byte)((c.b + color.b) / 2), c.a);
                }
                Wipe(g); all.Add(g); _dirty.Add(g);
            }
        }

        public void Clear() { Drop(); Array.Clear(px, 0, px.Length); _dirty = Area.All; Keep(Area.All); }
        /// <summary>The whole sheet as given (N by N), as a step that can be undone.</summary>
        public void Set(Color32[] all) { Drop(); Array.Copy(all, px, px.Length); _dirty = Area.All; Keep(Area.All); }
        /// <summary>A picture to begin with: nothing before it to go back to.</summary>
        public void Start(Color32[] all) { _on = false; _seg.Clear(); Wipe(Area.All); _stroke = Area.None; if (all != null) Array.Copy(all, px, px.Length); else Array.Clear(px, 0, px.Length); Array.Copy(px, _was, px.Length); _undo.Clear(); _redo.Clear(); _dirty = Area.All; Version++; }

        /// <summary>A picture laid on the sheet: its middle, how many dots of the sheet one of its own takes, how far it is turned (degrees), turned over, and which part of it (0 to 1).</summary>
        public void Put(Color32[] src, int w, int h, Vector2 mid, float scale, float turn, bool flip, Rect crop)
        {
            Drop(); while (scale < 0.5f && w > 8 && h > 8) { src = Half(src, ref w, ref h); scale *= 2f; }
            float c = Mathf.Cos(-turn * Mathf.Deg2Rad), s = Mathf.Sin(-turn * Mathf.Deg2Rad), k = 1f / Mathf.Max(0.001f, scale); float cx0 = crop.xMin * w, cx1 = crop.xMax * w, cy0 = crop.yMin * h, cy1 = crop.yMax * h; var from = src; int W = w, H = h;
            Parallel.For(0, N, y =>
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = x + 0.5f - mid.x, dy = y + 0.5f - mid.y, u = (dx * c - dy * s) * k, v = (dx * s + dy * c) * k; if (flip) u = -u; u += W * 0.5f; v += H * 0.5f;
                    float edge = Mathf.Min(Mathf.Min(u - cx0, cx1 - u), Mathf.Min(v - cy0, cy1 - v)) * scale + 0.5f; if (edge <= 0) continue; var q = Soft(from, W, H, u - 0.5f, v - 0.5f); int cov = (int)(q.a * Mathf.Min(1f, edge)); if (cov <= 0) continue; px[y * N + x] = Blend(px[y * N + x], q, cov);
                }
            });
            _dirty = Area.All; Keep(Area.All);
        }
        static Color32 Soft(Color32[] p, int w, int h, float x, float y)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0; int x1 = Mathf.Clamp(x0 + 1, 0, w - 1), y1 = Mathf.Clamp(y0 + 1, 0, h - 1); x0 = Mathf.Clamp(x0, 0, w - 1); y0 = Mathf.Clamp(y0, 0, h - 1); var a = p[y0 * w + x0]; var b = p[y0 * w + x1]; var c = p[y1 * w + x0]; var d = p[y1 * w + x1];
            float wa = (1 - fx) * (1 - fy) * a.a, wb = fx * (1 - fy) * b.a, wc = (1 - fx) * fy * c.a, wd = fx * fy * d.a, al = wa + wb + wc + wd; if (al < 0.5f) return default; float i = 1f / al;
            return new Color32((byte)((a.r * wa + b.r * wb + c.r * wc + d.r * wd) * i), (byte)((a.g * wa + b.g * wb + c.g * wc + d.g * wd) * i), (byte)((a.b * wa + b.b * wb + c.b * wc + d.b * wd) * i), (byte)al);
        }
        /// <summary>Half as large, each dot the middle of four.</summary>
        public static Color32[] Half(Color32[] p, ref int w, ref int h)
        {
            int W = Math.Max(1, w / 2), H = Math.Max(1, h / 2), w0 = w, h0 = h; var r = new Color32[W * H];
            Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { int R = 0, G = 0, B = 0, A = 0; for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { var c = p[Math.Min(h0 - 1, y * 2 + j) * w0 + Math.Min(w0 - 1, x * 2 + i)]; R += c.r * c.a; G += c.g * c.a; B += c.b * c.a; A += c.a; } r[y * W + x] = A == 0 ? default : new Color32((byte)(R / A), (byte)(G / A), (byte)(B / A), (byte)(A / 4)); } });
            w = W; h = H; return r;
        }

        // ------------------------------------------------------------------ back and forth

        /// <summary>One small square of the picture as it was; packed small a moment later, on another thread.</summary>
        sealed class Tile
        {
            public int at; Color32[] _raw; volatile byte[] _small; Color32 _one; bool _plain;
            public Tile(int at, Color32[] from)
            {
                this.at = at; var r = new Color32[T * T]; int x = at % Ts * T, y = at / Ts * T; for (int j = 0; j < T; j++) Array.Copy(from, (y + j) * N + x, r, j * T, T);
                _one = r[0]; _plain = true; foreach (var c in r) if (c.r != _one.r || c.g != _one.g || c.b != _one.b || c.a != _one.a) { _plain = false; break; } if (!_plain) _raw = r;
            }
            public void Pack()
            {
                var r = _raw; if (_plain || r == null) return; var b = new byte[T * T * 4]; for (int i = 0; i < r.Length; i++) { b[i * 4] = r[i].r; b[i * 4 + 1] = r[i].g; b[i * 4 + 2] = r[i].b; b[i * 4 + 3] = r[i].a; }
                var m = new MemoryStream(); using (var z = new DeflateStream(m, System.IO.Compression.CompressionLevel.Fastest, true)) z.Write(b, 0, b.Length); _small = m.ToArray(); _raw = null;
            }
            public void To(Color32[] all)
            {
                var r = _raw; if (r == null && !_plain) { var b = new byte[T * T * 4]; using (var z = new DeflateStream(new MemoryStream(_small), CompressionMode.Decompress)) { int o = 0, n; while (o < b.Length && (n = z.Read(b, o, b.Length - o)) > 0) o += n; } r = new Color32[T * T]; for (int i = 0; i < r.Length; i++) r[i] = new Color32(b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]); }
                int x = at % Ts * T, y = at / Ts * T; for (int j = 0; j < T; j++) for (int i = 0; i < T; i++) all[(y + j) * N + x + i] = _plain ? _one : r[j * T + i];
            }
        }
        readonly List<Tile[]> _undo = new List<Tile[]>(), _redo = new List<Tile[]>(); public const int Steps = 120;
        public bool CanUndo => _undo.Count > 0; public bool CanRedo => _redo.Count > 0;

        void Keep(Area a)
        {
            var t = new List<Tile>(); for (int ty = a.y0 / T; ty <= a.y1 / T; ty++) for (int tx = a.x0 / T; tx <= a.x1 / T; tx++) if (Differs(tx, ty)) t.Add(new Tile(ty * Ts + tx, _was)); if (t.Count == 0) return;
            foreach (var x in t) Copy(x.at, px, _was); var step = t.ToArray(); _undo.Add(step); if (_undo.Count > Steps) _undo.RemoveAt(0); _redo.Clear(); Version++; Task.Run(() => { foreach (var x in step) x.Pack(); });
        }
        bool Differs(int tx, int ty) { for (int y = ty * T; y < (ty + 1) * T; y++) for (int i = y * N + tx * T, e = i + T; i < e; i++) { var a = px[i]; var b = _was[i]; if (a.a != b.a || a.r != b.r || a.g != b.g || a.b != b.b) return true; } return false; }
        static void Copy(int at, Color32[] from, Color32[] to) { int x = at % Ts * T, y = at / Ts * T; for (int j = 0; j < T; j++) Array.Copy(from, (y + j) * N + x, to, (y + j) * N + x, T); }
        void Step(List<Tile[]> from, List<Tile[]> to)
        {
            Drop(); Back(); if (from.Count == 0) return; var s = from[from.Count - 1]; from.RemoveAt(from.Count - 1); var other = new Tile[s.Length];
            for (int i = 0; i < s.Length; i++) { other[i] = new Tile(s[i].at, px); s[i].To(px); Copy(s[i].at, px, _was); int x = s[i].at % Ts * T, y = s[i].at / Ts * T; _dirty.Add(new Area { x0 = x, y0 = y, x1 = x + T - 1, y1 = y + T - 1 }); }
            to.Add(other); Version++; Task.Run(() => { foreach (var x in other) x.Pack(); });
        }
        public void Undo() => Step(_undo, _redo); public void Redo() => Step(_redo, _undo);
    }
}
