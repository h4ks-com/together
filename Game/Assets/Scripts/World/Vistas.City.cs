using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Fly;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The city's gardens, as Town/TownGreen.cs lays them out: its trees and bushes go to Flora (Forest draws them, near and far, and makes them solid);
    /// its benches are benches like any other (TownThings); beds, vegetable rows, sheds, washing, hives and low walls are drawn here, a square of the city
    /// as one shape, with their fine parts only close by; and its flowers, near by, are Blossoms'. Nothing is done for a thing by itself at any frame.
    /// Where a player has built, moved or paved something, what would stand in its way is left out, and comes back when that is gone.
    /// </summary>
    public static partial class Vistas
    {
        /// <summary>The city's gardens may be switched off by themselves (-tg-nogardens).</summary>
        public static bool Gardens = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-nogardens") < 0;

        const float ThingSq = 32f;
        /// <summary>All of it, as it was thought out; never changed afterwards but for what is left out (a new array each time, so any thread may read it).</summary>
        sealed class Green
        {
            public TownGreen.Tree[] trees; public TownGreen.Thing[] things; public int[] kind; public readonly Dictionary<int, List<int>> treesIn = new Dictionary<int, List<int>>(), thingsIn = new Dictionary<int, List<int>>(), beds = new Dictionary<int, List<int>>();
            public readonly List<int> homeTrees = new List<int>(), homeThings = new List<int>(); public volatile bool[] noTree, noThing; public TownLand land; public List<TownPlan.Prop> benches = new List<TownPlan.Prop>();
        }
        static volatile Green _green; static TownGreen.Ask _ask; static Vector4 _askHome; static int KeyOf(float v, float s) => Mathf.FloorToInt(v / s); static int Sq2(int i, int j) => (i + 8192) * 16384 + j + 8192;
        static void In(Dictionary<int, List<int>> d, int key, int what) { if (!d.TryGetValue(key, out var l)) d[key] = l = new List<int>(); l.Add(what); }
        /// <summary>The gardens are up (the loading screen waits for them by way of Forest).</summary>
        public static bool CityUp => !Gardens || _green == null || Plots.One == null || Plots.One.Up;

        // ------------------------------------------------------------------ asking for it

        /// <summary>On the game's own thread, before the woods are planted: what stands in the city now, copied, so that another thread can think about it. The city as it came is asked about, not what players made of it: then everybody has the same trees.</summary>
        static void CityLook()
        {
            var t = Town.Town.One; if (!Gardens || _ask != null || _green != null || t == null || t.Plan == null || t.Land == null || TownPlan.GrownText == null) return; var plan = t.Plan;
            var q = new TownGreen.Ask { x0 = TownPlan.X0, y0 = TownPlan.Y0, x1 = TownPlan.X1, y1 = TownPlan.Y1, shore = TownPlan.Shore, hill = TownPlan.Hill, beach = TownPlan.Beach }; q.home = true; void Keep(Vector2 p, float r) => q.keep.Add(new Vector3(p.x, p.y, r)); bool Here(Vector2 p) => p.x > q.x0 && p.x < q.x1 && p.y > q.y0 && p.y < q.y1;
            foreach (var b in TownEdits.Came(plan.buildings)) if (Here(b.Centre) && BigLand.Own(-b.x, -b.y) > 0.4f) q.houses.Add(new TownGreen.House { c = b.Centre, ang = b.ang, l = b.W, t = b.D, seed = b.seed, shop = b.shop, plain = b.style != TownPlan.Style.shore || b.kind == "hall" || b.kind == "inn" });
            foreach (var s in plan.strips) if (!s.top && s.cover != TownPlan.Cover.None && s.cover != TownPlan.Cover.Grass) q.strips.Add(new TownGreen.Strip { a = s.a, b = s.b, w = s.w });
            foreach (var p in TownEdits.Came(plan.props)) { if (!Here(p.P)) continue; string k = p.kind; Keep(p.P, k == "city_ferris" ? 46 : k == "city_fountain" || k == "city_lighthouse" ? 9 : k == "city_crane" || k == "city_landing" ? 7 : k.StartsWith("city_pine") || k.Contains("tree") || k.Contains("palm") || k == "city_cypress" ? 1.6f : k == "street_hedge" || k.StartsWith("street_picket") ? 0.5f : k.Contains("bridge") ? 4 : k.Contains("greenhouse") || k.Contains("polytunnel") || k.Contains("stall") || k.Contains("cafe") || k == "patio_set" || k.Contains("swings") ? 2.4f : 0.7f); }
            foreach (var p in plan.places) if (!p.road && Here(p.at)) Keep(p.at, 4); foreach (var g in plan.signs) Keep(g.p, 1.6f); foreach (var f in plan.flats) Keep(f.p, f.r + 2); foreach (var f in plan.level) Keep(f.p, f.r + 1); foreach (var f in plan.pylons) Keep(f.p, 3); foreach (var b in plan.bridges) { Keep(b.a, 5); Keep(b.b, 5); } foreach (var p in plan.pads) Keep(p.c, p.Reach + 2);
            foreach (var l in plan.lines) if (l.kind == "cable") for (int i = 0; i + 1 < l.pts.Count; i++) { float len = (l.pts[i + 1] - l.pts[i]).magnitude; for (float s = 0; s < len; s += 5) if (s < 110 || s > len - 110) Keep(Vector2.Lerp(l.pts[i], l.pts[i + 1], s / len), 7); }
            foreach (var l in plan.lines) if (l.kind == "tram") for (int i = 0; i < l.pts.Count; i++) q.strips.Add(new TownGreen.Strip { a = l.pts[i], b = l.pts[(i + 1) % l.pts.Count], w = 5 });
            if (plan.field.sqrMagnitude > 1) Keep(plan.field, 60); if (plan.ferris.sqrMagnitude > 1) Keep(plan.ferris, 40);
            if (Rail.Go) foreach (var l in Rail.Loops) for (int i = 0; i < l.p.Length; i++) { Vector3 a = l.p[i], b = l.p[(i + 1) % l.p.Length]; if (!Here(new Vector2(-a.x, -a.z))) continue; int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 6f)); for (int k = 0; k < n; k++) { var c = Vector3.Lerp(a, b, k / (float)n); Keep(new Vector2(-c.x, -c.z), 9.5f); } }
            foreach (var c in plan.cuts) for (float x = c.x0; x <= c.x1 + 5; x += 6) for (float y = c.y0; y <= c.y1 + 5; y += 6) Keep(new Vector2(Mathf.Min(x, c.x1), Mathf.Min(y, c.y1)), 6);
            _askHome = Shader.GetGlobalVector("_TgHomeLand"); var ours = TownPlan.Keep; float hx0 = Mathf.Min(ours.x0, _askHome.x), hy0 = Mathf.Min(ours.y0, _askHome.y), hx1 = Mathf.Max(ours.x1, _askHome.z), hy1 = Mathf.Max(ours.y1, _askHome.w); for (float x = hx0 + 8; ; x += 12) { x = Mathf.Min(x, hx1 - 8); for (float y = hy0 + 8; ; y += 12) { y = Mathf.Min(y, hy1 - 8); q.mine.Add(new Vector3(x, y, 9.5f)); if (y >= hy1 - 8) break; } if (x >= hx1 - 8) break; } YardLook();
            foreach (var s in JObject.Parse(TownPlan.GrownText)["sites"] ?? new JArray()) Keep(new Vector2(-(float)s[1], -(float)s[2]), Mathf.Sqrt((float)s[4] * (float)s[4] + (float)s[5] * (float)s[5]) / 2 + 1.5f);
            try { foreach (var p in Together.Build.WildPonds.Ahead()) q.ponds.Add(new Vector3(p.x, p.y, 5.2f)); } catch (Exception e) { Debug.LogWarning("[Gardens] the ponds could not be asked for: " + e.Message); }
            _ask = q;
        }

        /// <summary>On another thread, before Flora plants: all of it laid out, and whatever cannot stand taken out again.</summary>
        public static void CityThink()
        {
            var q = _ask; if (q == null || _green != null) return; try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); var plan = TownGreen.Think(q); long laid = sw.ElapsedMilliseconds; var town = Town.Town.One; var land = town.Land; var g = new Green { land = land }; var kinds = new int[TownGreen.Sorts.Length]; for (int k = 0; k < kinds.Length; k++) { kinds[k] = -1; for (int i = 0; i < Flora.All.Count; i++) if (Flora.All[i].id == TownGreen.Sorts[k]) kinds[k] = i; }
                bool Ground(Vector2 p, float room) { float x = -p.x, z = -p.y; if (Rail.Near(x, z, room + 6.5f) || Shrines.On(x, z, room - 0.4f) || BigLand.Own(x, z) < 0.5f || land.At(p) < TownPlan.Sea + (TownPlan.Inland(p) ? 0.3f : 0.7f)) return false; if (BigLand.Lined(x, z) && (BigLand.RoadOut(x, z) < 0.6f + room || BigLand.TrailOut(x, z) < 0.5f + room || BigLand.RiverOut(x, z) < 0.6f + room || BigLand.UnderBridge(x, z, room))) return false; var lake = BigLand.LakeAt(x, z); return lake == null || land.At(p) > lake.y + 0.2f; }
                var trees = new TownGreen.Tree[plan.trees.Count]; var ok = new bool[trees.Length]; Parallel.For(0, trees.Length, i => { trees[i] = plan.trees[i]; ok[i] = kinds[trees[i].sort] >= 0 && Ground(trees[i].p, trees[i].sort >= 17 ? 0.6f : 1.6f); }); var keptT = new List<TownGreen.Tree>(); for (int i = 0; i < trees.Length; i++) if (ok[i]) keptT.Add(trees[i]);
                var keptB = new List<TownGreen.Thing>(); foreach (var t in plan.things)
                {
                    if (!Ground(t.p, t.Reach * 0.8f)) continue; Vector2 f = new Vector2(Mathf.Cos(t.ang * Mathf.Deg2Rad), Mathf.Sin(t.ang * Mathf.Deg2Rad)), s = new Vector2(-f.y, f.x); float lo = 1e9f, hi = -1e9f; for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) { float y = land.At(t.p + s * (a * t.l / 2) + f * (b * t.w / 2)); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    if (hi - lo > (t.what == TownGreen.What.Wall ? 1.1f : t.what == TownGreen.What.Bed || t.what == TownGreen.What.Rows ? 0.9f : 0.55f)) continue;
                    if (t.what == TownGreen.What.Bench) { if (!YardFree(t.p, 0.8f)) continue; g.benches.Add(new TownPlan.Prop { id = $"green-{Mathf.RoundToInt(t.p.x * 10)}-{Mathf.RoundToInt(t.p.y * 10)}", kind = t.l < 1.55f ? "garden_bench" : "street_bench", x = t.p.x, y = t.p.y, rot = t.ang }); continue; } keptB.Add(t);
                }
                g.trees = keptT.ToArray(); g.things = keptB.ToArray(); g.kind = kinds; g.noTree = new bool[g.trees.Length]; g.noThing = new bool[g.things.Length];
                for (int i = 0; i < g.trees.Length; i++) if (TownGreen.OnHome(g.trees[i].p, 6)) g.homeTrees.Add(i); for (int i = 0; i < g.things.Length; i++) if (TownGreen.OnHome(g.things[i].p, 6)) g.homeThings.Add(i);
                for (int i = 0; i < g.trees.Length; i++) In(g.treesIn, Key(I(-g.trees[i].p.x), J(-g.trees[i].p.y)), i);
                for (int i = 0; i < g.things.Length; i++) { var t = g.things[i]; In(g.thingsIn, Sq2(KeyOf(-t.p.x, ThingSq), KeyOf(-t.p.y, ThingSq)), i); if (t.what == TownGreen.What.Wall || t.what == TownGreen.What.Line || t.what == TownGreen.What.Gate) continue; float r = t.Reach + 0.5f; for (int a = KeyOf(-t.p.x - r, 8); a <= KeyOf(-t.p.x + r, 8); a++) for (int b = KeyOf(-t.p.y - r, 8); b <= KeyOf(-t.p.y + r, 8); b++) In(g.beds, Sq2(a, b), i); }
                // (whoever finds a way through the city by themselves keeps to the lanes and goes round what is solid)
                var rough = new byte[land.nx * land.ny]; void Stands(Vector2 p, int much) { int i = Mathf.FloorToInt((p.x - TownPlan.X0) / TownLand.C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / TownLand.C); if (i >= 0 && j >= 0 && i < land.nx && j < land.ny) rough[j * land.nx + i] = (byte)Mathf.Min(60, Mathf.Max(rough[j * land.nx + i], much)); }
                void More(Vector2 p) { int i = Mathf.FloorToInt((p.x - TownPlan.X0) / TownLand.C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / TownLand.C); if (i >= 0 && j >= 0 && i < land.nx && j < land.ny) Stands(p, rough[j * land.nx + i] + 8); }
                foreach (var t in g.trees) if (Flora.All[kinds[t.sort]].trunk > 0) More(t.p); var way = TownLand.MapScale;
                for (int j = 0; j < land.ny; j++) for (int i = 0; i < land.nx; i++) if (rough[j * land.nx + i] > 0) for (int k = 0; k < 9; k++) { float x = (i + (k % 3 + 0.5f) / 3f) * TownLand.C, y = (j + (k / 3 + 0.5f) / 3f) * TownLand.C; var m = land.map[Mathf.Clamp((int)(y / way.y), 0, TownLand.MH - 1) * TownLand.MW + Mathf.Clamp((int)(x / way.x), 0, TownLand.MW - 1)]; if (Mathf.Max(m.r, Mathf.Max(m.g, m.b)) > 132) { rough[j * land.nx + i] = 0; break; } }
                foreach (var t in g.things) { if (t.what == TownGreen.What.Bed || t.what == TownGreen.What.Rows || t.what == TownGreen.What.Gate) continue; float c = Mathf.Cos(t.ang * Mathf.Deg2Rad), s = Mathf.Sin(t.ang * Mathf.Deg2Rad); for (float u = -t.l / 2; u <= t.l / 2 + 0.01f; u += t.l / 4) for (int v = -1; v <= 1; v++) Stands(t.p + new Vector2(-s, c) * u + new Vector2(c, s) * (v * t.w / 2), t.what == TownGreen.What.Line ? 20 : 40); }
                land.rough = rough; _green = g; Debug.Log($"[Gardens] {g.trees.Length} trees and bushes, {g.things.Length} beds, walls and sheds, {g.benches.Count} benches between {q.houses.Count} houses; laid out in {laid} ms, looked over in {sw.ElapsedMilliseconds - laid} ms");
            }
            catch (Exception e) { Debug.LogError("[Gardens] could not be laid out, the city stays as it was: " + e); }
        }

        /// <summary>The city's trees in one of Flora's squares.</summary>
        static void CityPlant(List<Flora.Item> list, float x0, float z0)
        {
            var g = _green; if (g == null || !g.treesIn.TryGetValue(Key(I(x0 + 1), J(z0 + 1)), out var l)) return; var no = g.noTree;
            foreach (int i in l) { if (no[i]) continue; var t = g.trees[i]; int k = g.kind[t.sort]; list.Add(new Flora.Item { at = new Vector3(-t.p.x, g.land.At(t.p) - Flora.All[k].sink - 0.05f, -t.p.y), kind = (byte)k, turn = (byte)Mathf.RoundToInt(Mathf.Repeat(t.turn, 360) / 360f * 255f), own = (byte)Mathf.Clamp(Mathf.RoundToInt(t.size * 160f), 1, 255) }); }
        }
        static bool CityPlants(float x0, float z0) { var g = _green; return g != null && g.treesIn.ContainsKey(Key(I(x0 + 1), J(z0 + 1))); }
        /// <summary>A bed, a shed or the like lies here: no grass.</summary>
        static bool CityHolds(float x, float z, float room)
        {
            var g = _green; if (g == null) return false; var p = new Vector2(-x, -z); if (TownGreen.OnHome(p) && TownGreen.TrodAt(p) < 0.42f + 0.16f * BigLand.Noise(x / 3f, z / 3f, 9440)) return true; if (!g.beds.TryGetValue(Sq2(KeyOf(x, 8), KeyOf(z, 8)), out var l)) return false; room = Mathf.Max(room, 0f); var no = g.noThing;
            foreach (int i in l) { if (no[i]) continue; var t = g.things[i]; float c = Mathf.Cos(t.ang * Mathf.Deg2Rad), s = Mathf.Sin(t.ang * Mathf.Deg2Rad), dx = p.x - t.p.x, dy = p.y - t.p.y; if (Mathf.Abs(-dx * s + dy * c) < t.l / 2 + room && Mathf.Abs(dx * c + dy * s) < t.w / 2 + room) return true; } return false;
        }

        // ------------------------------------------------------------------ making room for what players build

        /// <summary>Something of the city was put up, moved, taken away or paved: what stood in its way goes, what no longer does comes back.</summary>
        public static void CityEdited()
        {
            var g = _green; if (g == null) return; var noT = new bool[g.trees.Length]; var noB = new bool[g.things.Length];
            // (round: how far from its middle to look; near: does a round of this size at this place touch it)
            void Cut(Vector2 mid, float round, Func<Vector2, float, bool> near)
            {
                float x = -mid.x, z = -mid.y, r = round + 8; for (int i = I(x - r); i <= I(x + r); i++) for (int j = J(z - r); j <= J(z + r); j++) if (g.treesIn.TryGetValue(Key(i, j), out var l)) foreach (int k in l) { var t = g.trees[k]; if (!noT[k] && near(t.p, t.sort >= 17 ? 0.9f : 1.2f + 2.4f * t.size)) noT[k] = true; }
                for (int i = KeyOf(x - r, ThingSq); i <= KeyOf(x + r, ThingSq); i++) for (int j = KeyOf(z - r, ThingSq); j <= KeyOf(z + r, ThingSq); j++) if (g.thingsIn.TryGetValue(Sq2(i, j), out var l)) foreach (int k in l) { var t = g.things[k]; if (!noB[k] && near(t.p, t.Reach + 0.3f)) noB[k] = true; }
            }
            foreach (var e in TownEdits.Now.things.Values)
            {
                if (e.b != null) { var b = e.b; Cut(b.Centre, b.Reach, (p, r) => b.Contains(p, r) || Beside(p, b.Centre, b.Centre + b.Out * (b.D / 2 + 5), 0.8f + r * 0.5f)); } if (e.p != null) { var c = e.p.P; float own = TownPlan.OnWater(e.p.kind) ? 3f : 0.9f; Cut(c, 6, (p, r) => (p - c).sqrMagnitude < (own + r * 0.8f) * (own + r * 0.8f)); }
            }
            foreach (var s in TownEdits.Now.paving) { if (s.cover == TownPlan.Cover.None || s.cover == TownPlan.Cover.Grass) continue; var q = s; Cut((s.a + s.b) / 2, (s.b - s.a).magnitude / 2 + s.w / 2, (p, r) => Beside(p, q.a, q.b, q.w / 2 + Mathf.Min(r, 1.3f))); }
            foreach (var s in Together.Build.WildPonds.Sites) { var c = Together.Build.PlanDoc.Plan(s.at); Cut(c, 8, (p, r) => (p - c).magnitude < 6.2f + Mathf.Min(r, 1.2f)); }
            // (round the home street, and wherever else somebody has put something out in the open: Vistas.Home.cs)
            foreach (int i in g.homeTrees) { var t = g.trees[i]; if (!noT[i] && !YardFree(t.p, t.sort >= 17 ? 0.9f : 1.2f + 2.6f * t.size)) noT[i] = true; } foreach (int i in g.homeThings) { var t = g.things[i]; if (!noB[i] && !YardFree(t.p, t.Reach * 0.8f)) noB[i] = true; }
            var yard = _yard; if (yard != null) foreach (var l in yard.things.Values) foreach (var q in l) { var c = new Vector2(q.x, q.y); float own = q.z; if (!TownGreen.OnHome(c, -20)) Cut(c, own, (p, r) => (p - c).sqrMagnitude < (own + r) * (own + r)); }
            var squares = new HashSet<(int, int)>(); var was = g.noTree; for (int i = 0; i < noT.Length; i++) if (noT[i] != was[i]) squares.Add((Flora.CellX(-g.trees[i].p.x), Flora.CellZ(-g.trees[i].p.y))); bool things = false; var wasB = g.noThing; var where = new HashSet<int>(); for (int i = 0; i < noB.Length; i++) if (noB[i] != wasB[i]) { things = true; where.Add(i); }
            if (_relaid) { _relaid = false; foreach (int i in g.homeTrees) squares.Add((Flora.CellX(-g.trees[i].p.x), Flora.CellZ(-g.trees[i].p.y))); foreach (int i in g.homeThings) { things = true; where.Add(i); } }      // (the ground itself may lie a little otherwise)
            g.noTree = noT; g.noThing = noB; if (squares.Count > 0) { Flora.Again(squares); if (Forest.One != null) Forest.One.Again(squares); } if (things && Plots.One != null) Plots.One.Again(where);
        }
        static bool Beside(Vector2 p, Vector2 a, Vector2 b, float r) { var e = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-6f, e.sqrMagnitude)); return (p - a - e * t).sqrMagnitude < r * r; }

        // ------------------------------------------------------------------ what the things look like

        static readonly Color SoilC = Hex(0x6d5240), SoilD = Hex(0x523d31), Pole = Hex(0xa98a68), Wood = Hex(0x9a7a5c), WoodD = Hex(0x74583f);
        static readonly Color[] Sheds = { Hex(0x8fa58a), Hex(0xd9cfb4), Hex(0x7f99a8), Hex(0xa65f4c), Hex(0x8a6c52), Hex(0xb9a06f), Hex(0x6f8577) }, Roofs = { Hex(0x6b5f66), Hex(0x8a4f42), Hex(0x5f6f73), Hex(0x7a6a55) }, Cloths = { Hex(0xf6f1e6), Hex(0x9fc0d8), Hex(0xf0c9c4), Hex(0xf4e2a4), Hex(0xc9d8b4), Hex(0xd8655a), Hex(0xf6f1e6), Hex(0x7f8fc0) }, HiveC = { Hex(0xf2ead2), Hex(0xe9cf7f), Hex(0xa9c6c9) }, Petal = { Hex(0xd98aa6), Hex(0xe8c65a), Hex(0xece6d6), Hex(0x8e84cc), Hex(0xd8644c) }, Leaves = { Hex(0x6d9a4c), Hex(0x86ab58), Hex(0x5c8a4e), Hex(0x9ab868) };
        static readonly Wall Low = new Wall { high = 0.74f };

        /// <summary>Draws one thing into a heap (about the heap's own middle). how: 0 plain, 1 with its fine parts, 2 only what one bumps into.</summary>
        static void Draw(Heap h, in TownGreen.Thing t, Vector3 foot, TownLand land, int how)
        {
            float ca = Mathf.Cos(t.ang * Mathf.Deg2Rad), sa = Mathf.Sin(t.ang * Mathf.Deg2Rad), hl = t.l / 2, hw = t.w / 2; Vector2 f = new Vector2(ca, sa), s = new Vector2(-sa, ca), mid = t.p; Vector3 S = new Vector3(-s.x, 0, -s.y), F = new Vector3(-f.x, 0, -f.y), up = Vector3.up, o = new Vector3(-t.p.x, 0, -t.p.y) - foot; int seed = t.seed; bool fine = how == 1; float R(int k) => Flora.Rnd(seed, k, 9500);
            float Y(float u, float v) => land.At(mid + s * u + f * v); Vector3 P(float u, float v, float y) => o + S * u + F * v + up * y;
            // (a box: its middle, half as long along the front, half as deep, from how low to how high)
            void Box(float u, float v, float l, float w, float y0, float y1, Color c, Color top, float shade = 0.8f)
            {
                var d = c * shade; Vector3 a0 = P(u - l, v - w, y0), b0 = P(u + l, v - w, y0), c0 = P(u + l, v + w, y0), d0 = P(u - l, v + w, y0), r = up * (y1 - y0);
                h.Side(d0, c0, c0 + r, d0 + r, F, d, c); h.Side(a0, b0, b0 + r, a0 + r, -F, d, c); h.Side(b0, c0, c0 + r, b0 + r, S, d, c); h.Side(a0, d0, d0 + r, a0 + r, -S, d, c); h.Side(a0 + r, b0 + r, c0 + r, d0 + r, up, top, top);
            }
            float lo = Mathf.Min(Mathf.Min(Y(-hl, -hw), Y(hl, -hw)), Mathf.Min(Y(-hl, hw), Y(hl, hw))), hi = Mathf.Max(Mathf.Max(Y(-hl, -hw), Y(hl, -hw)), Mathf.Max(Y(-hl, hw), Y(hl, hw)));
            switch (t.what)
            {
                case TownGreen.What.Shed:
                {
                    float y0 = lo - 0.15f, y1 = hi + 1.98f, ridge = y1 + 0.35f + hw * 0.42f; if (how == 2) { Box(0, 0, hl, hw, y0, ridge - 0.1f, Wood, Wood); return; } var c = Sheds[(int)(R(1) * 6.99f)]; var roof = Roofs[(int)(R(2) * 3.99f)];
                    if (!fine) Box(0, 0, hl, hw, y0, y1, c, c, 0.84f);
                    else for (int e = 0; e < 4; e++)
                    {
                        // (boards, each a little its own color, with a dark joint between)
                        bool lng = e < 2; float len = lng ? hl : hw, off = lng ? hw : hl; int n = Mathf.RoundToInt(len * 2 / 0.17f); float sg = e % 2 == 0 ? 1 : -1; var to = (lng ? F : S) * sg; for (int k = 0; k < n; k++) { float a = -len + 2 * len * k / n, b = -len + 2 * len * (k + 1) / n - 0.012f; var cc = c * Mathf.Lerp(0.9f, 1.05f, R(20 + e * 40 + k)); Vector3 A = lng ? P(a, off * sg, y0) : P(off * sg, a, y0), B = lng ? P(b, off * sg, y0) : P(off * sg, b, y0); var r = up * (y1 - y0); h.Side(A, B, B + r, A + r, to, cc * 0.8f, cc); } Vector3 A2 = lng ? P(-len, (off - 0.012f) * sg, y0) : P((off - 0.012f) * sg, -len, y0), B2 = lng ? P(len, (off - 0.012f) * sg, y0) : P((off - 0.012f) * sg, len, y0); var r2 = up * (y1 - y0); h.Side(A2, B2, B2 + r2, A2 + r2, to, c * 0.45f, c * 0.5f);
                    }
                    foreach (float g in new[] { -1f, 1f }) h.Side(P(g * hl, -hw, y1), P(g * hl, hw, y1), P(g * hl, 0, ridge), P(g * hl, 0, ridge), S * g, c * 0.94f, c); float eave = 0.20f, dy = (ridge - y1) / hw * eave; foreach (float g in new[] { -1f, 1f })
                    {
                        Vector3 a = P(-hl - 0.16f, g * (hw + eave), y1 - dy), b = P(hl + 0.16f, g * (hw + eave), y1 - dy), c1 = P(hl + 0.16f, 0, ridge), d = P(-hl - 0.16f, 0, ridge), n = (F * g * (ridge - y1) + up * hw).normalized, th = n * 0.05f; h.Side(a + th, b + th, c1 + th, d + th, n, roof * 0.88f, roof); h.Side(a, b, b + th, a + th, F * g, roof * 0.6f, roof * 0.7f); if (fine) for (int k = 1; k < 5; k++) { Vector3 q0 = Vector3.Lerp(a, d, k / 5f) + th * 1.02f, q1 = Vector3.Lerp(b, c1, k / 5f) + th * 1.02f; h.Side(q0, q1, q1 + n * 0.018f, q0 + n * 0.018f, F * g, roof * 0.55f, roof * 0.7f); }
                    }
                    float door = hl > 1.1f ? -hl * 0.42f : 0, fl = Y(door, hw); var dc = c * 0.72f; Box(door, hw + 0.01f, 0.40f, 0.025f, fl - 0.05f, fl + 1.78f, dc, dc); if (fine) { foreach (float y in new[] { 0.35f, 1.4f }) Box(door, hw + 0.045f, 0.37f, 0.015f, fl + y, fl + y + 0.11f, dc * 0.86f, dc); Box(door + 0.31f, hw + 0.06f, 0.025f, 0.03f, fl + 0.86f, fl + 0.96f, Hex(0x3a3a40), Hex(0x4a4a50)); }
                    if (hl > 1.1f) { Box(hl * 0.48f, hw + 0.01f, 0.31f, 0.02f, hi + 0.92f, hi + 1.50f, Hex(0xf0eadc), Hex(0xf0eadc)); Box(hl * 0.48f, hw + 0.025f, 0.25f, 0.015f, hi + 0.98f, hi + 1.44f, Hex(0x5c7480), Hex(0x5c7480), 0.9f); if (fine) { Box(hl * 0.48f, hw + 0.04f, 0.015f, 0.01f, hi + 0.98f, hi + 1.44f, Hex(0xf0eadc), Hex(0xf0eadc)); Box(hl * 0.48f, hw + 0.13f, 0.32f, 0.08f, hi + 0.74f, hi + 0.88f, WoodD, SoilC); } }
                    return;
                }
                case TownGreen.What.Bed:
                {
                    if (how == 2) return; const float up0 = 0.10f; int n = Mathf.Max(1, Mathf.RoundToInt(t.l / 0.9f)); for (int k = 0; k < n; k++)
                    {
                        float a = -hl + t.l * k / n, b = -hl + t.l * (k + 1) / n; var c = SoilC * Mathf.Lerp(0.9f, 1.08f, R(30 + k)); Vector3 p0 = P(a, -hw, Y(a, -hw) + 0.02f), p1 = P(b, -hw, Y(b, -hw) + 0.02f), p2 = P(b, hw, Y(b, hw) + 0.02f), p3 = P(a, hw, Y(a, hw) + 0.02f), m0 = P(a, 0, Y(a, 0) + up0), m1 = P(b, 0, Y(b, 0) + up0); h.Side(p0, p1, m1, m0, up, SoilD, c); h.Side(p3, p2, m1, m0, up, SoilD, c); if (fine) continue;
                        // (from further off, where its flowers are no longer drawn one by one: a low cushion of their colors)
                        var pc = Mix(Leaves[(int)(R(50 + k) * 3.99f)], Petal[(int)((R(3) + 0.35f * R(60 + k)) * 4.99f) % 5], 0.45f); float ty = 0.30f + 0.12f * R(70 + k); Vector3 q0 = P(a, -hw * 0.6f, Y(a, 0) + ty), q1 = P(b, -hw * 0.6f, Y(b, 0) + ty), q2 = P(b, hw * 0.6f, Y(b, 0) + ty), q3 = P(a, hw * 0.6f, Y(a, 0) + ty); h.Side(p0, p1, q1, q0, -F + up * 0.5f, Leaves[0] * 0.7f, pc); h.Side(p3, p2, q2, q3, F + up * 0.5f, Leaves[0] * 0.7f, pc); h.Side(q0, q1, q2, q3, up, pc, pc);
                    }
                    if (!fine) return; for (int e = -1; e <= 1; e += 2) for (float u = -hl + 0.14f; u < hl; u += 0.29f) { int k = Mathf.RoundToInt(u * 10) + e * 300 + 700; var c = Stones[(int)(R(k) * 5.99f)]; float y = Y(u, e * hw), th = 0.07f + 0.06f * R(k + 1); Box(u + 0.03f * R(k + 2), e * hw, 0.10f + 0.03f * R(k + 3), 0.07f, y - 0.05f, y + th, c, c * 1.05f, 0.7f); }
                    return;
                }
                case TownGreen.What.Rows:
                {
                    if (how == 2) return; int n = Mathf.Max(2, Mathf.RoundToInt(t.w / 0.62f)); for (int k = 0; k < n; k++)
                    {
                        float a = -hw + t.w * k / n, b = -hw + t.w * (k + 1) / n, m = (a + b) / 2; var c = SoilC * Mathf.Lerp(0.92f, 1.06f, R(30 + k)); int parts = Mathf.Max(1, Mathf.RoundToInt(t.l / 1.6f)); for (int i = 0; i < parts; i++) { float u0 = -hl + t.l * i / parts, u1 = -hl + t.l * (i + 1) / parts; Vector3 p0 = P(u0, a, Y(u0, a) + 0.015f), p1 = P(u1, a, Y(u1, a) + 0.015f), q0 = P(u0, m, Y(u0, m) + 0.14f), q1 = P(u1, m, Y(u1, m) + 0.14f), r0 = P(u0, b, Y(u0, b) + 0.015f), r1 = P(u1, b, Y(u1, b) + 0.015f); h.Side(p0, p1, q1, q0, up - F * 0.5f, SoilD, c); h.Side(r0, r1, q1, q0, up + F * 0.5f, SoilD, c); }
                        if (fine) continue; var g = Leaves[(int)(R(40 + k) * 3.99f)]; float y = Y(0, m); Box(0, m, hl * 0.94f, 0.15f, y + 0.1f, y + 0.28f + 0.2f * R(50 + k), g, g * 1.08f, 0.66f);
                    }
                    return;
                }
                case TownGreen.What.Line:
                {
                    float y0 = Mathf.Max(Y(-hl, 0), Y(hl, 0)) + 1.96f; foreach (float e in new[] { -1f, 1f }) { if (how == 2) { Box(e * hl, 0, 0.05f, 0.05f, lo - 0.1f, y0, Pole, Pole); continue; } Box(e * hl, 0, 0.04f, 0.04f, Y(e * hl, 0) - 0.2f, y0 + 0.06f, Pole, Pole); Box(e * hl, 0, 0.03f, 0.42f, y0 - 0.06f, y0, Pole, Pole); } if (how == 2) return;
                    foreach (float v in new[] { -0.36f, 0.36f })
                    {
                        if (fine) { Vector3 a = P(-hl, v, y0), m = P(0, v, y0 - 0.09f), b = P(hl, v, y0), z = up * 0.012f; h.Side(a, m, m + z, a + z, F, Cloths[0], Cloths[0]); h.Side(m, b, b + z, m + z, F, Cloths[0], Cloths[0]); }
                        float u = -hl + 0.3f + 0.4f * R(v > 0 ? 5 : 6); for (int k = 0; u < hl - 0.5f; k++) { int q = k + (v > 0 ? 80 : 100); float w = 0.36f + 0.5f * R(q), dr = 0.42f + 0.6f * R(q + 40); if (u + w > hl - 0.15f) break; if (R(q + 80) < 0.82f) { var c = Cloths[(int)(R(q + 120) * 7.99f)]; float y = y0 - 0.09f * (1 - Mathf.Abs(u + w / 2) / hl); Vector3 a = P(u, v, y), b = P(u + w, v, y), low = up * -dr + F * (0.03f * (R(q + 160) - 0.5f)); h.Side(a + low, b + low, b, a, F, c * 0.9f, c); h.Side(a + low - F * 0.012f, b + low - F * 0.012f, b - F * 0.012f, a - F * 0.012f, -F, c * 0.9f, c); } u += w + 0.06f + 0.2f * R(q + 200); }
                    }
                    return;
                }
                case TownGreen.What.Heap: Box(0, 0, hl, hw, lo - 0.1f, hi + 0.62f, WoodD, Hex(0x5f6b3f)); if (fine) { for (int k = 0; k < 3; k++) { float y = hi + 0.1f + k * 0.2f; Box(0, 0, hl + 0.02f, hw + 0.02f, y, y + 0.13f, Wood, Wood, 0.86f); } Box(0.1f, 0, hl * 0.6f, hw * 0.6f, hi + 0.6f, hi + 0.78f, Hex(0x6f7a45), Hex(0x7f8a4f)); } return;
                case TownGreen.What.Logs: if (how != 1) { Box(0, 0, hl, hw, lo - 0.1f, hi + 0.85f, Wood, WoodD); return; } for (int k = 0; k < 5; k++) for (int i = 0; i < 9; i++) { float r = hl / 9, y = hi + 0.02f + k * 0.17f; var c = Mix(WoodD, Hex(0xd8b98c), R(k * 9 + i) * 0.7f); Box(-hl + r * (2 * i + 1) + (k & 1) * 0.03f, 0.05f * (R(k * 9 + i + 60) - 0.5f), r * 0.9f, hw, y - (k == 0 ? 0.15f : 0), y + 0.155f, c, WoodD, 0.9f); } return;
                case TownGreen.What.Hives: for (int k = 0; k < 3; k++) { float u = (k - 1) * hl * 0.72f, y = Y(u, 0); var c = HiveC[(int)(R(k + 1) * 2.99f)]; if (how == 2) { Box(u, 0, 0.26f, 0.26f, y, y + 0.95f, c, c); continue; } Box(u, 0, 0.22f, 0.22f, y - 0.1f, y + 0.28f, WoodD, WoodD); Box(u, 0, 0.25f, 0.25f, y + 0.28f, y + 0.58f, c, c); Box(u, 0, 0.23f, 0.23f, y + 0.58f, y + 0.82f, c * 0.95f, c); Box(u, 0, 0.29f, 0.29f, y + 0.82f, y + 0.90f, Hex(0x9aa0a0), Hex(0xb4baba)); if (fine) Box(u, 0.255f, 0.14f, 0.01f, y + 0.30f, y + 0.33f, SoilD, SoilD); } return;
                case TownGreen.What.Hay:
                {
                    if (how == 2) { Box(0, 0, hl * 0.72f, hw * 0.72f, lo - 0.1f, hi + 1.35f, Pole, Pole); return; } int n = fine ? 14 : 8, rings = fine ? 6 : 4; float tall = 1.75f; Vector3 On(int i, int k, out Vector3 nrm) { float v = k / (float)rings, a = i * 6.2832f / n, r = hl * Mathf.Sqrt(Mathf.Max(0, 1 - v * v)) * (1 + 0.07f * (R(i % n + k * 20) - 0.5f)); nrm = (S * Mathf.Cos(a) + F * Mathf.Sin(a) + up * (0.2f + v)).normalized; return P(Mathf.Cos(a) * r, Mathf.Sin(a) * r, lo - 0.05f + v * tall); }
                    for (int k = 0; k < rings; k++) for (int i = 0; i < n; i++) { Color C(int a, int b) => Mix(Hex(0xb39a55), Hex(0xe0cb84), b / (float)rings * 0.7f + 0.3f * R(a % n + b * 31 + 400)); int v0 = h.V(On(i, k, out var n0), n0, C(i, k), 0, 0); h.V(On(i + 1, k, out var n1), n1, C(i + 1, k), 0, 0); h.V(On(i + 1, k + 1, out var n2), n2, C(i + 1, k + 1), 0, 0); h.V(On(i, k + 1, out var n3), n3, C(i, k + 1), 0, 0); h.T(v0, v0 + 1, v0 + 2); h.T(v0, v0 + 2, v0 + 3); }
                    return;
                }
                case TownGreen.What.Gate:
                {
                    foreach (float e in new[] { -1f, 1f }) { float y = Y(e * hl, 0); Box(e * hl, 0, 0.075f, 0.075f, y - 0.2f, y + 1.16f, Pole, Pole); if (fine) Box(e * hl, 0, 0.095f, 0.095f, y + 1.16f, y + 1.21f, Pole * 0.9f, Pole); } if (how == 2) return;
                    // (its leaf stands open, back against the wall's line)
                    Vector2 way = (new Vector2(-0.35f, 0.94f)).normalized; float g = Y(-hl, 0.7f) + 0.14f; Vector3 A = P(-hl + 0.05f, 0.08f, g), W = S * way.x + F * way.y, side = Vector3.Cross(up, W).normalized; float leaf = t.l - 0.2f; void Bar(Vector3 a, Vector3 b, float th) { var z = up * th; h.Side(a + side * 0.02f, b + side * 0.02f, b + side * 0.02f + z, a + side * 0.02f + z, side, Wood * 0.85f, Wood); h.Side(a - side * 0.02f, b - side * 0.02f, b - side * 0.02f + z, a - side * 0.02f + z, -side, Wood * 0.85f, Wood); if (fine) h.Side(a + side * 0.02f + z, b + side * 0.02f + z, b - side * 0.02f + z, a - side * 0.02f + z, up, Wood, Wood); }
                    for (int k = 0; k < 5; k++) Bar(A + up * (k * 0.21f), A + W * leaf + up * (k * 0.21f), 0.075f); Bar(A + up * 0.02f, A + W * leaf + up * 0.82f, 0.07f); foreach (float e in new[] { 0.03f, leaf - 0.05f }) { Vector3 a = A + W * e, b = A + W * (e + 0.07f); var z = up * 0.94f; h.Side(a + side * 0.03f, b + side * 0.03f, b + side * 0.03f + z, a + side * 0.03f + z, side, Wood * 0.85f, Wood); h.Side(a - side * 0.03f, b - side * 0.03f, b - side * 0.03f + z, a - side * 0.03f + z, -side, Wood * 0.85f, Wood); }
                    return;
                }
                case TownGreen.What.Wall:
                {
                    if (how == 2) { Vector3 a = P(-hl, 0, Y(-hl, 0)), b = P(hl, 0, Y(hl, 0)); foreach (float g in new[] { -1f, 1f }) { var n = F * (0.24f * g); h.Side(a + n - up * 0.3f, b + n - up * 0.3f, b + n + up * 0.92f, a + n + up * 0.92f, F * g, Wood, Wood); var e = P(g * hl, 0, Y(g * hl, 0)); h.Side(e + F * 0.24f - up * 0.3f, e - F * 0.24f - up * 0.3f, e - F * 0.24f + up * 0.92f, e + F * 0.24f + up * 0.92f, S * g, Wood, Wood); } var z = F * 0.24f; h.Side(a - z + up * 0.92f, b - z + up * 0.92f, b + z + up * 0.92f, a + z + up * 0.92f, up, Wood, Wood); return; }
                    var run = new Vector4[5]; for (int i = 0; i < 5; i++) { float u = -hl + t.l * i / 4f; var p = mid + s * u; run[i] = new Vector4(-p.x, land.At(p), -p.y, Low.high * (0.90f + 0.14f * BigLand.Noise(p.x / 5f, p.y / 5f, 9520))); } var part = fine ? Laid(run, 0, 4, foot, Low) : Plain(run, 0, 4, foot, Low); if (fine) foreach (float g in new[] { -1f, 1f }) { float y = Y(g * hl, 0), top = run[g < 0 ? 0 : 4].w; h.Side(P(g * hl, 0.38f, y - 0.4f), P(g * hl, -0.38f, y - 0.4f), P(g * hl, -0.24f, y + top), P(g * hl, 0.24f, y + top), S * g, Stones[2] * 0.62f, Stones[3]); } int from = h.v.Count; foreach (var r in part.v) h.v.Add(r); foreach (int k in part.t) h.t.Add(from + k); h.lo = Vector3.Min(h.lo, part.lo); h.hi = Vector3.Max(h.hi, part.hi); return;
                }
            }
        }

        // ------------------------------------------------------------------ up and in the picture

        [DefaultExecutionOrder(9001)]
        sealed class Plots : MonoBehaviour
        {
            public static Plots One { get; private set; }
            const float TileSq = 128f, Gone = 850f, NearTile = 58f, FineAt = 50f, Fade = 7f;
            sealed class Cell { public int[] what; public Vector3 foot; public float r, reach, wrote = -1; public Mesh plain, fine; public Task<(Heap plain, Heap fine)> job; public bool wantFine, stale, none; public MaterialPropertyBlock a, b; public Mesh solid; public GameObject body; public Task<Heap> bump; public Task bake; public float needed; }
            sealed class Tile { public Vector3 foot; public float r; public Mesh mesh; public List<Cell> cells = new List<Cell>(); public Task<Heap> job; public bool stale; }
            readonly List<Tile> _tiles = new List<Tile>(); readonly Dictionary<int, Cell> _cells = new Dictionary<int, Cell>(); readonly Dictionary<Cell, Tile> _of = new Dictionary<Cell, Tile>(); Material _mat; MaterialPropertyBlock _far; int _jobs; readonly Plane[] _view = new Plane[6]; Green _g; bool _blind;
            static readonly int BandId = Shader.PropertyToID("_Band"), SwayId = Shader.PropertyToID("_Sway"), LitId = Shader.PropertyToID("_Lit"); public bool Up { get; private set; }

            public static void Begin() { if (One != null || !Gardens) return; var g = new GameObject("City gardens"); DontDestroyOnLoad(g); One = g.AddComponent<Plots>(); }
            void OnDestroy() { if (One == this) One = null; }
            static MaterialPropertyBlock Block(float a, float b, float c, float d) { var p = new MaterialPropertyBlock(); p.SetVector(BandId, new Vector4(a, b, c, d)); p.SetFloat(SwayId, 0); p.SetColor(LitId, Color.clear); return p; }

            IEnumerator Start()
            {
                float from = Time.realtimeSinceStartup; while (_green == null) { if (Flora.Ready || Time.realtimeSinceStartup - from > 120f) { Up = true; enabled = false; yield break; } yield return null; }
                while (!Flora.Ready) yield return null; _g = _green; _blind = Town.Town.Blind; var things = Town.Town.One != null ? Town.Town.One.things : null; if (things != null) things.Also(_g.benches); YardLook(); YardWatch(); CityEdited();
                if (!_blind) { _mat = Town.Town.Instanced("Shaders/FloraInstanced", "Shaders/Flora"); _mat.name = "city gardens"; _far = Block(-2, -1, Gone * 0.8f, Gone); }
                var tiles = new Dictionary<int, Tile>(); foreach (var kv in _g.thingsIn)
                {
                    int i = kv.Key / 16384 - 8192, j = kv.Key % 16384 - 8192; float x = (i + 0.5f) * ThingSq, z = (j + 0.5f) * ThingSq; var c = new Cell { what = kv.Value.ToArray(), foot = new Vector3(x, _g.land.At(new Vector2(-x, -z)), z), r = ThingSq * 0.75f }; _cells[kv.Key] = c; int k = Sq2(KeyOf(x, TileSq), KeyOf(z, TileSq));
                    if (!tiles.TryGetValue(k, out var t)) { float tx = (KeyOf(x, TileSq) + 0.5f) * TileSq, tz = (KeyOf(z, TileSq) + 0.5f) * TileSq; tiles[k] = t = new Tile { foot = new Vector3(tx, _g.land.At(new Vector2(-tx, -tz)), tz), r = TileSq * 0.74f }; _tiles.Add(t); } t.cells.Add(c); _of[c] = t;
                }
                if (!_blind) { foreach (var t in _tiles) t.job = Whole(t); float began = Time.realtimeSinceStartup; foreach (var t in _tiles) { while (!t.job.IsCompleted) yield return null; Take(t); if (Time.realtimeSinceStartup - began > 0.004f) { yield return null; began = Time.realtimeSinceStartup; } } }
                Up = true;
            }
            Task<Heap> Whole(Tile t) { var g = _g; var foot = t.foot; var cells = t.cells.ToArray(); return Task.Run(() => { var h = new Heap(); var no = g.noThing; foreach (var c in cells) foreach (int i in c.what) if (!no[i]) Draw(h, g.things[i], foot, g.land, 0); return h; }); }
            void Take(Tile t) { var j = t.job; t.job = null; if (j.IsFaulted) { Debug.LogError("[Gardens] " + j.Exception.GetBaseException()); return; } if (t.mesh != null) Destroy(t.mesh); t.mesh = Made("city gardens", j.Result, false); if (t.mesh != null) t.r = Mathf.Max(t.mesh.bounds.max.magnitude, t.mesh.bounds.min.magnitude); }

            static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4) };
            static Mesh Made(string name, Heap h, bool keep)
            {
                int n = h.t.Count; if (n == 0) return null; const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers; var m = new Mesh { name = name }; m.SetVertexBufferParams(h.v.Count, Layout); m.SetVertexBufferData(h.v, 0, 0, h.v.Count, 0, Fast); m.SetIndexBufferParams(n, IndexFormat.UInt32); m.SetIndexBufferData(h.t, 0, 0, n, Fast);
                m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n), Fast); var b = new Bounds(); b.SetMinMax(h.lo, h.hi); m.bounds = b; if (!keep) m.UploadMeshData(true); return m;
            }

            /// <summary>Some things were left out, or came back: the squares they are in are made anew (the old shapes stay until then).</summary>
            public void Again(HashSet<int> things)
            {
                foreach (int i in things) { var t = _g.things[i]; if (!_cells.TryGetValue(Sq2(KeyOf(-t.p.x, ThingSq), KeyOf(-t.p.y, ThingSq)), out var c)) continue; c.stale = true; _of[c].stale = true; if (c.body != null) { Destroy(c.body); c.body = null; } if (c.solid != null) { Destroy(c.solid); c.solid = null; } c.bump = null; c.bake = null; }
                foreach (var p in _plots.Values) p.stale = true;
            }
            /// <summary>Somebody put something down here, or took it away: the flowers are sown anew.</summary>
            public void Sown(float x, float z, float r) { foreach (var kv in _plots) { float a = (kv.Key.Item1 + 0.5f) * Sq - x, b = (kv.Key.Item2 + 0.5f) * Sq - z, m = r + Sq * 0.71f; if (a * a + b * b < m * m) kv.Value.stale = true; } }

            void LateUpdate() { using (Hitches.Took("city gardens")) After(); }
            void After()
            {
                if (!Up || _g == null) return; YardMind(); Bodies(); if (_blind || _mat == null || Down.Shut) return; var cam = Camera.main; if (cam == null) return; var eye = Drone.Eye; bool all = Drone.Full; if (!all) GeometryUtility.CalculateFrustumPlanes(cam, _view);
                for (int i = 0; i < _tiles.Count; i++)
                {
                    var t = _tiles[i]; if (t.job != null && t.job.IsCompleted) { Take(t); _jobs--; } if (t.stale && t.job == null && _jobs < 3) { t.stale = false; t.job = Whole(t); _jobs++; }
                    float far = (t.foot - eye).magnitude, d = far - t.r; if (far > Gone) continue; bool near = d < NearTile, ready = true;
                    if (d < NearTile + 60f) for (int k = 0; k < t.cells.Count; k++) { var c = t.cells[k]; if (!Ready(c, (c.foot - eye).magnitude)) ready = false; }
                    else if (d > NearTile + 140f) for (int k = 0; k < t.cells.Count; k++) Free(t.cells[k]);
                    if (!near || !ready) { if (t.mesh != null && (all || d < 0 || Seen(t.foot, t.r))) Graphics.RenderMesh(new RenderParams(_mat) { matProps = _far, shadowCastingMode = d < 110f ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true }, t.mesh, 0, Matrix4x4.Translate(t.foot)); continue; }
                    for (int k = 0; k < t.cells.Count; k++)
                    {
                        var c = t.cells[k]; if (c.none) continue; float e = (c.foot - eye).magnitude; if (c.fine != null && c.reach < FineAt) c.reach = Mathf.Min(FineAt, c.reach + Time.deltaTime * 110f); if (e > c.r + 20f && !all && !Seen(c.foot, c.r)) continue;
                        if (c.wrote != c.reach) { c.wrote = c.reach; c.a ??= Block(-2, -1, 0, 1); c.b ??= Block(-2, -1, Gone * 0.8f, Gone); c.a.SetVector(BandId, new Vector4(-2, -1, c.reach, c.reach + Fade)); c.b.SetVector(BandId, c.fine != null ? new Vector4(c.reach, c.reach + Fade, Gone * 0.8f, Gone) : new Vector4(-2, -1, Gone * 0.8f, Gone)); }
                        var shade = e < 120f ? ShadowCastingMode.On : ShadowCastingMode.Off; if (c.fine != null && e < c.reach + Fade) Graphics.RenderMesh(new RenderParams(_mat) { matProps = c.a, shadowCastingMode = shade, receiveShadows = true }, c.fine, 0, Matrix4x4.Translate(c.foot)); if (c.plain != null && (c.fine == null || e > c.reach)) Graphics.RenderMesh(new RenderParams(_mat) { matProps = c.b, shadowCastingMode = shade, receiveShadows = true }, c.plain, 0, Matrix4x4.Translate(c.foot));
                    }
                }
                Flowers(eye);
            }
            bool Seen(Vector3 p, float r) { for (int k = 0; k < 6; k++) if (_view[k].GetDistanceToPoint(p) < -r - 3f) return false; return true; }
            /// <summary>Has a square its own shape by now? If not, it is begun.</summary>
            bool Ready(Cell c, float d)
            {
                bool fine = d < FineAt + 22f; if (c.job != null && c.job.IsCompleted) { var j = c.job; c.job = null; _jobs--; if (j.IsFaulted) { Debug.LogError("[Gardens] " + j.Exception.GetBaseException()); if (c.plain == null) { c.plain = new Mesh(); c.none = true; } return true; } bool had = c.fine != null; c.none = j.Result.plain.t.Count == 0; if (c.plain != null) Destroy(c.plain); if (c.fine != null) Destroy(c.fine); c.plain = c.none ? new Mesh { name = "nothing left" } : Made("garden", j.Result.plain, false); c.fine = j.Result.fine != null ? Made("garden, near", j.Result.fine, false) : null; if (!had) c.reach = 0; c.wrote = -1; }
                if (c.fine != null && d > FineAt + 60f) { Destroy(c.fine); c.fine = null; c.wrote = -1; c.reach = 0; c.wantFine = false; }
                if (c.job == null && _jobs < 3 && (c.plain == null || c.stale || fine && !c.wantFine)) { c.stale = false; c.wantFine = fine; _jobs++; c.job = Shapes(c, fine); } return c.plain != null;
            }
            Task<(Heap, Heap)> Shapes(Cell c, bool fine) { var g = _g; var what = c.what; var foot = c.foot; return Task.Run(() => { var a = new Heap(); var b = fine ? new Heap() : null; var no = g.noThing; foreach (int i in what) { if (no[i]) continue; Draw(a, g.things[i], foot, g.land, 0); if (fine) Draw(b, g.things[i], foot, g.land, 1); } return (a, b); }); }
            void Free(Cell c) { if (c.plain == null || c.job != null) return; Destroy(c.plain); c.plain = null; if (c.fine != null) Destroy(c.fine); c.fine = null; c.wantFine = false; c.reach = 0; c.wrote = -1; }

            // ---- to bump into: round everybody who is about, made before they come there
            readonly List<Vector3> _feet = new List<Vector3>(); readonly List<Cell> _held = new List<Cell>(); float _feetAt;
            void Bodies()
            {
                float now = Time.unscaledTime; if (now < _feetAt) return; _feetAt = now + 0.25f; _feet.Clear(); Ground.Feet(_feet);
                foreach (var f in _feet) for (int i = KeyOf(f.x - 26f, ThingSq); i <= KeyOf(f.x + 26f, ThingSq); i++) for (int j = KeyOf(f.z - 26f, ThingSq); j <= KeyOf(f.z + 26f, ThingSq); j++)
                {
                    if (!_cells.TryGetValue(Sq2(i, j), out var c)) continue; c.needed = now; if (c.body != null) continue; if (!_held.Contains(c)) _held.Add(c);
                    if (c.bump == null) { c.bump = Bump(c); continue; } if (!c.bump.IsCompleted) continue; if (c.solid == null) { if (c.bump.IsFaulted || c.bump.Result.t.Count == 0) { c.body = new GameObject("nothing to bump into"); c.body.transform.SetParent(transform, false); continue; } c.solid = Made("garden solids", c.bump.Result, true); c.bake = Solids.Ready(c.solid); continue; }
                    if (!c.bake.IsCompleted) continue; var g = new GameObject("garden solids"); g.transform.SetParent(transform, false); g.transform.position = c.foot; g.AddComponent<MeshCollider>().sharedMesh = c.solid; c.body = g;
                }
                for (int i = _held.Count - 1; i >= 0; i--) { var c = _held[i]; if (now - c.needed < 20f) continue; if (c.bake != null && !c.bake.IsCompleted) continue; if (c.body != null) Destroy(c.body); if (c.solid != null) Destroy(c.solid); c.body = null; c.solid = null; c.bump = null; c.bake = null; _held.RemoveAt(i); }
            }
            Task<Heap> Bump(Cell c) { var g = _g; var what = c.what; var foot = c.foot; return Task.Run(() => { var h = new Heap(); var no = g.noThing; foreach (int i in what) if (!no[i]) Draw(h, g.things[i], foot, g.land, 2); return h; }); }

            // ------------------------------------------------------------------ flowers and vegetables, near by (as Meadow has them out on the land)

            const float Sq = 16f, Reach = 62f; sealed class Plot { public Blossoms.Bed bed; public Task<Blossoms.Bed> job; public float seen; public bool stale; }
            readonly Dictionary<(int, int), Plot> _plots = new Dictionary<(int, int), Plot>(); readonly List<(float d, int i, int j)> _want = new List<(float, int, int)>(); readonly List<(int, int)> _old = new List<(int, int)>(); static readonly Comparison<(float d, int i, int j)> Nearer = (a, b) => a.d.CompareTo(b.d); int _digging; Vector3 _was = Vector3.one * 1e7f; float _next; Soil _soil;
            void Flowers(Vector3 eye)
            {
                if (!Blossoms.Ready || (eye - _was).sqrMagnitude < 4f && Time.unscaledTime < _next) return; _was = eye; float now = Time.unscaledTime; _next = now + 0.25f; _soil ??= new Soil { town = Town.Town.One, home = Shader.GetGlobalVector("_TgHomeLand") };
                float up = eye.y - _g.land.At(new Vector2(-eye.x, -eye.z)); int r = up > Reach ? -1 : Mathf.CeilToInt(Reach / Sq), ci = KeyOf(eye.x, Sq), cj = KeyOf(eye.z, Sq); _want.Clear();
                for (int j = cj - r; j <= cj + r; j++) for (int i = ci - r; i <= ci + r; i++) { float dx = Mathf.Max(0, Mathf.Abs(eye.x - (i + 0.5f) * Sq) - Sq / 2), dz = Mathf.Max(0, Mathf.Abs(eye.z - (j + 0.5f) * Sq) - Sq / 2), d = Mathf.Sqrt(dx * dx + dz * dz); if (d > Reach || BigLand.Own((i + 0.5f) * Sq, (j + 0.5f) * Sq) < 0.5f) continue; _want.Add((d, i, j)); } _want.Sort(Nearer);
                foreach (var kv in _plots) { var p = kv.Value; if (p.job == null || !p.job.IsCompleted) continue; _digging--; if (p.job.IsFaulted) Debug.LogError("[Gardens] " + p.job.Exception.GetBaseException()); else { if (p.bed != null) Blossoms.One.Remove(p.bed); p.bed = p.job.Result; if (p.bed != null) Blossoms.One.Add(p.bed); } p.job = null; }
                foreach (var (_, i, j) in _want) { if (!_plots.TryGetValue((i, j), out var p)) { if (_digging >= 4) continue; _plots[(i, j)] = p = new Plot { stale = true }; } if (p.stale && p.job == null && _digging < 4) { p.stale = false; _digging++; p.job = Dig(_g, _soil, i, j); } p.seen = now; Blossoms.One.Show(p.bed, true); }
                _old.Clear(); foreach (var kv in _plots) if (kv.Value.seen < now) { Blossoms.One.Show(kv.Value.bed, false); if (kv.Value.job == null && now - kv.Value.seen > 6f) _old.Add(kv.Key); } foreach (var k in _old) { Blossoms.One.Remove(_plots[k].bed); _plots.Remove(k); }
            }
            static Task<Blossoms.Bed> Dig(Green g, Soil soil, int i, int j) => Task.Run(() => Blossoms.Lay(Sow(g, soil, i, j), Sq / 2));

            static readonly string[][] Mixes = { new[] { "lupins", "daisies", "golds" }, new[] { "poppies", "cornflowers", "daisies" }, new[] { "foxglove", "lupins", "bluebells" }, new[] { "golds", "cornflowers", "heather" }, new[] { "lupins", "foxglove", "cornflowers" }, new[] { "sage", "heather", "thrift" } }; static readonly string[] Crops = { "crop_cabbage", "crop_chard", "crop_carrot", "crop_leek", "crop_beans" };
            /// <summary>What the city's meadows are colored by from afar (Grass.cs, Petals), as the flowers that stand there near by.</summary>
            static readonly string[] Drifts = { "daisies", "buttercups", "poppies", "cornflowers", "thrift", "lupins" };
            static Blossoms.Sowing Sow(Green g, Soil soil, int ci, int cj)
            {
                var bed = new Blossoms.Sowing(); var land = g.land; float x0 = ci * Sq, z0 = cj * Sq; var white = new Color32(255, 255, 255, 255); int n = 0; float R(uint w) => Flora.Rnd(n, ci * 4099 + cj, 9600 + w);
                void Set(string kind, float x, float z, float size, float rank)
                {
                    int first = Blossoms.Shapes(kind, out int many); if (first < 0) return; const float e = 0.6f; float y = land.At(new Vector2(-x, -z)), sx = (land.At(new Vector2(-x - e, -z)) - land.At(new Vector2(-x + e, -z))) / (2 * e), sz = (land.At(new Vector2(-x, -z - e)) - land.At(new Vector2(-x, -z + e))) / (2 * e); var tint = kind == "lupins" ? Lupins[Mathf.Min(Lupins.Length - 1, (int)(R(40) * Lupins.Length))] : white;
                    bed.Add(first + Mathf.Min(many - 1, (int)(R(41) * many)), new Vector3(x, y - 0.01f, z), R(42) * 6.2832f, size, rank, R(43), tint, 0.92f + 0.14f * R(44), Mathf.Clamp(sx, -1.2f, 1.2f), Mathf.Clamp(sz, -1.2f, 1.2f), Reach);
                }
                // ---- the beds and the vegetable rows
                for (int a = KeyOf(x0 - 5, ThingSq); a <= KeyOf(x0 + Sq + 5, ThingSq); a++) for (int b = KeyOf(z0 - 5, ThingSq); b <= KeyOf(z0 + Sq + 5, ThingSq); b++) if (g.thingsIn.TryGetValue(Sq2(a, b), out var l)) foreach (int i in l)
                {
                    var t = g.things[i]; if (t.what != TownGreen.What.Bed && t.what != TownGreen.What.Rows || g.noThing[i]) continue; float px = -t.p.x, pz = -t.p.y; if (px < x0 || pz < z0 || px >= x0 + Sq || pz >= z0 + Sq) continue;      // (a bed is planted whole, with the square its middle is in)
                    float ca = Mathf.Cos(t.ang * Mathf.Deg2Rad), sa = Mathf.Sin(t.ang * Mathf.Deg2Rad); Vector2 f = new Vector2(ca, sa), s = new Vector2(-sa, ca); n = t.seed * 97;
                    if (t.what == TownGreen.What.Bed) { var mix = Mixes[(int)(Flora.Rnd(t.seed, 1, 9640) * 5.99f)]; const float Step = 0.30f; int nu = Mathf.Max(1, Mathf.RoundToInt(t.l / Step)), nv = Mathf.Max(1, Mathf.RoundToInt((t.w - 0.12f) / Step)); for (int u = 0; u < nu; u++) for (int v = 0; v < nv; v++) { n++; if (R(1) < 0.08f) continue; float patch = 0.5f + 0.5f * BigLand.Noise(u / 3.1f + t.seed * 0.37f, v / 2f, 9641); var p = t.p + s * (((u + 0.5f + 0.5f * (R(2) - 0.5f)) / nu - 0.5f) * t.l) + f * (((v + 0.5f + 0.5f * (R(3) - 0.5f)) / nv - 0.5f) * (t.w - 0.15f)); Set(mix[Mathf.Min(2, (int)(Mathf.Clamp01(patch * 1.4f - 0.2f + 0.25f * (R(4) - 0.5f)) * 3))], -p.x, -p.y, 0.80f + 0.32f * R(5), R(6)); } }
                    else { int rows = Mathf.Max(2, Mathf.RoundToInt(t.w / 0.62f)); for (int k = 0; k < rows; k++) { string crop = Crops[Mathf.Min(4, (int)(Flora.Rnd(t.seed, k >> 1, 9642) * 4.6f))]; float gap = crop == "crop_cabbage" ? 0.52f : crop == "crop_beans" ? 0.6f : 0.36f; int m = Mathf.Max(1, Mathf.FloorToInt(t.l / gap)); for (int q = 0; q < m; q++) { n++; if (R(1) < 0.05f) continue; var p = t.p + s * (((q + 0.5f + 0.16f * (R(2) - 0.5f)) / m - 0.5f) * t.l) + f * (((k + 0.5f) / rows - 0.5f) * t.w); Set(crop, -p.x, -p.y, 0.86f + 0.26f * R(5), R(6)); } } }
                }
                // ---- reeds and irises round the ponds
                foreach (var w in Together.Build.WildPonds.Rounds) { if (w.x < x0 - 8 || w.y < z0 - 8 || w.x > x0 + Sq + 8 || w.y > z0 + Sq + 8) continue; for (int k = 0; k < 64; k++) { n = 50000 + k; float a = k * 0.09817f; if (BigLand.Noise(a * 1.6f, w.x * 0.1f, 9650) < -0.10f) continue; float dx = Mathf.Cos(a), dz = Mathf.Sin(a), r = 7f; while (r > 1.5f && !Together.Build.WildPonds.On(w.x + dx * r, w.y + dz * r)) r -= 0.25f; r += 0.18f + 0.5f * R(1); float x = w.x + dx * r, z = w.y + dz * r; if (x < x0 || z < z0 || x >= x0 + Sq || z >= z0 + Sq) continue; Set(R(2) < 0.45f ? "iris" : R(2) < 0.8f ? "reeds" : "bulrush", x, z, 0.62f + 0.3f * R(3), R(4) * 0.8f); } }
                // ---- by the lanes, on the banks, in the meadows and under the trees
                const int Try = 25; const float Go = Sq / Try; for (int b = 0; b < Try; b++) for (int a = 0; a < Try; a++)
                {
                    n = 100000 + b * Try + a; float x = x0 + (a + R(1)) * Go, z = z0 + (b + R(2)) * Go, roll = R(3); if (roll > 0.42f) continue; if (!soil.Free(x, z, 0.1f, out _)) continue; var p = new Vector2(-x, -z); var fd = TownGreen.FieldAt(p); var use = TownGreen.UseOf(fd);
                    var sc = TownLand.MapScale; var c = land.map[Mathf.Clamp((int)((p.y - TownPlan.Y0) / sc.y), 0, TownLand.MH - 1) * TownLand.MW + Mathf.Clamp((int)((p.x - TownPlan.X0) / sc.x), 0, TownLand.MW - 1)]; float lane = -(Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f - 0.5f) * 16f;
                    float u = x * 0.8645f + z * 0.5026f + 9 * BigLand.Noise(x / 30f, z / 30f, 991), v = -x * 0.5026f + z * 0.8645f + 9 * BigLand.Noise(x / 30f, z / 30f, 992), best = 0; int kind = 0; for (int q = 0; q < Drifts.Length; q++) { float m = BigLand.Noise(u / 52f + 3.7f * q, v / 19f, 1000 + (uint)q) + 0.34f * BigLand.Noise(u / 13f, v / 6f, 1010 + (uint)q); m = Mathf.Clamp01((m - 0.20f) / 0.46f); if (m > best) { best = m; kind = q; } }
                    float bank = Mathf.Abs(land.At(p + new Vector2(1.5f, 0)) - land.At(p - new Vector2(1.5f, 0))) + Mathf.Abs(land.At(p + new Vector2(0, 1.5f)) - land.At(p - new Vector2(0, 1.5f))), much = 0; string what = Drifts[kind]; bool home = TownGreen.OnHome(p);      // (the drifts themselves are the meadow's: Vistas.Shore.cs, CityMeadow)
                    float y0 = land.At(p); if (home && y0 < TownPlan.Sea + 0.34f)
                    {
                        // a hollow where the wet gathers: rushes in clumps, irises, plantain, a few stones
                        float wet = Mathf.Clamp01((TownPlan.Sea + 0.34f - y0) / 0.26f), clump = Mathf.Clamp01(0.35f + 1.6f * BigLand.Noise(x / 3.2f, z / 3.2f, 9670)); if (roll < 0.36f * wet * clump) { float k = R(4); Set(k < 0.62f ? "marram" : k < 0.78f ? "iris" : k < 0.90f ? "fern" : "bulrush", x, z, k < 0.62f ? 0.62f + 0.4f * R(5) : 0.42f + 0.25f * R(5), R(6)); } else if (R(7) < 0.05f * wet) Set(R(8) < 0.55f ? "lakestones" : "pebbles", x, z, 0.5f + 0.6f * R(5), R(6) * 0.6f); continue;
                    }
                    if (home) continue;
                    if (use == TownGreen.Use.Copse && fd.edge > 2f) { what = R(4) < 0.55f ? "bluebells" : R(4) < 0.86f ? "fern" : "foxglove"; much = 0.10f + 0.24f * Mathf.Clamp01(0.5f + BigLand.Noise(x / 9f, z / 9f, 9660)); }
                    else if (lane > 0.3f && lane < 2.4f) { float strip = 0.5f + 0.7f * BigLand.Noise(x / 7f, z / 7f, 9661); what = R(4) < 0.34f ? "daisies" : R(4) < 0.60f ? "buttercups" : R(4) < 0.80f && lane > 0.8f ? "cowparsley" : best > 0.2f ? Drifts[kind] : "cornflowers"; much = Mathf.Max(much, 0.30f * Mathf.Clamp01(strip)); }
                    else if (bank > 0.42f) { if (best < 0.15f) what = R(4) < 0.4f ? "golds" : R(4) < 0.7f ? "daisies" : "poppies"; much = Mathf.Max(much, 0.26f); }
                    else if (fd.edge < 1.6f && fd.edge > 0.6f) { what = R(4) < 0.5f ? "cowparsley" : R(4) < 0.75f ? "foxglove" : "buttercups"; much = Mathf.Max(much, 0.10f); }
                    if (roll < much) Set(what, x, z, 0.78f + 0.4f * R(5), R(6));
                }
                return bed;
            }
        }
    }
}
