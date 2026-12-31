using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What lies along the ground for the view's sake, made here from the land as it is: old walls of field stone that wander over the hills (and drifts
    /// of heather and meadow flowers: Vistas.Drifts.cs). Each is cut into pieces of some twenty meters. A piece has a plain shape that is there
    /// from far off, made once; close to somebody it gets its single stones, worked out on another thread, and the one gives way to the
    /// other in a fine dither. Never on rails, roads, paths, water, paving, or in a town.
    /// </summary>
    public static partial class Vistas
    {
        sealed class Wall { public Vector2[] p; public float high = 1.05f; public string look; }
        sealed class Drift { public string kind; public Vector2 at; public float a, b, turn, much; public int seed; }
        static readonly List<Wall> _walls = new List<Wall>(); static readonly List<Drift> _drifts = new List<Drift>();
        static void ReadGround(Func<string, IEnumerable<JToken>> all)
        {
            foreach (var t in all("walls")) { var q = t["p"].ToObject<float[]>(); var w = new Wall { p = new Vector2[q.Length / 2], look = (string)t["look"] ?? "gray" }; for (int i = 0; i < w.p.Length; i++) w.p[i] = new Vector2(q[i * 2], q[i * 2 + 1]); if (t["high"] != null) w.high = (float)t["high"]; _walls.Add(w); }
            foreach (var t in all("drifts")) _drifts.Add(new Drift { kind = (string)t[0], at = new Vector2((float)t[1], (float)t[2]), a = (float)t[3], b = (float)t[4], turn = (float)t[5] * Mathf.Deg2Rad, much = (float)t[6], seed = _drifts.Count * 13 + 5 });
        }

        // ------------------------------------------------------------------ where something may lie

        /// <summary>The ground one may use here (big land, or the green of the city's own land), and its height.</summary>
        sealed class Soil
        {
            public Town.Town town; public Vector4 home;
            public bool Free(float x, float z, float room, out float y)
            {
                y = 0; if (Rail.Near(x, z, room + 5.7f) || Holds(x, z, room - 1f) || Shrines.On(x, z, room - 0.5f)) return false;
                if (BigLand.Own(x, z) > 0.5f)
                {
                    if (town == null || town.Land == null) return false; var p = new Vector2(-x, -z); if (!YardFree(p, room)) return false; var land = town.Land; y = land.At(p); if (y < TownPlan.Sea + 0.6f && !TownPlan.Inland(p)) return false;
                    var sc = TownLand.MapScale; int mx = (int)((p.x - TownPlan.X0) / sc.x), my = (int)((p.y - TownPlan.Y0) / sc.y); if (mx < 0 || my < 0 || mx >= TownLand.MW || my >= TownLand.MH) return false; var c = land.map[my * TownLand.MW + mx]; float In(byte b) => (b / 255f - 0.5f) * 16f;
                    if (!(In(c.a) > 0.3f + room || In(c.r) < -0.35f - room && In(c.g) < -0.35f - room && In(c.b) < -0.8f - room)) return false; if (town.Plan.At(p, room + 0.6f) != null) return false; foreach (var q in town.Plan.pads) if (q.Out(p) < room + 0.4f) return false;
                }
                else { if (BigLand.InTown(x, z, room)) return false; y = BigLand.At(x, z); if (y < TownPlan.Sea + 0.7f) return false; }
                if (BigLand.Lined(x, z) && (BigLand.RoadOut(x, z) < 0.7f + room || BigLand.RiverOut(x, z) < 0.5f + room || BigLand.TrailOut(x, z) < 0.5f + room || BigLand.UnderBridge(x, z, room))) return false;
                var lake = BigLand.LakeAt(x, z); return lake == null || y > lake.y + 0.15f;
            }
        }
        /// <summary>The height at which a tree of the city's own land may stand; not a number where it may not (for Plant).</summary>
        static Func<float, float, float> _city;
        /// <summary>On the game's own thread, before the other threads plant: the city's own ground is asked for by them.</summary>
        public static void Look() { CityLook(); if (_ask != null) Plots.Begin(); if (There && _city == null) _city = CityGround(Town.Town.One, Shader.GetGlobalVector("_TgHomeLand")); }
        static Func<float, float, float> CityGround(Town.Town town, Vector4 home) { var s = new Soil { town = town, home = home }; return (x, z) => s.Free(x, z, 1.6f, out float y) ? y : float.NaN; }

        // ------------------------------------------------------------------ shapes, corner by corner

        sealed class Heap
        {
            public readonly List<Row> v = new List<Row>(4096); public readonly List<int> t = new List<int>(8192); public Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            static uint S(float f) => (uint)(byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127); static uint B(float f) => (uint)Mathf.RoundToInt(Mathf.Clamp01(f) * 255);
            public int V(Vector3 p, Vector3 n, Color c, float leaf, float up) { v.Add(new Row { p = p, n = S(n.x) | S(n.y) << 8 | S(n.z) << 16, c = B(c.r) | B(c.g) << 8 | B(c.b) << 16, uv = B(leaf) | B(up) << 8 }); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); return v.Count - 1; }
            public void T(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }
            /// <summary>A flat side with its own corners, turned to look along 'to'.</summary>
            public void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 to, Color lowC, Color highC) { var n = Vector3.Cross(b - a, c - a).normalized; bool turn = Vector3.Dot(n, to) < 0; if (turn) n = -n; int i = V(a, n, lowC, 0, 0); V(b, n, lowC, 0, 0); V(c, n, highC, 0, 0); V(d, n, highC, 0, 0); if (turn) { T(i, i + 2, i + 1); T(i, i + 3, i + 2); } else { T(i, i + 1, i + 2); T(i, i + 2, i + 3); } }
        }
        static Color Hex(int h) => new Color((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f);
        static Color Mix(Color a, Color b, float t) => Color.LerpUnclamped(a, b, Mathf.Clamp01(t));

        // ------------------------------------------------------------------ pieces

        /// <summary>One piece on the ground: a plain shape for afar, the fine one when somebody is near.</summary>
        sealed class Piece { public Vector3 foot; public float r, near, gone, reach, sway; public Heap plain, fine; public Mesh far, close, solid; public Task<Heap> job; public Func<Heap> make; public MaterialPropertyBlock a, b; public float wrote = -1; public bool wall; }

        static List<Piece> Pieces(Soil soil)
        {
            var l = new List<Piece>(); foreach (var w in _walls) try { Lay(l, w, soil); } catch (Exception e) { Debug.LogError("[Vistas] a wall: " + e); } return l;
        }

        // ---- walls: laid by hand long ago, never quite straight, sunk here and there, open where a way goes through
        static readonly Color[] Stones = { Hex(0x8d9391), Hex(0xa7a99d), Hex(0x767e84), Hex(0x9b9184), Hex(0xb4b3a6), Hex(0x858b80) }; static readonly Color Lichen = Hex(0xcdc48e), MossC = Hex(0x74884a);
        static void Lay(List<Piece> into, Wall w, Soil soil)
        {
            // (a soft line through its points, a place every 0.45 m)
            var line = new List<Vector2>(); int n = w.p.Length; for (int i = 0; i + 1 < n; i++) { Vector2 a = w.p[Mathf.Max(0, i - 1)], b = w.p[i], c = w.p[i + 1], d = w.p[Mathf.Min(n - 1, i + 2)]; int k = Mathf.Max(1, Mathf.RoundToInt((c - b).magnitude / 0.45f)); for (int q = 0; q < k; q++) { float t = q / (float)k, t2 = t * t, t3 = t2 * t; line.Add(0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3)); } } line.Add(w.p[n - 1]);
            var run = new List<Vector4>(); void End() { if (run.Count > 8) Cut(into, run.ToArray(), w); run.Clear(); }
            for (int i = 0; i < line.Count; i++)
            {
                var p = line[i]; if (!soil.Free(p.x, p.y, 0.9f, out float y)) { End(); continue; }
                // (fallen down in places: a low heap, and now and then a gap)
                float worn = 0.5f + 0.5f * BigLand.Noise(p.x / 13f, p.y / 13f, 4401), tall = w.high * Mathf.Lerp(0.38f, 1.06f, Mathf.SmoothStep(0, 1, (worn - 0.16f) / 0.26f)); run.Add(new Vector4(p.x, y, p.y, tall));
            }
            End();
        }
        static void Cut(List<Piece> into, Vector4[] run, Wall w)
        {
            const int Long = 44; for (int i0 = 0; i0 < run.Length - 1; i0 += Long)
            {
                int i1 = Mathf.Min(run.Length - 1, i0 + Long); if (run.Length - 1 - i1 < 8) i1 = run.Length - 1; int a = i0, b = i1; var m = run[(a + b) / 2]; var foot = new Vector3(m.x, m.y, m.z);
                into.Add(new Piece { foot = foot, near = 52f, gone = 1500f, wall = true, plain = Plain(run, a, b, foot, w), make = () => Laid(run, a, b, foot, w) }); if (b == run.Length - 1) break;
            }
        }
        static Vector3 Across(Vector4[] r, int i) { var a = r[Mathf.Max(0, i - 1)]; var b = r[Mathf.Min(r.Length - 1, i + 1)]; return new Vector3(b.z - a.z, 0, a.x - b.x).normalized; }
        static Heap Plain(Vector4[] r, int a, int b, Vector3 foot, Wall w)
        {
            var h = new Heap(); Color low = Hex(0x656b62), side = Hex(0x92968f), top = Hex(0xb3b3a4); const int Step = 5;
            for (int i = a; i < b; i += Step)
            {
                int j = Mathf.Min(b, i + Step); if (b - j < 2) j = b; Vector3 p = (Vector3)r[i] - foot, q = (Vector3)r[j] - foot, sp = Across(r, i), sq = Across(r, j); float hp = r[i].w, hq = r[j].w; Vector3 up = Vector3.up; float tone = 0.92f + 0.14f * Flora.Rnd(i, (int)foot.x, 61);
                foreach (float s in new[] { 1f, -1f }) h.Side(p + sp * (0.40f * s) - up * 0.4f, q + sq * (0.40f * s) - up * 0.4f, q + sq * (0.24f * s) + up * hq, p + sp * (0.24f * s) + up * hp, sp * s, low * tone, side * tone);
                h.Side(p + sp * 0.24f + up * hp, q + sq * 0.24f + up * hq, q - sq * 0.24f + up * hq, p - sp * 0.24f + up * hp, up, top * tone, top * tone);
                if (i == a) h.Side(p + sp * 0.40f - up * 0.4f, p - sp * 0.40f - up * 0.4f, p - sp * 0.24f + up * hp, p + sp * 0.24f + up * hp, p - q, low, side); if (j == b) { h.Side(q + sq * 0.40f - up * 0.4f, q - sq * 0.40f - up * 0.4f, q - sq * 0.24f + up * hq, q + sq * 0.24f + up * hq, q - p, low, side); break; }
            }
            return h;
        }
        static Heap Laid(Vector4[] r, int a, int b, Vector3 foot, Wall w)
        {
            var h = new Heap(); uint sd = (uint)(Mathf.Abs(foot.x * 7 + foot.z * 3)); float R(int i, int k) => Flora.Rnd(i, k, sd);
            for (int i = a; i < b; i++)
            {
                Vector3 p = (Vector3)r[i] - foot, q = (Vector3)r[i + 1] - foot, sp = Across(r, i), sq = Across(r, i + 1), up = Vector3.up; float tp = r[i].w, tq = r[i + 1].w; int rows = tp > 0.75f ? 3 : 2;
                foreach (int s in new[] { 1, -1 }) for (int k = 0; k < rows; k++)
                {
                    // one stone of a course: its face a little out or in, the joints round it darker
                    float a0 = k / (float)rows, a1 = (k + 1f) / rows, push = 0.05f * R(i * 3 + k, 11 + s) - 0.015f, lean = R(i * 3 + k, 21 + s); if (k == 0) a0 = -0.4f / tp; float W(float v) => Mathf.Lerp(0.38f, 0.23f, Mathf.Max(0, v)) + push; float slip = (k & 1) * 0.2f; Vector3 along = (q - p) * slip;
                    var c = Mix(Stones[(int)(R(i * 5 + k, 31 + s) * 5.99f)], Stones[(int)(R(i * 5 + k, 41 + s) * 5.99f)], 0.4f); c = Mix(c, Lichen, Mathf.Max(0, R(i * 7 + k, 51 + s) - 0.72f) * 1.6f); if (k == 0) c = Mix(c, MossC, 0.22f + 0.3f * R(i, 61 + s)); var dark = c * 0.66f; h.Side(p + along + sp * (s * W(a0)) + up * (a0 * tp), q + along + sq * (s * W(a0)) + up * (a0 * tq), q + along + sq * (s * W(a1)) + up * (a1 * tq + 0.03f * (lean - 0.5f)), p + along + sp * (s * W(a1)) + up * (a1 * tp - 0.03f * (lean - 0.5f)), sp * s, dark, c);
                }
                h.Side(p + sp * 0.25f + up * tp, q + sq * 0.25f + up * tq, q - sq * 0.25f + up * tq, p - sp * 0.25f + up * tp, up, Stones[2] * 0.7f, Stones[2] * 0.7f);
                // the stones along the top, set on edge, leaning on one another
                if (tp < 0.62f || R(i, 71) < 0.08f) continue; Vector3 d = (q - p).normalized, m = (p + q) / 2 + up * ((tp + tq) / 2 - 0.02f); float hi = Mathf.Lerp(0.16f, 0.30f, R(i, 81)), wd = Mathf.Lerp(0.22f, 0.31f, R(i, 91)), th = 0.15f + 0.05f * R(i, 95); var tip = up * hi + d * (0.10f + 0.06f * R(i, 97)); var cc = Mix(Stones[(int)(R(i, 101) * 5.99f)], Lichen, Mathf.Max(0, R(i, 103) - 0.6f)); var cd = cc * 0.72f; Vector3 sm = sp;
                h.Side(m - d * th + sm * wd, m + d * th + sm * wd, m + d * th * 0.8f + sm * (wd * 0.8f) + tip, m - d * th * 0.8f + sm * (wd * 0.8f) + tip, sm, cd, cc); h.Side(m - d * th - sm * wd, m + d * th - sm * wd, m + d * th * 0.8f - sm * (wd * 0.8f) + tip, m - d * th * 0.8f - sm * (wd * 0.8f) + tip, -sm, cd, cc);
                h.Side(m + d * th + sm * wd, m + d * th - sm * wd, m + d * th * 0.8f - sm * (wd * 0.8f) + tip, m + d * th * 0.8f + sm * (wd * 0.8f) + tip, d, cd, cc); h.Side(m - d * th + sm * wd, m - d * th - sm * wd, m - d * th * 0.8f - sm * (wd * 0.8f) + tip, m - d * th * 0.8f + sm * (wd * 0.8f) + tip, -d, cd, cc); h.Side(m - d * th * 0.8f + sm * (wd * 0.8f) + tip, m + d * th * 0.8f + sm * (wd * 0.8f) + tip, m + d * th * 0.8f - sm * (wd * 0.8f) + tip, m - d * th * 0.8f - sm * (wd * 0.8f) + tip, up, cc * 1.06f, cc * 1.06f);
            }
            return h;
        }
    }
}
