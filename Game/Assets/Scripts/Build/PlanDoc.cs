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

        /// <summary>thin: a loft's floor, boards on the beams of the room below.</summary>
        public class Storey { public string id, name; public float z, h; public bool thin; public float Slab => thin ? 0.06f : 0.2f; }

        public class Room
        {
            public string id, name, storey, kind = "room";      // kind: room, hall, locked, attic, outdoor
            public float x0, y0, x1, y1;
            public string wall = "wall_cream", floor = "floor_honey", ceil = "ceiling";
            public bool trim = true;
            /// <summary>A room of a round building: nothing of it lies further than this from the building's own middle (0: a room like any other).</summary>
            public float round;
            public bool Outdoor => kind == "outdoor";
            /// <summary>No ceiling of its own: open to the underside of the building's roof ("open"), or to whatever the building has over it ("none").</summary>
            public bool Open => ceil == "open"; public bool Bare => ceil == "open" || ceil == "none";
            public float W => x1 - x0;
            public float D => y1 - y0;
            public float Side(char s) => s == 'N' ? y1 : s == 'S' ? y0 : s == 'E' ? x1 : x0;
            public void SetSide(char s, float v) { if (s == 'N') y1 = v; else if (s == 'S') y0 = v; else if (s == 'E') x1 = v; else x0 = v; }
            /// <summary>Where a side runs from and to, along its wall.</summary>
            public (float a, float b) Span(char s) => s == 'N' || s == 'S' ? (x0, x1) : (y0, y1);
            public bool Contains(float x, float y, float margin = 0) => x >= x0 + margin && x <= x1 - margin && y >= y0 + margin && y <= y1 - margin && (round <= 0 || x * x + y * y <= (round - margin) * (round - margin));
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
            public bool facade;                // a town building opened up: a window or door of its own front (it follows the outside; Town/Opened.cs)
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
            /// <summary>The stairs of an old cottage: a little narrower and steeper, but never so steep that they can't be walked (people climb slopes of up to 45 degrees; these are 38).</summary>
            public bool narrow;
            public float Wide => narrow ? 1.0f : Width; public float Deep => narrow ? 0.25f : Tread;
            public int Steps(float rise) => Mathf.Max(8, Mathf.RoundToInt(rise / (narrow ? 0.20f : 0.19f)));
        }

        /// <summary>A secret hatch in a floor with a ladder down to the storey below. (x, y) is its middle.</summary>
        /// <summary>dir: the side its ladder leans on (0 north, 1 east, 2 south, 3 west); one climbs out on the other.</summary>
        public class Hatch { public string id, storey; public float x, y; public int dir; public const float Size = 0.8f; }

        /// <summary>A lift: a shaft from the lowest storey it serves (from) up to the highest (to), with a car that
        /// rides it. (x, y) is the middle of the shaft. Each storey it serves has a door, on whichever side of the shaft
        /// that storey's entry says (N, E, S or W; south when none is set). Kinds: steel (modern, brushed steel), cage
        /// (old ironwork, with a folding gate pulled shut by hand), glass (it can also stand outside against a wall) and
        /// home (a small, slow house lift). Music: off, lift (the lift's own tune), radio:&lt;station's name&gt; or playlist
        /// (the music files in the folder songs, on the host's computer).</summary>
        public class Lift
        {
            public string id, from, to;
            public float x, y;
            public string kind = "steel", music = "lift", songs = "";
            public Dictionary<string, char> doors = new Dictionary<string, char>();
            public char DoorOn(string storey) => doors.TryGetValue(storey, out var c) ? c : 'S';
            public static readonly string[] Kinds = { "steel", "cage", "glass", "home" };
            /// <summary>"a glass lift", "an old cage lift".</summary>
            public static string ANameOf(string kind) => (kind == "cage" ? "an " : "a ") + NameOf(kind);
            public static string NameOf(string kind) => kind == "cage" ? "old cage elevator" : kind == "glass" ? "glass elevator" : kind == "home" ? "small home lift" : "modern steel lift";
            /// <summary>How wide and deep its shaft is, outside.</summary>
            public static float Size(string kind) => kind == "home" ? 1.5f : 2.0f;
            /// <summary>How wide its doorway is.</summary>
            public static float DoorW(string kind) => kind == "home" ? 0.7f : 0.9f;
            public static float DoorH(string kind) => kind == "home" ? 2.0f : 2.05f;
            public float S => Size(kind);
        }

        public List<Storey> storeys = new List<Storey>();
        public List<Room> rooms = new List<Room>();
        public List<Opening> openings = new List<Opening>();
        public List<Stair> stairs = new List<Stair>();
        public List<Hatch> hatches = new List<Hatch>();
        public List<Lift> lifts = new List<Lift>();
        /// <summary>The built stairwell, which runs through the storeys it was built for and can't be built over.</summary>
        public float[] shaft = { 11.75f, 8f, 14.25f, 14f };
        public int shaftStoreys = 4;
        /// <summary>How many storeys have been dug underneath the ones the house was built with (the stairwell starts above them).</summary>
        public int shaftFrom = 0;
        /// <summary>The roof over the top storey: "" a pitched one of tiles, "flat" a flat one to stand on.</summary>
        public string roof = "";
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
            foreach (var l in lifts) { l.x += dx; l.y += dy; }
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
            var j = new JObject { ["shaft"] = new JArray(shaft.Cast<object>().ToArray()), ["shaftStoreys"] = shaftStoreys, ["next"] = next, ["floors"] = 1 };      // (floors: 1 = counted from the street, the First floor at street level; a plan without it is from before and is carried over when read: Floors.CarryOver)
            if (!string.IsNullOrEmpty(tag)) j["tag"] = tag;
            if (roof == "flat") j["roof"] = roof;      // (left out for a pitched one, so a house reads as it always did)
            if (shaftFrom != 0) j["shaftFrom"] = shaftFrom;      // (left out when nothing is dug, so a house without basements reads as it always did)
            j["storeys"] = new JArray(storeys.Select(s => new JObject { ["id"] = s.id, ["name"] = s.name, ["z"] = s.z, ["h"] = s.h }.Also(s.thin, "thin", true)).ToArray());
            j["rooms"] = new JArray(rooms.Select(r => new JObject
            {
                ["id"] = r.id, ["name"] = r.name, ["storey"] = r.storey, ["kind"] = r.kind, ["rect"] = new JArray(r.x0, r.y0, r.x1, r.y1),
                ["wall"] = r.wall, ["floor"] = r.floor, ["ceil"] = r.ceil, ["trim"] = r.trim,
            }.Also(r.round > 0, "round", r.round)).ToArray());
            j["openings"] = new JArray(openings.Select(o => Facade(o, new JObject
            {
                ["id"] = o.id, ["storey"] = o.storey, ["kind"] = o.kind, ["axis"] = o.axis.ToString(), ["pos"] = o.pos, ["at"] = o.at, ["w"] = o.w, ["zb"] = o.zb, ["zt"] = o.zt,
                ["leaf"] = o.leaf, ["hingeB"] = o.hingeB, ["locked"] = o.locked, ["mullions"] = o.mullions, ["flip"] = o.flip,
            })).ToArray());
            j["stairs"] = new JArray(stairs.Select(s => new JObject { ["id"] = s.id, ["storey"] = s.storey, ["x"] = s.x, ["y"] = s.y, ["dir"] = s.dir }.Also(s.narrow, "narrow", true)).ToArray());
            j["hatches"] = new JArray(hatches.Select(h => new JObject { ["id"] = h.id, ["storey"] = h.storey, ["x"] = h.x, ["y"] = h.y }.Also(h.dir != 0, "dir", h.dir)).ToArray());
            // (left out when there are none, so a house without lifts reads as it always did)
            if (lifts.Count > 0)
                j["lifts"] = new JArray(lifts.Select(l =>
                {
                    var doorsJ = new JObject();
                    foreach (var kv in l.doors.OrderBy(kv => kv.Key, StringComparer.Ordinal)) doorsJ[kv.Key] = kv.Value.ToString();
                    var o = new JObject { ["id"] = l.id, ["from"] = l.from, ["to"] = l.to, ["x"] = l.x, ["y"] = l.y, ["kind"] = l.kind, ["music"] = l.music, ["doors"] = doorsJ };
                    if (!string.IsNullOrEmpty(l.songs)) o["songs"] = l.songs;
                    return o;
                }).ToArray());
            return j.ToString(Newtonsoft.Json.Formatting.None);
        }

        // (left out unless set, so a plan without any reads as it always did)
        static JObject Facade(Opening o, JObject j) { if (o.facade) j["facade"] = true; return j; }

        public static PlanDoc FromJson(string json)
        {
            var j = JObject.Parse(json);
            var d = new PlanDoc();
            if (j["shaft"] is JArray sh && sh.Count == 4) d.shaft = sh.Select(v => (float)v).ToArray();
            d.roof = (string)j["roof"] == "flat" ? "flat" : "";
            d.shaftStoreys = (int?)j["shaftStoreys"] ?? 4;
            d.shaftFrom = (int?)j["shaftFrom"] ?? 0;
            d.next = (int?)j["next"] ?? 100;
            d.tag = (string)j["tag"] ?? "";
            foreach (var s in j["storeys"] as JArray ?? new JArray()) d.storeys.Add(new Storey { id = (string)s["id"], name = (string)s["name"], z = (float)s["z"], h = (float)s["h"], thin = (bool?)s["thin"] ?? false });
            foreach (var r in j["rooms"] as JArray ?? new JArray())
            {
                var rect = (JArray)r["rect"];
                d.rooms.Add(new Room
                {
                    id = (string)r["id"], name = (string)r["name"], storey = (string)r["storey"], kind = (string)r["kind"] ?? "room",
                    x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3],
                    wall = (string)r["wall"] ?? "wall_cream", floor = (string)r["floor"] ?? "floor_honey", ceil = (string)r["ceil"] ?? "ceiling", trim = (bool?)r["trim"] ?? true, round = (float?)r["round"] ?? 0,
                });
            }
            foreach (var o in j["openings"] as JArray ?? new JArray())
                d.openings.Add(new Opening
                {
                    id = (string)o["id"], storey = (string)o["storey"], kind = (string)o["kind"] ?? "door", axis = ((string)o["axis"] ?? "x")[0], pos = (float)o["pos"], at = (float)o["at"],
                    w = (float)o["w"], zb = (float?)o["zb"] ?? 0, zt = (float?)o["zt"] ?? 2.1f, leaf = (string)o["leaf"] ?? "door_cream", hingeB = (bool?)o["hingeB"] ?? false, locked = (bool?)o["locked"] ?? false,
                    mullions = (int?)o["mullions"] ?? 0, flip = (bool?)o["flip"] ?? false, facade = (bool?)o["facade"] ?? false,
                });
            foreach (var s in j["stairs"] as JArray ?? new JArray()) d.stairs.Add(new Stair { id = (string)s["id"], storey = (string)s["storey"], x = (float)s["x"], y = (float)s["y"], dir = (int)s["dir"], narrow = (bool?)s["narrow"] ?? false });
            foreach (var h in j["hatches"] as JArray ?? new JArray()) d.hatches.Add(new Hatch { id = (string)h["id"], storey = (string)h["storey"], x = (float)h["x"], y = (float)h["y"], dir = (int?)h["dir"] ?? 0 });
            foreach (var l in j["lifts"] as JArray ?? new JArray())
            {
                var lift = new Lift
                {
                    id = (string)l["id"], from = (string)l["from"], to = (string)l["to"], x = (float)l["x"], y = (float)l["y"],
                    kind = (string)l["kind"] ?? "steel", music = (string)l["music"] ?? "lift", songs = (string)l["songs"] ?? "",
                };
                if (Array.IndexOf(Lift.Kinds, lift.kind) < 0) lift.kind = "steel";
                if (l["doors"] is JObject dj)
                    foreach (var kv in dj) { var s = (string)kv.Value; if (!string.IsNullOrEmpty(s) && "NESW".IndexOf(s[0]) >= 0) lift.doors[kv.Key] = s[0]; }
                d.lifts.Add(lift);
            }
            if (((int?)j["floors"] ?? 0) < 1) Floors.CarryOver(d);      // (saved when floors were counted from Ground: their names are carried over)
            return d;
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>Where this plan stands, when it is not on the map as it is (a town building, turned along its street):
        /// plan to world. Identity for her house and the street's.</summary>
        public Matrix4x4 frame { get => _frame ?? (FrameOf != null && tag != null && tag.StartsWith("T") ? FrameOf(tag) : null) ?? Matrix4x4.identity; set => _frame = value; }
        Matrix4x4? _frame;
        /// <summary>Where a plan stands, by its tag (a town building's: Town/Opened.cs), so every copy of it knows.</summary>
        public static Func<string, Matrix4x4?> FrameOf;
        public Vector3 ToWorld(float x, float y, float z) => frame.MultiplyPoint3x4(World(x, y, z));
        public Vector2 ToPlan(Vector3 world) => Plan(frame.inverse.MultiplyPoint3x4(world));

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
            float run = s.Steps(rise) * s.Deep, hw = s.Wide / 2;
            switch (s.dir)
            {
                case 0: return new Rect4(s.x - hw, s.y, s.x + hw, s.y + run);
                case 1: return new Rect4(s.x, s.y - hw, s.x + run, s.y + hw);
                case 2: return new Rect4(s.x - hw, s.y - run, s.x + hw, s.y);
                default: return new Rect4(s.x - run, s.y - hw, s.x, s.y + hw);
            }
        }

        public static Rect4 Footprint(Hatch h) => new Rect4(h.x - Hatch.Size / 2, h.y - Hatch.Size / 2, h.x + Hatch.Size / 2, h.y + Hatch.Size / 2);

        /// <summary>The ground a lift's shaft stands on, outside its walls.</summary>
        public static Rect4 Footprint(Lift l) => new Rect4(l.x - l.S / 2, l.y - l.S / 2, l.x + l.S / 2, l.y + l.S / 2);

        /// <summary>The storeys a lift serves, lowest first (none if either end is gone).</summary>
        public List<Storey> Served(Lift l)
        {
            int a = IndexOf(l.from), b = IndexOf(l.to);
            if (a < 0 || b < 0 || b <= a) return new List<Storey>();
            return storeys.GetRange(a, b - a + 1);
        }

        public bool Serves(Lift l, string storey) { int a = IndexOf(l.from), b = IndexOf(l.to), i = IndexOf(storey); return i >= 0 && i >= a && i <= b; }

        /// <summary>Does the lift's shaft stand on this storey: one it serves, or (out of doors) one its tower passes on
        /// its way down to the lawn?</summary>
        public bool LiftPasses(Lift l, Storey st)
        {
            int i = storeys.IndexOf(st), b = IndexOf(l.to);
            if (i < 0 || i > b) return false;
            return Serves(l, st.id) || (Outside(l) && !Underground(st));
        }

        /// <summary>Does it stand out of doors (a glass lift against an outside wall) rather than in a room?</summary>
        public bool Outside(Lift l)
        {
            var f = Footprint(l);
            return !RoomsOn(l.from).Any(r => !r.Outdoor && RectOf(r).Overlaps(f));
        }

        /// <summary>How far the outside wall stands beyond a room's line (HouseBuilder.FT).</summary>
        public const float OutWall = 0.25f;

        /// <summary>The middle of the strip a lift's door opens onto, on its side c: where you stand to wait for it.</summary>
        public static Vector2 InFront(Lift l, char c, float by)
        {
            float h = l.S / 2 + by;
            return c == 'N' ? new Vector2(l.x, l.y + h) : c == 'S' ? new Vector2(l.x, l.y - h) : c == 'E' ? new Vector2(l.x + h, l.y) : new Vector2(l.x - h, l.y);
        }

        /// <summary>The floor in front of a lift's door on side c, depth deep and as wide as the doorway and a bit.</summary>
        public static Rect4 Front(Lift l, char c, float depth)
        {
            float hw = Lift.DoorW(l.kind) / 2 + 0.15f, e = l.S / 2;
            switch (c)
            {
                case 'N': return new Rect4(l.x - hw, l.y + e, l.x + hw, l.y + e + depth);
                case 'S': return new Rect4(l.x - hw, l.y - e - depth, l.x + hw, l.y - e);
                case 'E': return new Rect4(l.x + e, l.y - hw, l.x + e + depth, l.y + hw);
                default: return new Rect4(l.x - e - depth, l.y - hw, l.x - e, l.y + hw);
            }
        }

        /// <summary>The doorways cut through the house's outside walls by glass lifts standing against them, on this
        /// storey (as openings, not kept in the plan).</summary>
        public List<Opening> LiftDoorways(string storey)
        {
            var list = new List<Opening>();
            foreach (var l in lifts)
            {
                if (!Serves(l, storey) || !Outside(l)) continue;
                char c = l.DoorOn(storey);
                float e = l.S / 2 + OutWall;
                bool ns = c == 'N' || c == 'S';
                float pos = c == 'N' ? l.y + e : c == 'S' ? l.y - e : c == 'E' ? l.x + e : l.x - e;
                list.Add(new Opening { id = l.id + "_door_" + storey, storey = storey, kind = "lift", axis = ns ? 'y' : 'x', pos = pos, at = ns ? l.x : l.y, w = Lift.DoorW(l.kind) + 0.12f, zb = 0, zt = Lift.DoorH(l.kind) + 0.06f });
            }
            return list;
        }

        /// <summary>The holes through the floor of this storey (and the ceiling of the one below): the stairwell, the
        /// tops of added flights, hatches, lift shafts passing through.</summary>
        public List<Rect4> HolesInFloor(string storey)
        {
            var holes = new List<Rect4>();
            int at = IndexOf(storey);
            if (at <= 0) return holes;
            if (at > shaftFrom && at < shaftFrom + shaftStoreys) holes.Add(Shaft);
            string below = storeys[at - 1].id;
            foreach (var s in stairs) if (s.storey == below) holes.Add(Footprint(s));
            foreach (var h in hatches) if (h.storey == storey) holes.Add(Footprint(h));
            foreach (var l in lifts) if (IndexOf(l.from) < at && IndexOf(l.to) >= at) holes.Add(Footprint(l));
            return holes;
        }

        /// <summary>Where a lift's pit is let into this storey's floor (the lowest storey it serves; its car stands level
        /// with the floor there). Only the floor: the ceiling under it stays.</summary>
        public List<Rect4> PitsIn(string storey) => lifts.Where(l => l.from == storey && !Outside(l)).Select(Footprint).ToList();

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
            openings.Concat(LiftDoorways(o.storey)).Any(x => x != o && x.storey == o.storey && x.axis == o.axis && Mathf.Abs(x.pos - o.pos) < 0.02f && Mathf.Abs(x.at - o.at) < (x.w + o.w) / 2 + 0.1f && x.zb < o.zt && x.zt > o.zb);

        /// <summary>Why this plan can't be built, or null if it can.</summary>
        public string Problem()
        {
            foreach (var s in storeys)
            {
                var rs = RoomsOn(s.id).ToList();
                for (int i = 0; i < rs.Count; i++)
                {
                    if (rs[i].W < 0.99f || rs[i].D < 0.99f) return $"{rs[i].name} would be under a meter across.";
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
    static class PlanJson { /// <summary>One thing more, only where it is so (a plan without reads as it always did).</summary>
        public static JObject Also(this JObject j, bool so, string key, JToken v) { if (so) j[key] = v; return j; } }
}
