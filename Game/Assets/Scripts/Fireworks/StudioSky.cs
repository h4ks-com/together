using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>
    /// A small night sky painted by sums: the same stars the great one has, worked out as its shader does (FireStar.shader), onto a picture for the
    /// studio's screen. Everything here may run on a thread of its own; nothing of it touches the real sky.
    /// </summary>
    public sealed class SkyPainter
    {
        public readonly int W, H; public readonly Color32[] px; readonly float[] _sum; readonly float[] _ground;
        /// <summary>Where one looks from and to, and how wide (the height of the view at a distance of one).</summary>
        public Vector3 eye = new Vector3(0, 30, -330), look = new Vector3(0, 120, 0); public float open = 0.9f;
        public float calm, gain = 1f; float _held = 1f; float _lastT = float.MinValue;
        static readonly byte[] Shown = Curve(); const float Most = 4f;

        static byte[] Curve() { var b = new byte[2049]; for (int i = 0; i < b.Length; i++) { float v = 1 - Mathf.Exp(-1.15f * i / 2048f * Most); b[i] = (byte)(255 * (v <= 0.0031308f ? v * 12.92f : 1.055f * Mathf.Pow(v, 1 / 2.4f) - 0.055f)); } return b; }

        public SkyPainter(int w, int h, bool land)
        {
            W = w; H = h; px = new Color32[w * h]; _sum = new float[w * h * 3]; _ground = new float[w * h * 3]; var rng = new System.Random(11);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float v = y / (float)h, u = x / (float)w - 0.5f, low = Mathf.Exp(-v * 3.2f), mid = Mathf.Exp(-u * u * 3f); int o = (y * w + x) * 3; _ground[o] = 0.0045f + 0.018f * low * mid; _ground[o + 1] = 0.0028f + 0.005f * low; _ground[o + 2] = 0.0135f + 0.024f * low; }
            // far, quiet stars that never move
            for (int i = 0; i < w * h / 2600; i++) { int x = rng.Next(1, w - 1), y = rng.Next(h / 6, h - 1), o = (y * w + x) * 3; float k = 0.012f + 0.05f * (float)Math.Pow(rng.NextDouble(), 3); for (int c = 0; c < 3; c++) { _ground[o + c] += k; _ground[o + c - 3] += k * 0.25f; _ground[o + c + 3 < _ground.Length ? o + c + 3 : o + c] += k * 0.25f; } }
            if (land) for (int x = 0; x < w; x++) { float u = x / (float)w * 9; int top = (int)(h * (0.055f + 0.018f * Mathf.Sin(u) + 0.012f * Mathf.Sin(u * 2.3f + 1) + 0.006f * Mathf.Sin(u * 7.1f))); for (int y = 0; y < top; y++) { int o = (y * w + x) * 3; _ground[o] = 0.0022f; _ground[o + 1] = 0.0016f; _ground[o + 2] = 0.0045f; } }
        }

        static float Smooth(float a, float b, float x) { x = (x - a) / Math.Max(0.0001f, b - a); x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }

        Vector3 _r, _u, _f; float _k; float _tx, _ty, _tz;
        bool To(in Vector3 p, out float x, out float y, out float z) { float a = p.x - eye.x, b = p.y - eye.y, c = p.z - eye.z; z = a * _f.x + b * _f.y + c * _f.z; if (z < 1f) { x = y = 0; return false; } float i = _k / z; x = W * 0.5f + (a * _r.x + b * _r.y + c * _r.z) * i; y = H * 0.5f + (a * _u.x + b * _u.y + c * _u.z) * i; return true; }

        void Turn() { _f = (look - eye).normalized; _r = Vector3.Cross(Vector3.up, _f).normalized; _u = Vector3.Cross(_f, _r); _k = H / open; }

        /// <summary>Looks so that all of these is well in the picture, however large or small they are. Gives the second at which there is most to see.
        /// Something that travels far across the sky is followed: way is where to look at each twelfth of its time (null when it stays in its place).</summary>
        public float Frame(List<Burst> up, out float first, out float last, out Vector3[] way, float room = 1.2f)
        {
            way = null; var mids = new Vector2?[13]; var wide = new List<float>();
            eye = new Vector3(0, 30, -330); look = new Vector3(0, 100, 0); open = 1f; Turn(); var seen = up.FindAll(b => b.light > 0); if (seen.Count == 0) seen = up; first = 0; last = 1; if (seen.Count == 0) return 0; first = float.MaxValue; foreach (var b in seen) { first = Mathf.Min(first, b.start); last = Mathf.Max(last, b.start + LifeOf(b)); }
            var xs = new List<float>(); var ys = new List<float>(); var best = first; float most = -1; for (int i = 1; i < 12; i++)
            {
                float t = first + (last - first) * i / 12f, x0 = 9e9f, x1 = -9e9f, y0 = 9e9f, y1 = -9e9f; int lit = 0; foreach (var b in seen)
                {
                    float bt = t - b.start; if (bt <= 0 || bt > LifeOf(b)) continue; Axes(b, out var bx, out var by, out var bz); float road = Road(b); int step = Mathf.Max(1, b.stars.Count / 90); for (int k = 0; k < b.stars.Count; k += step)
                    {
                        var s = b.stars[k]; float st = bt - s.delay; if (st <= 0.3f || st >= s.life * Mathf.Min(0.98f, b.keep)) continue; var p = Where(b, s, st, road); if (!To(b.at + bx * p.x + by * p.y + bz * p.z, out float x, out float y, out _)) continue; x = (x - W * 0.5f) / _k; y = (y - H * 0.5f) / _k; xs.Add(x); ys.Add(y); lit += step; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                    }
                }
                float much = lit > 0 ? lit * Mathf.Sqrt((x1 - x0) * (y1 - y0) + 1e-6f) : 0; if (much > most) { most = much; best = t; } if (lit > 0) { mids[i] = new Vector2((x0 + x1) / 2, (y0 + y1) / 2); wide.Add(Mathf.Max(y1 - y0, (x1 - x0) * H / W)); }
            }
            if (xs.Count == 0) return best; xs.Sort(); ys.Sort(); float P(List<float> l, float q) => l[Mathf.Clamp((int)(l.Count * q), 0, l.Count - 1)]; float ax = P(xs, 0.02f), cx = P(xs, 0.98f), ay = P(ys, 0.02f), cy = P(ys, 0.98f); look = eye + _f + _r * ((ax + cx) / 2) + _u * ((ay + cy) / 2); open = Mathf.Clamp(Mathf.Max(cy - ay, (cx - ax) * H / W) * room, 0.02f, 2.4f);
            wide.Sort(); float mine = P(wide, 0.6f) * room; if (mine < open * 0.55f) { open = Mathf.Max(0.02f, mine * 1.15f); way = new Vector3[13]; Vector2 had = default; for (int i = 0; i < 13; i++) if (mids[i] != null) { had = mids[i].Value; break; } for (int i = 0; i < 13; i++) { if (mids[i] != null) had = mids[i].Value; way[i] = eye + _f + _r * had.x + _u * had.y; } look = Along(way, (best - first) / (last - first)); } return best;
        }
        public static Vector3 Along(Vector3[] way, float part) { float x = Mathf.Clamp01(part) * (way.Length - 1); int i = Mathf.Min((int)x, way.Length - 2); return Vector3.Lerp(way[i], way[i + 1], x - i); }
        static float Road(Burst b) { float road = 0; if (b.road != null) for (int i = 1; i < b.road.Length; i++) road += Vector3.Distance(b.road[i - 1], b.road[i]); return road; }

        /// <summary>The sky at second t with these things in it (their starts counted from the same second 0).</summary>
        public void Paint(IReadOnlyList<Burst> up, float t)
        {
            Array.Copy(_ground, _sum, _sum.Length); Turn(); float calmed = 1 + calm * 0.6f;
            // the light of all of it is held as the great sky holds it
            float all = 0; for (int i = 0; i < up.Count; i++) all += Mathf.Max(Light(up[i], t), Light(up[i], t + 0.8f)); float want = Mathf.Min(1f, 2.4f / Mathf.Max(0.01f, all)), dt = t - _lastT; _held = dt < 0 || dt > 1f ? want : _held + (want - _held) * (1 - Mathf.Exp(-dt * (want < _held ? 3f : 0.7f))); _lastT = t;
            for (int i = 0; i < up.Count; i++) One(up[i], t, calmed);
            for (int i = 0, o = 0; i < px.Length; i++, o += 3) { float a = _sum[o], b = _sum[o + 1], c = _sum[o + 2]; px[i] = new Color32(Shown[a >= Most ? 2048 : (int)(a * (2048 / Most))], Shown[b >= Most ? 2048 : (int)(b * (2048 / Most))], Shown[c >= Most ? 2048 : (int)(c * (2048 / Most))], 255); }
        }

        /// <summary>How much light a burst gives at second t (as Sky counts it).</summary>
        public static float Light(Burst b, float t) { t -= b.start; if (t <= 0 || b.light <= 0) return 0; float life = LifeOf(b); return t > life ? 0 : b.Gives(t, life); }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Burst, float[]> _life = new System.Runtime.CompilerServices.ConditionalWeakTable<Burst, float[]>();
        public static float LifeOf(Burst b) { if (_life.TryGetValue(b, out var l)) return l[0]; l = new[] { b.Life }; try { _life.Add(b, l); } catch (ArgumentException) { } return l[0]; }

        void Axes(Burst b, out Vector3 bx, out Vector3 by, out Vector3 bz)
        {
            bx = new Vector3(1, 0, 0); by = new Vector3(0, 1, 0); bz = new Vector3(0, 0, 1);
            if (b.faces) { var l = b.at - eye; l.y *= 0.35f; bz = l.normalized; bx = Vector3.Cross(Vector3.up, bz).normalized; by = Vector3.Cross(bz, bx); }
            else { var q = b.turn; if (q.x != 0 || q.y != 0 || q.z != 0) { float x2 = q.x * 2, y2 = q.y * 2, z2 = q.z * 2, xx = q.x * x2, yy = q.y * y2, zz = q.z * z2, xy = q.x * y2, xz = q.x * z2, yz = q.y * z2, wx = q.w * x2, wy = q.w * y2, wz = q.w * z2; bx = new Vector3(1 - yy - zz, xy + wz, xz - wy); by = new Vector3(xy - wz, 1 - xx - zz, yz + wx); bz = new Vector3(xz + wy, yz - wx, 1 - xx - yy); } }
        }

        void One(Burst b, float t, float calmed)
        {
            float bt = t - b.start; if (bt <= 0 || bt > LifeOf(b)) return; Axes(b, out var bx, out var by, out var bz);
            float open1 = b.Opens * (b.flow == Vector2.zero ? calmed : 1f), bright = b.bright * b.faint * _held * gain * (1 - calm * 0.55f); float road = Road(b); var stars = b.stars; int n = stars.Count;
            // (in a small picture a great crowd of stars is drawn by a part of them, each a little stronger)
            for (int si = 0; si < n; si++)
            {
                var s = stars[si]; float st = bt - s.delay; if (st <= 0 || st >= s.life) continue; float shown = Smooth(0, open1, st) * (1 - Smooth(s.life * Mathf.Min(0.98f, b.keep), s.life, st)); if (shown <= 0.002f) continue; float g = Smooth(0.35f, 0.85f, st / Mathf.Max(s.life, 0.01f)); if (b.flow.y > 0) { g = Smooth(0, 1, (st - s.glideAt) / Mathf.Max(s.glideFor, 0.001f)); shown *= 1 - b.flow.y * 4 * g * (1 - g); }
                var p = Where(b, s, st, road); var w = b.at + bx * p.x + by * p.y + bz * p.z; if (!To(w, out float x, out float y, out float z)) continue; float dot = z / _k, size = Mathf.Max(s.size * 2.5f, dot * 2.5f) * b.wide, dim = s.size * 2.5f / size; dim *= dim; float k = shown * dim * bright; float cr = s.a.r + (s.b.r - s.a.r) * g, cg = s.a.g + (s.b.g - s.a.g) * g, cb = s.a.b + (s.b.b - s.a.b) * g;
                float h = b.drawn < 0 ? s.tail : b.drawn; Vector3 pa, pb; if (h > 0 && To(b.at + bx * (pa = Where(b, s, Mathf.Max(0, st - h), road)).x + by * pa.y + bz * pa.z, out float ax, out float ay, out _) && To(b.at + bx * (pb = Where(b, s, st + h, road)).x + by * pb.y + bz * pb.z, out float ex, out float ey, out _)) Long(ax, ay, ex, ey, size / dot, cr * k, cg * k, cb * k); else Dot(x, y, size / dot, cr * k, cg * k, cb * k);
                if (s.tail > 0.01f && b.drawn >= 0)
                {
                    float from = Mathf.Max(0, st - s.tail); int parts = Mathf.Clamp(b.joints, 2, 14); float lx = x, ly = y; for (int j = 1; j <= parts; j++)
                    {
                        float f = j / (float)parts, at = st - f * s.tail; if (at < 0 && from <= 0 && f > 0 && st < s.tail * (j - 1) / parts) break; at = Mathf.Max(0, at); p = Where(b, s, at, road); w = b.at + bx * p.x + by * p.y + bz * p.z; if (!To(w, out float qx, out float qy, out float qz)) break;
                        float wide = s.size * 0.85f * (1 - 0.8f * f), ww = Mathf.Max(wide, dot * 0.7f) * b.wide, v = shown * bright * (1 - f) * (1 - f) * 0.7f * Mathf.Min(1, wide / ww); if (v > 0.003f) Thread(lx, ly, qx, qy, ww / dot, cr * v, cg * v, cb * v); lx = qx; ly = qy; if (at <= 0) break;
                    }
                }
            }
        }

        static Vector3 Where(Burst b, in Star s, float t, float road)
        {
            float k = Mathf.Max(s.drag, 0.01f), e = (1 - Mathf.Exp(-k * t)) / k; var p = s.from;
            if (b.road != null && b.road.Length > 1)
            {
                float q = (t * b.speed - p.x) / Mathf.Max(road, 0.1f); var on = b.On(q); var ahead = (b.On(q + 0.004f) - b.On(q - 0.004f)).normalized; if (ahead.sqrMagnitude < 0.5f) ahead = new Vector3(1, 0, 0); var side = Vector3.Cross(new Vector3(0, 1, 0), ahead).normalized; if (side.sqrMagnitude < 0.5f) side = new Vector3(0, 0, 1); var up = Vector3.Cross(ahead, side);
                float beat = b.beat.x * Mathf.Abs(p.z) * Mathf.Sin(t * b.beat.y - p.x * b.beat.z), swell = 1 + b.pulse.x * Mathf.Sin(t * b.pulse.y), wag = b.sway.x * (p.x + s.delay * b.speed) * Mathf.Sin(t * b.sway.y); return on + up * (p.y * swell + beat) + side * (p.z * swell + wag) + s.way * e;
            }
            p += s.way * e; if (s.glideFor > 0.001f) { float u = Smooth(0, 1, (t - s.glideAt) / s.glideFor); p += s.glide * u; if (b.flow.x != 0) p += new Vector3(-s.glide.y, s.glide.x, 0) * (b.flow.x * 4 * u * (1 - u)); } float all = t + s.delay; if (b.pulse.x != 0) p *= 1 + b.pulse.x * Mathf.Sin(all * b.pulse.y);
            float spin = b.spin.magnitude; if (spin > 0) { var ax = b.spin / spin; float turn = spin * (b.spinFor > 0 ? b.spinFor * Smooth(0, 1, all / b.spinFor) : all), c = Mathf.Cos(turn); p = p * c + Vector3.Cross(ax, p) * Mathf.Sin(turn) + ax * (Vector3.Dot(ax, p) * (1 - c)); }
            float tf = Mathf.Max(0, t - b.hang), ef = (1 - Mathf.Exp(-k * tf)) / k; p.y -= 9.81f * s.fall * (tf - ef) / k;
            if (b.sway.x != 0) { float ph = Vector3.Dot(s.from, new Vector3(0.13f, 0.21f, 0.17f)) + Vector3.Dot(s.way, new Vector3(1.7f, 2.3f, 1.9f)), far = b.sway.x * Smooth(0, 3, t); p.x += far * Mathf.Sin(all * b.sway.y + ph); p.z += far * 0.8f * Mathf.Cos(all * b.sway.y * 0.73f + ph * 1.3f); }
            return p + b.drift * t;
        }

        void Dot(float x, float y, float r, float cr, float cg, float cb)
        {
            r = Mathf.Min(r, 40); int x0 = Math.Max(0, (int)(x - r)), x1 = Math.Min(W - 1, (int)(x + r)), y0 = Math.Max(0, (int)(y - r)), y1 = Math.Min(H - 1, (int)(y + r)); if (x1 < x0 || y1 < y0) return; float i = 1f / (r * r);
            for (int v = y0; v <= y1; v++) { float dy = v + 0.5f - y; for (int u = x0; u <= x1; u++) { float dx = u + 0.5f - x, q = (dx * dx + dy * dy) * i; if (q >= 1) continue; float s = 1 - q, c = s * s * s * 0.34f; if (q < 0.2f) { float t = 1 - q / 0.2f; c += t * t * (3 - 2 * t) * 1.5f; } int o = (v * W + u) * 3; _sum[o] += cr * c; _sum[o + 1] += cg * c; _sum[o + 2] += cb * c; } }
        }
        /// <summary>A star drawn out along its way (Burst.drawn), as the shader has it.</summary>
        void Long(float ax, float ay, float bx, float by, float r, float cr, float cg, float cb)
        {
            r = Mathf.Min(r, 40); float dx = bx - ax, dy = by - ay, l = Mathf.Sqrt(dx * dx + dy * dy); float mx = (ax + bx) / 2, my = (ay + by) / 2; if (l < 0.3f) { Dot(mx, my, r, cr, cg, cb); return; } dx /= l; dy /= l; l = Mathf.Min(l, 200); float m = Mathf.Min(1, l / r), hold = l / 2 + r * (1 - 0.4f * m), dim = Mathf.Pow(Mathf.Clamp01((1 - 0.45f * m) * r / hold), 0.75f); cr *= dim; cg *= dim; cb *= dim;
            float wx = Mathf.Abs(dx) * hold + Mathf.Abs(dy) * r, wy = Mathf.Abs(dy) * hold + Mathf.Abs(dx) * r; int x0 = Math.Max(0, (int)(mx - wx)), x1 = Math.Min(W - 1, (int)(mx + wx)), y0 = Math.Max(0, (int)(my - wy)), y1 = Math.Min(H - 1, (int)(my + wy));
            for (int v = y0; v <= y1; v++) for (int u = x0; u <= x1; u++)
                {
                    float px_ = u + 0.5f - mx, py = v + 0.5f - my, f = (px_ * dx + py * dy) / hold, g = (py * dx - px_ * dy) / r; f *= f; g *= g; if (f >= 1 || g >= 1) continue; float c = (1 - f) * (1 - f) * Soft1(g); if (m < 1) { float q = (px_ * px_ + py * py) / (r * r); c = c * m + (q < 1 ? Soft1(q) : 0) * (1 - m); } Put((v * W + u) * 3, cr, cg, cb, c);
                }
        }
        static float Soft1(float q) { float s = 1 - q, c = s * s * s * 0.34f; if (q < 0.2f) { float t = 1 - q / 0.2f; c += t * t * (3 - 2 * t) * 1.5f; } return c; }
        void Thread(float ax, float ay, float bx, float by, float r, float cr, float cg, float cb)
        {
            float dx = bx - ax, dy = by - ay, l = Mathf.Sqrt(dx * dx + dy * dy); if (l < 0.05f || l > 4000) return; int n = Mathf.Clamp((int)(l * 0.9f) + 1, 1, 60); float part = l / n; if (r < 1.1f)
            {
                // (thin: laid over the four dots round each step)
                float k = part * Mathf.Min(1f, r) * 1.0f; cr *= k; cg *= k; cb *= k; for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n, x = ax + dx * t - 0.5f, y = ay + dy * t - 0.5f; int u = (int)Math.Floor(x), v = (int)Math.Floor(y); if (u < 0 || v < 0 || u >= W - 1 || v >= H - 1) continue; float fx = x - u, fy = y - v; int o = (v * W + u) * 3; Put(o, cr, cg, cb, (1 - fx) * (1 - fy)); Put(o + 3, cr, cg, cb, fx * (1 - fy)); Put(o + W * 3, cr, cg, cb, (1 - fx) * fy); Put(o + W * 3 + 3, cr, cg, cb, fx * fy); }
            }
            else { float k = part / r * 0.9f; int m = Mathf.Max(1, (int)(l / (r * 0.5f))); k = l / m / r * 1.1f; for (int i = 0; i < m; i++) { float t = (i + 0.5f) / m; Soft(ax + dx * t, ay + dy * t, r, cr * k, cg * k, cb * k); } }
        }
        void Put(int o, float r, float g, float b, float k) { _sum[o] += r * k; _sum[o + 1] += g * k; _sum[o + 2] += b * k; }
        void Soft(float x, float y, float r, float cr, float cg, float cb)
        {
            int x0 = Math.Max(0, (int)(x - r)), x1 = Math.Min(W - 1, (int)(x + r)), y0 = Math.Max(0, (int)(y - r)), y1 = Math.Min(H - 1, (int)(y + r)); float i = 1f / (r * r); for (int v = y0; v <= y1; v++) { float dy = v + 0.5f - y; for (int u = x0; u <= x1; u++) { float dx = u + 0.5f - x, q = (dx * dx + dy * dy) * i; if (q >= 1) continue; Put((v * W + u) * 3, cr, cg, cb, (1 - q) * (1 - q)); } }
        }
    }

    /// <summary>A window onto such a sky in the screen. Another thread paints, this one only shows what is done; a new picture some thirty times a second, no more.</summary>
    public sealed class SkyView : MonoBehaviour
    {
        public SkyPainter painter; public RawImage image; Texture2D _tex; readonly List<Burst> _up = new List<Burst>(), _next = new List<Burst>(); volatile bool _busy, _done; bool _new, _shown; float _t, _drawnT = float.NaN, _wait; int _asked;
        static readonly WaitCallback _paint = o => { var v = (SkyView)o; try { v.painter.Paint(v._up, v._t); } catch (Exception e) { Debug.LogWarning("[Fireworks] preview: " + e.Message); } v._done = true; v._busy = false; };
        /// <summary>The second to show; what plays it moves this on.</summary>
        public float at; public bool still; public float every = 0.03f;

        public static SkyView Make(RawImage on, int w, int h, bool land) { var v = on.gameObject.AddComponent<SkyView>(); v.image = on; v.painter = new SkyPainter(w, h, land); v._tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "small sky", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; on.texture = v._tex; v.painter.Paint(v._up, 0); v._tex.SetPixels32(v.painter.px); v._tex.Apply(false); on.color = Color.white; return v; }
        public void Show(IEnumerable<Burst> what) { _next.Clear(); if (what != null) _next.AddRange(what); _new = true; _asked++; }
        public bool Has => _next.Count > 0;

        void Update()
        {
            if (painter == null) return; if (_done) { _done = false; _tex.SetPixels32(painter.px); _tex.Apply(false); }
            _wait -= Time.unscaledDeltaTime; if (_busy || _wait > 0) return; if (!_new && at == _drawnT) return; if (_new) { _new = false; _up.Clear(); _up.AddRange(_next); }
            _t = _drawnT = at; painter.calm = Sky.Calm; _wait = every; _busy = true; ThreadPool.UnsafeQueueUserWorkItem(_paint, this);
        }
        void OnDestroy() { if (_tex != null) Destroy(_tex); }
    }
}
