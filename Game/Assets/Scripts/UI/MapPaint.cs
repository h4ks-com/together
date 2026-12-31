using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Town;
using UnityEngine;

namespace Together.UI
{
    /// <summary>
    /// The map's picture, painted from what the island is made of (the ground's own heights, the picture of its paving,
    /// the plan's buildings, bridges, tram and boats, the street's roads, plots and houses), so it is always the island
    /// as it stands: nothing is drawn by hand and nothing is photographed. North is up (the world's +z), east to the
    /// right (+x); the plan's own x and y run the other way (PlanDoc.World).
    /// The painting is plain sums on numbers taken beforehand (Shot), done away from the game's own thread.
    /// </summary>
    public static class MapPaint
    {
        static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        public static readonly Color32 Deep = C(56, 78, 138), Shallow = C(104, 144, 196), Sand = C(234, 217, 176), Grass = C(136, 182, 126), High = C(182, 176, 132),
            Flag = C(218, 210, 220), Cobble = C(192, 180, 186), Road = C(120, 112, 132), Pavement = C(208, 202, 210), Lawn = C(158, 202, 138), Home = C(246, 208, 180),
            Mine = C(240, 110, 170), Wood = C(152, 114, 86), Tree = C(88, 140, 96), Rail = C(110, 48, 104), Cable = C(84, 70, 110), Boat = C(236, 240, 250), Park = C(172, 172, 186), Below = C(122, 62, 20), Edge = C(84, 60, 92);
        static readonly Color32[] Styles = { C(224, 164, 132), C(242, 224, 230), C(208, 136, 122), C(160, 160, 182), C(178, 190, 216), C(246, 236, 206), C(226, 186, 128) };      // old, deco, canal, port, tall, church

        /// <summary>The world (x, z) of a point on the plan.</summary>
        public static Vector2 XZ(Vector2 plan) => new Vector2(-plan.x, -plan.y);
        public static Vector2 XZ(Vector3 world) => new Vector2(world.x, world.z);
        static Rect XZ(float x0, float y0, float x1, float y1) => Rect.MinMaxRect(-x1, -y1, -x0, -y0);
        /// <summary>All the map covers.</summary>
        public static Rect World => Together.World.BigLand.There ? new Rect(Together.World.BigLand.X0, Together.World.BigLand.Z0, Together.World.BigLand.Size, Together.World.BigLand.Size) : Island;
        /// <summary>The island's own part of it: the only part that anybody changes.</summary>
        public static readonly Rect Island = XZ(TownPlan.X0, TownPlan.Y0, TownPlan.X1, TownPlan.Y1);

        /// <summary>What a picture is painted from: taken on the game's thread, read on any.</summary>
        public class Shot
        {
            public TownLand land; public int stamp;
            public (Vector2 c, Vector2 side, Vector2 outw, float hw, float hd, float reach, byte style, bool open)[] buildings;
            public (Vector2 a, Vector2 b, float half, Color32 col, float dash)[] strokes;
            public Vector2[] trees;
            public (string id, Vector2[] pts)[] below;
            public (Vector2[] pts, float half, bool bulbA, bool bulbB)[] roads;
            public Rect street; public Rect[] lawns; public (Rect r, bool mine)[] houses;
            public (Vector2 c, Vector2 r, Vector2 f, float hw, float hd)[] pads;
        }

        static bool Tall(string k) => k.Contains("tree") || k.Contains("palm") || k == "city_pine" || k == "city_cypress";

