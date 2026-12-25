using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The street as a map, in the same measure as the floor plan (x and y across the ground, metres): roads drawn as
    /// lines with a width and, at a dead end, a turning circle; plots of land beside them, each with its edging (picket
    /// fence, hedge or nothing), perhaps a house (a floor plan of its own) or the supermarket; and things stood along
    /// it (trees, bushes, flower beds, benches, extra lamps). Kerbs, sidewalks, lawns, the lamps along a road, the
    /// drains and the postboxes are not in the map: they follow from it.
    /// </summary>
    public class StreetDoc
    {
        public const float KerbFace = 0.035f, Kerb = 0.18f, Walk = 1.75f, Gutter = 0.38f, BulbExtra = 3.6f;
        public const float RoadZ = -0.32f, GroundZ = -0.2f;
        /// <summary>The first house's own plot (its lawn and hedge were built with it).</summary>
        public static readonly PlanDoc.Rect4 Home = new PlanDoc.Rect4(-14, -14, 40, 36);

        public class Road
        {
            public string id;
            public List<Vector2> pts = new List<Vector2>();
            public float w = 5f;
            public bool bulbA, bulbB;      // a turning circle at the first / last point
            public float Half => w / 2;
            public float Length { get { float l = 0; for (int i = 1; i < pts.Count; i++) l += Vector2.Distance(pts[i - 1], pts[i]); return l; } }
            /// <summary>The point a distance along the road, and the way the road runs there.</summary>
            public (Vector2 p, Vector2 dir) Along(float s)
            {
                for (int i = 1; i < pts.Count; i++)
                {
                    float l = Vector2.Distance(pts[i - 1], pts[i]);
                    if (s <= l || i == pts.Count - 1) { var d = l > 1e-4f ? (pts[i] - pts[i - 1]) / l : Vector2.right; return (pts[i - 1] + d * Mathf.Clamp(s, 0, l), d); }
                    s -= l;
                }
                return (pts.Count > 0 ? pts[0] : Vector2.zero, Vector2.right);
            }
        }

        public class Plot
        {
            public string id, name = "Plot";
            public float x0, y0, x1, y1;
            public string edge = "picket";      // picket, hedge, none
            public char face = 'S';             // the side with the gate
            public string house;                // the floor plan of the house on it (json), or null
            public string wall = "F1DCC6", roof = "9A5B4E";
            /// <summary>The front door's paint (six hex digits); empty: one of its own, by the plot (HouseBuilder.DoorPaintFor).</summary>
            public string door = "";
            public bool shop;
            public float W => x1 - x0;
            public float D => y1 - y0;
            public PlanDoc.Rect4 Rect => new PlanDoc.Rect4(x0, y0, x1, y1);
            public Vector2 Centre => new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
            public bool Contains(Vector2 p, float m = 0) => p.x >= x0 - m && p.x <= x1 + m && p.y >= y0 - m && p.y <= y1 + m;
            /// <summary>Out of the plot through its gate side.</summary>
            public Vector2 Out => face == 'N' ? Vector2.up : face == 'S' ? Vector2.down : face == 'E' ? Vector2.right : Vector2.left;
            /// <summary>Where the gate is: the middle of the gate side (or in line with the house's front door).</summary>
            public Vector2 Gate
            {
                get
                {
                    if (gateGiven.HasValue) return gateGiven.Value;
                    float along = face == 'N' || face == 'S' ? (x0 + x1) / 2 : (y0 + y1) / 2;
                    var d = Front();
                    if (d.HasValue) along = face == 'N' || face == 'S' ? d.Value.x : d.Value.y;
                    return face == 'N' ? new Vector2(along, y1) : face == 'S' ? new Vector2(along, y0) : face == 'E' ? new Vector2(x1, along) : new Vector2(x0, along);
                }
            }
            PlanDoc _doc; string _docOf;
            /// <summary>(for a plot that is no plot of the street's own: the big house as somebody's home, People/Npc.BigHome.cs)</summary>
            internal PlanDoc given; internal Vector2? gateGiven;
            public PlanDoc Doc { get { if (given != null) return given; if (house == null) return null; if (_docOf != house) { try { _doc = PlanDoc.FromJson(house); } catch { _doc = null; } _docOf = house; } return _doc; } }
            /// <summary>The house's front door: the outside door on the gate side nearest the gate side's middle.</summary>
            public Vector2? Front()
            {
                var d = shop ? Supermarket.Plan(this) : Doc; if (d == null || d.storeys.Count == 0) return null;
                var ground = d.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
                char axis = face == 'N' || face == 'S' ? 'y' : 'x';
                Vector2? best = null; float bestD = 1e9f;
                foreach (var o in d.openings)
                {
                    if (o.storey != ground.id || !(o.kind == "door" || shop && o.kind == "open") || o.axis != axis) continue;      // (the supermarket's sliding doors stand in an opening)
                    var at = axis == 'y' ? new Vector2(o.at, o.pos) : new Vector2(o.pos, o.at);
                    // (an outside door: nothing indoors on the gate side of it)
                    var beyond = at + Out * 0.3f;
                    if (d.RoomsOn(ground.id).Any(r => !r.Outdoor && r.Contains(beyond.x, beyond.y))) continue;
                    float dist = Vector2.Dot(Gate0 - at, Out);
                    if (dist < bestD) { bestD = dist; best = at; }
                }
                return best;
            }
            Vector2 Gate0 => face == 'N' ? new Vector2((x0 + x1) / 2, y1) : face == 'S' ? new Vector2((x0 + x1) / 2, y0) : face == 'E' ? new Vector2(x1, (y0 + y1) / 2) : new Vector2(x0, (y0 + y1) / 2);
        }

        public class Prop { public string id, kind; public float x, y, rot; }

        public List<Road> roads = new List<Road>();
        public List<Plot> plots = new List<Plot>();
        public List<Prop> props = new List<Prop>();
        public string lamp = "street_lamp_lantern";
        public float lampGap = 15f;
        public bool drains = true;
        public HedgeDoc hedges = new HedgeDoc();
        public int next = 1;
        public string NewId(string prefix) => prefix + (next++);

        // ------------------------------------------------------------------ where the road is

        static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            var ab = b - a; float l2 = ab.sqrMagnitude;
            t = l2 < 1e-8f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>How far a point is from the edge of the nearest road: under 0 on the road, 0 at the kerb line.</summary>
        public float Field(Vector2 p)
        {
            float best = 1e6f;
            foreach (var r in roads)
            {
                for (int i = 1; i < r.pts.Count; i++) best = Mathf.Min(best, SegDist(p, r.pts[i - 1], r.pts[i], out _) - r.Half);
                if (r.pts.Count == 0) continue;
                if (r.bulbA) best = Mathf.Min(best, Vector2.Distance(p, r.pts[0]) - r.Half - BulbExtra);
                if (r.bulbB) best = Mathf.Min(best, Vector2.Distance(p, r.pts[r.pts.Count - 1]) - r.Half - BulbExtra);
            }
            return best;
        }

        /// <summary>The road nearest a point, the corner or stretch of it, and how far from its middle line.</summary>
        public (Road road, int seg, float t, float d) Nearest(Vector2 p)
        {
            Road road = null; int seg = -1; float bt = 0, best = 1e6f;
            foreach (var r in roads)
                for (int i = 1; i < r.pts.Count; i++)
                {
                    float d = SegDist(p, r.pts[i - 1], r.pts[i], out float t);
                    if (d < best) { best = d; road = r; seg = i - 1; bt = t; }
                }
            return (road, seg, bt, best);
        }

        /// <summary>The corners of the land the street takes up (roads with their sidewalks, plots, the first house).</summary>
        public PlanDoc.Rect4 Extent(float margin)
        {
            float x0 = Home.x0, y0 = Home.y0, x1 = Home.x1, y1 = Home.y1;
            void Take(float x, float y, float m) { x0 = Mathf.Min(x0, x - m); y0 = Mathf.Min(y0, y - m); x1 = Mathf.Max(x1, x + m); y1 = Mathf.Max(y1, y + m); }
            foreach (var r in roads) foreach (var p in r.pts) Take(p.x, p.y, r.Half + BulbExtra + Walk);
            foreach (var p in plots) { Take(p.x0, p.y0, 0); Take(p.x1, p.y1, 0); }
            foreach (var p in props) Take(p.x, p.y, 1);
            return new PlanDoc.Rect4(x0 - margin, y0 - margin, x1 + margin, y1 + margin);
        }

        /// <summary>Turns a plot's gate towards the nearest road.</summary>
        public void FaceRoad(Plot p)
        {
            if (roads.Count == 0) return;
            float best = 1e9f;
            foreach (char side in "SNEW")
            {
                var mid = side == 'N' ? new Vector2((p.x0 + p.x1) / 2, p.y1) : side == 'S' ? new Vector2((p.x0 + p.x1) / 2, p.y0) : side == 'E' ? new Vector2(p.x1, (p.y0 + p.y1) / 2) : new Vector2(p.x0, (p.y0 + p.y1) / 2);
                float f = Field(mid);
                if (f < best - 0.01f) { best = f; p.face = side; }
            }
        }

        /// <summary>What is wrong with the map, in words (null: nothing).</summary>
        const string Far = "The town begins there: roads and plots stay in your own quarter.";
        static bool InQuarter(Vector2 p) => Together.Town.Town.One == null || Together.Town.TownPlan.Ours(p, 6);
        public string Problem(Plot p)
        {
            if (p.W < 6 || p.D < 6) return "A plot needs to be at least 6 m each way.";
            if (p.Rect.Overlaps(Home)) return "That is the first house's yard.";
            if (!InQuarter(new Vector2(p.x0, p.y0)) || !InQuarter(new Vector2(p.x1, p.y1))) return Far;
            foreach (var o in plots) if (o != p && o.Rect.Overlaps(p.Rect)) return "Another plot is there.";
            foreach (var c in new[] { new Vector2(p.x0, p.y0), new Vector2(p.x1, p.y0), new Vector2(p.x0, p.y1), new Vector2(p.x1, p.y1), p.Centre,
                                      new Vector2((p.x0 + p.x1) / 2, p.y0), new Vector2((p.x0 + p.x1) / 2, p.y1), new Vector2(p.x0, (p.y0 + p.y1) / 2), new Vector2(p.x1, (p.y0 + p.y1) / 2) })
                if (Field(c) < Walk - 0.3f) return "That would be on the road or its sidewalk.";
            return null;
        }

        public string Problem(Road r)
        {
            if (r.pts.Count < 2 || r.Length < 4) return "A road needs some length.";
            if (r.pts.Exists(q => !InQuarter(q))) return Far;
            for (int i = 1; i < r.pts.Count; i++)
            {
                int n = Mathf.CeilToInt(Vector2.Distance(r.pts[i - 1], r.pts[i]) / 1f);
                for (int k = 0; k <= n; k++)
                {
                    var p = Vector2.Lerp(r.pts[i - 1], r.pts[i], k / (float)Mathf.Max(1, n));
                    float reach = r.Half + Walk + ((k == 0 && i == 1 && r.bulbA) || (k == n && i == r.pts.Count - 1 && r.bulbB) ? BulbExtra : 0);
                    if (p.x > Home.x0 - reach + 0.3f && p.x < Home.x1 + reach - 0.3f && p.y > Home.y0 - reach + 0.3f && p.y < Home.y1 + reach - 0.3f) return "That would run through the first house's yard.";
                    foreach (var pl in plots) if (pl.Contains(p, reach - 0.3f)) return $"That would run through {pl.name}.";
                }
            }
            return null;
        }

        // ------------------------------------------------------------------ reading and writing

        public string ToJson()
        {
            var j = new JObject { ["lamp"] = lamp, ["lampGap"] = lampGap, ["drains"] = drains, ["next"] = next };
            j["roads"] = new JArray(roads.Select(r => new JObject
            {
                ["id"] = r.id, ["w"] = r.w, ["bulbA"] = r.bulbA, ["bulbB"] = r.bulbB, ["pts"] = new JArray(r.pts.SelectMany(p => new object[] { p.x, p.y }).ToArray()),
            }).ToArray());
            j["plots"] = new JArray(plots.Select(p =>
            {
                var o = new JObject { ["id"] = p.id, ["name"] = p.name, ["rect"] = new JArray(p.x0, p.y0, p.x1, p.y1), ["edge"] = p.edge, ["face"] = p.face.ToString(), ["wall"] = p.wall, ["roof"] = p.roof, ["door"] = p.door ?? "", ["shop"] = p.shop };
                if (p.house != null) o["house"] = JObject.Parse(p.house);
                return o;
            }).ToArray());
            j["props"] = new JArray(props.Select(p => new JObject { ["id"] = p.id, ["kind"] = p.kind, ["x"] = p.x, ["y"] = p.y, ["rot"] = p.rot }).ToArray());
            if (!hedges.Empty) j["hedges"] = hedges.ToJson();
            return j.ToString(Newtonsoft.Json.Formatting.None);
        }

        public static StreetDoc FromJson(string json)
        {
            var j = JObject.Parse(json);
            var d = new StreetDoc { lamp = (string)j["lamp"] ?? "street_lamp_lantern", lampGap = (float?)j["lampGap"] ?? 15f, drains = (bool?)j["drains"] ?? true, next = (int?)j["next"] ?? 1 };
            foreach (var r in j["roads"] as JArray ?? new JArray())
            {
                var road = new Road { id = (string)r["id"], w = (float?)r["w"] ?? 5f, bulbA = (bool?)r["bulbA"] ?? false, bulbB = (bool?)r["bulbB"] ?? false };
                var pts = r["pts"] as JArray ?? new JArray();
                for (int i = 0; i + 1 < pts.Count; i += 2) road.pts.Add(new Vector2((float)pts[i], (float)pts[i + 1]));
                if (road.pts.Count >= 2) d.roads.Add(road);
            }
            foreach (var p in j["plots"] as JArray ?? new JArray())
            {
                var rect = (JArray)p["rect"];
                d.plots.Add(new Plot
                {
                    id = (string)p["id"], name = OldName((string)p["name"]) ?? "Plot", x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3],
                    edge = (string)p["edge"] ?? "picket", face = ((string)p["face"] ?? "S")[0], wall = (string)p["wall"] ?? "F1DCC6", roof = (string)p["roof"] ?? "9A5B4E", door = (string)p["door"] ?? "",
                    shop = (bool?)p["shop"] ?? false, house = p["house"] is JObject h ? h.ToString(Newtonsoft.Json.Formatting.None) : null,
                });
            }
            foreach (var p in j["props"] as JArray ?? new JArray())
                d.props.Add(new Prop { id = (string)p["id"], kind = (string)p["kind"], x = (float)p["x"], y = (float)p["y"], rot = (float?)p["rot"] ?? 0 });
            d.hedges = HedgeDoc.FromJson(j["hedges"]);
            foreach (var p in d.plots.Where(x => x.shop)) d.Deepen(p, ShopDeep);
            return d;
        }

        /// <summary>How deep the shop's plot is (front to back): the supermarket with its Home section needs 50 m.</summary>
        public const float ShopDeep = 50f;

        /// <summary>A street saved before 2026-12-22 has its store's plot under the name the game gave it then; it reads as the name the game gives now. A name somebody typed is left alone.</summary>
        static string OldName(string name) => name == "The corner shop" ? "The supermarket" : name == "Corner shop" ? "Supermarket" : name;

        /// <summary>Makes a plot deeper, away from the road it faces, as far as the land behind it is free (no other
        /// plot, no road) up to `deep`. (The first small store's plot was 19 m; the supermarket needs 40.)</summary>
        public void Deepen(Plot p, float deep)
        {
            bool ns = p.face == 'N' || p.face == 'S';
            float now = ns ? p.y1 - p.y0 : p.x1 - p.x0;
            if (now >= deep - 0.01f) return;
            float x0 = p.x0, y0 = p.y0, x1 = p.x1, y1 = p.y1;
            for (float want = deep; want > now + 0.25f; want -= 0.5f)
            {
                switch (p.face)
                {
                    case 'N': y0 = p.y1 - want; break;      // the road is north: the plot goes on south
                    case 'S': y1 = p.y0 + want; break;
                    case 'W': x1 = p.x0 + want; break;
                    default: x0 = p.x1 - want; break;
                }
                bool clear = !plots.Any(o => o != p && o.x0 < x1 - 0.01f && o.x1 > x0 + 0.01f && o.y0 < y1 - 0.01f && o.y1 > y0 + 0.01f);
                // (and no road through the new land: the far edge stays a pavement's width off any road)
                if (clear)
                    foreach (var r in roads)
                    {
                        float m = r.w / 2f + 1.5f;
                        for (int i = 0; i + 1 < r.pts.Count && clear; i++)
                        {
                            Vector2 a = r.pts[i], b = r.pts[i + 1];
                            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.5f));
                            for (int s = 0; s <= steps; s++)
                            {
                                var q = Vector2.Lerp(a, b, s / (float)steps);
                                bool inNew = q.x > x0 - m && q.x < x1 + m && q.y > y0 - m && q.y < y1 + m;
                                bool inOld = q.x > p.x0 - m && q.x < p.x1 + m && q.y > p.y0 - m && q.y < p.y1 + m;
                                if (inNew && !inOld) { clear = false; break; }
                            }
                        }
                        if (!clear) break;
                    }
                if (!clear) continue;
                Debug.Log($"[Street] {p.name}: the plot is {want:0.#} m deep now (was {now:0.#}), for the supermarket");
                p.x0 = x0; p.y0 = y0; p.x1 = x1; p.y1 = y1;
                return;
            }
            Debug.Log($"[Street] {p.name}: no room behind the plot to make it deeper ({now:0.#} m): the supermarket is squeezed in");
        }

        // ------------------------------------------------------------------ a house to start a plot with

        /// <summary>A small cottage on a plot, its front door towards the gate: five rooms on one floor, set back behind
        /// a front garden. A floor plan like any other, hers to change.</summary>
        public static PlanDoc Cottage(Plot p, bool mirror, string wall = "wall_cream")
        {
            const float W = 9, D = 7;
            bool ns = p.face == 'N' || p.face == 'S';
            float across = ns ? p.W : p.D, deep = ns ? p.D : p.W;
            float setback = Mathf.Clamp((deep - D) * 0.42f, 1.5f, 5f);
            float side = PlanDoc.Snap((across - W) / 2);
            var d = new PlanDoc { shaftStoreys = 0, shaft = new float[] { 0, 0, 0, 0 }, tag = p.id + "_", next = 1 };
            d.storeys.Add(new PlanDoc.Storey { id = p.id + "_G", name = "Downstairs", z = 0, h = 2.6f });
            string st = d.storeys[0].id;
            // (u across the front, v back from it) to the map
            Vector2 M(float u, float v)
            {
                if (mirror) u = W - u;
                u += side; v += setback;
                switch (p.face)
                {
                    case 'S': return new Vector2(p.x0 + u, p.y0 + v);
                    case 'N': return new Vector2(p.x1 - u, p.y1 - v);
                    case 'W': return new Vector2(p.x0 + v, p.y1 - u);
                    default: return new Vector2(p.x1 - v, p.y0 + u);
                }
            }
            void Room(string name, string kind, float u0, float v0, float u1, float v1, string floor, string walls)
            {
                Vector2 a = M(u0, v0), b = M(u1, v1);
                d.rooms.Add(new PlanDoc.Room
                {
                    id = d.NewId("R"), name = name, storey = st, kind = kind, x0 = PlanDoc.Snap(Mathf.Min(a.x, b.x)), y0 = PlanDoc.Snap(Mathf.Min(a.y, b.y)), x1 = PlanDoc.Snap(Mathf.Max(a.x, b.x)), y1 = PlanDoc.Snap(Mathf.Max(a.y, b.y)),
                    floor = floor, wall = walls,
                });
            }
            // (alongU: the wall runs across the front, at depth v; else it runs back, at u)
            void Open(string kind, bool alongU, float line, float at, float w, float zb = 0, float zt = 2.1f, int mullions = 0)
            {
                Vector2 c = alongU ? M(at, line) : M(line, at);
                bool wallAlongX = alongU == ns;
                d.openings.Add(new PlanDoc.Opening
                {
                    id = d.NewId(kind + "_"), storey = st, kind = kind, axis = wallAlongX ? 'y' : 'x', pos = PlanDoc.Snap(wallAlongX ? c.y : c.x), at = wallAlongX ? c.x : c.y, w = w, zb = zb, zt = zt, mullions = mullions,
                });
            }
            Room("Living room", "room", 0, 0, 5, 4, "floor_honey", wall);
            Room("Kitchen", "room", 0, 4, 5, 7, "floor_honey", wall);
            Room("Hall", "hall", 5, 0, 9, 2.5f, "floor_honey", wall);
            Room("Bedroom", "room", 5, 2.5f, 9, 5.25f, "floor_honey", wall);
            Room("Bathroom", "room", 5, 5.25f, 9, 7, "floor_honey", wall);
            Open("door", true, 0, 7, 0.95f);                    // the front door
            Open("door", false, 5, 1.25f, 0.9f);                // hall to living room
            Open("arch", true, 4, 2.5f, 1.4f);                  // living room to kitchen
            Open("door", true, 2.5f, 7, 0.9f);                  // hall to bedroom
            Open("door", true, 5.25f, 8, 0.8f);                 // bedroom to bathroom
            Open("door", true, 7, 1.2f, 0.9f);                  // the back door, from the kitchen
            Open("window", true, 0, 2.5f, 1.8f, 0.85f, 2.1f, 2);
            Open("window", false, 0, 2, 1.4f, 0.85f, 2.1f, 1);
            Open("window", false, 0, 5.5f, 1.2f, 1.0f, 2.1f, 1);
            Open("window", true, 7, 3.5f, 1.2f, 1.0f, 2.1f, 1);
            Open("window", false, 9, 3.9f, 1.4f, 0.85f, 2.1f, 1);
            Open("window", false, 9, 6.1f, 0.7f, 1.3f, 2.1f, 0);
            Open("window", false, 9, 1.25f, 0.8f, 0.85f, 2.1f, 0);
            return d;
        }

        // ------------------------------------------------------------------ the street a new game starts with

        /// <summary>A cosy lane past the first house's front gate: a turning circle at each end, six plots across the
        /// road and one either side of the house, a few cottages already standing, trees, bushes and flower beds.</summary>
        public static StreetDoc Default()
        {
            var d = new StreetDoc();
            float yc = Home.y0 - Walk - 2.5f;                   // the near sidewalk runs along the garden hedge
            d.roads.Add(new Road { id = d.NewId("road"), w = 5f, bulbA = true, bulbB = true, pts = { new Vector2(-44, yc), new Vector2(84, yc) } });
            float south = yc - 2.5f - Walk;
            string[] walls = { "F6E3C4", "E8D5E4", "D9E6EE", "F3D9CF", "E2ECD6", "F7EBD0", "E9DCCB", "DDE3F0" };
            string[] roofs = { "9A5B4E", "6F7F8F", "8A5A66", "7A6A52", "5F7A6A", "9A5B4E", "6F7F8F", "8A5A66" };
            string[] edges = { "picket", "hedge", "picket", "picket", "hedge", "picket", "hedge", "picket" };
            int n = 0;
            void Plot(string name, float x0, float y0, float x1, float y1, char face, bool cottage, bool shop = false)
            {
                var p = new Plot { id = d.NewId("plot"), name = name, x0 = x0, y0 = y0, x1 = x1, y1 = y1, face = face, edge = edges[n % 8], wall = walls[n % 8], roof = roofs[n % 8], shop = shop };
                if (cottage) p.house = Cottage(p, n % 2 == 1).ToJson();
                d.plots.Add(p); n++;
            }
            float x = -34;
            Plot("Number 2", x, south - 19, x + 17, south, 'N', true); x += 17;
            Plot("Number 4", x, south - 19, x + 17, south, 'N', false); x += 17;
            Plot("Number 6", x, south - 19, x + 17, south, 'N', true); x += 17;
            Plot("The supermarket", x, south - ShopDeep, x + 17, south, 'N', false, true); x += 17;
            Plot("Number 8", x, south - 19, x + 17, south, 'N', true); x += 17;
            Plot("Number 10", x, south - 19, x + 17, south, 'N', false);
            Plot("Number 1", -33, Home.y0, -15, Home.y0 + 19, 'S', true);
            Plot("Number 5", 41, Home.y0, 59, Home.y0 + 19, 'S', false);
            // trees along the far sidewalk's verge and in the turning circles' corners, bushes and beds between
            var rnd = new System.Random(7);
            string[] trees = { "street_tree_maple", "street_tree_cherry", "street_tree_birch" };
            int t = 0;
            for (float tx = -38; tx <= 78; tx += 14.5f) d.props.Add(new Prop { id = d.NewId("prop"), kind = trees[t++ % 3], x = tx + 4, y = Home.y0 + 1.6f + (tx < Home.x0 - 2 || tx > Home.x1 ? 0 : -1e3f), rot = rnd.Next(360) });
            d.props.RemoveAll(p => p.y < -500);
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_tree_maple", x = -53, y = yc + 11, rot = 40 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_tree_birch", x = -55, y = yc - 9, rot = 200 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_tree_cherry", x = 94, y = yc + 9, rot = 120 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_tree_maple", x = 93, y = yc - 10, rot = 300 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_bench", x = 62, y = Home.y0 + 0.9f, rot = 180 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_flowerbed", x = 65.5f, y = Home.y0 + 1.2f, rot = 0 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_flowerbed", x = -37, y = Home.y0 + 1.2f, rot = 0 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_bush_hydrangea", x = -40, y = Home.y0 + 1.4f, rot = 70 });
            d.props.Add(new Prop { id = d.NewId("prop"), kind = "street_bush_box", x = 68.5f, y = Home.y0 + 1.5f, rot = 10 });
            return d;
        }
    }
}
