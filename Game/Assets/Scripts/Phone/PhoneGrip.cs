using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// How a right hand holds a phone (her picture, 2026-12-30): the phone lies in the palm, of the four fingers only the tips come round its left edge, the thumb lies up along its right edge,
    /// the wrist goes off to the lower right, and nothing lies over the screen. Worked out on the model's own hand, point by point, so nothing of it goes into the phone, whatever the hand's shape.
    /// Only numbers here (it runs beside the game, a second or so, once for each body). The axes: x to the right, y up, z to the eye; in the hand: x to the thumb, y to the fingers, z out of the palm.
    /// </summary>
    public class PhoneGrip
    {
        public const float W = 0.074f, H = 0.156f, D = 0.0082f; public const int Bones = 17;      // 0 forearm, 1 hand, then 3 each: index, middle, ring, little, thumb
        public struct Mat
        {
            public Vector3 x, y, z;      // (its rows)
            public static readonly Mat One = new Mat { x = new Vector3(1, 0, 0), y = new Vector3(0, 1, 0), z = new Vector3(0, 0, 1) };
            public static Vector3 operator *(in Mat m, Vector3 v) => new Vector3(m.x.x * v.x + m.x.y * v.y + m.x.z * v.z, m.y.x * v.x + m.y.y * v.y + m.y.z * v.z, m.z.x * v.x + m.z.y * v.y + m.z.z * v.z);
            public static Mat operator *(in Mat a, in Mat b) { var c0 = a * new Vector3(b.x.x, b.y.x, b.z.x); var c1 = a * new Vector3(b.x.y, b.y.y, b.z.y); var c2 = a * new Vector3(b.x.z, b.y.z, b.z.z); return new Mat { x = new Vector3(c0.x, c1.x, c2.x), y = new Vector3(c0.y, c1.y, c2.y), z = new Vector3(c0.z, c1.z, c2.z) }; }
            /// <summary>A turn of so many degrees about an axis (counted as in a school book, whatever way the game's own space goes round).</summary>
            public static Mat Turn(Vector3 a, float degrees)
            {
                a = a.normalized; float r = degrees * Mathf.Deg2Rad, s = Mathf.Sin(r), c = Mathf.Cos(r), t = 1 - c;
                return new Mat { x = new Vector3(c + t * a.x * a.x, t * a.x * a.y - s * a.z, t * a.x * a.z + s * a.y), y = new Vector3(t * a.x * a.y + s * a.z, c + t * a.y * a.y, t * a.y * a.z - s * a.x), z = new Vector3(t * a.x * a.z - s * a.y, t * a.y * a.z + s * a.x, c + t * a.z * a.z) };
            }
            /// <summary>The same turn as one axis and one angle.</summary>
            public (Vector3 axis, float degrees) Axis()
            {
                var v = new Vector3(z.y - y.z, x.z - z.x, y.x - x.y); float s = v.magnitude, c = x.x + y.y + z.z - 1; return s < 1e-6f ? (Vector3.up, 0) : (v / s, Mathf.Atan2(s, c) * Mathf.Rad2Deg);
            }
        }

        // what it works on: the hand as the model was made, in the hand's own axes, the wrist at nought
        public Vector3[] points; public int[] bone; public float[] weight;      // (four of each to a point; bone -1: none)
        public Vector3[] joints = new Vector3[Bones]; public float size = 1;      // (size: how big the phone is, counted in the model's own meters)
        // what comes out of it
        public readonly Mat[] turn = new Mat[Bones]; public readonly Vector3[] move = new Vector3[Bones]; public readonly Mat[] bend = new Mat[15]; public string said = ""; public float cost;
        public volatile bool done;

        static readonly float[] Lo = { 0, -35, -30, -6, -14, -12, -10, 0, 0, -14, -10, 0, 0, -14, -10, 0, 0, -14, -10, 0, 0, -14, -60, -60, -60, -10, -10, -35, -45 }, Hi = { 80, 35, 30, 10, 2, 0, 85, 100, 70, 14, 85, 100, 70, 14, 85, 100, 70, 14, 85, 100, 70, 14, 60, 60, 60, 70, 70, 35, 45 };
        static readonly float[] Down = { 0.45f, 0.58f, 0.705f, 0.83f };      // (how far down the phone's edge each fingertip lies)
        static readonly Vector3 X = new Vector3(1, 0, 0), Y = new Vector3(0, 1, 0), Z = new Vector3(0, 0, 1), Arm = new Vector3(0.5f, -0.8f, -0.25f).normalized;
        Vector3[] _at; int[] _main; readonly Mat[] _r = new Mat[15];

        static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        void Pose(float[] p)
        {
            var hand = Mat.Turn(Z, p[0]) * Mat.Turn(Y, p[1]) * Mat.Turn(X, p[2]); var t = new Vector3(p[3], p[4], p[5]) * (size / 100f); turn[1] = hand; move[1] = t; turn[0] = hand * (Mat.Turn(Z, p[27]) * Mat.Turn(X, p[28])); move[0] = t;
            for (int f = 0; f < 5; f++)
            {
                int j = 2 + f * 3; var d = (joints[j + 2] - joints[j]).normalized; var fold = Cross(d, Z).normalized;
                if (f < 4) { int q = 6 + f * 4; _r[f * 3] = Mat.Turn(Z, p[q + 3]) * Mat.Turn(fold, p[q]); _r[f * 3 + 1] = Mat.Turn(fold, p[q + 1]); _r[f * 3 + 2] = Mat.Turn(fold, p[q + 2]); }
                else { var own = Cross(d, fold).normalized; _r[12] = Mat.Turn(Z, p[22]) * Mat.Turn(fold, p[23]) * Mat.Turn(d, p[24]); _r[13] = Mat.Turn(own, p[25]); _r[14] = Mat.Turn(own, p[26]); }
                var m = Mat.One; var o = Vector3.zero; for (int k = 0; k < 3; k++) { var at = joints[j + k]; var r = _r[f * 3 + k]; o = m * (at - r * at) + o; m = m * r; turn[j + k] = hand * m; move[j + k] = hand * o + t; }
            }
        }
        /// <summary>Where a point of the hand is, held so.</summary>
        public Vector3 Put(Vector3 v, int b0, float w0, int b1, float w1, int b2, float w2, int b3, float w3)
        {
            var o = w0 * (turn[b0] * v + move[b0]); if (w1 > 0) o += w1 * (turn[b1] * v + move[b1]); if (w2 > 0) o += w2 * (turn[b2] * v + move[b2]); if (w3 > 0) o += w3 * (turn[b3] * v + move[b3]); return o;
        }
        void PutAll() { for (int i = 0, q = 0; i < points.Length; i++, q += 4) _at[i] = Put(points[i], bone[q], weight[q], bone[q + 1], weight[q + 1], bone[q + 2], weight[q + 2], bone[q + 3], weight[q + 3]); }

        readonly float[] _left = new float[5], _top = new float[5], _leftY = new float[5];
        float Cost(float[] p)
        {
            Pose(p); PutAll(); float hw = W / 2 * size, hh = H / 2 * size, hd = D / 2 * size, mm = 1000f / size, e = 0, deep = 0, deepAll = 0, over = 0, overAll = 0, palm = -1e9f, thumbY = -1e9f, thumbX = 1e9f, thumbZ = 0; int thumbs = 0;
            for (int f = 0; f < 5; f++) { _left[f] = 1e9f; _top[f] = -1e9f; }
            for (int i = 0; i < _at.Length; i++)
            {
                var v = _at[i]; float ix = hw - Mathf.Abs(v.x), iy = hh - Mathf.Abs(v.y), iz = hd - Mathf.Abs(v.z), flat = Mathf.Min(ix, iy);
                if (flat > 0) { float d = Mathf.Min(flat, iz) * mm; if (d > 0) { deepAll += d * d; if (d > deep) deep = d; } if (v.z > 0) { d = flat * mm; overAll += d * d; if (d > over) over = d; } }
                int b = _main[i]; if (b == 1) { if (v.z > palm) palm = v.z; } else if (b > 1 && (b - 2) % 3 == 2) { int f = (b - 2) / 3; if (f < 4) { if (v.x < _left[f]) { _left[f] = v.x; _leftY[f] = v.y; } if (v.z > _top[f]) _top[f] = v.z; } else { thumbs++; thumbZ += v.z; if (v.y > thumbY) thumbY = v.y; if (v.x < thumbX) thumbX = v.x; } }
            }
            e += 0.6f * deepAll + 20 * deep + 0.4f * overAll + 10 * over;
            for (int f = 0; f < 4; f++) { if (_top[f] < -1e8f) continue; float a = (-_left[f] - hw) * mm - 12, b = (_top[f] - hd) * mm - 2.5f, c = ((hh - _leftY[f]) / (2 * hh) - Down[f]) * 156; e += 0.6f * a * a + 0.8f * b * b + 0.6f * c * c; }
            if (thumbs > 0) { float a = ((hh - thumbY) / (2 * hh) - 0.37f) * 156, b = (thumbX - hw) * mm - 0.3f, c = thumbZ / thumbs * mm - 2; e += 0.5f * a * a + 1.2f * b * b + 0.3f * c * c; }
            if (palm > -1e8f) { float a = (-hd - palm) * mm; e += 0.4f * a * a; }
            // as a hand likes it: bent evenly, neighbours alike, the wrist not wrung
            for (int f = 0; f < 4; f++) { int q = 6 + f * 4; e += 0.004f * Sq(p[q] - 25) + 0.004f * Sq(p[q + 1] - 45) + 0.006f * Sq(p[q + 2] - 25) + 0.05f * Sq(p[q + 3]) + 0.01f * Sq(p[q + 2] - 0.6f * p[q + 1]); if (f > 0) e += 0.006f * Sq(p[q + 1] - p[q - 3]); }
            e += 0.005f * (Sq(p[22]) + Sq(p[23]) + Sq(p[24])) + 0.01f * (Sq(p[25] - 10) + Sq(p[26] - 10)) + 0.02f * (Sq(p[1]) + Sq(p[2])); e += 120 * (1 - Vector3.Dot(turn[0] * new Vector3(0, -1, 0), Arm)) + 0.01f * (Sq(p[27]) + Sq(p[28])); return e;
        }
        static float Sq(float a) => a * a;
        float Better(float[] p, float c, int rounds)
        {
            var st = new float[p.Length]; for (int i = 0; i < p.Length; i++) st[i] = (Hi[i] - Lo[i]) * 0.12f;
            for (int n = 0; n < rounds; n++)
            {
                float most = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    float was = p[i]; bool got = false; for (int s = 1; s >= -1; s -= 2) { p[i] = Mathf.Clamp(was + s * st[i], Lo[i], Hi[i]); float now = Cost(p); if (now < c - 1e-5f) { c = now; got = true; break; } }
                    if (got) st[i] *= 1.4f; else { p[i] = was; st[i] *= 0.5f; } if (st[i] > most) most = st[i];
                }
                if (most < 0.02f) break;
            }
            return c;
        }
        /// <summary>Finds it (not on the game's own thread).</summary>
        public void Solve()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); _at = new Vector3[points.Length]; _main = new int[points.Length]; for (int i = 0; i < points.Length; i++) { int best = i * 4; for (int k = 1; k < 4; k++) if (weight[i * 4 + k] > weight[best]) best = i * 4 + k; _main[i] = bone[best]; }
            var rng = new System.Random(7); float[] top = null; float least = 1e30f;
            foreach (float slant in new[] { 35f, 50f })
            {
                var p = new float[] { slant, 0, 0, 2, -7, -5, 25, 45, 25, 0, 25, 45, 25, 0, 25, 45, 25, 0, 25, 45, 25, 0, 0, 0, 0, 10, 10, 0, 0 }; float c = Better(p, Cost(p), 40);
                for (int t = 0; t < 3; t++) { var q = (float[])p.Clone(); for (int i = 0; i < q.Length; i++) q[i] = Mathf.Clamp(q[i] + (float)(rng.NextDouble() + rng.NextDouble() + rng.NextDouble() - 1.5) * 0.1f * (Hi[i] - Lo[i]), Lo[i], Hi[i]); float d = Better(q, Cost(q), 25); if (d < c) { c = d; p = q; } }
                if (c < least) { least = c; top = p; }
            }
            cost = Better(top, least, 80); Cost(top); Array.Copy(_r, bend, 15);
            float hw = W / 2 * size, hh = H / 2 * size, hd = D / 2 * size, mm = 1000f / size, deep = 0; int over = 0; foreach (var v in _at) { float flat = Mathf.Min(hw - Mathf.Abs(v.x), hh - Mathf.Abs(v.y)); deep = Mathf.Max(deep, Mathf.Min(flat, hd - Mathf.Abs(v.z)) * mm); if (v.z > 0 && flat * mm > 0.5f) over++; }
            said = $"{points.Length} points in {clock.ElapsedMilliseconds} ms, cost {cost:0.0}: {deep:0.0} mm into the phone, {over} points over the glass; fingertips past the edge {(-_left[0] - hw) * mm:0.0} {(-_left[1] - hw) * mm:0.0} {(-_left[2] - hw) * mm:0.0} {(-_left[3] - hw) * mm:0.0} mm"; done = true;
        }
    }
}