        static Shot _shot; static int _shotStamp; static float _shotAt, _shotRetry;
        /// <summary>The island as it stands now (kept for half a minute, or until the island changes: taking it is not free).</summary>
        public static Shot Take()
        {
            // (a picture that can't be made is not worth more than itself: the small map, the key for the big one and the waypoints go on without it)
            if (Time.unscaledTime < _shotRetry) return null; try { return Read(); } catch (Exception e) { _reading = null; _shotRetry = Time.unscaledTime + 10f; Debug.LogError("[Map] WRONG: the island could not be read for its picture: " + e); return null; }
        }
        static Shot Read()
        {
            var town = Together.Town.Town.One; if (town == null || !Together.Town.Town.Ready || town.Land == null || town.Plan == null) return null;
            bool same = _shot != null && _shot.land == town.Land && _shotStamp == MapPictures.Stamp;
            if (same && _reading == null && Time.unscaledTime - _shotAt < 30f) return _shot;
            if (_reading == null || _next.land != town.Land) { _next = new Shot { land = town.Land, stamp = MapPictures.Stamp }; _reading = Pieces(_next, town.Plan); }
            return Go() || same ? _shot : null;      // (while it is read again only because it is half a minute old, the one there will do; the next is there a few frames on)
        }
        // Reading it takes some forty milliseconds: a little of it a frame. True when that has made it whole.
        static IEnumerator<bool> _reading; static Shot _next; static int _readIn = -1;
        static bool Go()
        {
            if (_reading == null || _readIn == Time.frameCount) return false; _readIn = Time.frameCount;
            long until = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency * (LoadingScreen.Up ? 30 : 2) / 1000;
            while (_reading.MoveNext()) if (System.Diagnostics.Stopwatch.GetTimestamp() > until) return false;
            _reading = null; _shot = _next; _shotStamp = _next.stamp; _shotAt = Time.unscaledTime; return true;
        }
        /// <summary>Every frame: what is half read is read on.</summary>
        internal static void ReadOn() { if (_reading != null) Take(); }
        static IEnumerator<bool> Pieces(Shot s, TownPlan p)
        {
            int k0 = 0; bool Some() => (++k0 & 31) == 0;
            var built = new List<(Vector2, Vector2, Vector2, float, float, float, byte, bool)>();
            foreach (var b in p.buildings.ToArray()) { if (b.style != Together.Town.TownPlan.Style.shore || Together.World.TownLays.Known(-b.x, -b.y)) built.Add((XZ(b.Centre), -b.Side, -b.Out, b.W / 2, b.D / 2, b.Reach, (byte)b.style, b.Open)); if (Some()) yield return true; }
            s.buildings = built.ToArray(); yield return true;
            var strokes = new List<(Vector2, Vector2, float, Color32, float)>();
            foreach (var b in p.bridges) strokes.Add((XZ(b.a), XZ(b.b), b.w / 2 + 0.3f, Wood, 0));
            foreach (var l in p.lines.ToArray())
            {
                yield return true; int n = l.loop ? l.pts.Count : l.pts.Count - 1;
                for (int i = 0; i < n; i++) strokes.Add((XZ(l.pts[i]), XZ(l.pts[(i + 1) % l.pts.Count]), l.kind == "tram" ? 0.9f : 0.7f, l.kind == "tram" ? Rail : l.kind == "cable" ? Cable : Boat, l.kind == "tram" ? 0 : l.kind == "cable" ? 9f : 5f));
            }
            foreach (var l in Together.World.SeaLines.All) for (int i = 0; i < l.pts.Count; i++) strokes.Add((l.pts[i], l.pts[(i + 1) % l.pts.Count], 1.4f, Boat, 16f));      // (the sea ferries)
            s.strokes = strokes.ToArray(); yield return true; s.below = MapPictures.Lines(); yield return true;
            var tall = new Dictionary<string, bool>(); var trees = new List<Vector2>();
            foreach (var q in p.props.ToArray()) { if (q.kind != null && !tall.TryGetValue(q.kind, out bool yes)) tall[q.kind] = yes = Tall(q.kind); else yes = q.kind != null && tall[q.kind]; if (yes) trees.Add(XZ(q.P)); if (Some()) yield return true; }
            s.trees = trees.ToArray();
            s.pads = p.pads.Select(q => (XZ(q.c), -q.R, -q.F, q.hw, q.hd)).ToArray();
            var k = TownPlan.Keep; s.street = XZ(k.x0, k.y0, k.x1, k.y1);
            var doc = Street.Doc;
            s.roads = doc == null ? new (Vector2[], float, bool, bool)[0] : doc.roads.Select(r => (r.pts.Select(XZ).ToArray(), r.Half, r.bulbA, r.bulbB)).ToArray();
            var lawns = new List<Rect>(); var h = StreetDoc.Home; lawns.Add(XZ(h.x0, h.y0, h.x1, h.y1));
            if (doc != null) foreach (var q in doc.plots) lawns.Add(XZ(q.x0, q.y0, q.x1, q.y1));
            s.lawns = lawns.ToArray(); yield return true;
            var houses = new List<(Rect, bool)>();
            foreach (var r in HousePlan.EveryRoom.ToArray())
            {
                if (Some()) yield return true;
                if (r == null || r.turned || r.kind == "outdoor" || (r.house != null && r.house.StartsWith("town:"))) continue;      // (a town building is on the plan already)
                houses.Add((Rect.MinMaxRect(r.box.min.x, r.box.min.z, r.box.max.x, r.box.max.z), r.house == null));
            }
            s.houses = houses.ToArray();      // (kept only once it is whole)
        }

