using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The house's rooms as the plan has them (Resources/house.json): which room a point is in, its box in the world,
    /// its floor and ceiling. The plan's x and y run across and its z up; the game's world is (-x, z, -y).
    /// </summary>
    public static class HousePlan
    {
        public class Room
        {
            public string id, name, storey, storeyName, kind;
            public Bounds box;                 // in the world (a turned room: the box round it)
            /// <summary>The house it belongs to (null: hers; a street plot's id; "town:..." for a town building's).</summary>
            public string house;
            /// <summary>A room of a house that stands turned (a town building): its box where the house stands, and from the world into there.</summary>
            public bool turned; public Bounds local; public Matrix4x4 toLocal = Matrix4x4.identity;
            /// <summary>Is this point in the room (from a little under its floor to just under its ceiling)?</summary>
            public bool Holds(Vector3 world, float under = 0.4f)
            {
                if (turned && (world.x < box.min.x || world.x > box.max.x || world.z < box.min.z || world.z > box.max.z)) return false;
                var b = turned ? local : box; var p = turned ? toLocal.MultiplyPoint3x4(world) : world;
                return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z && p.y >= b.min.y - under && p.y < b.max.y - 0.02f;
            }
            /// <summary>A point of the room's floor plan (its own x and z, in the room's box) in the world.</summary>
            public Vector3 Point(float fx, float y, float fz) { var b = turned ? local : box; var p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, fx), y, Mathf.Lerp(b.min.z, b.max.z, fz)); return turned ? toLocal.inverse.MultiplyPoint3x4(p) : p; }
            public float Floor => box.min.y;
            public float Ceiling => box.max.y;
            /// <summary>"Her bedroom (upstairs)", or a name of its own for rooms that run through every storey.</summary>
            public string FullName => storey == "*" ? name : $"{name} ({storeyName.ToLowerInvariant()})";
        }

        static List<Room> _rooms;
        static List<(string name, float z, float h)> _storeys;

        /// <summary>The storeys, bottom to top.</summary>
        public static List<(string name, float z, float h)> Storeys
        {
            get
            {
                if (_storeys != null) return _storeys;
                _storeys = new List<(string, float, float)>();
                var house = Resources.Load<TextAsset>("house");
                if (house != null)
                    foreach (var s in (JArray)JObject.Parse(house.text)["storeys"]) _storeys.Add(((string)s["name"], (float)s["z"], (float)s["h"]));
                if (_storeys.Count == 0) _storeys.Add(("Downstairs", 0, 3));
                return _storeys;
            }
        }

        /// <summary>The house is now this plan (your house, built from its floor plan); null: the house as it was built.</summary>
        public static void Use(PlanDoc d)
        {
            _rooms = null; _windows = null; _storeys = null;
            if (d == null) return;
            _storeys = new List<(string, float, float)>();
            _rooms = new List<Room>();
            _windows = new List<Window>();
            foreach (var s in d.storeys)
            {
                _storeys.Add((s.name, s.z, s.h));
                foreach (var r in d.RoomsOn(s.id))
                {
                    var min = new Vector3(-r.x1, s.z, -r.y1);
                    var max = new Vector3(-r.x0, s.z + (r.Outdoor ? 2.6f : s.h), -r.y0);
                    _rooms.Add(new Room { id = r.id, name = r.name, storey = s.id, storeyName = s.name, kind = r.kind, box = new Bounds((min + max) * 0.5f, max - min) });
                }
            }
            if (d.shaftStoreys > 0 && d.storeys.Count > 0)
            {
                int low = Mathf.Clamp(d.shaftFrom, 0, d.storeys.Count - 1);
                int top = Mathf.Min(d.shaftFrom + d.shaftStoreys, d.storeys.Count) - 1;
                var min = new Vector3(-d.shaft[2], d.storeys[low].z, -d.shaft[3]);
                var max = new Vector3(-d.shaft[0], d.storeys[top].z + 1.2f, -d.shaft[1]);
                _rooms.Add(new Room { id = "Stair", name = "Stairs", storey = "*", storeyName = "*", kind = "stair", box = new Bounds((min + max) * 0.5f, max - min) });
            }
            foreach (var o in d.openings)
            {
                if (!o.IsWindow) continue;
                var st = d.StoreyOf(o.storey);
                if (st == null) continue;
                foreach (var r in d.RoomsOn(o.storey))
                {
                    if (r.Outdoor) continue;
                    bool done = false;
                    foreach (char side in o.axis == 'x' ? "EW" : "NS")
                    {
                        if (Mathf.Abs(r.Side(side) - o.pos) > 0.02f) continue;
                        var (a, b) = r.Span(side);
                        if (o.at < a || o.at > b) continue;
                        bool outside = false;
                        foreach (var (ea, eb) in d.OutsideStretches(r, side)) if (o.at > ea && o.at < eb) outside = true;
                        if (!outside) continue;
                        float z = st.z + (o.zb + o.zt) / 2f;
                        Vector3 c, inward, right;
                        switch (side)
                        {
                            case 'N': c = new Vector3(-o.at, z, -o.pos); inward = new Vector3(0, 0, 1); right = Vector3.right; break;
                            case 'S': c = new Vector3(-o.at, z, -o.pos); inward = new Vector3(0, 0, -1); right = Vector3.right; break;
                            case 'E': c = new Vector3(-o.pos, z, -o.at); inward = new Vector3(1, 0, 0); right = Vector3.forward; break;
                            default: c = new Vector3(-o.pos, z, -o.at); inward = new Vector3(-1, 0, 0); right = Vector3.forward; break;
                        }
                        _windows.Add(new Window { name = "Win_" + o.id, room = _rooms.Find(x => x.id == r.id), centre = c, inward = inward, right = right, up = Vector3.up, w = o.w, h = o.zt - o.zb, panes = o.mullions + 1 });
                        done = true; break;
                    }
                    if (done) break;
                }
            }
        }

        public static List<Room> Rooms
        {
            get
            {
                if (_rooms != null) return _rooms;
                _rooms = new List<Room>();
                var house = Resources.Load<TextAsset>("house");
                if (house == null) return _rooms;
                var j = JObject.Parse(house.text);
                var storeys = new Dictionary<string, string>();
                foreach (var s in (JArray)j["storeys"]) storeys[(string)s["id"]] = (string)s["name"];
                foreach (var r in (JArray)j["rooms"])
                {
                    var rect = (JArray)r["rect"];
                    float x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3], z = (float)r["z"], h = (float)r["h"];
                    var min = new Vector3(-x1, z, -y1);
                    var max = new Vector3(-x0, z + h, -y0);
                    string st = (string)r["storey"];
                    var b = new Bounds((min + max) * 0.5f, max - min);
                    _rooms.Add(new Room
                    {
                        id = (string)r["id"], name = (string)r["name"], storey = st, kind = (string)r["kind"],
                        storeyName = storeys.TryGetValue(st ?? "", out var sn) ? sn : st, box = b,
                    });
                }
                return _rooms;
            }
        }

        /// <summary>A window in an outside wall or the roof: where its middle is, which way is into the room, and its size.</summary>
        public class Window
        {
            public string name;
            public Room room;
            public Vector3 centre, inward, right, up;      // (right and up run across and up the glass)
            public float w, h;
            public int panes = 1;
        }

        static List<Window> _windows;

        public static List<Window> Windows
        {
            get
            {
                if (_windows != null) return _windows;
                _windows = new List<Window>();
                var house = Resources.Load<TextAsset>("house");
                if (house == null) return _windows;
                var j = JObject.Parse(house.text);
                var rects = new Dictionary<string, JArray>();
                foreach (var r in (JArray)j["rooms"]) rects[(string)r["id"]] = (JArray)r["rect"];
                foreach (var w in j["windows"] as JArray ?? new JArray())
                {
                    string id = (string)w["room"], side = (string)w["side"];
                    if (!rects.TryGetValue(id ?? "", out var rect)) continue;
                    float x0 = (float)rect[0], y0 = (float)rect[1], x1 = (float)rect[2], y1 = (float)rect[3];
                    float at = (float)w["at"], zb = (float)w["zb"], zt = (float)w["zt"], z = (zb + zt) / 2f;
                    Vector3 c, inward, right;
                    switch (side)
                    {
                        case "N": c = new Vector3(-at, z, -y1); inward = new Vector3(0, 0, 1); right = Vector3.right; break;
                        case "S": c = new Vector3(-at, z, -y0); inward = new Vector3(0, 0, -1); right = Vector3.right; break;
                        case "E": c = new Vector3(-x1, z, -at); inward = new Vector3(1, 0, 0); right = Vector3.forward; break;
                        default: c = new Vector3(-x0, z, -at); inward = new Vector3(-1, 0, 0); right = Vector3.forward; break;
                    }
                    _windows.Add(new Window
                    {
                        name = (string)w["name"], room = Rooms.Find(r => r.id == id), centre = c, inward = inward, right = right, up = Vector3.up,
                        w = (float)w["w"], h = zt - zb, panes = ((int?)w["mullions"] ?? 0) + 1,
                    });
                }
                foreach (var w in j["roofWindows"] as JArray ?? new JArray())
                {
                    var cc = (JArray)w["centre"]; var nn = (JArray)w["normal"];
                    var c = new Vector3(-(float)cc[0], (float)cc[2], -(float)cc[1]);
                    var outward = new Vector3(-(float)nn[0], (float)nn[2], -(float)nn[1]).normalized;
                    var right = Vector3.Cross(Vector3.up, outward);
                    if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
                    right.Normalize();
                    _windows.Add(new Window
                    {
                        name = (string)w["name"], room = At(c - outward * 0.5f), centre = c, inward = -outward, right = right, up = Vector3.Cross(outward, right).normalized,
                        w = (float)w["w"], h = (float)w["l"], panes = 1,
                    });
                }
                return _windows;
            }
        }

        static readonly Dictionary<string, List<Room>> _also = new Dictionary<string, List<Room>>();
        /// <summary>The rooms of another house (a street plot's, a town building's), by its key; none if it isn't up.</summary>
        /// <summary>Every room there is now: hers, and those of the other houses that are up (for the map's picture).</summary>
        public static IEnumerable<Room> EveryRoom { get { var mine = Rooms; if (mine != null) foreach (var r in mine) yield return r; foreach (var l in _also.Values) foreach (var r in l) yield return r; } }
        public static IReadOnlyList<Room> RoomsOf(string key) => key != null && _also.TryGetValue(key, out var l) ? l : (IReadOnlyList<Room>)System.Array.Empty<Room>();

        /// <summary>The rooms of another house (one on a plot of the street), so a point in it has a room too. null takes them away.</summary>
        public static void Also(string key, PlanDoc d, string houseName)
        {
            _also.Remove(key);
            if (d == null) return;
            var list = new List<Room>();
            bool turned = d.frame != Matrix4x4.identity; var inv = d.frame.inverse;
            foreach (var s in d.storeys)
                foreach (var r in d.RoomsOn(s.id))
                {
                    var min = new Vector3(-r.x1, s.z, -r.y1);
                    var max = new Vector3(-r.x0, s.z + (r.Outdoor ? 2.6f : s.h), -r.y0);
                    var lb = new Bounds((min + max) * 0.5f, max - min);
                    var room = new Room { id = r.id, name = r.name, storey = s.id, storeyName = houseName, kind = r.kind, house = key, box = lb };
                    if (turned)
                    {
                        room.turned = true; room.local = lb; room.toLocal = inv;
                        var wb = new Bounds(d.frame.MultiplyPoint3x4(lb.min), Vector3.zero);
                        for (int i = 1; i < 8; i++) wb.Encapsulate(d.frame.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z)));
                        room.box = wb;
                    }
                    list.Add(room);
                }
            _also[key] = list;
        }

        /// <summary>Every room of every house.</summary>
        public static IEnumerable<Room> Every => Everywhere();

        static IEnumerable<Room> Everywhere()
        {
            foreach (var r in Rooms) yield return r;
            foreach (var l in _also.Values) foreach (var r in l) yield return r;
        }

        /// <summary>The room a point is in (rooms of a single storey first), or null outside.</summary>
        public static Room At(Vector3 world)
        {
            Room any = null;
            foreach (var r in Everywhere())
            {
                if (!r.Holds(world)) continue;
                if (r.storey != "*") return r;
                any = any ?? r;
            }
            return any;
        }

        public static string NameAt(Vector3 world) => At(world)?.FullName ?? "Outside";
    }
}
