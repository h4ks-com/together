using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The towns of the big land as they were laid out by hand (Resources/World/towns, made by Art/world/towns/ship_town.py): each has
    /// its houses, its lanes, its squares, and for every half meter around it what that bit of ground is for. The houses go into the
    /// one plan all buildings are in (TownPlan), so they are drawn, stood on and changed as the city's are; the ground under them is
    /// the land's own (BigLand.Cut), which asks here last of all: lanes worn level across, squares smoothed by feet, each house on a
    /// floor of its own at the height of its doorstep, and between them the hillside as it always was.
    /// </summary>
    public sealed class TownLay
    {
        public const float S = 0.5f, Rim = 12f;
        public enum Use : byte { None, Kitchen, Orchard, Flowers, Yard, Lawn, Grove, Meadow, Allotments, Hay, Cabbages, Shore, Green, Paved }
        public sealed class Way { public string name; public Vector3[] pts; public float[] y; }      // (x, z, half its width)
        public sealed class Quay { public Vector2[] pts; public float high, wall; }
        /// <summary>Where a lane goes over a brook (x, z, which way it runs, how long, how high its two ends): one of the land's own bridges (BigLand.Bridges), and the lane's two halves come up to it.</summary>
        public struct Span { public string lane, over; public float x, z, dir, len, ya, yb; }
        public Span[] bridges = new Span[0];
        /// <summary>Its files' name (World/towns/...).</summary>
        public string file;
        public string name; public Vector2 at; public float water, X0, Z0; public int W, H;      // (at: its drawing's middle, world x and z; X0, Z0: its first sample)
        public Way[] ways; public (string name, Vector2[] pts)[] open; public Quay[] quays; public TownPlan.Building[] houses;
        /// <summary>Four numbers for each half meter: what it is for, how far in from that patch's edge (0 to 8 m), which way its rows run (0 to half a turn), how far from the nearest lane's edge (-2 to 8 m).</summary>
        public byte[] raw;
        /// <summary>What stands about in it (its things' file): trees and hedge plants, things like the city's, and what runs between the houses (in the drawing's own measures).</summary>
        /// <summary>For each line of flags how high the foot of the pole at either end stands; -99 where it is tied to a wall.</summary>
        public Vector2[] feet = new Vector2[0];
        /// <summary>The wires over its lanes and the poles they go along (Town/ShoreHouse.Yard.cs draws them).</summary>
        public (Vector3 at, Vector3 hold, float tall, float yaw, int kind)[] poles = new (Vector3, Vector3, float, float, int)[0]; public (Vector3 a, Vector3 b, float sag, float thick)[] wires = new (Vector3, Vector3, float, float)[0];
        public (string id, Vector2 p, float yaw, float size)[] trees = new (string, Vector2, float, float)[0]; public TownPlan.Prop[] props = new TownPlan.Prop[0]; public (string kind, Vector2[] pts)[] fences = new (string, Vector2[])[0]; public (Vector2 a, Vector2 b, float w)[] jetties = new (Vector2, Vector2, float)[0]; public (Vector3 a, Vector3 b, float w)[] steps = new (Vector3, Vector3, float)[0], flags = new (Vector3, Vector3, float)[0];
        internal void Things(string json)
        {
            var j = JObject.Parse(json); float F(JToken t) => (float)t; int no = 0; trees = j["trees"].Select(t => ((string)t[0], new Vector2(at.x + F(t[1]), at.y + F(t[2])), F(t[3]), F(t[4]))).ToArray();
            props = j["props"].Select(t => new TownPlan.Prop { id = $"{name}-t{no++}", kind = (string)t[0], x = -(at.x + F(t[1])), y = -(at.y + F(t[2])), rot = F(t[3]), up = F(t[4]), afloat = (int)t[5] == 1 }).ToArray();
            fences = j["fences"].Select(t => ((string)t[0], Enumerable.Range(0, (((JArray)t).Count - 1) / 2).Select(i => new Vector2(F(t[1 + i * 2]), F(t[2 + i * 2]))).ToArray())).Where(f => f.Item2.Length > 1).ToArray(); jetties = j["jetties"].Select(t => (new Vector2(F(t[0]), F(t[1])), new Vector2(F(t[2]), F(t[3])), F(t[4]))).ToArray();
            (Vector3, Vector3, float)[] L(string k) => j[k].Select(t => (new Vector3(F(t[0]), F(t[1]), F(t[2])), new Vector3(F(t[3]), F(t[4]), F(t[5])), F(t[6]))).ToArray(); steps = L("steps"); flags = L("flags"); wires = (j["wires"] ?? new JArray()).Select(t => (new Vector3(F(t[0]), F(t[1]), F(t[2])), new Vector3(F(t[3]), F(t[4]), F(t[5])), F(t[6]), F(t[7]))).ToArray(); poles = (j["poles"] ?? new JArray()).Select(t => (new Vector3(F(t[0]), F(t[1]), F(t[2])), t.Count() > 8 ? new Vector3(F(t[6]), F(t[7]), F(t[8])) : new Vector3(F(t[0]), F(t[1]), F(t[2])), F(t[3]), F(t[4]), (int)t[5])).ToArray(); feet = j["flags"].Select(t => t.Count() > 8 ? new Vector2(F(t[7]), F(t[8])) : new Vector2(-99, -99)).ToArray();
        }
        float[] _bare, _y; volatile bool _made; readonly List<TownPlan.Building> _on = new List<TownPlan.Building>();
        public bool Made => _made;

        internal static TownLay Read(string json, byte[] raw)
        {
            var j = JObject.Parse(json); float F(JToken t) => (float)t; var l = new TownLay { name = (string)j["name"], at = new Vector2(F(j["at"][0]), F(j["at"][1])), water = F(j["water"]), W = (int)j["size"][0], H = (int)j["size"][1], raw = raw }; if (raw == null || raw.Length != l.W * l.H * 4) { Debug.LogError($"[Towns] {l.name}: its ground's picture is not whole"); return null; }
            l.X0 = l.at.x + F(j["box"][0]); l.Z0 = l.at.y + F(j["box"][1]); Vector2 P(JToken t) => new Vector2(l.at.x + F(t[0]), l.at.y + F(t[1]));
            l.ways = j["ways"].Select(w => new Way { name = (string)w["name"], pts = w["pts"].Select(p => new Vector3(l.at.x + F(p[0]), l.at.y + F(p[1]), F(p[2]))).ToArray() }).ToArray(); l.open = j["open"].Select(o => ((string)o["name"], o["pts"].Select(P).ToArray())).ToArray();
            l.quays = j["quays"].Select(q => new Quay { pts = l.open.First(o => o.name == (string)q["area"]).pts, high = l.water + F(q["high"]), wall = l.at.x + F(q["wall"]) }).ToArray();
            l.bridges = (j["bridges"] ?? new JArray()).Select(b => new Span { lane = (string)b["lane"], over = (string)b["over"], x = l.at.x + F(b["x"]), z = l.at.y + F(b["y"]), dir = F(b["dir"]), len = F(b["len"]), ya = F(b["ya"]), yb = F(b["yb"]) }).ToArray();
            int era = (int?)j["era"] ?? 0; l.houses = j["houses"].Select(h => new TownPlan.Building { id = (string)h["id"], era = era, style = TownPlan.Style.shore, kind = (string)h["kind"], name = (string)h["name"], x = -(l.at.x + F(h["x"])), y = -(l.at.y + F(h["y"])), ang = Mathf.Repeat(90 + F(h["yaw"]), 360), l = F(h["l"]), t = F(h["t"]), hi = (float?)h["hi"] ?? 0, pitch = (float?)h["pitch"] ?? 0, wall = (int?)h["wall"] ?? 0, accent = (int?)h["accent"] ?? 0, floors = (int?)h["floors"] ?? 1, roof = (int?)h["roof"] ?? 0, form = (int?)h["form"] ?? 0, trade = (int?)h["trade"] ?? 0, sign = (string)h["sign"], shop = (bool?)h["shop"] ?? false, seed = (int?)h["seed"] ?? 1, w = Mathf.Max(1, Mathf.RoundToInt(F(h["l"]) / 3)), d = Mathf.Max(1, Mathf.RoundToInt(F(h["t"]) / 3)) }).ToArray(); return l;
        }

        public bool Has(float x, float z, float room = 0) => x >= X0 - room && z >= Z0 - room && x <= X0 + (W - 1) * S + room && z <= Z0 + (H - 1) * S + room;
        int Cell(float x, float z) => Mathf.Clamp(Mathf.RoundToInt((z - Z0) / S), 0, H - 1) * W + Mathf.Clamp(Mathf.RoundToInt((x - X0) / S), 0, W - 1);
        public Use UseAt(float x, float z) => Has(x, z) ? (Use)raw[Cell(x, z) * 4] : Use.None;
        /// <summary>How far in from the edge of its patch of ground a spot is.</summary>
        public float EdgeAt(float x, float z) => Has(x, z) ? raw[Cell(x, z) * 4 + 1] / 255f * 8f : 0;
        /// <summary>Which way the rows there run (radians, from east toward north).</summary>
        public float TurnAt(float x, float z) => Has(x, z) ? raw[Cell(x, z) * 4 + 2] / 255f * Mathf.PI : 0;
        /// <summary>How far outside the nearest lane a spot is (less than nought: on it; 8 at most).</summary>
        public float LaneOut(float x, float z) => Has(x, z) ? raw[Cell(x, z) * 4 + 3] / 255f * 10f - 2f : 8f;
        /// <summary>A spot along one of its wires, from 0 at one end to 1 at the other.</summary>
        public Vector3 WireAt((Vector3 a, Vector3 b, float sag, float thick) w, float t) { var q = Vector3.Lerp(w.a, w.b, t); return new Vector3(at.x + q.x, water + q.z - w.sag * 4 * t * (1 - t) + w.thick, at.y + q.y); }
        /// <summary>Under a house (or within some way of one).</summary>
        public bool Under(float x, float z, float room = 0) { var p = new Vector2(-x, -z); lock (_on) foreach (var b in _on) if (Mathf.Abs(b.x - p.x) < 14 && Mathf.Abs(b.y - p.y) < 14 && b.Contains(p, room)) return true; return false; }

        static float Ease(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        /// <summary>How far inside a shape a spot is (less than nought: outside).</summary>
        public static float Inside(Vector2[] p, float x, float z)
        {
            float d = 1e9f; bool c = false; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) { Vector2 a = p[j], b = p[i], e = b - a; float t = Mathf.Clamp01(((x - a.x) * e.x + (z - a.y) * e.y) / Mathf.Max(1e-6f, e.sqrMagnitude)), u = x - a.x - e.x * t, v = z - a.y - e.y * t; d = Mathf.Min(d, u * u + v * v); if (a.y > z != b.y > z && x < (b.x - a.x) * (z - a.y) / (b.y - a.y) + a.x) c = !c; } d = Mathf.Sqrt(d); return c ? d : -d;
        }
        static float[] Blur(float[] a, int w, int h, int r)
        {
            var b = new float[a.Length]; var c = new float[a.Length]; float k = 1f / (2 * r + 1);
            Parallel.For(0, h, j => { int o = j * w; double s = 0; for (int i = -r; i <= r; i++) s += a[o + Mathf.Clamp(i, 0, w - 1)]; for (int i = 0; i < w; i++) { b[o + i] = (float)(s * k); s += a[o + Mathf.Min(w - 1, i + r + 1)] - a[o + Mathf.Max(0, i - r)]; } });
            Parallel.For(0, w, i => { double s = 0; for (int j = -r; j <= r; j++) s += b[Mathf.Clamp(j, 0, h - 1) * w + i]; for (int j = 0; j < h; j++) { c[j * w + i] = (float)(s * k); s += b[Mathf.Min(h - 1, j + r + 1) * w + i] - b[Mathf.Max(0, j - r) * w + i]; } }); return c;
        }
        float Sample(float[] a, float x, float z) { float u = Mathf.Clamp((x - X0) / S, 0, W - 1.001f), v = Mathf.Clamp((z - Z0) / S, 0, H - 1.001f); int i = (int)u, j = (int)v; float fu = u - i, fv = v - j; int k = j * W + i; return Mathf.Lerp(Mathf.Lerp(a[k], a[k + 1], fu), Mathf.Lerp(a[k + W], a[k + W + 1], fu), fv); }

        /// <summary>The ground of the town, houses and all, worked out (on a thread).</summary>
        internal void Make(IEnumerable<TownPlan.Building> all)
        {
            int n = W * H; var y = new float[n]; Parallel.For(0, H, () => new BigLand.Reader(), (j, _, r) => { float z = Z0 + j * S; for (int i = 0; i < W; i++) { float x = X0 + i * S; y[j * W + i] = BigLand.Carve(x, z, r.Natural(x, z)); } return r; }, _ => { });
            // where people live the ground is worn smooth: the more the nearer to lanes and gardens, most of all in the squares
            var fine = Blur(Blur(y, W, H, 4), W, H, 4); var broad = Blur(Blur(y, W, H, 11), W, H, 11); var k = new float[n];
            Parallel.For(0, H, j => { for (int i = 0; i < W; i++) { int q = j * W + i; var u = (Use)raw[q * 4]; float lane = raw[q * 4 + 3] / 255f * 10f - 2f; k[q] = Mathf.Max(1 - Ease(2.5f, 7.5f, lane), u == Use.None || u == Use.Shore ? 0 : u == Use.Grove || u == Use.Meadow || u == Use.Hay ? 0.6f : 1); } }); k = Blur(k, W, H, 6);
            Parallel.For(0, H, j => { for (int i = 0; i < W; i++) { int q = j * W + i; y[q] = Mathf.Lerp(y[q], fine[q], k[q]); } });
            foreach (var o in open) Box(o.pts, 5, (q, x, z) => { y[q] = Mathf.Lerp(y[q], broad[q], Ease(-4f, 3f, Inside(o.pts, x, z))); });
            // the lanes, each at the ground's own height along its middle, evened out, and level from side to side
            var sw = new float[n]; var sy = new float[n]; var top = new float[n]; var near = new float[n]; var ny = new float[n];
            foreach (var w in ways)
            {
                int m = w.pts.Length; var a = new float[m]; for (int i = 0; i < m; i++) a[i] = Sample(y, w.pts[i].x, w.pts[i].y); foreach (var b in bridges) for (int e = -1; e <= 1; e += 2) { float ex = b.x + Mathf.Cos(b.dir) * e * b.len / 2, ez = b.z + Mathf.Sin(b.dir) * e * b.len / 2, eh = e < 0 ? b.ya : b.yb; if ((w.pts[0].x - ex) * (w.pts[0].x - ex) + (w.pts[0].y - ez) * (w.pts[0].y - ez) < 0.5f) a[0] = eh; if ((w.pts[m - 1].x - ex) * (w.pts[m - 1].x - ex) + (w.pts[m - 1].y - ez) * (w.pts[m - 1].y - ez) < 0.5f) a[m - 1] = eh; }
                for (int pass = 0; pass < 6; pass++) { var b = (float[])a.Clone(); for (int i = 1; i + 1 < m; i++) a[i] = b[i] * 0.5f + (b[i - 1] + b[i + 1]) * 0.25f; } w.y = a;
                Array.Fill(near, 99f); const float soft = 2.2f;
                for (int i = 0; i + 1 < m; i++) { Vector3 p = w.pts[i], e = w.pts[i + 1]; int c = i; Box(new[] { new Vector2(p.x, p.y), new Vector2(e.x, e.y) }, soft + Mathf.Max(p.z, e.z), (q, x, z) => { float dx = e.x - p.x, dz = e.y - p.y, t = Mathf.Clamp01(((x - p.x) * dx + (z - p.y) * dz) / Mathf.Max(1e-6f, dx * dx + dz * dz)), u = x - p.x - dx * t, v = z - p.y - dz * t, d = Mathf.Sqrt(u * u + v * v) - Mathf.Lerp(p.z, e.z, t); if (d < near[q]) { near[q] = d; ny[q] = Mathf.Lerp(a[c], a[c + 1], t); } }); }
                Parallel.For(0, n, q => { if (near[q] >= soft) return; float v = 1 - Ease(0, soft, near[q]); sw[q] += v * v; sy[q] += v * v * ny[q]; if (v > top[q]) top[q] = v; });
            }
            foreach (var o in open) Box(o.pts, 2, (q, x, z) => top[q] *= 1 - 0.85f * Ease(-1.5f, 1.5f, Inside(o.pts, x, z)));      // (a square has no lanes in it)
            foreach (var b in bridges) { float c = Mathf.Cos(b.dir), s = Mathf.Sin(b.dir); Box(new[] { new Vector2(b.x, b.z) }, b.len / 2 + 5, (q, x, z) => { float t = Mathf.Abs((x - b.x) * c + (z - b.z) * s), o = Mathf.Abs((z - b.z) * c - (x - b.x) * s); if (o < 5) top[q] *= Ease(b.len / 2 - 1.1f, b.len / 2 - 0.2f, t); }); }      // (under a bridge the ground stays the brook's)
            Parallel.For(0, n, q => { if (top[q] > 0.001f) y[q] = Mathf.Lerp(y[q], sy[q] / sw[q], top[q]); });
            // a quay is flat, and falls straight into the water behind its wall
            foreach (var o in quays) Box(o.pts, 8, (q, x, z) => { float d = Inside(o.pts, x, z); y[q] = x >= o.wall ? d > 0.55f ? o.high : y[q] : Mathf.Lerp(y[q], o.high, Ease(-7, 0, d)); });
            _lane = top; _bare = y; var mine = all.Where(b => Has(-b.x, -b.y)).ToArray(); foreach (var b in mine) Level(b); _y = (float[])y.Clone(); Floors(mine, 0, 0, W - 1, H - 1); _made = true;
        }
        float[] _lane;
        void Box(Vector2[] p, float room, Action<int, float, float> each)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; foreach (var q in p) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.y); z1 = Mathf.Max(z1, q.y); }
            int i0 = Mathf.Max(0, Mathf.FloorToInt((x0 - room - X0) / S)), i1 = Mathf.Min(W - 1, Mathf.CeilToInt((x1 + room - X0) / S)), j0 = Mathf.Max(0, Mathf.FloorToInt((z0 - room - Z0) / S)), j1 = Mathf.Min(H - 1, Mathf.CeilToInt((z1 + room - Z0) / S)); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) each(j * W + i, X0 + i * S, Z0 + j * S);
        }
        /// <summary>A house stands as high as the ground before its door.</summary>
        public void Level(TownPlan.Building b)
        {
            float s = 0, w = 0; foreach (var (t, k) in new[] { (-0.32f, 1f), (0f, 1.6f), (0.32f, 1f) }) { var p = b.Centre + b.Out * (b.D / 2 + 0.7f) + b.Side * (b.W * t); s += Sample(_bare, -p.x, -p.y) * k; w += k; } float z = s / w + 0.05f;
            if (b.kind == "hall") for (int e = -1; e <= 1; e += 2) { var p = b.Centre + b.Out * (b.D / 2 + 1.1f) + b.Side * (e * (b.W / 2 + 0.92f)); z = Mathf.Min(z, Sample(_bare, -p.x, -p.y) + 0.05f); }      // (the stair to the room over a market hall begins beside its front, outside: its first step is a step)
            if (b.kind == "boathouse" || b.kind == "windmill" || b.kind == "roundbarn") z = Mathf.Max(z, Sample(_bare, -b.x, -b.y) - 0.6f); b.z = Mathf.Max(z, water + (b.kind == "boathouse" ? 1.2f : 0.9f));
        }
        /// <summary>The floors under the houses, over some samples: level under each, run back into the slope round it; a lane keeps its own height right up to the wall.</summary>
        void Floors(TownPlan.Building[] all, int i0, int j0, int i1, int j1)
        {
            lock (_on) { _on.Clear(); _on.AddRange(all); } var put = new List<(TownPlan.Building b, float x0, float z0, float x1, float z1)>(); foreach (var b in all) { float r = b.Reach + 5.5f; put.Add((b, -b.x - r, -b.y - r, -b.x + r, -b.y + r)); }
            Parallel.For(j0, j1 + 1, j =>
            {
                float z = Z0 + j * S; var row = new List<TownPlan.Building>(); foreach (var q in put) if (z > q.z0 && z < q.z1) row.Add(q.b);
                for (int i = i0; i <= i1; i++)
                {
                    int k = j * W + i; float x = X0 + i * S, y = _bare[k], sum = 0, sy = 0, top = 0, deep = 1e9f, own = 0; var p = new Vector2(-x, -z);
                    foreach (var b in row)
                    {
                        float dx0 = p.x - b.x, dy0 = p.y - b.y, r = b.Reach + 5.5f; if (dx0 * dx0 + dy0 * dy0 > r * r) continue; var l = b.Local(p); float dx = Mathf.Abs(l.x) - b.W / 2 - 0.12f, dy = Mathf.Abs(l.y) - b.D / 2 - 0.12f, d = dx <= 0 && dy <= 0 ? Mathf.Max(dx, dy) : Mathf.Sqrt(Mathf.Max(0, dx) * Mathf.Max(0, dx) + Mathf.Max(0, dy) * Mathf.Max(0, dy));
                        if (d <= 0) { if (d < deep) { deep = d; own = b.z; } continue; } float over = Mathf.Clamp(0.9f + Mathf.Abs(b.z - y) * 1.6f, 1.3f, 4.6f), v = (1 - Ease(0.25f, over, d)) * (1 - _lane[k]); if (v <= 0) continue; sum += v * v; sy += v * v * b.z; if (v > top) top = v;
                    }
                    _y[k] = deep < 1e8f ? own - 0.03f : top > 0 ? Mathf.Lerp(y, sy / sum - 0.03f, top) : y;
                }
            });
        }
        /// <summary>Houses put up, moved or taken away: the ground over a part of the map again (world x and z).</summary>
        internal void Again(IEnumerable<TownPlan.Building> all, Rect r)
        {
            if (!_made) return; int i0 = Mathf.Max(0, Mathf.FloorToInt((r.xMin - X0) / S)), i1 = Mathf.Min(W - 1, Mathf.CeilToInt((r.xMax - X0) / S)), j0 = Mathf.Max(0, Mathf.FloorToInt((r.yMin - Z0) / S)), j1 = Mathf.Min(H - 1, Mathf.CeilToInt((r.yMax - Z0) / S)); Floors(all.Where(b => Has(-b.x, -b.y)).ToArray(), i0, j0, i1, j1);
        }
        /// <summary>The town's ground at a spot, run into the land's own at its rim.</summary>
        internal float On(float x, float z, float y)
        {
            if (!_made) return y; float rim = Mathf.Min(Mathf.Min(x - X0, X0 + (W - 1) * S - x), Mathf.Min(z - Z0, Z0 + (H - 1) * S - z)); if (rim <= 0) return y; float t = Sample(_y, x, z); return rim >= Rim ? t : Mathf.Lerp(y, t, Ease(0, Rim, rim));
        }
    }

    public static class TownLays
    {
        public static TownLay[] All { get; private set; } = new TownLay[0];
        /// <summary>Somewhere on a wire over a village's lanes, no further from there than that (looked at from above): for a bird to sit on.</summary>
        public static bool OnWire(Vector3 near, float reach, out Vector3 spot)
        {
            spot = default; foreach (var l in All)
            {
                int n = l.wires.Length; if (n == 0 || !l.Has(near.x, near.z)) continue; var p = new Vector2(near.x - l.at.x, near.z - l.at.y); int from = UnityEngine.Random.Range(0, n);
                for (int k = 0; k < n; k++)
                {
                    var w = l.wires[(from + k) % n]; var a = new Vector2(w.a.x, w.a.y); var d = new Vector2(w.b.x, w.b.y) - a; float len = d.magnitude; if (len < 2f) continue; float t = Vector2.Dot(p - a, d) / (len * len), off = (a + d * t - p).magnitude; if (off > reach) continue;
                    float half = Mathf.Sqrt(reach * reach - off * off) / len, lo = Mathf.Max(0.04f, t - half), hi = Mathf.Min(0.96f, t + half); if (lo >= hi) continue; spot = l.WireAt(w, UnityEngine.Random.Range(lo, hi)); return true;
                }
            }
            return false;
        }
        /// <summary>Which way the wire there runs (degrees), or -1: there is none.</summary>
        public static float WireWay(Vector3 p)
        {
            foreach (var l in All)
            {
                if (l.wires.Length == 0 || !l.Has(p.x, p.z)) continue; var q = new Vector2(p.x - l.at.x, p.z - l.at.y);
                foreach (var w in l.wires) { var a = new Vector2(w.a.x, w.a.y); var d = new Vector2(w.b.x, w.b.y) - a; float s = d.sqrMagnitude; if (s < 1f) continue; float t = Vector2.Dot(q - a, d) / s; if (t < 0 || t > 1 || (a + d * t - q).sqrMagnitude > 0.05f * 0.05f || Mathf.Abs(l.WireAt(w, t).y - p.y) > 0.05f) continue; return Mathf.Repeat(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 180f); }
            }
            return -1;
        }
        /// <summary>Read (on the main thread). What it mixes into the ground's own mark (BigLand.Stamp).</summary>
        public static uint Load()
        {
            uint h = 2166136261; var l = new List<TownLay>(); foreach (var t in BigLand.Towns)
            {
                string f = "World/towns/" + t.name.ToLowerInvariant().Replace(" ", "_").Replace("'", ""); var j = Resources.Load<TextAsset>(f); if (j == null) continue; var b = Resources.Load<TextAsset>(f + "_ground"); var raw = b != null ? b.bytes : null; string text = j.text; Resources.UnloadAsset(j); if (b != null) Resources.UnloadAsset(b); var lay = TownLay.Read(text, raw); if (lay == null) continue; lay.name = t.name; lay.file = f; l.Add(lay); var th = Resources.Load<TextAsset>(f + "_things"); if (th != null) { lay.Things(th.text); Resources.UnloadAsset(th); } foreach (char c in text) { h ^= c; h *= 16777619; }
            }
            All = l.ToArray(); _ready.Reset(); if (All.Length == 0) _ready.Set(); return l.Count > 0 ? h : 0;
        }
        public static TownLay At(float x, float z, float room = 0) { foreach (var l in All) if (l.Has(x, z, room)) return l; return null; }
        /// <summary>Every town's houses, for the plan of all buildings (TownPlan.Make).</summary>
        public static IEnumerable<TownPlan.Building> Houses() { foreach (var l in All) foreach (var b in l.houses) yield return b.Copy(); }
        static readonly System.Threading.ManualResetEventSlim _ready = new System.Threading.ManualResetEventSlim(true);
        /// <summary>Holds up another thread until the towns' ground lies (what grows asks how high it is).</summary>
        public static void Wait() => _ready.Wait(60000);
        /// <summary>The things of every town, for the plan (as the city's own are).</summary>
        public static IEnumerable<TownPlan.Prop> Props() { foreach (var l in All) foreach (var p in l.props) yield return p.Copy(); }
        /// <summary>The ground of every town, once it is known what stands in it (away from the game's own thread, before anybody asks how high the land is).</summary>
        public static void Make(TownPlan p) { var sw = System.Diagnostics.Stopwatch.StartNew(); try { foreach (var l in All) l.Make(p.buildings); } finally { _ready.Set(); } if (All.Length > 0) Debug.Log($"[Towns] the ground of {string.Join(", ", All.Select(l => $"{l.name} ({p.buildings.Count(b => l.Has(-b.x, -b.y))} houses)"))} in {sw.ElapsedMilliseconds} ms"); }
        internal static float On(float x, float z, float y) { var a = All; for (int i = 0; i < a.Length; i++) if (a[i].Has(x, z)) return a[i].On(x, z, y); return y; }
        /// <summary>How high a building of the big land stands; false if it is in no town.</summary>
        public static bool Level(TownPlan.Building b) { var l = At(-b.x, -b.y); if (l == null || !l.Made) return false; l.Level(b); return true; }
        /// <summary>Whoever plays here has been to the town at a spot (the maps show no houses before).</summary>
        public static bool Known(float x, float z) { var l = At(x, z); if (l == null) return true; var p = Finds.All.Find(q => q.name == l.name); return p == null || Finds.Has(p); }
        /// <summary>Nothing wild takes root here: a lane, a square, a garden, a floor (a town's own trees are planted by hand).</summary>
        public static bool Used(float x, float z, float room = 0)
        {
            var l = At(x, z); if (l == null) return false; if (l.LaneOut(x, z) < 1f + room || l.Under(x, z, 1f + room)) return true; var u = l.UseAt(x, z); return u != TownLay.Use.None && u != TownLay.Use.Shore;
        }
        /// <summary>Grass may grow and animals graze here though it is in a town: on its greens, meadows and gardens, off its lanes and floors.</summary>
        public static bool Green(float x, float z, float room = 0)
        {
            var l = At(x, z); if (l == null) return false; if (l.LaneOut(x, z) < 0.25f + room || l.Under(x, z, 0.35f + room)) return false; switch (l.UseAt(x, z)) { case TownLay.Use.Kitchen: case TownLay.Use.Yard: case TownLay.Use.Allotments: case TownLay.Use.Cabbages: case TownLay.Use.Paved: return false; default: return true; }
        }
    }
}