        // ------------------------------------------------------------------ the ground

        static Color32 Mix(Color32 a, Color32 b, float t)
        {
            if (t <= 0) return a; if (t >= 1) return b;
            return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);
        }
        static Color32 Lit(Color32 c, float k) => new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), 255);

        // how far inside each kind of paving a spot is, in metres (the picture keeps that, 8 m either way)
        static void Cover(TownLand land, Vector2 plan, out float flag, out float cobble, out float sand)
        {
            var sc = TownLand.MapScale; float fx = (plan.x - TownPlan.X0) / sc.x - 0.5f, fy = (plan.y - TownPlan.Y0) / sc.y - 0.5f;
            int x = Mathf.Clamp(Mathf.FloorToInt(fx), 0, TownLand.MW - 2), y = Mathf.Clamp(Mathf.FloorToInt(fy), 0, TownLand.MH - 2); float u = Mathf.Clamp01(fx - x), v = Mathf.Clamp01(fy - y);
            var m = land.map; Color32 a = m[y * TownLand.MW + x], b = m[y * TownLand.MW + x + 1], c = m[(y + 1) * TownLand.MW + x], d = m[(y + 1) * TownLand.MW + x + 1];
            float Ch(float p, float q, float r, float t) => ((p * (1 - u) + q * u) * (1 - v) + (r * (1 - u) + t * u) * v) / 255f * 16f - 8f;
            flag = Ch(a.r, b.r, c.r, d.r); cobble = Ch(a.g, b.g, c.g, d.g); sand = Ch(a.b, b.b, c.b, d.b);
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l2 = ab.sqrMagnitude, t = l2 < 1e-8f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return (p - a - ab * t).magnitude;
        }

        // the big land's kinds of country, as the map shows them (BigLand.Kind's order)
        static readonly Color32[] Land = { C(150, 188, 134), C(178, 204, 122), C(160, 152, 116), C(168, 186, 164), C(204, 132, 94), C(236, 212, 156), C(208, 192, 118), C(62, 134, 78), C(92, 146, 92), C(132, 164, 124), C(92, 84, 84), C(152, 190, 126) };
        static readonly Color32 Stone = C(146, 140, 138), RedStone = C(176, 106, 76), Ash = C(62, 56, 58), Snow = C(244, 247, 252), Way = C(238, 214, 160), WayEdge = C(140, 106, 78), Fresh = C(96, 150, 204);
        /// <summary>A spot of the big land as the map shows it: its kind of country, rock where it is steep, snow, woods, sand, lakes, rivers and roads.</summary>
        static Color32 Wild(float x, float z, float res, float h, float slope)
        {
            var k = Together.World.BigLand.KindOf(x, z); var cover = Together.World.BigLand.CoverAt(x, z); float soft = Mathf.Max(res, 0.8f);
            bool red = k == Together.World.BigLand.Kind.canyon || k == Together.World.BigLand.Kind.dunes || k == Together.World.BigLand.Kind.savanna, fire = k == Together.World.BigLand.Kind.fire;
            var c = Mix(Land[(int)k], Tree, cover.y * 0.55f); c = Mix(c, fire ? Ash : red ? RedStone : Stone, Mathf.Clamp01(Mathf.Max((slope - 0.55f) * 2.2f, cover.w * 1.4f - 0.4f)));
            c = Mix(c, fire ? Ash : Sand, Mathf.Clamp01(cover.z * 2f - 0.5f)); c = Mix(c, Snow, Mathf.Clamp01(cover.x * 2.4f - 0.7f));
            var lake = Together.World.BigLand.LakeAt(x, z); if (lake != null && lake.y > h) return Mix(Fresh, Deep, Mathf.Clamp01((lake.y - h) / 14f));
            float river = Together.World.BigLand.RiverOut(x, z); c = Mix(c, Fresh, Mathf.Clamp01(0.5f - river / soft + (res > 2f ? 0.35f : 0f)));
            float road = Together.World.BigLand.RoadOut(x, z); if (res > 2.5f) road -= res * 0.35f; c = Mix(c, WayEdge, Mathf.Clamp01(0.5f - (road - soft * 0.8f) / soft)); return Mix(c, Way, Mathf.Clamp01(0.5f - road / soft));
        }
        static Color32 Ground(Shot s, float x, float z, float res)
        {
            if (Together.World.BigLand.OpenSea(x, z)) return Deep;
            if (Together.World.BigLand.There && Together.World.BigLand.Own(x, z) < 0.5f)
            {
                float hh = s.land.At(new Vector2(-x, -z)), wet2 = Mathf.Clamp01((TownPlan.Sea - 0.03f - hh) * 16f + 0.5f); if (wet2 >= 1) return Mix(Shallow, Deep, Mathf.Clamp01((TownPlan.Sea - hh) / 4.5f));
                float dd = Mathf.Max(res, 2f), ex = (s.land.At(new Vector2(-(x + dd), -z)) - hh) / dd, ez = (s.land.At(new Vector2(-x, -(z + dd))) - hh) / dd;
                return Mix(Lit(Wild(x, z, res, hh, Mathf.Sqrt(ex * ex + ez * ez)), Mathf.Clamp(1f + (ex * 0.6f - ez * 0.45f) * 1.1f, 0.62f, 1.25f)), Shallow, wet2);
            }
            var plan = new Vector2(-x, -z); float h = s.land.At(plan);
            float wet = Mathf.Clamp01((TownPlan.Sea - 0.03f - h) * 16f + 0.5f);
            Color32 water = Mix(Shallow, Deep, Mathf.Clamp01((TownPlan.Sea - h) / 4.5f));
            if (wet >= 1) return water;
            Color32 c = Mix(Grass, High, Mathf.Clamp01((h - 5f) / 55f));
            Cover(s.land, plan, out float flag, out float cobble, out float sand);
            float soft = Mathf.Max(res, 0.8f);
            c = Mix(c, Sand, Mathf.Clamp01(0.5f + sand / soft));
            if (s.street.Contains(new Vector2(x, z)))
            {
                var q = new Vector2(x, z);
                foreach (var l in s.lawns) if (l.Contains(q)) { c = Lawn; break; }
                float f = 1e6f;
                foreach (var r in s.roads)
                {
                    for (int i = 1; i < r.pts.Length; i++) f = Mathf.Min(f, Seg(q, r.pts[i - 1], r.pts[i]) - r.half);
                    if (r.pts.Length == 0) continue;
                    if (r.bulbA) f = Mathf.Min(f, (q - r.pts[0]).magnitude - r.half - StreetDoc.BulbExtra);
                    if (r.bulbB) f = Mathf.Min(f, (q - r.pts[r.pts.Length - 1]).magnitude - r.half - StreetDoc.BulbExtra);
                }
                c = Mix(c, Pavement, Mathf.Clamp01(0.5f + (StreetDoc.Walk - f) / soft));
                c = Mix(c, Road, Mathf.Clamp01(0.5f - f / soft));
            }
            c = Mix(c, Cobble, Mathf.Clamp01(0.5f + cobble / soft));
            c = Mix(c, Flag, Mathf.Clamp01(0.5f + flag / soft));
            if (h > TownPlan.Street + 0.4f)
            {      // the hills catch the light from the north-west
                float d = Mathf.Max(res, 2f), hx = s.land.At(new Vector2(-(x + d), -z)), hz = s.land.At(new Vector2(-x, -(z + d)));
                c = Lit(c, Mathf.Clamp(1f + ((hx - h) * 0.6f - (hz - h) * 0.45f) / d * 1.5f, 0.7f, 1.22f));
            }
            return Mix(c, water, wet);
        }

        // ------------------------------------------------------------------ what stands on it

        static void Box(Color32[] px, int w, int h, float x0, float z0, float res, Vector2 c, Vector2 r, Vector2 f, float hw, float hd, Color32 fill, Color32 line, float lineWide)
        {
            float reach = Mathf.Sqrt(hw * hw + hd * hd) + res;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((c.x - reach - x0) / res)), i1 = Mathf.Min(w - 1, Mathf.CeilToInt((c.x + reach - x0) / res)), j0 = Mathf.Max(0, Mathf.FloorToInt((c.y - reach - z0) / res)), j1 = Mathf.Min(h - 1, Mathf.CeilToInt((c.y + reach - z0) / res));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var p = new Vector2(x0 + (i + 0.5f) * res - c.x, z0 + (j + 0.5f) * res - c.y);
                    float inside = Mathf.Min(hw - Mathf.Abs(Vector2.Dot(p, r)), hd - Mathf.Abs(Vector2.Dot(p, f)));
                    float a = Mathf.Clamp01(inside / res + 0.5f); if (a <= 0) continue;
                    px[j * w + i] = Mix(px[j * w + i], inside < lineWide ? line : fill, a);
                }
        }

        static void Stroke(Color32[] px, int w, int h, float x0, float z0, float res, Vector2 a, Vector2 b, float half, Color32 col, float dash)
        {
            half = Mathf.Max(half, res * 0.55f); float m = half + res;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - m - x0) / res)), i1 = Mathf.Min(w - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + m - x0) / res)), j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - m - z0) / res)), j1 = Mathf.Min(h - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + m - z0) / res));
            if (i0 > i1 || j0 > j1) return;
            var ab = b - a; float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude), len = Mathf.Sqrt(l2);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var p = new Vector2(x0 + (i + 0.5f) * res, z0 + (j + 0.5f) * res); float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2), d = (p - a - ab * t).magnitude;
                    float k = Mathf.Clamp01((half - d) / res + 0.5f); if (k <= 0) continue;
                    if (dash > 0 && Mathf.Repeat((a.x + a.y) * 0.37f + t * len, dash * 2) > dash) continue;
                    px[j * w + i] = Mix(px[j * w + i], col, k);
                }
        }

        /// <summary>Paints w by h dots, each res metres, the first at the world's (x0, z0): south-west corner, rows going north.</summary>
        public static void Paint(Shot s, float x0, float z0, float res, int w, int h, Color32[] px)
        {
            Parallel.For(0, h, j => { float z = z0 + (j + 0.5f) * res; for (int i = 0; i < w; i++) px[j * w + i] = Ground(s, x0 + (i + 0.5f) * res, z, res); });
            var view = Rect.MinMaxRect(x0, z0, x0 + w * res, z0 + h * res);
            bool Seen(Vector2 c, float reach) => c.x + reach > view.xMin && c.x - reach < view.xMax && c.y + reach > view.yMin && c.y - reach < view.yMax;
            foreach (var q in s.pads) if (Seen(q.c, q.hw + q.hd)) Box(px, w, h, x0, z0, res, q.c, q.r, q.f, q.hw, q.hd, Park, Edge, Mathf.Max(0.5f, res * 0.8f));
            // (the underground, under everything: dashes, only between stations one knows)
            foreach (var (_, q) in s.below) for (int i = 0; i + 1 < q.Length; i += 2) Stroke(px, w, h, x0, z0, res, q[i], q[i + 1], 2.4f, Below, 0);
            foreach (var k in s.strokes) if (k.col.r == Wood.r && k.col.g == Wood.g) Stroke(px, w, h, x0, z0, res, k.a, k.b, k.half, k.col, k.dash);      // (bridges under what crosses them)
            foreach (var k in s.strokes) if (!(k.col.r == Wood.r && k.col.g == Wood.g)) Stroke(px, w, h, x0, z0, res, k.a, k.b, k.half, k.col, k.dash);
            float line = Mathf.Max(0.7f, res * 0.9f);
            foreach (var r in s.houses) if (r.r.Overlaps(view)) Box(px, w, h, x0, z0, res, r.r.center, Vector2.right, Vector2.up, r.r.width / 2, r.r.height / 2, r.mine ? Mine : Home, r.mine ? Mine : Home, 0);
            foreach (var b in s.buildings) if (Seen(b.c, b.reach)) { var col = Styles[Mathf.Min(b.style, Styles.Length - 1)]; Box(px, w, h, x0, z0, res, b.c, b.side, b.outw, b.hw, b.hd, b.open ? Lit(col, 1.06f) : col, b.open ? Mine : Lit(col, 0.62f), line); }
            if (res <= 1.3f) foreach (var t in s.trees) if (Seen(t, 3)) Stroke(px, w, h, x0, z0, res, t, t + new Vector2(0.01f, 0), 1.7f, Tree, 0);
        }
    }

    /// <summary>The pictures the maps show: the whole island, two metres a dot, painted once and again when the
    /// island changes; and for each map a closer piece round what it is looking at.</summary>
    public static class MapPictures
    {
        public static float Res => Together.World.BigLand.There ? 4f : 2f;
        public static Texture2D Far { get; private set; }
        /// <summary>Goes up whenever the island changes (a building opened, the street redrawn): pictures older than it are painted again.</summary>
        public static int Stamp { get; private set; } = 1;
        static int _farStamp, _farAsked; static Task _job; static Color32[] _px; static float _retry; static bool _hooked;
        public static bool Painting => _job != null;
        /// <summary>Something that is drawn on it has come to be known.</summary>
        public static void Again() => Stamp++;
        static HashSet<string> _below = new HashSet<string>(), _belowAsked;
        /// <summary>The underground's tracks to draw: one for each two stations in a row that are both on my map.</summary>
        internal static (string id, Vector2[] pts)[] Lines()
        {
            var l = new List<(string, Vector2[])>(); var had = new HashSet<(int, int)>();
            foreach (var v in Together.World.Deep.Services) for (int i = 0; i < v.stops.Length && i < v.legs.Length; i++)      // (the outer line has one leg more than it has stops: the loop it turns around in)
            {
                var a = Together.World.Deep.Of(v.stops[i]); var b = Together.World.Deep.Of(v.stops[(i + 1) % v.stops.Length]); if (a == null || b == null || !Together.World.Finds.Knows(a) || !Together.World.Finds.Knows(b) || !had.Add((Mathf.Min(a.index, b.index), Mathf.Max(a.index, b.index)))) continue;
                var p = Together.World.Deep.Tracks[v.legs[i]]; var o = new List<Vector2>(); for (int k = 0; k < p.Length; k += 4) o.Add(new Vector2(p[k].x, p[k].z)); l.Add((v.legs[i], o.ToArray()));      // (a dash of twenty meters, a gap of twenty)
            }
            return l.ToArray();
        }
        /// <summary>For checking: the last picture's dots.</summary>
        public static Color32[] FarDots { get; private set; }
        public static int FarW => Mathf.RoundToInt(MapPaint.World.width / Res);
        public static int FarH => Mathf.RoundToInt(MapPaint.World.height / Res);

        static void Hook()
        {
            if (_hooked) return; _hooked = true;
            Street.Changed += () => Stamp++; Together.Town.Town.Changed += () => Stamp++; Together.Town.Town.OpenedChanged += () => Stamp++;
        }

        /// <summary>Called every frame by the minimap: paints what is owed, a piece at a time.</summary>
        public static void Tick()
        {
            Hook(); MapPaint.ReadOn();
            if (_job != null)
            {
                if (!_job.IsCompleted) return;
                if (_job.IsFaulted) { Debug.LogWarning("[Map] the island's picture could not be painted: " + _job.Exception?.GetBaseException().Message); _retry = Time.unscaledTime + 10f; }
                else
                {
                    if (Far == null) Far = new Texture2D(FarW, FarH, TextureFormat.RGBA32, false) { name = "Map (island)", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    Far.SetPixels32(_px); Far.Apply(false); FarDots = _px; _farStamp = _farAsked; _below = _belowAsked; _retry = Time.unscaledTime + 20f;
                }
                _job = null; _px = null; return;
            }
            if (Far != null && _farStamp == Stamp) return;
            if (Time.unscaledTime < _retry) return;      // (not more than once in twenty seconds, however fast the island is being changed)
            var shot = MapPaint.Take(); if (shot == null) return;
            int w = FarW, h = FarH; var px = new Color32[w * h]; _px = px; _farAsked = shot.stamp; var sw = System.Diagnostics.Stopwatch.StartNew();
            var kept = FarDots; float res = Res; var world = MapPaint.World; var isle = MapPaint.Island; _belowAsked = new HashSet<string>(shot.below.Select(q => q.id)); var fresh = shot.below.Where(q => !_below.Contains(q.id)).ToArray();
            _job = Task.Run(() =>
            {
                if (kept == null || kept.Length != px.Length || world == isle) { MapPaint.Paint(shot, world.xMin, world.yMin, res, w, h, px); Debug.Log($"[Map] the land painted: {w} x {h} dots in {sw.ElapsedMilliseconds} ms"); return; }
                // (painted before: only the island's part of it is ever changed, so only that is painted again)
                Array.Copy(kept, px, px.Length); int iw = 0, ih = 0;
                void Part(Rect r)
                {
                    int i0 = Mathf.Clamp(Mathf.FloorToInt((r.xMin - world.xMin) / res), 0, w - 1), j0 = Mathf.Clamp(Mathf.FloorToInt((r.yMin - world.yMin) / res), 0, h - 1); iw = Mathf.Clamp(Mathf.CeilToInt(r.width / res), 1, w - i0); ih = Mathf.Clamp(Mathf.CeilToInt(r.height / res), 1, h - j0); var part = new Color32[iw * ih];
                    MapPaint.Paint(shot, world.xMin + i0 * res, world.yMin + j0 * res, res, iw, ih, part); for (int j = 0; j < ih; j++) Array.Copy(part, j * iw, px, (j0 + j) * w + i0, iw);
                }
                foreach (var (_, q) in fresh) { var r = new Rect(q[0], Vector2.zero); foreach (var p in q) { r.xMin = Mathf.Min(r.xMin, p.x); r.xMax = Mathf.Max(r.xMax, p.x); r.yMin = Mathf.Min(r.yMin, p.y); r.yMax = Mathf.Max(r.yMax, p.y); } r.xMin -= 12; r.yMin -= 12; r.xMax += 12; r.yMax += 12; Part(r); }      // (and where a new piece of the underground is known)
                Part(isle);
                Debug.Log($"[Map] the island painted again: {iw} x {ih} dots in {sw.ElapsedMilliseconds} ms");
            });
        }

        /// <summary>A closer piece of the map, painted again as what it is for moves.</summary>
        public class Tile
        {
            public const int N = 512;
            public Texture2D tex; public Vector2 centre; public float span; public bool Has => tex != null && _has;
            bool _has; Task _job; Color32[] _px; Vector2 _c; float _s; int _stamp, _asked; float _at = -99f, _retry;
            public int Painted { get; private set; }

            /// <summary>Wanted: a piece this wide (metres) round here. Painted when the one there no longer does.</summary>
            public void Want(Vector2 c, float wide)
            {
                if (_job != null)
                {
                    if (!_job.IsCompleted) return;
                    if (_job.IsFaulted) { Debug.LogWarning("[Map] a piece of the map could not be painted: " + _job.Exception?.GetBaseException().Message); _retry = Time.unscaledTime + 5f; }
                    else
                    {
                        if (tex == null) tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Map (near)", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                        tex.SetPixels32(_px); tex.Apply(false); centre = _c; span = _s; _has = true; _stamp = _asked; _at = Time.unscaledTime; Painted++;
                    }
                    _job = null; _px = null;
                }
                if (Time.unscaledTime < _retry) return;
                bool stale = !_has || _stamp != Stamp && Time.unscaledTime - _at > 3f || Time.unscaledTime - _at > 45f;
                bool off = _has && (Mathf.Abs(c.x - centre.x) > (span - wide) / 2 || Mathf.Abs(c.y - centre.y) > (span - wide) / 2 || span > wide * 3.2f || span < wide);
                if (!stale && !off) return;
                var shot = MapPaint.Take(); if (shot == null) return;
                float s = wide * 1.9f, res = s / N; var px = new Color32[N * N]; _px = px; _c = c; _s = s; _asked = shot.stamp;
                _job = Task.Run(() => MapPaint.Paint(shot, c.x - s / 2, c.y - s / 2, res, N, N, px));
            }
            public void Drop() { if (tex != null) UnityEngine.Object.Destroy(tex); tex = null; _has = false; }
        }
    }
}
