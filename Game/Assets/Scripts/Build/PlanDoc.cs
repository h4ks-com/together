using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// A house as a floor plan that can be changed: storeys, the rooms on each (rectangles), the openings in the walls
    /// (doors, archways, windows and the secret doors), stairs added between storeys and hatches in floors. "Your
    /// house" is one of these, begun as a copy of the house as it was built; HouseBuilder makes the real walls from it.
    /// The plan's x and y run across the ground and z up, in metres; the game's world is (-x, z, -y). North is +y.
    /// </summary>
    public class PlanDoc
    {
        public const float Grid = 0.25f;
        public const float T = 0.08f;           // each room's own wall panel; a wall between two rooms is two of them

        public class Storey { public string id, name; public float z, h; }

        public class Room
        {
            public string id, name, storey, kind = "room";      // kind: room, hall, locked, attic, outdoor
            public float x0, y0, x1, y1;
            public string wall = "wall_cream", floor = "floor_honey", ceil = "ceiling";
            public bool trim = true;
            public bool Outdoor => kind == "outdoor";
            public float W => x1 - x0;
            public float D => y1 - y0;
            public float Side(char s) => s == 'N' ? y1 : s == 'S' ? y0 : s == 'E' ? x1 : x0;
            public void SetSide(char s, float v) { if (s == 'N') y1 = v; else if (s == 'S') y0 = v; else if (s == 'E') x1 = v; else x0 = v; }
            /// <summary>Where a side runs from and to, along its wall.</summary>
            public (float a, float b) Span(char s) => s == 'N' || s == 'S' ? (x0, x1) : (y0, y1);
            public bool Contains(float x, float y, float margin = 0) => x >= x0 + margin && x <= x1 - margin && y >= y0 + margin && y <= y1 - margin;
        }

        /// <summary>A hole in a wall and what fills it. The wall is the line x = pos (axis 'x', running along y) or
        /// y = pos (axis 'y', running along x); the hole is centred at `at` along it, w wide, from zb to zt above the floor.</summary>
        public class Opening
        {
            public string id, storey;
            public string kind = "door";       // door, arch, open, window, bookcase, panel, mirror, walkthrough
            public char axis = 'x';
            public float pos, at, w = 0.9f, zb, zt = 2.1f;
            public string leaf = "door_cream";
            public bool hingeB, locked;
            public int mullions;
            public bool flip;                  // which room a one-sided secret door shows its face to
            public bool Secret => kind == "bookcase" || kind == "panel" || kind == "mirror" || kind == "walkthrough";
            public bool IsWindow => kind == "window";
        }

        /// <summary>A straight flight added in the builder, from its storey up to the next. (x, y) is the foot of the
        /// flight's middle; dir is the way it climbs: 0 north, 1 east, 2 south, 3 west.</summary>
        public class Stair
        {
            public string id, storey;
            public float x, y;
            public int dir;
            public const float Width = 1.1f, Tread = 0.27f;
        }

        /// <summary>A secret hatch in a floor with a ladder down to the storey below. (x, y) is its middle.</summary>
        public class Hatch { public string id, storey; public float x, y; public const float Size = 0.8f; }

        public List<Storey> storeys = new List<Storey>();
        public List<Room> rooms = new List<Room>();
        public List<Opening> openings = new List<Opening>();
        public List<Stair> stairs = new List<Stair>();
        public List<Hatch> hatches = new List<Hatch>();
        /// <summary>The built stairwell, which runs through the storeys it was built for and can't be built over.</summary>
        public float[] shaft = { 11.75f, 8f, 14.25f, 14f };
        public int shaftStoreys = 4;
        /// <summary>How many storeys have been dug underneath the ones the house was built with (the stairwell starts above them).</summary>
        public int shaftFrom = 0;
        public int next = 1;
        /// <summary>Put before every name this plan gives out, so two houses never share one (a house on the street has its plot's).</summary>
        public string tag = "";

        /// <summary>The house as built stands on this much ground; the garden runs out to the hedge.</summary>
        static Rect4 _foot = new Rect4(0, 0, 26, 21);
        static readonly Rect4 HomePlot = new Rect4(-13.2f, -13.2f, 39.2f, 35.2f);
        /// <summary>Set while the house on a plot of the street is being planned: the land its rooms may stand on.</summary>
        public static Rect4? SiteLand;
        public static Rect4 Foot { get => SiteLand ?? _foot; set => _foot = value; }
        public static Rect4 Plot => SiteLand ?? HomePlot;
        /// <summary>The underside of the lawn (the garden is a step below the ground floor).</summary>
        public const float LawnUnder = -0.45f;

        public bool Underground(Storey s) => s != null && s.z < -0.5f;
        public static bool UnderGarden(Room r) => r.x0 < Foot.x0 - 0.01f || r.y0 < Foot.y0 - 0.01f || r.x1 > Foot.x1 + 0.01f || r.y1 > Foot.y1 + 0.01f;

        /// <summary>How high a room's ceiling is: its storey's height, except that a basement room reaching out under
        /// the garden stays under the lawn.</summary>
        public float HeightOf(Room r)
        {
            var s = StoreyOf(r.storey);
            if (s == null) return 2.8f;
            if (Underground(s) && UnderGarden(r) && s.z + s.h + 0.1f > LawnUnder - 0.02f) return LawnUnder - 0.14f - s.z;
            return s.h;
        }

        public Storey StoreyOf(string id) => storeys.FirstOrDefault(s => s.id == id);
        public int IndexOf(string storey) => storeys.FindIndex(s => s.id == storey);
        public IEnumerable<Room> RoomsOn(string storey) => rooms.Where(r => r.storey == storey);
        public Room RoomAt(string storey, float x, float y) => rooms.FirstOrDefault(r => r.storey == storey && r.Contains(x, y));
        public bool ShaftOn(string storey) => IndexOf(storey) >= shaftFrom && IndexOf(storey) < shaftFrom + shaftStoreys;
        public string NewId(string prefix) => tag + prefix + (next++);

        /// <summary>Moves the whole plan across the ground (a house going with its plot).</summary>
        public void Shift(float dx, float dy)
        {
            foreach (var r in rooms) { r.x0 += dx; r.x1 += dx; r.y0 += dy; r.y1 += dy; }
            foreach (var o in openings) { if (o.axis == 'y') { o.pos += dy; o.at += dx; } else { o.pos += dx; o.at += dy; } }
            foreach (var s in stairs) { s.x += dx; s.y += dy; }
            foreach (var h in hatches) { h.x += dx; h.y += dy; }
        }

        public static float Snap(float v) => Mathf.Round(v / Grid) * Grid;
        public static Vector3 World(float x, float y, float z) => new Vector3(-x, z, -y);
        public static Vector2 Plan(Vector3 world) => new Vector2(-world.x, -world.z);

        // ------------------------------------------------------------------ from the house as built

        static PlanDoc _built;

        /// <summary>The house as it was built, as a plan (a fresh copy each time).</summary>
        public static PlanDoc Built()
        {
            if (_built == null)
            {
                var text = Resources.Load<TextAsset>("house_plan");
                _built = text != null ? FromBuiltJson(JObject.Parse(text.text)) : new PlanDoc();
            }
            return FromJson(_built.ToJson());
        }

        static PlanDoc FromBuiltJson(JObject j)
        {
            var d = new PlanDoc();
            var sh = j["stair"]?["rect"] as JArray;
            if (sh != null) d.shaft = sh.Select(v => (float)v).ToArray();
            int n = 0;
            foreach (var st in (JArray)j["storeys"])
            {
                var s = new Storey { id = (string)st["id"], name = (string)st["name"], z = (float)st["z"], h = (float)st["h"] };
                d.storeys.Add(s);
                foreach (var r in st["rooms"] as JArray ?? new JArray())
                {
                    var rect = (JArray)r["rect"];
                    string kind = (string)r["kind"] ?? "room";
                    d.rooms.Add(new Room
                    {
                        id = (string)r["id"], name = (string)r["name"], storey = s.id, kind = kind,
                        x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3],
                        wall = (string)r["wall"] ?? (kind == "attic" ? "wall_attic" : "wall_cream"),
                        floor = (string)r["floor"] ?? (kind == "attic" ? "floor_attic" : "floor_honey"),
                        ceil = (string)r["ceil"] ?? (kind == "attic" ? "ceiling_attic" : "ceiling"),
                        trim = (bool?)r["trim"] ?? false,
                    });
                }
            }
            d.shaftStoreys = d.storeys.Count;
            if (j["footprint"] is JArray fp && fp.Count == 2) Foot = new Rect4(0, 0, (float)fp[0], (float)fp[1]);
            foreach (var st in (JArray)j["storeys"])
            {
                string sid = (string)st["id"];
                float sh2 = (float)st["h"];
                foreach (var c in st["connections"] as JArray ?? new JArray())
                {
                    var a = d.rooms.FirstOrDefault(r => r.id == (string)c["a"]);
                    if (a == null) continue;
                    string b = (string)c["b"], kind = (string)c["kind"] ?? "door", name = (string)c["name"];
                    char side;
                    if (b == "OUT") side = ((string)c["side"])[0];
                    else
                    {
                        float[] other = b == "STAIR" ? d.shaft : d.rooms.Where(r => r.id == b).Select(r => new[] { r.x0, r.y0, r.x1, r.y1 }).FirstOrDefault();
                        if (other == null) continue;
                        side = Mathf.Abs(a.x1 - other[0]) < 0.01f ? 'E' : Mathf.Abs(a.x0 - other[2]) < 0.01f ? 'W' : Mathf.Abs(a.y1 - other[1]) < 0.01f ? 'N' : 'S';
                    }
                    var o = new Opening
                    {
                        id = name ?? "Opening" + (n++), storey = sid, axis = side == 'E' || side == 'W' ? 'x' : 'y', pos = a.Side(side),
                        at = (float)c["at"], w = (float)c["w"], zb = 0, zt = (float?)c["zt"] ?? sh2,
                        kind = kind == "door" ? "door" : kind == "open" ? "open" : kind == "existing" && name != "Balcony_Door" ? "door" : "arch",
                        leaf = (string)c["leaf"] ?? (name == "Door_Front" ? "door_front" : name == "Door_Locked" ? "door_locked" : name == "Door_Bedroom" ? "door_blush" : "door_cream"), hingeB = (string)c["hinge"] == "b",
                        locked = name == "Door_Locked",
                    };
                    d.openings.Add(o);
                }
                foreach (var w in st["windows"] as JArray ?? new JArray())
                {
                    var a = d.rooms.FirstOrDefault(r => r.id == (string)w["room"]);
                    if (a == null) continue;
                    char side = ((string)w["side"])[0];
                    d.openings.Add(new Opening
                    {
                        id = "Win" + (n++), storey = sid, kind = "window", axis = side == 'E' || side == 'W' ? 'x' : 'y', pos = a.Side(side),
                        at = (float)w["at"], w = (float)w["w"], zb = (float)w["zb"], zt = (float)w["zt"], mullions = (int?)w["mullions"] ?? (((float)w["w"]) > 1.2f ? 1 : 0),
                    });
                }
            }
            d.next = 100;
            return d;
        }

        // ------------------------------------------------------------------ reading and writing

        public string ToJson()
        {
            var j = new JObject { ["shaft"] = new JArray(shaft.Cast<object>().ToArray()), ["shaftStoreys"] = shaftStoreys, ["next"] = next };
            if (!string.IsNullOrEmpty(tag)) j["tag"] = tag;
            if (shaftFrom != 0) j["shaftFrom"] = shaftFrom;      // (left out when nothing is dug, so a house without basements reads as it always did)
            j["storeys"] = new JArray(storeys.Select(s => new JObject { ["id"] = s.id, ["name"] = s.name, ["z"] = s.z, ["h"] = s.h }).ToArray());
            j["rooms"] = new JArray(rooms.Select(r => new JObject
            {
                ["id"] = r.id, ["name"] = r.name, ["storey"] = r.storey, ["kind"] = r.kind, ["rect"] = new JArray(r.x0, r.y0, r.x1, r.y1),
                ["wall"] = r.wall, ["floor"] = r.floor, ["ceil"] = r.ceil, ["trim"] = r.trim,
            }).ToArray());
            j["openings"] = new JArray(openings.Select(o => new JObject
            {
                ["id"] = o.id, ["storey"] = o.storey, ["kind"] = o.kind, ["axis"] = o.axis.ToString(), ["pos"] = o.pos, ["at"] = o.at, ["w"] = o.w, ["zb"] = o.zb, ["zt"] = o.zt,
                ["leaf"] = o.leaf, ["hingeB"] = o.hingeB, ["locked"] = o.locked, ["mullions"] = o.mullions, ["flip"] = o.flip,
            }).ToArray());
            j["stairs"] = new JArray(stairs.Select(s => new JObject { ["id"] = s.id, ["storey"] = s.storey, ["x"] = s.x, ["y"] = s.y, ["dir"] = s.dir }).ToArray());
            j["hatches"] = new JArray(hatches.Select(h => new JObject { ["id"] = h.id, ["storey"] = h.storey, ["x"] = h.x, ["y"] = h.y }).ToArray());
            return j.ToString(Newtonsoft.Json.Formatting.None);
        }

        public static PlanDoc FromJson(string json)
        {
            var j = JObject.Parse(json);
            var d = new PlanDoc();
            if (j["shaft"] is JArray sh && sh.Count == 4) d.shaft = sh.Select(v => (float)v).ToArray();
            d.shaftStoreys = (int?)j["shaftStoreys"] ?? 4;
            d.shaftFrom = (int?)j["shaftFrom"] ?? 0;
            d.next = (int?)j["next"] ?? 100;
            d.tag = (string)j["tag"] ?? "";
            foreach (var s in j["storeys"] as JArray ?? new JArray()) d.storeys.Add(new Storey { id = (string)s["id"], name = (string)s["name"], z = (float)s["z"], h = (float)s["h"] });
            foreach (var r in j["rooms"] as JArray ?? new JArray())
            {
                var rect = (JArray)r["rect"];
                d.rooms.Add(new Room
                {
                    id = (string)r["id"], name = (string)r["name"], storey = (string)r["storey"], kind = (string)r["kind"] ?? "room",
                    x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3],
                    wall = (string)r["wall"] ?? "wall_cream", floor = (string)r["floor"] ?? "floor_honey", ceil = (string)r["ceil"] ?? "ceiling", trim = (bool?)r["trim"] ?? true,
                });
            }
            foreach (var o in j["openings"] as JArray ?? new JArray())
                d.openings.Add(new Opening
                {
                    id = (string)o["id"], storey = (string)o["storey"], kind = (string)o["kind"] ?? "door", axis = ((string)o["axis"] ?? "x")[0], pos = (float)o["pos"], at = (float)o["at"],
                    w = (float)o["w"], zb = (float?)o["zb"] ?? 0, zt = (float?)o["zt"] ?? 2.1f, leaf = (string)o["leaf"] ?? "door_cream", hingeB = (bool?)o["hingeB"] ?? false, locked = (bool?)o["locked"] ?? false,
                    mullions = (int?)o["mullions"] ?? 0, flip = (bool?)o["flip"] ?? false,
                });
            foreach (var s in j["stairs"] as JArray ?? new JArray()) d.stairs.Add(new Stair { id = (string)s["id"], storey = (string)s["storey"], x = (float)s["x"], y = (float)s["y"], dir = (int)s["dir"] });
            foreach (var h in j["hatches"] as JArray ?? new JArray()) d.hatches.Add(new Hatch { id = (string)h["id"], storey = (string)h["storey"], x = (float)h["x"], y = (float)h["y"] });
            return d;
        }

        // ------------------------------------------------------------------ geometry

        public struct Rect4
        {
            public float x0, y0, x1, y1;
            public Rect4(float x0, float y0, float x1, float y1) { this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
            public bool Overlaps(Rect4 o, float eps = 0.01f) => x0 < o.x1 - eps && x1 > o.x0 + eps && y0 < o.y1 - eps && y1 > o.y0 + eps;
            public bool Valid => x1 - x0 > 0.005f && y1 - y0 > 0.005f;
        }

        public static Rect4 RectOf(Room r) => new Rect4(r.x0, r.y0, r.x1, r.y1);
        public Rect4 Shaft => new Rect4(shaft[0], shaft[1], shaft[2], shaft[3]);

        /// <summary>The ground a flight covers (its treads), as a rectangle.</summary>
        public Rect4 Footprint(Stair s)
        {
            int at = IndexOf(s.storey);
            float rise = at >= 0 && at + 1 < storeys.Count ? storeys[at + 1].z - storeys[at].z : 3.3f;
            int steps = Mathf.Max(8, Mathf.RoundToInt(rise / 0.19f));
            float run = steps * Stair.Tread, hw = Stair.Width / 2;
            switch (s.dir)
            {
                case 0: return new Rect4(s.x - hw, s.y, s.x + hw, s.y + run);
                case 1: return new Rect4(s.x, s.y - hw, s.x + run, s.y + hw);
                case 2: return new Rect4(s.x - hw, s.y - run, s.x + hw, s.y);
                default: return new Rect4(s.x - run, s.y - hw, s.x, s.y + hw);
            }
        }

        public static Rect4 Footprint(Hatch h) => new Rect4(h.x - Hatch.Size / 2, h.y - Hatch.Size / 2, h.x + Hatch.Size / 2, h.y + Hatch.Size / 2);

        /// <summary>The holes through the floor of this storey (and the ceiling of the one below): the stairwell, the
        /// tops of added flights, hatches.</summary>
        public List<Rect4> HolesInFloor(string storey)
        {
            var holes = new List<Rect4>();
            int at = IndexOf(storey);
            if (at <= 0) return holes;
            if (at > shaftFrom && at < shaftFrom + shaftStoreys) holes.Add(Shaft);
            string below = storeys[at - 1].id;
            foreach (var s in stairs) if (s.storey == below) holes.Add(Footprint(s));
            foreach (var h in hatches) if (h.storey == storey) holes.Add(Footprint(h));
            return holes;
        }

        /// <summary>A rectangle with holes cut out of it, as rectangles.</summary>
        public static List<Rect4> Cut(Rect4 whole, IEnumerable<Rect4> holes)
        {
            var parts = new List<Rect4> { whole };
            foreach (var h in holes)
            {
                var next = new List<Rect4>();
                foreach (var p in parts)
                {
                    if (!p.Overlaps(h, 0.001f)) { next.Add(p); continue; }
                    // below, above, left and right of the hole
                    if (h.y0 > p.y0) next.Add(new Rect4(p.x0, p.y0, p.x1, Mathf.Min(h.y0, p.y1)));
                    if (h.y1 < p.y1) next.Add(new Rect4(p.x0, Mathf.Max(h.y1, p.y0), p.x1, p.y1));
                    float ya = Mathf.Max(p.y0, h.y0), yb = Mathf.Min(p.y1, h.y1);
                    if (h.x0 > p.x0) next.Add(new Rect4(p.x0, ya, Mathf.Min(h.x0, p.x1), yb));
                    if (h.x1 < p.x1) next.Add(new Rect4(Mathf.Max(h.x1, p.x0), ya, p.x1, yb));
                }
                parts = next.Where(r => r.Valid).ToList();
            }
            return parts;
        }

        /// <summary>The openings in one side of a room: those on its wall's line, within its span.</summary>
        public List<Opening> OpeningsIn(Room r, char side)
        {
            char axis = side == 'E' || side == 'W' ? 'x' : 'y';
            float pos = r.Side(side);
            var (a, b) = r.Span(side);
            return openings.Where(o => o.storey == r.storey && o.axis == axis && Mathf.Abs(o.pos - pos) < 0.02f && o.at + o.w / 2 > a + 0.01f && o.at - o.w / 2 < b - 0.01f).OrderBy(o => o.at).ToList();
        }

        /// <summary>The stretches of one side of a room that have nothing indoors beyond them (an outside wall).</summary>
        public List<(float a, float b)> OutsideStretches(Room r, char side)
        {
            float pos = r.Side(side);
            var (a, b) = r.Span(side);
            var spans = new List<(float, float)> { (a, b) };
            var others = RoomsOn(r.storey).Where(o => o != r && !o.Outdoor).Select(RectOf).ToList();
            if (ShaftOn(r.storey)) others.Add(Shaft);
            foreach (var o in others)
            {
                bool touches = side == 'N' ? Mathf.Abs(o.y0 - pos) < 0.02f : side == 'S' ? Mathf.Abs(o.y1 - pos) < 0.02f : side == 'E' ? Mathf.Abs(o.x0 - pos) < 0.02f : Mathf.Abs(o.x1 - pos) < 0.02f;
                if (!touches) continue;
                float oa = side == 'N' || side == 'S' ? o.x0 : o.y0, ob = side == 'N' || side == 'S' ? o.x1 : o.y1;
                var next = new List<(float, float)>();
                foreach (var (sa, sb) in spans)
                {
                    if (ob <= sa + 0.001f || oa >= sb - 0.001f) { next.Add((sa, sb)); continue; }
                    if (oa > sa + 0.001f) next.Add((sa, oa));
                    if (ob < sb - 0.001f) next.Add((ob, sb));
                }
                spans = next;
            }
            return spans;
        }

        /// <summary>Is there a wall along this line here (some room's edge runs through the whole opening)?</summary>
        public bool OnAWall(Opening o)
        {
            foreach (var r in RoomsOn(o.storey))
            {
                if (r.Outdoor) continue;
                foreach (char side in o.axis == 'x' ? "EW" : "NS")
                {
                    if (Mathf.Abs(r.Side(side) - o.pos) > 0.02f) continue;
                    var (a, b) = r.Span(side);
                    if (o.at - o.w / 2 >= a + 0.05f && o.at + o.w / 2 <= b - 0.05f) return true;
                }
            }
            return false;
        }

        public bool Collides(Opening o) =>
            openings.Any(x => x != o && x.storey == o.storey && x.axis == o.axis && Mathf.Abs(x.pos - o.pos) < 0.02f && Mathf.Abs(x.at - o.at) < (x.w + o.w) / 2 + 0.1f && x.zb < o.zt && x.zt > o.zb);

        /// <summary>Why this plan can't be built, or null if it can.</summary>
        public string Problem()
        {
            foreach (var s in storeys)
            {
                var rs = RoomsOn(s.id).ToList();
                for (int i = 0; i < rs.Count; i++)
                {
                    if (rs[i].W < 0.99f || rs[i].D < 0.99f) return $"{rs[i].name} would be under a metre across.";
                    if (rs[i].x0 < Plot.x0 - 0.01f || rs[i].y0 < Plot.y0 - 0.01f || rs[i].x1 > Plot.x1 + 0.01f || rs[i].y1 > Plot.y1 + 0.01f) return $"{rs[i].name} would go past the garden hedge.";
                    if (rs[i].Outdoor && Underground(s)) return $"{rs[i].name} is underground: it can't be outdoors.";
                    if (ShaftOn(s.id) && RectOf(rs[i]).Overlaps(Shaft) && rs[i].kind != "attic") return $"{rs[i].name} would be built over the stairs.";
                    for (int k = i + 1; k < rs.Count; k++)
                        if (RectOf(rs[i]).Overlaps(RectOf(rs[k]))) return $"{rs[i].name} and {rs[k].name} would overlap.";
                }
            }
            return null;
        }

        /// <summary>Takes away doors and windows that are no longer in any wall (their wall was moved or removed). Returns how many.</summary>
        public int DropStrays() => openings.RemoveAll(o => !OnAWall(o));
    }
}
