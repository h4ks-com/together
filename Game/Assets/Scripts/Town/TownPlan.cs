using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The island as a map: two halves and a lagoon. West, north to south: the old town on its hills, the centre with
    /// its towers and trams, the harbour. East: the beach and its hotels, the canal quarter, and the street our house is
    /// on. It is all made from one seed, the same on every computer, so only what somebody changed has to be kept and
    /// sent (TownEdits). Plain data and sums: it is worked out away from the game's own thread.
    /// </summary>
    public partial class TownPlan
    {
        public const float Sea = -1.0f, Street = StreetDoc.GroundZ, BedCut = Sea - 2.2f;
        public const float X0 = -1856, Y0 = -640, X1 = 640, Y1 = 2688;      // what the grid covers
        /// <summary>Nothing of the town comes in here: our street and its fields.</summary>
        public static readonly PlanDoc.Rect4 Keep = new PlanDoc.Rect4(-150, -180, 200, 140);

        public enum Style { old, deco, canal, port, tall, church, shore }
        public enum Cover { Flag, Cobble, Sand, Grass, None }

        public class Building
        {
            /// <summary>Nobody lives in it: no light, no fire (Town.Evening).</summary>
            [JsonIgnore] public bool cold;
            public string id; public Style style; public float x, y, ang;      // the middle, and which way its front looks (degrees on the map, 0 east)
            public int w = 3, d = 3, floors = 3, wall, accent, seed; public bool shop;
            /// <summary>The houses of the big land's towns (style shore: ShoreHouse) are no two alike: which kind it is, its own length and depth in
            /// meters, how high its eaves are and how much its roof rises over them (0: what is usual for its kind), what is on its roof (0 tiles,
            /// 1 thatch, 2 old thatch), which form of its kind, and what is sold in it (0: whatever its seed says).</summary>
            [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public string kind; [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public float l, t, hi, pitch; [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int roof, form, trade;
            /// <summary>The year its village lives in (0: as long ago as can be): what is painted, laid, glazed and hung on it goes by that (ShoreHouse.Era.cs).</summary>
            [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int era;
            /// <summary>What stands over its shop window: "its name|a second line|its color|its second color|the letters' color|whose hand|which front" (ShoreHouse.Fronts.cs; whatever is left out is as was usual in its year).</summary>
            [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public string sign;
            public float W => l > 0 ? l : w * 3f; public float D => t > 0 ? t : d * 3f;
            public float Eaves => hi > 0 ? hi : ShoreHouse.EavesOf(kind, floors, seed); public float Ridge => pitch > 0 ? pitch : ShoreHouse.RiseOf(kind, seed);
            public Vector2 Centre => new Vector2(x, y);
            public Vector2 Out => new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            /// <summary>Along the front, to the left as you stand in the door looking out.</summary>
            public Vector2 Side { get { var o = Out; return new Vector2(-o.y, o.x); } }
            public float Height => style == Style.shore ? Eaves : style == Style.church ? Church.High(this) : 4f + (floors - 1) * 3.2f;
            public Vector2 Local(Vector2 p) { p -= Centre; return new Vector2(Vector2.Dot(p, Side), Vector2.Dot(p, Out)); }
            public bool Contains(Vector2 p, float m = 0) { var l = Local(p); return Mathf.Abs(l.x) < W / 2 + m && Mathf.Abs(l.y) < D / 2 + m; }
            public float Reach => Mathf.Sqrt(W * W + D * D) / 2;
            [NonSerialized] public float z;
            /// <summary>Opened up: its name, and the floor plan of what is inside (one plan for each house it holds: a
            /// canal plot can hold two or more side by side). Null: a finished outside with nothing to go into.</summary>
            public string name; public List<string> inside;
            public bool Open => inside != null && inside.Count > 0;
            public Building Copy() { var c = (Building)MemberwiseClone(); if (inside != null) c.inside = new List<string>(inside); return c; }
        }
        public class Prop { public string id, kind; public float x, y, rot; public float up; public bool afloat; public Vector2 P => new Vector2(x, y); public Prop Copy() => (Prop)MemberwiseClone(); }
        /// <summary>Paving from a to b. On top: laid by hand, over whatever was there.</summary>
        public struct Strip { public float ax, ay, bx, by, w; public Cover cover; public bool top; [Newtonsoft.Json.JsonIgnore] public Vector2 a { get => new Vector2(ax, ay); set { ax = value.x; ay = value.y; } } [Newtonsoft.Json.JsonIgnore] public Vector2 b { get => new Vector2(bx, by); set { bx = value.x; by = value.y; } } public bool Same(Strip o) => ax == o.ax && ay == o.ay && bx == o.bx && by == o.by && w == o.w && cover == o.cover && top == o.top; }
        public class Line { public string id, kind, name; public List<Vector2> pts = new List<Vector2>(); public bool loop; public List<(string name, float s)> stops = new List<(string, float)>(); /* boats: how far aside they draw in at each stop, and over what length */ public List<(Vector2 side, float off, float len)> quays = new List<(Vector2, float, float)>(); }
        /// <summary>Ground made level (under the cable car's stations).</summary>
        public readonly List<(Vector2 p, float r, float z)> flats = new List<(Vector2, float, float)>();
        /// <summary>Ground brought to the height of the paths, at the feet of the long footbridges.</summary>
        public readonly List<(Vector2 p, float r)> level = new List<(Vector2, float)>();
        /// <summary>The cable car's pylons: where, and along which line.</summary>
        public readonly List<(Vector2 p, Vector2 dir, string line)> pylons = new List<(Vector2, Vector2, string)>();
        /// <summary>late: added to the island after the wild ponds' places were chosen (they are not drawn towards it, so they stay where they are).</summary>
        public class Place { public string name, alias; public Vector2 at; public bool late; /* a road's name: on its sign, known to who is asked the way, not a place to search */ [JsonIgnore] public bool road; }
        /// <summary>The name plates at the mouths of the town's roads: where, which way they look, what they say (RoadSigns).</summary>
        public readonly List<(Vector2 p, float rot, string name)> signs = new List<(Vector2, float, string)>();
        /// <summary>A humpback bridge: half its length, how high its crest stands over its feet, and its curve between
        /// (the same one its model is made by: citythings.py).</summary>
        public const float ArchHalf = 7.6f, ArchRise = 1.72f;
        public static float ArchHeight(float x)
        {
            float s = ArchRise / 6.2f, d = ArchHalf - Mathf.Abs(x), e = d - 6f;
            return d <= 0 ? 0 : d < 1.2f ? s * d * d / 2.4f : d < 6f ? s * (d - 0.6f) : s * (5.4f + e - e * e / 3.2f);
        }
        /// <summary>A footbridge is laid this far into the ground, so its planks are level with the path: nothing to step over.</summary>
        public const float Sunk = 0.40f;
        public class Bridge { public Vector2 a, b; public float w = 1.9f, deck; public bool arch; }

        public readonly List<Building> buildings = new List<Building>();
        public readonly List<Prop> props = new List<Prop>();
        public readonly List<Strip> strips = new List<Strip>();
        public readonly List<PlanDoc.Rect4> cuts = new List<PlanDoc.Rect4>();
        public readonly List<Line> lines = new List<Line>();
        public readonly List<Place> places = new List<Place>();
        public readonly List<Bridge> bridges = new List<Bridge>();

        // ------------------------------------------------------------------ the shape of the land

        static float N(float x, float y) => Mathf.PerlinNoise(x + 500.3f, y + 300.7f);
        static float Seg(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); return (p - a - ab * t).magnitude; }

        /// <summary>Metres from the nearest natural shore: over 0 on land, under 0 in the water.</summary>
        public static float Shore(Vector2 p)
        {
            float dx = Mathf.Abs(p.x + 600) / 1050f, dy = Mathf.Abs(p.y - 1050) / 1500f;
            float r = Mathf.Pow(dx * dx * dx + dy * dy * dy, 1f / 3f);
            float gx = dx * dx / 1050f, gy = dy * dy / 1500f, g = r > 0.05f ? Mathf.Sqrt(gx * gx + gy * gy) / (r * r) : 0.001f;
            float main = (1 - r) / Mathf.Max(g, 1f / 1500f) + (N(p.x * 0.004f, p.y * 0.004f) - 0.5f) * 80f + (N(p.x * 0.015f, p.y * 0.015f) - 0.5f) * 16f;
            float lx = (p.x + 560 + (N(p.y * 0.0021f, 7f) - 0.5f) * 120f) / 165f, ly = (p.y - 1180) / 880f, lr = Mathf.Sqrt(lx * lx + ly * ly);
            float lagoon = (lr - 1) / Mathf.Max(1f / 880f, Mathf.Sqrt(lx * lx / (165f * 165f) + ly * ly / (880f * 880f)) / Mathf.Max(lr, 0.05f)) + (N(p.x * 0.011f, p.y * 0.011f + 40) - 0.5f) * 22f;
            float channel = Seg(p, new Vector2(-560, 360), new Vector2(-575, -900)) - 34f;
            return Mathf.Min(main, Mathf.Min(lagoon, channel));
        }

        static readonly (float x, float y, float h, float r)[] Hills = { (-1230, 2060, 84, 430), (-980, 2290, 40, 250), (-1460, 1830, 34, 240), (330, 420, 0, 10) };
        public static float Hill(Vector2 p)
        {
            float z = 0;
            foreach (var h in Hills) { float q = 1 - ((p.x - h.x) * (p.x - h.x) + (p.y - h.y) * (p.y - h.y)) / (h.r * h.r); if (q > 0) z = Mathf.Max(z, h.h * q * q) + Mathf.Min(z, h.h * q * q) * 0.35f; }
            return z;
        }
        static float Outside(PlanDoc.Rect4 r, Vector2 p) { float dx = Mathf.Max(Mathf.Max(r.x0 - p.x, 0), p.x - r.x1), dy = Mathf.Max(Mathf.Max(r.y0 - p.y, 0), p.y - r.y1); return Mathf.Sqrt(dx * dx + dy * dy); }      // (not Max(a, b, c): that makes an array every call)
        /// <summary>How wild the ground is (0 in the built quarters, 1 in the country round our street).</summary>
        public static float Country(Vector2 p) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(690, 600, p.y)) * Mathf.SmoothStep(0, 1, (Outside(Keep, p) - 5) / 60f) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-520, -420, p.x));

        /// <summary>The land before anything is built on it.</summary>
        public static float Wild(Vector2 p)
        {
            float s = Shore(p);
            if (s < 0) return Mathf.Max(Sea - 6.2f, Sea + s * 0.085f);
            float slope = Beach(p) > 0.5f ? 0.021f : 0.05f;
            float z = Mathf.Min(Street, Sea + s * slope);
            float inl = Mathf.SmoothStep(0, 1, (s - 25) / 130f);
            z += Hill(p) * inl;
            float c = Country(p) * Mathf.SmoothStep(0, 1, (s - 20) / 40f);
            if (c > 0) z = Mathf.Max(Street - 0.35f, z + c * ((N(p.x * 0.011f, p.y * 0.011f) - 0.35f) * 7f + (N(p.x * 0.04f, p.y * 0.04f) - 0.5f) * 1.4f));
            return z;
        }
        public static float Beach(Vector2 p) => p.x > -100 && p.y > 700 ? 1 : 0;

        // ------------------------------------------------------------------ putting things on it

        System.Random _rnd; readonly Dictionary<(int, int), List<Building>> _near = new Dictionary<(int, int), List<Building>>(); int _n;
        readonly List<(Vector2 a, Vector2 b, float w)> _free = new List<(Vector2, Vector2, float)>();      // kept clear: under the cable, the tram's way
        float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);
        int RI(int a, int b) => _rnd.Next(a, b + 1);
        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
        static float Ang(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        static bool Overlap(Building a, Building b)
        {
            foreach (var ax in new[] { a.Out, a.Side, b.Out, b.Side })
            {
                float ra = Mathf.Abs(Vector2.Dot(a.Out, ax)) * a.D / 2 + Mathf.Abs(Vector2.Dot(a.Side, ax)) * a.W / 2, rb = Mathf.Abs(Vector2.Dot(b.Out, ax)) * b.D / 2 + Mathf.Abs(Vector2.Dot(b.Side, ax)) * b.W / 2;
                if (Mathf.Abs(Vector2.Dot(b.Centre - a.Centre, ax)) > ra + rb - 0.25f) return false;
            }
            return true;
        }
        static (int, int) Cell(Vector2 p) => (Mathf.FloorToInt(p.x / 48f), Mathf.FloorToInt(p.y / 48f));

        /// <summary>Is there room for it? (Land, no canal, no other building, our own fields left alone.)</summary>
        public string Problem(Building b, Building not = null)
        {
            if (Abroad(b.Centre)) { foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) { string no = Wet(b.Centre + b.Side * (i * b.W / 2) + b.Out * (j * b.D / 2)); if (no != null) return no; } return Taken(b, not); }
            foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 })
            {
                var c = b.Centre + b.Side * (i * (b.W / 2 + 1f)) + b.Out * (j * (b.D / 2 + 1f));
                if (Shore(c) < 14) return "That's too near the water.";
                if (c.x > Keep.x0 && c.x < Keep.x1 && c.y > Keep.y0 && c.y < Keep.y1) return "That belongs to the street.";
                foreach (var q in cuts) if (c.x > q.x0 - 1 && c.x < q.x1 + 1 && c.y > q.y0 - 1 && c.y < q.y1 + 1) return "That's on a canal.";
            }
            foreach (var f in _free) for (int k = 0; k <= 4; k++) if (Seg(b.Centre + b.Side * ((k - 2) / 4f * b.W), f.a, f.b) < f.w + b.D / 2) return "Trams or cable cars pass there.";
            return Taken(b, not);
        }
        /// <summary>Not on the island: out on the big land.</summary>
        public static bool Abroad(Vector2 p) => Together.World.BigLand.There && (p.x < X0 || p.x > X1 || p.y < Y0 || p.y > Y1);
        static string Wet(Vector2 p)
        {
            float x = -p.x, z = -p.y; if (Together.World.TownLays.At(x, z) == null) return "Out here only the towns can be built in."; float y = Together.World.BigLand.At(x, z); var lake = Together.World.BigLand.LakeAt(x, z); if (y < Sea + 0.4f || lake != null && y < lake.y + 0.25f) return "That's too near the water."; return null;
        }
        string Taken(Building b, Building not)
        {
            var (cx, cy) = Cell(b.Centre);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_near.TryGetValue((cx + i, cy + j), out var l)) foreach (var o in l) if (o != not && o.id != b.id && Overlap(b, o)) return "Another building is there.";
            return null;
        }
        /// <summary>The building at a spot on the map.</summary>
        public Building At(Vector2 p, float m = 0) { var (cx, cy) = Cell(p); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_near.TryGetValue((cx + i, cy + j), out var l)) foreach (var b in l) if (b.Contains(p, m)) return b; return null; }
        public static bool OnWater(string kind) => kind.StartsWith("shore_boat_") && kind != "shore_boat_stocks" || kind.StartsWith("shore_sail_") || kind == "city_bridge_arch" || kind == "city_footbridge_span" || kind == "city_landing";
        public static bool Ours(Vector2 p, float m = 0) => p.x > Keep.x0 + m && p.x < Keep.x1 - m && p.y > Keep.y0 + m && p.y < Keep.y1 - m;
        /// <summary>The home street's own land, well away from the shore. Its lawns roll, and some of their hollows lie lower than the sea: they are dry all the same
        /// (the sea used to show through them as thin blue films on the grass).</summary>
        public static bool Inland(Vector2 p, float m = 0) => Ours(p, m) && Shore(p) > 40f;
        /// <summary>May a thing stand here? Null: yes; else why not.</summary>
        public string Problem(Prop q)
        {
            if (OnWater(q.kind)) return null; if (Abroad(q.P)) return Wet(q.P); if (Ours(q.P)) return "That belongs to the street: use its own things there.";
            if (Shore(q.P) < 0.5f) return "That's in the water."; foreach (var c in cuts) if (q.x > c.x0 && q.x < c.x1 && q.y > c.y0 && q.y < c.y1) return "That's in a canal.";
            var tram = lines.Find(l => l.kind == "tram"); if (tram != null) for (int i = 0; i < tram.pts.Count; i++) if (Seg(q.P, tram.pts[i], tram.pts[(i + 1) % tram.pts.Count]) < 1.9f) return "The tram runs there."; return null;
        }
        static Vector2 Way(Prop q) => Dir(q.rot);
        /// <summary>A piece of bridge put down by hand can be walked over; one taken away can't any more.</summary>
        public void Bridged(Prop q) { if (q.kind != "city_bridge_arch" && q.kind != "city_footbridge_span") return; bool a = q.kind == "city_bridge_arch"; var d = Way(q) * (a ? ArchHalf : 3); bridges.Add(new Bridge { a = q.P - d, b = q.P + d, w = a ? 2.6f : 1.9f, deck = q.up + (a ? ArchRise : 0.42f), arch = a }); }
        public void Unbridge(Prop q)
        {
            if (q.kind != "city_bridge_arch" && q.kind != "city_footbridge_span") return; float h = q.kind == "city_bridge_arch" ? ArchHalf : 3;
            for (int i = bridges.Count - 1; i >= 0; i--)
            {
                var r = bridges[i]; var d = (r.b - r.a).normalized; float len = (r.b - r.a).magnitude, t = Vector2.Dot(q.P - r.a, d); if (t < 0 || t > len || (r.a + d * t - q.P).magnitude > 0.6f || r.arch != (h > 5)) continue;
                bridges.RemoveAt(i); if (t - h > 1) bridges.Add(new Bridge { a = r.a, b = r.a + d * (t - h), w = r.w, deck = r.deck }); if (len - t - h > 1) bridges.Add(new Bridge { a = r.a + d * (t + h), b = r.b, w = r.w, deck = r.deck }); return;
            }
        }
        void Index(Building b) { var c = Cell(b.Centre); if (!_near.TryGetValue(c, out var l)) _near[c] = l = new List<Building>(); l.Add(b); }
        public void Reindex() { _near.Clear(); foreach (var b in buildings) Index(b); }

        Building Put(Style st, Vector2 centre, float ang, int w, int d, int floors, bool shop)
        {
            var b = new Building { id = "b" + _n++, style = st, x = centre.x, y = centre.y, ang = ang, w = w, d = d, floors = floors, wall = _rnd.Next(64), accent = _rnd.Next(64), seed = _rnd.Next(10000), shop = shop };
            if (Problem(b) != null) return null;
            buildings.Add(b); Index(b);
            return b;
        }

        /// <summary>Houses side by side along a line, their fronts on it, looking out.</summary>
        void Row(Vector2 a, Vector2 b, Vector2 outward, Style st, int d, int w0, int w1, int f0, int f1, float shops, float gap = 0, float skip = 0)
        {
            var dir = (b - a).normalized; float len = (b - a).magnitude, s = 0, ang = Ang(outward);
            while (true)
            {
                int w = RI(w0, w1); float left = len - s;
                if (left < w * 3) w = Mathf.FloorToInt(left / 3f);
                if (w < w0 && w < 2) break;
                if (left - w * 3 < w0 * 3 && left - w * 3 > 0 && Mathf.FloorToInt(left / 3f) <= w1 + 2) w = Mathf.FloorToInt(left / 3f);
                if (_rnd.NextDouble() >= skip) Put(st, a + dir * (s + w * 1.5f) - outward.normalized * (d * 1.5f), ang, w, d, RI(f0, f1), _rnd.NextDouble() < shops);
                s += w * 3 + gap;
            }
        }

        /// <summary>The canal quarter's church on its square: across the humpback bridge from the canal boat's stop, trees and lamps round it,
        /// a flower market before the door.</summary>
        void Kirk()
        {
            var c = new Vector2(-119.4f, 890); const float x0 = -136f, x1 = -94f, y0 = 867f, y1 = 913f; buildings.RemoveAll(b => b.x + b.D / 2 > x0 && b.x - b.D / 2 < x1 && b.y + b.W / 2 > y0 && b.y - b.W / 2 < y1 && b.style == Style.canal); Reindex();
            buildings.Add(new Building { id = "church", style = Style.church, x = c.x, y = c.y, ang = 0, w = 4, d = 10, floors = 4, seed = 41 }); Index(buildings[buildings.Count - 1]);
            strips.Add(new Strip { a = new Vector2(-99.5f, y0 + 1), b = new Vector2(-99.5f, y1 - 1), w = 11, cover = Cover.Flag }); foreach (float y in new[] { 880.2f, 899.8f }) strips.Add(new Strip { a = new Vector2(-104, y), b = new Vector2(-135.6f, y), w = 2.4f, cover = Cover.Flag }); strips.Add(new Strip { a = new Vector2(-135.6f, 880.2f), b = new Vector2(-135.6f, 899.8f), w = 2.2f, cover = Cover.Flag });
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++) { Add(i % 2 == 0 ? "street_tree_maple" : "street_tree_cherry", new Vector2(-109 - i * 7.5f, 890 + s * 17.5f), i * 80); if (i < 3) Add("city_bench_prom", new Vector2(-112.7f - i * 7.5f, 890 + s * 12.4f), s * 90); if (i < 3) Add("street_flowerbed", new Vector2(-112.7f - i * 7.5f, 890 + s * 15.6f), 90); }
                Add("city_lamp_old", new Vector2(-105.2f, 890 + s * 8.4f), 0); Add("city_lamp_old", new Vector2(-122, 890 + s * 12.2f), s * 90); for (int i = 0; i < 3; i++) Add("city_stall", new Vector2(-98.2f, 890 + s * (8.5f + i * 5f)), 0); Add("city_planter", new Vector2(-103.4f, 890 + s * 5.2f), 0); Add("city_cafe_set", new Vector2(-103, 890 + s * 18.5f), 20);
            }
            places.Add(new Place { name = "the church", alias = "canal church clock tower bells flower market square", at = new Vector2(-96.5f, 890) });
        }
        /// <summary>No canal house has the gable or the colour of the one beside it.</summary>
        void Unlike()
        {
            var left = new Dictionary<Building, Building>(); foreach (var b in buildings) if (b.style == Style.canal) { var q = At(b.Centre - b.Side * (b.W / 2 + 0.5f)); if (q != null && q != b && q.style == Style.canal && Mathf.Abs(Mathf.DeltaAngle(q.ang, b.ang)) < 1) left[b] = q; }
            var right = new Dictionary<Building, Building>(); foreach (var k in left) right[k.Value] = k.Key; bool Alike(Building a, Building b) { if (a == null || b == null) return false; var x = CanalHouse.Fronts(a); var y = CanalHouse.Fronts(b); return x[x.Count - 1].gable == y[0].gable || x[x.Count - 1].tint == y[0].tint; }
            for (int pass = 0; pass < 3; pass++) foreach (var b in buildings) if (b.style == Style.canal) { left.TryGetValue(b, out var l); right.TryGetValue(b, out var r); for (int i = 0; i < 40 && (Alike(b, l) || Alike(r, b)); i++) { b.seed = (b.seed + 613) % 10000; b.wall = (b.wall + 5) % 64; } }
        }

        void Path(Cover c, float w, params Vector2[] p) { for (int i = 1; i < p.Length; i++) strips.Add(new Strip { a = p[i - 1], b = p[i], w = w, cover = c }); }
        bool Dry(Vector2 p, float m = 6) { if (Shore(p) < m) return false; foreach (var q in cuts) if (p.x > q.x0 - 0.8f && p.x < q.x1 + 0.8f && p.y > q.y0 - 0.8f && p.y < q.y1 + 0.8f) return false; return true; }
        Prop Add(string kind, Vector2 p, float rot = 0, float up = 0, bool afloat = false)
        {
            if (!afloat) { if (!Dry(p, 3)) return null; if (p.x > Keep.x0 && p.x < Keep.x1 && p.y > Keep.y0 && p.y < Keep.y1) return null; var (cx, cy) = Cell(p); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_near.TryGetValue((cx + i, cy + j), out var l)) foreach (var o in l) if (o.Contains(p, 0.5f)) return null; }
            var q = new Prop { id = "p" + props.Count, kind = kind, x = p.x, y = p.y, rot = rot, up = up, afloat = afloat }; props.Add(q); return q;
        }
        static string Tree(System.Random r, params string[] k) => k[r.Next(k.Length)];

        // a footbridge of six metre spans, from bank to bank
        void Span(Vector2 a, Vector2 b, string name, params float[] gates)
        {
            int n = Mathf.CeilToInt((b - a).magnitude / 6f); var d = (b - a).normalized; float deck = Street + 0.42f - Sunk;
            // (a humpback arch where boats go under; the first length starts as far back on the land as puts it over them)
            float at = gates.Length > 0 ? -Mathf.Repeat(6 - Mathf.Repeat(gates[0] - ArchHalf, 6), 6) : 0, all = (b - a).magnitude; var arches = new List<float>();
            void Flat(float to) { if (to - at < 1) return; float from = at; for (; at < to - 1; at += 6) props.Add(new Prop { id = "p" + props.Count, kind = "city_footbridge_span", x = a.x + d.x * (at + 3), y = a.y + d.y * (at + 3), rot = Ang(d), up = Street - Sunk, afloat = true }); bridges.Add(new Bridge { a = a + d * from, b = a + d * at, deck = deck }); }
            foreach (float g in gates) { Flat(g - ArchHalf); var c = a + d * (at + ArchHalf); arches.Add(at + ArchHalf); props.Add(new Prop { id = "p" + props.Count, kind = "city_bridge_arch", x = c.x, y = c.y, rot = Ang(d), up = deck, afloat = true }); bridges.Add(new Bridge { a = c - d * ArchHalf, b = c + d * ArchHalf, w = 2.6f, deck = deck + ArchRise, arch = true }); at += 2 * ArchHalf; }
            Flat(all); foreach (float e in new[] { -3.5f, all + 3.5f }) level.Add((a + d * e, 5.5f));
            for (float s = 0; s <= at; s += 36) if (!arches.Exists(g => Mathf.Abs(g - s) < ArchHalf + 1)) props.Add(new Prop { id = "p" + props.Count, kind = "city_lamp_prom", x = a.x + d.x * s - d.y * 0.82f, y = a.y + d.y * s + d.x * 0.82f, rot = Ang(d), up = deck - 0.02f, afloat = true });
            places.Add(new Place { name = name, alias = "bridge footbridge", at = a + d * 2 });
        }

        public static TownPlan Make()
        {
            var t = new TownPlan { _rnd = new System.Random(20261216) };
            if (GrownText != null) { t._grow = true; t.Ways(); t.GrownTown(); t.buildings.AddRange(Together.World.TownLays.Houses()); t.props.AddRange(Together.World.TownLays.Props()); t.Reindex(); return t; }
            t.Ways(); t.Centre(); t.Harbour(); t.Canals(); t.OldTown(); t.Coast(); t.CountrySide(); t.Dress(); t.Unlike(); t.buildings.AddRange(Together.World.TownLays.Houses()); t.props.AddRange(Together.World.TownLays.Props()); t.Reindex();
            return t;
        }

        // ------------------------------------------------------------------ what goes round: trams, cable cars, boats

        void Ways()
        {
            var tram = new Line { id = "tram", kind = "tram", name = "the tram", loop = true };
            Rounded(tram.pts, 24, new Vector2(-1160, 1600), new Vector2(-860, 1600), new Vector2(-860, 560), new Vector2(-1160, 560));
            if (!_grow) lines.Add(tram);      // (the town that grew has no tram: trains go round the island's edge)
            foreach (var (n, p) in new[] { ("Old Town Foot", new Vector2(-1010, 1600)), ("Market Street", new Vector2(-860, 1320)), ("Lagoon Side", new Vector2(-860, 960)), ("Harbor Gate", new Vector2(-1010, 560)), ("West Gardens", new Vector2(-1160, 840)), ("Towers", new Vector2(-1160, 1220)) }) tram.stops.Add((n, Along(tram, p)));
            var cable = new Line { id = "cable", kind = "cable", name = "the cable car" };
            cable.pts.AddRange(new[] { new Vector2(-1010, 1735), new Vector2(-1230, 2060) });
            lines.Add(cable);
            var cable2 = new Line { id = "cable2", kind = "cable", name = "the lagoon cable car" }; cable2.pts.AddRange(new[] { new Vector2(-1208, 2084), new Vector2(-250, 1960) });
            foreach (var l in new[] { cable, cable2 })
            {
                Vector2 a = l.pts[0], b = l.pts[1], d = (b - a).normalized; float len = (b - a).magnitude; _free.Add((a, b, 6f));
                foreach (var e in new[] { a, b }) flats.Add((e, 12f, Mathf.Max(Street, Wild(e))));
                // the first pylon a little way out, then one every seventy metres or so; none in deep water
                float s = 26; while (s < len - 24) { var p = a + d * s; if (Shore(p) > 4) pylons.Add((p, d, l.id)); s += len - 26 - s < 40 ? 1e6f : Mathf.Min(70, len - 26 - s); }
            }
            if (!_grow) for (int i = 0; i < tram.pts.Count; i++) _free.Add((tram.pts[i], tram.pts[(i + 1) % tram.pts.Count], 5f));
            // the canals: 8 m wide, on the 4 m grid (the town that grew has none: water meadows lie there)
            if (!_grow) for (int k = 0; k <= 6; k++) cuts.Add(new PlanDoc.Rect4(-304 + 72 * k, 744, -296 + 72 * k, 1328));
            if (!_grow) foreach (float y in new[] { 748f, 1036f, 1324f }) cuts.Add(new PlanDoc.Rect4(y == 1036f ? -420 : -304, y - 4, 136, y + 4));
            if (!_grow) cuts.Add(new PlanDoc.Rect4(-420, 744, -296, 752));
            var boat = new Line { id = "boat", kind = "boat", name = "the canal boat", loop = true };
            Rounded(boat.pts, 4, new Vector2(-300, 748), new Vector2(60, 748), new Vector2(60, 1324), new Vector2(-300, 1324));
            foreach (var (n, p) in new[] { ("Lily Quay", new Vector2(-300, 956)), ("South Lock", new Vector2(-120, 748)), ("Baker's Bend", new Vector2(60, 1115)), ("North Lock", new Vector2(-120, 1324)) }) { float s = Along(boat, p); boat.stops.Add((n, s)); At(boat, s, out var d); boat.quays.Add((new Vector2(-d.y, d.x), 2.58f, 15f)); }
            if (!_grow) lines.Add(boat);
            // the harbour's basins, open to the channel
            cuts.Add(new PlanDoc.Rect4(-880, 100, -584, 180)); cuts.Add(new PlanDoc.Rect4(-880, 320, -584, 400));
            var ferry = new Line { id = "ferry", kind = "boat", name = "the lagoon boat", loop = true };
            // up the beach's side and down the town's, straight through the arches in the two long footbridges
            bool Open(float y) { for (float x = -660; x <= -456; x += 12) if (Shore(new Vector2(x, y)) > -9) return false; return true; }
            float y0 = 440, y1 = 1960; while (y0 < 640 && !Open(y0)) y0 += 4; while (y1 > 1500 && !Open(y1)) y1 -= 4;
            Rounded(ferry.pts, 34, new Vector2(FerryW, y0), new Vector2(FerryE, y0), new Vector2(FerryE, y1), new Vector2(FerryW, y1));
            Pier(ferry, "Beach Landing", FerryE, Mathf.Min(1720, y1 - 90), 1); Pier(ferry, "Old Town Landing", FerryW, 1500, -1); Pier(ferry, "Harbor Landing", FerryW, Mathf.Max(800, y0 + 90), -1); Pier(ferry, "Long Bridge Landing", FerryE, 1090, 1);
            ferry.stops.Sort((a, b) => a.s.CompareTo(b.s)); ferry.quays.Clear(); foreach (var (n, _) in ferry.stops) ferry.quays.Add(_pier[n]);
            lines.Add(ferry); lines.Add(cable2);
        }

        public const float FerryW = -647, FerryE = -469;
        readonly Dictionary<string, (Vector2 side, float off, float len)> _pier = new Dictionary<string, (Vector2, float, float)>();
        // a wooden pier out from the shore to where a boat floats, with a landing at its end
        void Pier(Line l, string name, float x, float y, int side)
        {
            float k = 0; while (k < 150 && Wild(new Vector2(x + side * k, y)) < Street - 0.1f) k += 0.5f;
            int n = 1; float At(int m) => k + 1 - m * 6 - 1.42f;
            while (n < 8 && (Wild(new Vector2(x + side * (At(n) - 2.9f), y)) > Sea - 0.75f || Wild(new Vector2(x + side * (At(n) - 1.4f), y)) > Sea - 0.75f)) n++;
            float c = Mathf.Max(3f, At(n)), up = Street - 0.4f;
            props.Add(new Prop { id = "p" + props.Count, kind = "city_landing", x = x + side * c, y = y, rot = side > 0 ? 180 : 0, up = up, afloat = true });
            for (int i = 0; i < n; i++) props.Add(new Prop { id = "p" + props.Count, kind = "city_footbridge_span", x = x + side * (c + 1.42f + 3 + i * 6), y = y, rot = 0, up = up, afloat = true });
            bridges.Add(new Bridge { a = new Vector2(x + side * (c - 1.3f), y), b = new Vector2(x + side * (c + 1.42f + n * 6), y), deck = Street });
            places.Add(new Place { name = name, alias = "ferry lagoon boat landing pier", at = new Vector2(x + side * (c + 1.42f + n * 6 + 1.5f), y) });
            l.stops.Add((name, Along(l, new Vector2(x, y)))); float off = c - 1.5f - 1.26f - 0.12f; _pier[name] = (new Vector2(side, 0), off, Mathf.Max(26, off * 2.4f));
        }

        static void Rounded(List<Vector2> into, float r, params Vector2[] c)
        {
            for (int i = 0; i < c.Length; i++)
            {
                Vector2 a = c[(i + c.Length - 1) % c.Length], b = c[i], d = c[(i + 1) % c.Length], u = (a - b).normalized, v = (d - b).normalized;
                for (int k = 0; k <= 6; k++) { float t = k / 6f; into.Add(Vector2.Lerp(Vector2.Lerp(b + u * r, b, t), Vector2.Lerp(b, b + v * r, t), t)); }
            }
        }
        public static float Along(Line l, Vector2 p)
        {
            float best = 1e9f, at = 0, s = 0; int n = l.loop ? l.pts.Count : l.pts.Count - 1;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = l.pts[i], b = l.pts[(i + 1) % l.pts.Count], ab = b - a; float len = ab.magnitude, t = len < 1e-4f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / (len * len)), d = (a + ab * t - p).magnitude;
                if (d < best) { best = d; at = s + t * len; } s += len;
            }
            return at;
        }

        // ------------------------------------------------------------------ the quarters

        void Centre()
        {
            bool Tram(float x, float y, bool ns) => ns ? (x == -1160 || x == -860) && y > 540 && y < 1620 : (y == 1600 || y == 560) && x > -1180 && x < -840;
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 14; j++)
                {
                    float x0 = -1560 + i * 100, x1 = x0 + 100, y0 = 560 + j * 80, y1 = y0 + 80; var c = new Vector2(x0 + 50, y0 + 40);
                    if (Shore(c) < 40) continue;
                    if (Hill(c) > 9) continue;
                    Path(Cover.Flag, 15, new Vector2(x0, y0), new Vector2(x1, y0)); Path(Cover.Flag, 15, new Vector2(x0, y0), new Vector2(x0, y1)); Path(Cover.Flag, 15, new Vector2(x1, y0), new Vector2(x1, y1)); Path(Cover.Flag, 15, new Vector2(x0, y1), new Vector2(x1, y1));
                    float l = x0 + (Tram(x0, c.y, true) ? 13 : 8), r = x1 - (Tram(x1, c.y, true) ? 13 : 8), b = y0 + (Tram(c.x, y0, false) ? 13 : 8), t = y1 - (Tram(c.x, y1, false) ? 13 : 8);
                    float core = (c - new Vector2(-1110, 1240)).magnitude;
                    if (i == 4 && j == 8) { Square(c, r - l, t - b, "city_fountain", "Fountain Square"); continue; }
                    if ((i * 7 + j * 5) % 13 == 0) { Garden(l, b, r, t); continue; }
                    if (core < 330)
                    {
                        // towers with a paved court between them
                        strips.Add(new Strip { a = new Vector2(l, c.y), b = new Vector2(r, c.y), w = t - b, cover = Cover.Flag });
                        int hi = Mathf.RoundToInt(Mathf.Lerp(26, 11, core / 330f));
                        Put(Style.tall, new Vector2(l + 12, t - 10.5f), 90, 8, 7, RI(hi - 5, hi + 2), true);
                        Put(Style.tall, new Vector2(r - 10.5f, t - 12), 0, 7, 7, RI(hi - 8, hi), _rnd.Next(2) == 0);
                        Put(Style.tall, new Vector2(r - 12, b + 9), -90, 8, 6, RI(hi - 7, hi + 1), true);
                        Put(Style.tall, new Vector2(l + 9, b + 12), 180, 7, 6, RI(hi - 9, hi - 2), _rnd.Next(2) == 0);
                        for (int k = 0; k < 4; k++) Add("city_planter", c + new Vector2(k * 5 - 7.5f, 0)); Add("city_bench_prom", c + new Vector2(0, 2.4f), 90); Add("city_bench_prom", c + new Vector2(0, -2.4f), -90);
                        continue;
                    }
                    var st = (i + j * 3) % 5 == 0 ? Style.deco : Style.tall; int f0 = core < 480 ? 5 : 3, f1 = core < 480 ? 9 : 6;
                    Row(new Vector2(l, t), new Vector2(r, t), Vector2.up, st, 4, 4, 7, f0, f1, 0.6f); Row(new Vector2(r, b), new Vector2(l, b), Vector2.down, st, 4, 4, 7, f0, f1, 0.6f);
                    Row(new Vector2(r, t - 12), new Vector2(r, b + 12), Vector2.right, st, 4, 3, 6, f0, f1, 0.4f); Row(new Vector2(l, b + 12), new Vector2(l, t - 12), Vector2.left, st, 4, 3, 6, f0, f1, 0.4f);
                    Add(Tree(_rnd, "street_tree_maple", "city_pine"), c, R(0, 360));
                }
            var tram = lines[0];
            for (int k = 0; k < tram.pts.Count; k++) { Vector2 a = tram.pts[k], b = tram.pts[(k + 1) % tram.pts.Count]; Path(Cover.Flag, 25, a, b); }
            for (int k = 0; k < tram.pts.Count; k++) { Vector2 a = tram.pts[k], b = tram.pts[(k + 1) % tram.pts.Count]; Path(Cover.Grass, 6.4f, a, b); }
            places.Add(new Place { name = "the towers", alias = "city center downtown middle of town", at = new Vector2(-1060, 1200) });
        }

        void Square(Vector2 c, float w, float h, string middle, string name)
        {
            strips.Add(new Strip { a = c - new Vector2(w / 2, 0), b = c + new Vector2(w / 2, 0), w = h, cover = Cover.Flag });
            Add(middle, c);
            for (int k = 0; k < 8; k++) { var d = Dir(k * 45 + 22.5f); Add("city_bench_prom", c + d * 9, k * 45 + 22.5f + 180); Add("street_tree_cherry", c + new Vector2(d.x * w * 0.4f, d.y * h * 0.4f), k * 40); }
            for (int k = 0; k < 4; k++) { var d = Dir(k * 90 + 45); Add("city_stall", c + new Vector2(d.x * w * 0.3f, d.y * h * 0.3f), k * 90 + 45); Add("city_lamp_prom", c + d * 12, k * 90); }
            places.Add(new Place { name = name, alias = "square fountain market", at = c + new Vector2(0, 5) });
        }
        void Garden(float l, float b, float r, float t)
        {
            var c = new Vector2((l + r) / 2, (b + t) / 2);
            Path(Cover.Sand, 3, new Vector2(l, b), new Vector2(r, t)); Path(Cover.Sand, 3, new Vector2(l, t), new Vector2(r, b));
            for (int k = 0; k < 14; k++) { var p = new Vector2(R(l + 4, r - 4), R(b + 4, t - 4)); if (Mathf.Min(Seg(p, new Vector2(l, b), new Vector2(r, t)), Seg(p, new Vector2(l, t), new Vector2(r, b))) > 3.4f) Add(Tree(_rnd, "street_tree_maple", "street_tree_birch", "street_tree_cherry", "city_pine", "street_bush_hydrangea"), p, R(0, 360)); }
            Add("city_statue", c, -90); for (int k = 0; k < 4; k++) Add("city_bench_prom", c + Dir(k * 90) * 5, k * 90 + 180);
        }

        void Harbour()
        {
            for (float y = -300; y < 540; y += 110) if (Shore(new Vector2(-1000, y)) > 20) Path(Cover.Cobble, 11, new Vector2(-1420, y), new Vector2(-600, y));
            for (float x = -1400; x <= -640; x += 120) Path(Cover.Cobble, 11, new Vector2(x, -330), new Vector2(x, 552));
            foreach (float y in new[] { 92f, 188f, 312f, 408f }) Path(Cover.Cobble, 16, new Vector2(-890, y), new Vector2(-590, y));
            Path(Cover.Cobble, 14, new Vector2(-887, 92), new Vector2(-887, 408));
            foreach (var (y, o) in new[] { (84f, -1f), (196f, 1f), (304f, -1f), (416f, 1f) })
            {
                var n = new Vector2(0, -o); float front = y;      // along the quays, looking at the water
                Row(o < 0 ? new Vector2(-870, front) : new Vector2(-620, front), o < 0 ? new Vector2(-620, front) : new Vector2(-870, front), n, Style.port, 5, 5, 8, 2, 4, 0.5f, 4);
                for (float x = -860; x < -620; x += 14) Add("city_bollard", new Vector2(x, y + (o < 0 ? 14.6f : -14.6f)));
                for (float x = -840; x < -640; x += 75) { Add("city_crane", new Vector2(x, y + (o < 0 ? 10 : -10)), o < 0 ? 90 : -90); Add("city_crates", new Vector2(x + 9, y + (o < 0 ? 4 : -4)), R(-20, 20)); Add("city_crates", new Vector2(x - 8, y + (o < 0 ? 3.4f : -3.4f)), R(-20, 110)); }
            }
            for (float x = -1400; x < -900; x += 120)
                for (float y = -300; y < 520; y += 110)
                {
                    float l = x + 7, r = x + 113, b = y + 7, t = y + 103;
                    Row(new Vector2(l, t), new Vector2(r, t), Vector2.up, Style.port, 5, 4, 8, 2, 3, 0.4f, 2, 0.08f); Row(new Vector2(r, b), new Vector2(l, b), Vector2.down, Style.port, 5, 4, 8, 1, 3, 0.4f, 2, 0.08f);
                    for (int k = 0; k < 4; k++) Add(k < 3 ? "city_crates" : "city_pine", new Vector2(R(l + 20, r - 20), R(b + 30, t - 30)), R(0, 360));
                }
            places.Add(new Place { name = "the harbor", alias = "port docks quay warehouses cranes", at = new Vector2(-884, 250) });
            var lh = new Vector2(-1120, -340); for (int k = 0; k < 60 && Shore(lh) > 26; k++) lh.y -= 6;
            Add("city_lighthouse", lh, -90); Path(Cover.Sand, 3, lh + Vector2.up * 5, new Vector2(-1120, -260));
            places.Add(new Place { name = "the lighthouse", alias = "lighthouse", at = lh + new Vector2(0, 7) });
            for (int k = 0; k < 5; k++) props.Add(new Prop { id = "p" + props.Count, kind = "city_landing", x = -850 + k * 55, y = k % 2 == 0 ? 178.4f : 321.6f, rot = k % 2 == 0 ? -90 : 90, up = Street - 0.42f, afloat = true });
        }

        void Canals()
        {
            float[] ew = { 748, 1036, 1324 };
            for (int k = 0; k <= 6; k++)
            {
                float x = -300 + 72 * k;
                foreach (int s in new[] { -1, 1 })
                {
                    Path(Cover.Cobble, 6.5f, new Vector2(x + s * 7.2f, 738), new Vector2(x + s * 7.2f, 1334));
                    for (int q = 0; q < 2; q++)
                    {
                        float a = ew[q] + 24, b = ew[q + 1] - 24, f = x + s * 10.6f; var o = new Vector2(-s, 0);
                        if (s > 0) Row(new Vector2(f, b), new Vector2(f, a), o, Style.canal, 3, 2, 3, 3, 4, 0.22f, 0, 0.03f); else Row(new Vector2(f, a), new Vector2(f, b), o, Style.canal, 3, 2, 3, 3, 4, 0.22f, 0, 0.03f);
                        for (float y = a + 8; y < b; y += 24) { Add(Tree(_rnd, "street_tree_birch", "street_tree_cherry", "street_tree_maple"), new Vector2(x + s * 5.4f, y), R(0, 360)); Add("city_lamp_old", new Vector2(x + s * 5.1f, y + 12), s > 0 ? 180 : 0); if (_rnd.Next(3) == 0) Add("city_bench_prom", new Vector2(x + s * 6.2f, y + 6), s > 0 ? 180 : 0); if (_rnd.Next(3) == 0) Add("city_planter", new Vector2(x + s * 9.6f, y + 3), 0); }
                    }
                }
                foreach (float y in new[] { 762f, 890f, 1022f, 1050f, 1180f, 1310f }) Arch(new Vector2(x, y), 0);
            }
            foreach (float y in ew)
                foreach (int s in new[] { -1, 1 })
                {
                    Path(Cover.Cobble, 6.5f, new Vector2(y == 1324f ? -310 : -400, y + s * 7.2f), new Vector2(142, y + s * 7.2f));
                    for (int k = 0; k < 6; k++) { float a = -300 + 72 * k + 24, b = a + 24, f = y + s * 10.6f; var o = new Vector2(0, -s); if (s > 0) Row(new Vector2(a, f), new Vector2(b, f), o, Style.canal, 3, 2, 4, 3, 5, 0.6f); else Row(new Vector2(b, f), new Vector2(a, f), o, Style.canal, 3, 2, 4, 3, 5, 0.6f); }
                    if (s > 0) for (int k = 0; k <= 6; k++) foreach (int q in new[] { -1, 1 }) if (k * q != 6) Arch(new Vector2(-300 + 72 * k + q * 12f, y), 90);
                }
            places.Add(new Place { name = "the canals", alias = "canal quarter canals", at = new Vector2(-84 + 7, 890) });
            foreach (var l in lines) if (l.id == "boat") foreach (var (n, s) in l.stops) { var p = At(l, s, out var d); var side = new Vector2(d.y, -d.x); if (!Dry(p + side * 7, 1)) side = -side; places.Add(new Place { name = n, alias = "boat stop landing", at = p + side * 6 }); }
            // rowing boats to take
            foreach (var p in new[] { new Vector2(-230.5f, 830), new Vector2(-84 + 2.4f, 960), new Vector2(57.6f, 860), new Vector2(-12 - 2.4f, 1120), new Vector2(-156 + 2.4f, 1260), new Vector2(-400, 1036) }) rowboats.Add((p, 90));
        }
        public readonly List<(Vector2 p, float rot)> rowboats = new List<(Vector2, float)>();

        void Arch(Vector2 c, float rot)
        {
            foreach (var b in bridges) if (b.arch && ((b.a + b.b) / 2 - c).magnitude < 3) return;
            var d = Dir(rot); props.Add(new Prop { id = "p" + props.Count, kind = "city_bridge_arch", x = c.x, y = c.y, rot = rot, up = Street, afloat = true });
            bridges.Add(new Bridge { a = c - d * ArchHalf, b = c + d * ArchHalf, w = 2.6f, deck = Street + ArchRise, arch = true });
        }

        public static Vector2 At(Line l, float s, out Vector2 dir)
        {
            int n = l.loop ? l.pts.Count : l.pts.Count - 1; float total = 0; for (int i = 0; i < n; i++) total += (l.pts[(i + 1) % l.pts.Count] - l.pts[i]).magnitude;
            s = l.loop ? Mathf.Repeat(s, total) : Mathf.Clamp(s, 0, total - 1e-3f);
            for (int i = 0; i < n; i++) { Vector2 a = l.pts[i], b = l.pts[(i + 1) % l.pts.Count]; float len = (b - a).magnitude; if (s <= len && len > 1e-5f) { dir = (b - a) / len; return a + dir * s; } s -= len; }
            dir = Vector2.right; return l.pts[0];
        }

        // nothing in the way of what goes round
        void Clear()
        {
            foreach (var f in flats) { buildings.RemoveAll(b => (b.Centre - f.p).magnitude < b.Reach + 19); props.RemoveAll(p => !p.afloat && (p.P - f.p).magnitude < 10.5f); strips.Add(new Strip { a = f.p, b = f.p + Vector2.right * 0.1f, w = 22, cover = Cover.Cobble }); }
            foreach (var (p, d, _) in pylons) { buildings.RemoveAll(b => (b.Centre - p).magnitude < b.Reach + 3.5f); props.RemoveAll(q => !q.afloat && (q.P - p).magnitude < 3.6f); }
            bool Tall(string k) => k.Contains("tree") || k.Contains("palm") || k == "city_pine" || k == "city_cypress" || k.Contains("lamp") || k == "city_statue";
            foreach (var l in lines) if (l.kind == "cable") props.RemoveAll(q => !q.afloat && Tall(q.kind) && Seg(q.P, l.pts[0], l.pts[1]) < 5.5f);
            var tram = lines.Find(l => l.kind == "tram"); if (tram != null) for (int i = 0; i < tram.pts.Count; i++) { Vector2 a = tram.pts[i], b = tram.pts[(i + 1) % tram.pts.Count]; props.RemoveAll(q => !q.afloat && Seg(q.P, a, b) < (q.kind.Contains("tree") ? 3.4f : 2.4f)); }
            // nothing stands on a bridge, or in the way onto one
            foreach (var b in bridges) if (b.arch) { var d = (b.b - b.a).normalized; float l = (b.b - b.a).magnitude; props.RemoveAll(q => { if (q.afloat || q.kind == "city_bridge_arch") return false; float t = Vector2.Dot(q.P - b.a, d); return t > -1.6f && t < l + 1.6f && Mathf.Abs(Vector2.Dot(q.P - b.a, new Vector2(-d.y, d.x))) < 2.3f; }); }
            SkateParks();
            Reindex(); Name();
        }
        // every building and thing is called after where it stands, so changes saved by name still fit after the plan grows
        void Name()
        {
            var had = new HashSet<string>(); string Of(char c, float x, float y) { string s = c + Mathf.RoundToInt(x * 2) .ToString() + "." + Mathf.RoundToInt(y * 2); while (!had.Add(s)) s += "+"; return s; }
            foreach (var b in buildings) b.id = Of('b', b.x, b.y); foreach (var q in props) q.id = Of('p', q.x, q.y);
        }

        void OldTown()
        {
            var top = new Vector2(-1230, 2060);
            foreach (var (c, r0, r1) in new[] { (top, 44f, 400f), (new Vector2(-980, 2290), 34f, 190f) })
            {
                for (float r = r0; r < r1; r += 31)
                {
                    int n = Mathf.Max(12, Mathf.RoundToInt(r * 2 * Mathf.PI / 10f)); Vector2? was = null;
                    for (int k = 0; k <= n; k++)      // the lane goes round the hill
                    {
                        var p = c + Dir(k * 360f / n) * (r + 3.2f); bool ok = Dry(p, 20) && (c == top || (p - top).magnitude > 300) && !Grid(p);
                        if (ok && was.HasValue) Path(Cover.Cobble, 5.6f, was.Value, p);
                        was = ok ? p : (Vector2?)null;
                    }
                    float a = 4;
                    while (a < 356)
                    {
                        int w = RI(2, 4); float da = w * 3 / r * Mathf.Rad2Deg; float mid = a + da / 2;
                        bool lane = Mathf.Abs(Mathf.DeltaAngle(mid, Mathf.Round(mid / 45) * 45)) < da / 2 + 2.6f / r * Mathf.Rad2Deg;      // (the steep lanes straight up the hill)
                        var p = c + Dir(mid) * (r - 4.6f);
                        if (!lane && !Grid(p) && Shore(p) > 24 && (c == top || (p - top).magnitude > 300)) Put(Style.old, p, mid, w, 3, RI(2, 4), _rnd.Next(5) == 0);
                        a += da + 0.25f + (_rnd.Next(6) == 0 ? 3 / r * Mathf.Rad2Deg : 0);
                    }
                }
                for (int k = 0; k < 8; k++) { var d = Dir(k * 45); Vector2? was = null; for (float r = 8; r < r1; r += 8) { var p = c + d * r; bool ok = Dry(p, 18) && !Grid(p) && (c == top || (p - top).magnitude > 300); if (ok && was.HasValue) Path(Cover.Cobble, 4, was.Value, p); was = ok ? p : (Vector2?)null; } }
                for (float r = r0; r < r1; r += 31) for (int k = 0; k < Mathf.RoundToInt(r / 5); k++) { float g = k * 360f / Mathf.RoundToInt(r / 5) + 3; Add(k % 4 == 0 ? "city_lamp_old" : k % 4 == 2 ? "city_planter" : "city_cypress", c + Dir(g) * (r + 6.2f), g + (k % 4 == 0 ? 180 : 0)); }
            }
            strips.Add(new Strip { a = top, b = top + Vector2.right * 0.1f, w = 60, cover = Cover.Cobble });
            Add("city_statue", top + new Vector2(0, 12), -90); for (int k = 0; k < 6; k++) { Add("city_bench_prom", top + Dir(k * 60 + 30) * 19, k * 60 + 30); Add("city_lamp_old", top + Dir(k * 60) * 22, k * 60 + 180); Add("city_cafe_set", top + Dir(k * 60 + 15) * 15, k * 25); }
            places.Add(new Place { name = "the old town", alias = "hilltop old town hill square", at = top + new Vector2(8, -6) });
        }
        static bool Grid(Vector2 p) => p.y < 1690 && Hill(p) < 9.5f && p.x > -1570 && p.x < -750;      // (the centre's streets)

        void Coast()
        {
            // the promenade follows the shore up the east side; hotels behind it, streets behind those
            Vector2? was = null; var line = new List<Vector2>();
            for (float y = 1400; y <= 2420; y += 20) { float x = 560; while (x > -500 && Shore(new Vector2(x, y)) < 52) x -= 2; line.Add(new Vector2(x, y)); }
            for (int pass = 0; pass < 3; pass++) for (int i = 1; i + 1 < line.Count; i++) line[i] = new Vector2((line[i - 1].x + line[i].x * 2 + line[i + 1].x) / 4, line[i].y);
            float run = 0;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i], b = line[i + 1], d = (b - a).normalized, o = new Vector2(d.y, -d.x);
                Path(Cover.Flag, 11, a, b); run += 20;
                Add("city_palm_a", a + o * 4.4f, R(0, 360)); Add(i % 2 == 0 ? "city_palm_b" : "city_palm_a", (a + b) / 2 - o * 4.6f, R(0, 360)); Add("city_lamp_prom", (a + b) / 2 + o * 4.2f, Ang(d)); if (i % 2 == 0) Add("city_bench_prom", a + d * 5 + o * 3.4f, Ang(o));
                if (i % 5 == 2) Add("city_kiosk", a - o * 3f + d * 5, Ang(o)); if (i % 6 == 3) Add("city_lifeguard", a + o * 26, Ang(o));
                for (int k = 0; k < 3; k++) Add("city_parasol_beach", a + d * R(0, 18) + o * R(12, 30), R(0, 360));
                if (i % 3 == 0 && i + 3 < line.Count) { var e = line[i + 3]; var dd = (e - a).normalized; var oo = new Vector2(dd.y, -dd.x); Row(e - oo * 9 - dd * 2, a - oo * 9 + dd * 2, oo, Style.deco, 5, 7, 10, 4, 9, 0.7f, 6); Path(Cover.Flag, 9, a - oo * 32, e - oo * 32); Row(a - oo * 38 + dd * 2, e - oo * 38 - dd * 2, -oo, Style.deco, 0 + 4, 4, 7, 2, 5, 0.3f, 5); Row(e - oo * 64 - dd * 2, a - oo * 64 + dd * 2, oo, Style.deco, 4, 4, 6, 2, 4, 0.3f, 5); Path(Cover.Flag, 9, a - oo * 57, e - oo * 57); Path(Cover.Flag, 7, a, a - oo * 100); }
                was = b;
            }
            places.Add(new Place { name = "the beach", alias = "seaside promenade sand hotels", at = line[12] }); _coast = line;
            var f = line[26]; var fo = new Vector2(1, 0);
            var ferris = new Vector2(f.x - 118, f.y + 8); buildings.RemoveAll(b => (b.Centre - ferris).magnitude < b.Reach + 22); Reindex();
            strips.Add(new Strip { a = ferris - new Vector2(22, 0), b = ferris + new Vector2(22, 0), w = 40, cover = Cover.Flag });
            Add("city_ferris", ferris, -90); this.ferris = ferris;
            places.Add(new Place { name = "the big wheel", alias = "ferris wheel funfair", at = ferris + new Vector2(0, -12) });
            for (int k = 0; k < 6; k++) Add("city_stall", ferris + new Vector2(-16 + k * 6.4f, -17), 90);
            places.Add(new Place { name = "the beach cable station", alias = "cable car", at = new Vector2(-250, 1952) });
            // behind the hotels: quieter streets with gardens
            for (float y = 1400; y < 2260; y += 66)
                for (float x = -330; x < 250; x += 96)
                {
                    float sh = Shore(new Vector2(x + 48, y + 30)); if (sh < 160 || Shore(new Vector2(x, y)) < 40) continue;
                    Path(Cover.Flag, 8, new Vector2(x, y), new Vector2(x + 96, y)); Path(Cover.Flag, 8, new Vector2(x, y), new Vector2(x, y + 66));
                    Row(new Vector2(x + 88, y + 8), new Vector2(x + 8, y + 8), Vector2.down, Style.deco, 4, 3, 5, 2, 3, 0.12f, 5); Row(new Vector2(x + 8, y + 58), new Vector2(x + 88, y + 58), Vector2.up, Style.deco, 4, 3, 5, 2, 3, 0.12f, 5);
                    for (int k = 0; k < 3; k++) Add(Tree(_rnd, "city_palm_b", "city_pine", "street_bush_hydrangea", "street_tree_cherry"), new Vector2(x + R(12, 84), y + 33), R(0, 360));
                }
        }
        public Vector2 ferris;

        void CountrySide()
        {
            // paths from our street: west over the channel to the harbour, north to the canals, south to the sea
            Path(Cover.Sand, 3.4f, new Vector2(-72, -18), new Vector2(-260, -10), new Vector2(-400, -18), new Vector2(-508, -18)); Path(Cover.Cobble, 6, new Vector2(-626, -18), new Vector2(-700, -18));
            Path(Cover.Sand, 3.4f, new Vector2(-150, -14), new Vector2(-190, 180), new Vector2(-120, 420), new Vector2(-84, 600), new Vector2(-84, 742));
            Path(Cover.Sand, 3.4f, new Vector2(120, -18), new Vector2(230, 10), new Vector2(250, 250), new Vector2(140, 470), new Vector2(-84, 600));
            Path(Cover.Sand, 3f, new Vector2(230, 10), new Vector2(270, -160), new Vector2(120, -280), new Vector2(-100, -300));
            Span(new Vector2(-506, -18), new Vector2(-632, -18), "the channel bridge");
            Span(new Vector2(-374, 1190), new Vector2(-752, 1190), "the long bridge", 95, 273); Path(Cover.Cobble, 6, new Vector2(-300, 1190), new Vector2(-376, 1190)); Path(Cover.Flag, 6, new Vector2(-752, 1190), new Vector2(-860, 1190));
            Span(new Vector2(-392, 700), new Vector2(-724, 700), "the south bridge", 77, 255); Path(Cover.Sand, 4, new Vector2(-84, 600), new Vector2(-392, 700)); Path(Cover.Flag, 6, new Vector2(-724, 700), new Vector2(-860, 700));
            field = new Vector2(70, 330); strips.Add(new Strip { a = field - Vector2.right * 8, b = field + Vector2.right * 8, w = 12, cover = Cover.Sand });
            places.Add(new Place { name = "the balloon field", alias = "balloons hot air balloon meadow", at = field + new Vector2(0, -9) });
            for (int k = 0; k < 900; k++)
            {
                var p = new Vector2(R(-520, 480), R(-460, 690)); if (Shore(p) < 22 || (p - field).magnitude < 55) continue;
                if (N(p.x * 0.012f, p.y * 0.012f + 70) < 0.52f) continue;
                bool onPath = false; foreach (var s in strips) if ((s.a.y < 760 || s.b.y < 760) && s.a.x > -600 && Seg(p, s.a, s.b) < s.w / 2 + 1.8f) { onPath = true; break; }
                if (!onPath) Add(Tree(_rnd, "city_pine", "street_tree_birch", "street_tree_maple", "city_cypress", "street_tree_cherry", "city_pine", "street_bush_box"), p, R(0, 360));
            }
            foreach (var p in new[] { new Vector2(-196, 120), new Vector2(-112, 440), new Vector2(246, 130), new Vector2(60, 318), new Vector2(270, -120) }) Add("city_bench_prom", p, R(0, 360));
        }
        public Vector2 field;

        void Dress()
        {
            // lamps and trees along the centre's streets, stops along the tram
            for (int i = 0; i <= 8; i++)
                for (int j = 0; j < 14; j++)
                {
                    float x = -1560 + i * 100, y = 560 + j * 80; bool t = (x == -1160 || x == -860) && y >= 560 && y < 1600;
                    if (Shore(new Vector2(x, y)) < 30 || Hill(new Vector2(x, y + 40)) > 9) continue;
                    float e = t ? 9.6f : 5.4f;
                    Add("city_lamp_prom", new Vector2(x + e, y + 20), 90); Add("city_lamp_prom", new Vector2(x - e, y + 60), 90); Add("street_tree_maple", new Vector2(x + e, y + 42), R(0, 360)); Add("street_tree_birch", new Vector2(x - e, y + 38), R(0, 360));
                    if ((i + j) % 4 == 0) Add("city_cafe_set", new Vector2(x + e, y + 52), R(0, 90)); if ((i + j) % 5 == 0) Add("city_planter", new Vector2(x - e, y + 26), 90);
                }
            var tram = lines[0];
            foreach (var (n, s) in tram.stops) { var p = At(tram, s, out var d); var o = new Vector2(d.y, -d.x); Add("city_tram_stop", p + o * 4.6f, Ang(-o)); places.Add(new Place { name = n, alias = "tram stop", at = p + o * 3.2f + d * 3 }); }
            var cable = lines[1];
            places.Add(new Place { name = "the cable car station", alias = "cable car", at = cable.pts[0] + new Vector2(0, -7) });
            places.Add(new Place { name = "the hilltop", alias = "hill top view cable car station", at = cable.pts[1] + (cable.pts[1] - cable.pts[0]).normalized * 9 });
            foreach (var l in lines) if (l.id == "boat") for (int k = 0; k < l.stops.Count; k++) { var p = At(l, l.stops[k].s, out var d); var o = l.quays[k].side; Add("city_bollard", p + o * 4.5f + d * 4.6f); Add("city_bollard", p + o * 4.5f - d * 4.6f); Add("city_lamp_old", p + o * 5f + d * 2.6f, Ang(-o)); Add("city_bench_prom", p + o * 6.4f - d * 2.2f, Ang(-o)); }
            Kirk(); Clear();
        }
    }
}
