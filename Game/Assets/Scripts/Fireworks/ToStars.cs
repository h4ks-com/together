using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// A picture into stars. Sums only; meant for a thread of its own (well under a second). A star is light, so what is bright gets many and what is
    /// dark gets few or none; they gather where there is something to see (edges, strong colors, faces against what is round them), and lie evenly
    /// apart there without rows: they are thrown by how much each place weighs, then each moves a few times to the middle of what is its own.
    /// </summary>
    public static class ToStars
    {
        public sealed class How
        {
            public int stars = 2600;
            /// <summary>A plain ground round the picture is left out.</summary>
            public bool noBackground = true;
            /// <summary>What is dark: left as a gap, or lit in this color.</summary>
            public bool lightDark; public Color32 dark = new Color32(255, 214, 150, 255);
        }
        const int Side = 380;
        /// <summary>For tests: what the last one made of the picture.</summary>
        public static float[] LastWeight; public static int LastW, LastH;

        static float Smooth(float a, float b, float x) { x = (x - a) / (b - a); x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }

        /// <summary>px: rows from the bottom up, any size.</summary>
        public static Stars Make(Color32[] px, int w, int h, How how, CancellationToken stop = default)
        {
            var none = new Stars(); if (px == null || w < 2 || h < 2 || px.Length < w * h) return none; int big = Math.Max(w, h); float f = Math.Min(1f, Side / (float)big); int W = Math.Max(2, Mathf.RoundToInt(w * f)), H = Math.Max(2, Mathf.RoundToInt(h * f)), n = W * H;
            var R = new float[n]; var G = new float[n]; var B = new float[n]; var A = new float[n];
            // smaller, each dot the middle of what it stands for
            Parallel.For(0, H, y =>
            {
                int y0 = (int)((long)y * h / H), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * h / H)); for (int x = 0; x < W; x++)
                {
                    int x0 = (int)((long)x * w / W), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * w / W)); float r = 0, g = 0, b = 0, a = 0; for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) { var c = px[j * w + i]; r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a; }
                    int o = y * W + x; if (a > 0) { R[o] = r / a / 255f; G[o] = g / a / 255f; B[o] = b / a / 255f; A[o] = a / (255f * (y1 - y0) * (x1 - x0)); }
                }
            });
            if (how.noBackground) Ground(R, G, B, A, W, H); if (stop.IsCancellationRequested) return none;

            // how light each place is (a deep blue counts by its strength, not only by how light the eye calls it), stretched to what the picture has
            var L = new float[n]; var S = new float[n]; var hist = new int[256]; int seen = 0;
            for (int i = 0; i < n; i++) { float v = Mathf.Max(R[i], Mathf.Max(G[i], B[i])), m = Mathf.Min(R[i], Mathf.Min(G[i], B[i])); S[i] = v > 0.02f ? (v - m) / v : 0; float y = 0.299f * R[i] + 0.587f * G[i] + 0.114f * B[i]; L[i] = Mathf.Lerp(y, v, 0.35f + 0.4f * S[i]); if (A[i] > 0.5f) { hist[Mathf.Clamp((int)(L[i] * 255), 0, 255)]++; seen++; } }
            float area = 0; for (int i = 0; i < n; i++) area += A[i]; if (area < 3) return none; float At(float p) { int c = 0, want = (int)(seen * p); for (int i = 0; i < 256; i++) { c += hist[i]; if (c > want) return i / 255f; } return 1f; }
            float lo = seen > 0 ? Mathf.Min(At(0.02f), 0.22f) : 0, hi = seen > 0 ? Mathf.Clamp(At(0.985f), 0.45f, 1f) : 1; for (int i = 0; i < n; i++) L[i] = Mathf.Clamp01((L[i] - lo) / (hi - lo));
            // a drawing of dark lines only, on nothing: gaps would leave nothing at all, so then the lines are lit whatever was chosen
            int dark = 0; for (int i = 0; i < n; i++) if (A[i] > 0.5f && Mathf.Max(R[i], Mathf.Max(G[i], B[i])) < 0.24f) dark++; bool lit = how.lightDark || seen > 0 && dark > seen * 0.86f;

            // against what is round it: a face's shadows stay shadows, its light side stays light
            var wide = Blur(L, A, W, H, Math.Max(3, W / 18)); var near = Blur(L, A, W, H, 2); var tone = new float[n]; for (int i = 0; i < n; i++) tone[i] = Mathf.Clamp01(L[i] + 0.55f * (near[i] - wide[i]) + 0.45f * (L[i] - near[i])); if (stop.IsCancellationRequested) return none;

            // edges: how fast light and color change there
            var E = new float[n]; Parallel.For(1, H - 1, y => { for (int x = 1; x < W - 1; x++) { int i = y * W + x; if (A[i] < 0.05f) continue; float e = 0; for (int c = 0; c < 3; c++) { var q = c == 0 ? R : c == 1 ? G : B; float C(int o) => q[o] * A[o]; float gx = C(i + 1 - W) + 2 * C(i + 1) + C(i + 1 + W) - C(i - 1 - W) - 2 * C(i - 1) - C(i - 1 + W), gy = C(i + W - 1) + 2 * C(i + W) + C(i + W + 1) - C(i - W - 1) - 2 * C(i - W) - C(i - W + 1); e = Mathf.Max(e, gx * gx + gy * gy); } E[i] = Smooth(0.10f, 1.5f, Mathf.Sqrt(e)); } });

            // what each place weighs
            var K = new float[n]; var isDark = new bool[n]; double sum = 0; int places = 0;
            for (int i = 0; i < n; i++)
            {
                if (A[i] < 0.06f) continue; float v = Mathf.Max(R[i], Mathf.Max(G[i], B[i])), gap = Smooth(0.10f, 0.34f, Mathf.Min(tone[i] * 1.15f, v * 1.5f)), k = gap * (0.16f + 1.0f * tone[i] * tone[i] + 0.30f * S[i] * v + 0.95f * E[i]);
                if (lit && gap < 0.5f) { isDark[i] = true; k = 0.85f + 0.4f * E[i]; }
                K[i] = k * A[i] * A[i]; if (K[i] > 0.004f) { places++; sum += K[i]; } else K[i] = 0;
            }
            LastWeight = K; LastW = W; LastH = H; if (places < 4 || sum <= 0) return none; int want2 = Mathf.Clamp(how.stars, 20, Stars.Most); want2 = Math.Min(want2, (int)(places * 0.9f));

            // thrown: carried on from dot to dot until there is enough for one, back and forth along the rows, with a little chance in it
            var at = Throw(K, W, H, want2, sum); if (at.Count == 0) return none; if (stop.IsCancellationRequested) return none;
            var X = new float[at.Count]; var Y = new float[at.Count]; for (int i = 0; i < X.Length; i++) { X[i] = at[i].x; Y[i] = at[i].y; }
            var own = new int[n]; for (int t = 0; t < 7; t++) { Nearest(K, W, H, X, Y, own); Middle(K, W, H, X, Y, own, t < 5 ? 1f : 0.7f); if (stop.IsCancellationRequested) return none; }
            Nearest(K, W, H, X, Y, own);

            // each star's color and size, from what is its own (what lies nearest counts most)
            int m2 = X.Length; var cr = new float[m2]; var cg = new float[m2]; var cb = new float[m2]; var ct = new float[m2]; var cw = new float[m2]; var ca = new float[m2]; var cd = new float[m2];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * W + x, o = own[i]; if (o < 0) continue; float dx = x + 0.5f - X[o], dy = y + 0.5f - Y[o], q = K[i] / (1f + 0.6f * (dx * dx + dy * dy)); cr[o] += R[i] * q; cg[o] += G[i] * q; cb[o] += B[i] * q; ct[o] += tone[i] * q; cw[o] += q; ca[o] += 1; if (isDark[i]) cd[o] += q; }
            var outAt = new List<Vector2>(m2); var outC = new List<Color32>(m2); var outS = new List<float>(m2); float half = Math.Max(W, H) * 0.5f, usual = Mathf.Sqrt(4f / 2600f); var dk = (Color)how.dark;
            for (int o = 0; o < m2; o++)
            {
                if (cw[o] <= 0) continue; float r = cr[o] / cw[o], g = cg[o] / cw[o], b = cb[o] / cw[o], t = ct[o] / cw[o]; bool d = cd[o] > cw[o] * 0.5f; float v = Mathf.Max(r, Mathf.Max(g, b)), mi = Mathf.Min(r, Mathf.Min(g, b)), s = v > 0.01f ? (v - mi) / v : 0;
                if (d && s * v < 0.10f) { r = dk.r; g = dk.g; b = dk.b; t = 0.75f; }
                else
                {
                    // the hue stays; pale colors grow a little stronger and dark ones are lifted until they glow
                    float s2 = s < 0.05f ? s : 1 - Mathf.Pow(1 - s, 1.45f), v2 = Mathf.Lerp(0.46f, 1f, Smooth(0f, 0.95f, d ? 0.5f : t)); if (s > 0.35f) v2 = Mathf.Max(v2, 0.72f); float span = v - mi; float Fix(float c) => v2 * (1 - s2 * (span > 0.0001f ? (v - c) / span : 0)); r = Fix(r); g = Fix(g); b = Fix(b);
                }
                float room = Mathf.Sqrt(ca[o]) / half, size = Mathf.Clamp(0.32f + 0.68f * room / usual, 0.5f, 2.1f) * Mathf.Lerp(0.72f, 1.18f, t);
                outAt.Add(new Vector2((X[o] - W * 0.5f) / half, (Y[o] - H * 0.5f) / half)); outC.Add(new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1)); outS.Add(size);
            }
            return new Stars { at = outAt.ToArray(), color = outC.ToArray(), size = outS.ToArray() };
        }

        // ------------------------------------------------------------------ a plain ground

        /// <summary>If the rim of the picture (of its solid part) is nearly all one color, that color is taken away from the rim inward, with the pale seam it leaves.</summary>
        static void Ground(float[] R, float[] G, float[] B, float[] A, int W, int H)
        {
            int x0 = W, y0 = H, x1 = -1, y1 = -1; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (A[y * W + x] > 0.5f) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); } if (x1 - x0 < 8 || y1 - y0 < 8) return;
            var rim = new List<int>(); int all = 0; void Look(int x, int y) { all++; int i = y * W + x; if (A[i] > 0.6f) rim.Add(i); } for (int d = 1; d < 3; d++) { for (int x = x0 + d; x <= x1 - d; x++) { Look(x, y0 + d); Look(x, y1 - d); } for (int y = y0 + d; y <= y1 - d; y++) { Look(x0 + d, y); Look(x1 - d, y); } } if (rim.Count < all * 0.6f) return;
            // the color most of the rim has: every seventh dot of it is asked how many are like it, and the best one's likes give the mean
            float r = 0, g = 0, b = 0; int most = -1; for (int t = 0; t < rim.Count; t += 7) { int j = rim[t], c = 0; for (int q = t % 3; q < rim.Count; q += 3) { int i = rim[q]; float u = R[i] - R[j], v = G[i] - G[j], w = B[i] - B[j]; if (u * u + v * v + w * w < 0.0196f) c++; } if (c > most) { most = c; r = R[j]; g = G[j]; b = B[j]; } }
            { float sr = 0, sg = 0, sb = 0; int c = 0; foreach (int i in rim) if (Far(i) < 0.14f) { sr += R[i]; sg += G[i]; sb += B[i]; c++; } if (c == 0) return; r = sr / c; g = sg / c; b = sb / c; }
            float Far(int i) { float a = R[i] - r, c = G[i] - g, d = B[i] - b; return Mathf.Sqrt(a * a + c * c + d * d); }
            int like = 0; foreach (int i in rim) if (Far(i) < 0.14f) like++; if (like < rim.Count * 0.55f) return;
            var gone = new bool[R.Length]; var todo = new Stack<int>(); foreach (int i in rim) if (Far(i) < 0.15f) todo.Push(i); for (int i = 0; i < A.Length; i++) if (A[i] <= 0.5f && A[i] > 0f && Far(i) < 0.2f) A[i] = 0;
            // (a wall that grows slowly lighter or darker is one ground: a small step from dot to dot is followed further than a jump)
            foreach (int i in todo) gone[i] = true; void On(int i, int j) { if (gone[j] || A[j] < 0.05f) return; float f = Far(j); if (f > 0.30f) return; if (f > 0.15f) { float ma = R[j] - r, mb = G[j] - g, mc = B[j] - b, me = (ma + mb + mc) / 3; ma -= me; mb -= me; mc -= me; if (ma * ma + mb * mb + mc * mc > 0.022f) return; float p = R[i] - R[j], q = G[i] - G[j], s = B[i] - B[j]; if (p * p + q * q + s * s > 0.0004f) return; } gone[j] = true; todo.Push(j); }
            while (todo.Count > 0) { int i = todo.Pop(), x = i % W, y = i / W; if (x > 0) On(i, i - 1); if (x < W - 1) On(i, i + 1); if (y > 0) On(i, i - W); if (y < H - 1) On(i, i + W); }
            for (int t = 0; t < 3; t++) for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) { int i = y * W + x; if (!gone[i] && A[i] > 0 && Far(i) < 0.36f && (gone[i - 1] ? 1 : 0) + (gone[i + 1] ? 1 : 0) + (gone[i - W] ? 1 : 0) + (gone[i + W] ? 1 : 0) >= 3) gone[i] = true; }
            for (int i = 0; i < gone.Length; i++) if (gone[i]) A[i] = 0;
            // the seam: dots beside the ground are half of it, half of what stands before it; they become wholly the latter
            var fix = new List<(int i, float r, float g, float b, float a)>(); for (int y = 2; y < H - 2; y++) for (int x = 2; x < W - 2; x++)
            {
                int i = y * W + x; if (gone[i] || A[i] < 0.05f || !(gone[i - 1] || gone[i + 1] || gone[i - W] || gone[i + W] || gone[i - 2] || gone[i + 2] || gone[i - 2 * W] || gone[i + 2 * W])) continue; float mine = Far(i), top = mine; int who = i;
                for (int j = -2; j <= 2; j++) for (int k = -2; k <= 2; k++) { int q = i + j * W + k; if (gone[q] || A[q] < 0.05f) continue; float d = Far(q); if (d > top) { top = d; who = q; } } if (top > mine * 1.08f) fix.Add((i, R[who], G[who], B[who], A[i] * Smooth(0.1f, 0.7f, mine / top)));
            }
            foreach (var q in fix) { R[q.i] = q.r; G[q.i] = q.g; B[q.i] = q.b; A[q.i] = q.a; }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The mean round each dot (r to each side), of what is there.</summary>
        static float[] Blur(float[] v, float[] a, int W, int H, int r)
        {
            var o = new float[v.Length]; var s = new double[(W + 1) * (H + 1)]; var c = new double[(W + 1) * (H + 1)]; for (int y = 0; y < H; y++) { double rs = 0, rc = 0; for (int x = 0; x < W; x++) { int i = y * W + x; rs += v[i] * a[i]; rc += a[i]; int q = (y + 1) * (W + 1) + x + 1; s[q] = s[q - W - 1] + rs; c[q] = c[q - W - 1] + rc; } }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int x0 = Math.Max(0, x - r), x1 = Math.Min(W, x + r + 1), y0 = Math.Max(0, y - r) * (W + 1), y1 = Math.Min(H, y + r + 1) * (W + 1); double q = c[y1 + x1] - c[y0 + x1] - c[y1 + x0] + c[y0 + x0]; o[y * W + x] = q > 0.01 ? (float)((s[y1 + x1] - s[y0 + x1] - s[y1 + x0] + s[y0 + x0]) / q) : v[y * W + x]; }
            return o;
        }

        static List<Vector2> Throw(float[] K, int W, int H, int want, double sum)
        {
            var r = new List<Vector2>(want + 64); var rng = new System.Random(5); float k = (float)(want / sum); // (no place may take more than nearly one star: what is over is given to the others)
            for (int t = 0; t < 6; t++) { double s = 0; foreach (float v in K) s += Math.Min(0.92f, v * k); if (s > want * 0.985f) break; k *= (float)(want / Math.Max(1, s)); }
            var owe = new float[W + 2]; var next = new float[W + 2];
            for (int y = 0; y < H; y++)
            {
                bool back = (y & 1) == 1; Array.Clear(next, 0, next.Length); float carry = 0;
                for (int q = 0; q < W; q++)
                {
                    int x = back ? W - 1 - q : q, i = y * W + x; float v = Math.Min(0.92f, K[i] * k) + owe[x + 1] + carry; carry = 0; if (K[i] <= 0) { v *= 0.98f; }
                    bool star = K[i] > 0 && v > 0.5f + 0.34f * ((float)rng.NextDouble() - 0.5f); if (star) { r.Add(new Vector2(x + 0.2f + 0.6f * (float)rng.NextDouble(), y + 0.2f + 0.6f * (float)rng.NextDouble())); v -= 1; }
                    v = Mathf.Clamp(v, -1.5f, 1.5f); int d = back ? -1 : 1; carry = v * 7 / 16f; next[x + 1 - d] += v * 3 / 16f; next[x + 1] += v * 5 / 16f; next[x + 1 + d] += v * 1 / 16f;
                }
                var h = owe; owe = next; next = h;
            }
            return r;
        }

        /// <summary>Which star each dot with weight belongs to.</summary>
        static void Nearest(float[] K, int W, int H, float[] X, float[] Y, int[] own)
        {
            int n = X.Length; float cell = Mathf.Clamp(Mathf.Sqrt(W * H / (float)Math.Max(1, n)), 2f, 24f); int gw = (int)(W / cell) + 1, gh = (int)(H / cell) + 1; var head = new int[gw * gh]; var link = new int[n]; for (int i = 0; i < head.Length; i++) head[i] = -1;
            for (int i = 0; i < n; i++) { int c = Mathf.Clamp((int)(Y[i] / cell), 0, gh - 1) * gw + Mathf.Clamp((int)(X[i] / cell), 0, gw - 1); link[i] = head[c]; head[c] = i; }
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int p = y * W + x; if (K[p] <= 0) { own[p] = -1; continue; } float px = x + 0.5f, py = y + 0.5f, best = float.MaxValue; int who = -1, cx = (int)(px / cell), cy = (int)(py / cell);
                    for (int ring = 0; ring < gw + gh; ring++)
                    {
                        if (who >= 0 && (ring - 1) * cell > 0 && (ring - 1) * cell * ((ring - 1) * cell) > best) break;
                        for (int j = Math.Max(0, cy - ring); j <= Math.Min(gh - 1, cy + ring); j++) { bool edge = j == cy - ring || j == cy + ring; for (int i = cx - ring; i <= cx + ring; i += edge || ring == 0 ? 1 : 2 * ring) { if (i < 0 || i >= gw) continue; for (int s = head[j * gw + i]; s >= 0; s = link[s]) { float dx = X[s] - px, dy = Y[s] - py, d = dx * dx + dy * dy; if (d < best) { best = d; who = s; } } } }
                    }
                    own[p] = who;
                }
            });
        }

        /// <summary>Each star toward the middle of what is its own (weighed twice over, so that the crowds stay where they were thrown).</summary>
        static void Middle(float[] K, int W, int H, float[] X, float[] Y, int[] own, float part)
        {
            int n = X.Length; var sx = new double[n]; var sy = new double[n]; var sw = new double[n]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * W + x, o = own[i]; if (o < 0) continue; double k = K[i] * K[i]; sx[o] += (x + 0.5) * k; sy[o] += (y + 0.5) * k; sw[o] += k; }
            for (int i = 0; i < n; i++) if (sw[i] > 0) { X[i] += (float)(sx[i] / sw[i] - X[i]) * part; Y[i] += (float)(sy[i] / sw[i] - Y[i]) * part; }
        }
    }
}
