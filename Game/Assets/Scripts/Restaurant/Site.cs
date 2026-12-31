using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// A restaurant as it stands, read from what is there: the plot (or the big house) its Open sign is on, the building's
    /// rooms, the front door and the gate, the tables at dining height with the seats drawn up to them, the pass, the
    /// kitchen's cookers, sinks and fridge. Read again whenever something there is moved, so whatever is done to the
    /// place in build mode, diners find their way and their seats.
    /// </summary>
    public class Site
    {
        public const string SignId = "rest_open_sign", PassId = "rest_pass", RailId = "rest_ticket_rail", FasciaId = "rest_fascia";

        public class Table
        {
            public Placed p;
            public int number;
            public Vector3 centre;       // the middle of its top
            public float topY;
            public readonly List<Seat> seats = new List<Seat>();
        }

        public class Seat
        {
            public Placed p;
            public Table table;
            public int number;
            public Vector3 point;        // the seat's surface, where the hips go
            public float yaw;            // facing the table
            public Vector3 stand;        // the floor in front of it, where a diner stands before sitting
            public Vector3 place;        // the table in front of them, where their plate goes
            public string Key => p != null ? p.key : null;
        }

        public Placed sign;
        public StreetDoc.Plot plot;      // null: the big house
        public string name;
        public PlanDoc.Rect4 land;       // the plot (map metres)
        public readonly List<Bounds> rooms = new List<Bounds>();
        public Vector3 door, outward = Vector3.forward, gate, street;      // the front door; out of it; the gate; on the pavement outside
        public bool hasDoor;
        public readonly List<Table> tables = new List<Table>();
        public readonly List<Seat> seats = new List<Seat>();
        public readonly List<Cooker> cookers = new List<Cooker>();
        public readonly List<Sink> sinks = new List<Sink>();
        public readonly List<Openable> fridges = new List<Openable>(), cupboards = new List<Openable>();
        public Placed pass, rail, fascia;
        public float floorY;
        public string Key => sign != null ? sign.key : null;

        // ------------------------------------------------------------------ where

        /// <summary>Is a spot on this restaurant's land (its plot, or the big house's garden)?</summary>
        public bool OnLand(Vector3 world, float margin = 0)
        {
            var m = PlanDoc.Plan(world);
            return m.x >= land.x0 - margin && m.x <= land.x1 + margin && m.y >= land.y0 - margin && m.y <= land.y1 + margin;
        }

        /// <summary>Is a spot inside the building?</summary>
        public bool Inside(Vector3 world)
        {
            foreach (var b in rooms)
                if (world.x >= b.min.x && world.x <= b.max.x && world.z >= b.min.z && world.z <= b.max.z && world.y >= b.min.y - 0.4f && world.y < b.max.y) return true;
            return false;
        }

        /// <summary>The ways this kitchen can cook: fry (a pan and a cooker), boil (a pot, a cooker and a tap), bake (an
        /// oven and an oven dish).</summary>
        public HashSet<string> Ways()
        {
            var w = new HashSet<string>();
            if (cookers.Count == 0) return w;
            var vessels = Vessel.All.Where(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && OnLand(v.transform.position, 1f)).ToList();
            if (vessels.Any(v => v.kind == Vessel.Kind.Pan)) w.Add("fry");
            if (vessels.Any(v => v.kind == Vessel.Kind.Pot) && sinks.Count > 0) w.Add("boil");
            if (vessels.Any(v => v.kind == Vessel.Kind.Dish) && cookers.Any(HasOven)) w.Add("bake");
            if (vessels.Count(v => v.kind == Vessel.Kind.Plate || v.kind == Vessel.Kind.Bowl) == 0) w.Clear();      // nothing to serve on
            return w;
        }

        static bool HasOven(Cooker c)
        {
            var o = c.GetComponent<Openable>();
            return o != null && c.RingCount > 1 && o.Parts.Any(p => p.kind == "flap" || p.name.Contains("oven") || p.kind == "lid");
        }

        /// <summary>Where the pass is: the pass itself, else the kitchen worktop nearest the dining room.</summary>
        public Vector3 PassPoint
        {
            get
            {
                if (pass != null) { var b = pass.Bounds; return new Vector3(b.center.x, b.min.y + 0.95f, b.center.z); }
                if (cookers.Count > 0) return cookers[0].transform.position + Vector3.up * 0.95f;
                return door;
            }
        }

        /// <summary>Where dirty plates come back to: in and beside the restaurant's sink.</summary>
        public Vector3 WashSpot(int n)
        {
            var s = sinks.FirstOrDefault();
            if (s == null) return PassPoint + Vector3.up * (0.03f * n);
            var basin = s.Basin;
            return basin + Vector3.up * (0.025f * n + 0.01f);
        }

        // ------------------------------------------------------------------ reading it

        static Dictionary<string, string> _cats;
        public static string Category(string catalogueId)
        {
            if (catalogueId == null) return null;
            if (_cats == null)
            {
                _cats = new Dictionary<string, string>();
                var text = Resources.Load<TextAsset>("catalogue");
                if (text != null)
                    foreach (var it in (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(text.text)["items"])
                        _cats[(string)it["id"]] = (string)it["cat"];
            }
            int at = catalogueId.IndexOf('@');
            if (at >= 0) catalogueId = catalogueId.Substring(0, at);
            return _cats.TryGetValue(catalogueId, out var c) ? c : null;
        }

        static readonly System.Text.RegularExpressions.Regex NotADiningSeat = new System.Text.RegularExpressions.Regex("sofa|bed|hammock|beanbag|toilet|cushion|swing|hot_tub|lounge|rocking|egg_chair|barbershop|gaming|office|pouf|ottoman|rede|cadeira_balanco|deck_chair");

        /// <summary>Reads the restaurant whose Open sign this is (null if the sign isn't on a plot or at the big house).</summary>
        public static Site Read(Placed sign)
        {
            if (sign == null) return null;
            var s = new Site { sign = sign };
            var m = PlanDoc.Plan(sign.transform.position);
            s.plot = Street.PlotAt(m);
            PlanDoc plan = null;
            if (s.plot != null)
            {
                if (s.plot.shop) return null;
                s.land = s.plot.Rect;
                s.name = s.plot.name;
                plan = s.plot.Doc;
                var front = s.plot.Front();
                var outM = s.plot.Out;
                s.outward = new Vector3(-outM.x, 0, -outM.y);
                if (front.HasValue) { s.door = PlanDoc.World(front.Value.x, front.Value.y, 0); s.hasDoor = true; }
                var g = s.plot.Gate;
                s.gate = PlanDoc.World(g.x, g.y, StreetDoc.GroundZ);
                s.street = s.gate + s.outward * 2.2f;
                if (plan != null)
                    foreach (var st in plan.storeys)
                        foreach (var r in plan.RoomsOn(st.id))
                        {
                            if (r.Outdoor) continue;
                            var min = new Vector3(-r.x1, st.z, -r.y1); var max = new Vector3(-r.x0, st.z + st.h, -r.y0);
                            var b = new Bounds((min + max) / 2, max - min);
                            s.rooms.Add(b);
                        }
            }
            else
            {
                var h = StreetDoc.Home;
                if (!(m.x > h.x0 && m.x < h.x1 && m.y > h.y0 && m.y < h.y1)) return null;
                s.land = h;
                s.name = "the house";
                foreach (var r in HousePlan.Rooms) s.rooms.Add(r.box);
                var hg = StreetBuilder.HomeGate;
                s.gate = PlanDoc.World(hg.x, hg.y, StreetDoc.GroundZ);
                s.outward = new Vector3(0, 0, 1);      // (the big house's gate faces the road to the south: map -y is world +z)
                s.street = s.gate + s.outward * 2.2f;
                if (Kitchen.FrontDoor(out var d, out var o)) { s.door = d; s.outward = o; s.hasDoor = true; }
            }
            if (!s.hasDoor) { s.door = s.gate - s.outward * 3f; }
            s.floorY = s.door.y;
            s.Gather();
            return s;
        }

        void Gather()
        {
            var here = Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && p.catalogueId != null && OnLand(p.transform.position)).ToList();
            foreach (var p in here)
            {
                if (p.catalogueId == PassId && pass == null) pass = p;
                else if (p.catalogueId == RailId && rail == null) rail = p;
                else if (p.catalogueId == FasciaId && fascia == null) fascia = p;
            }
            foreach (var c in Cooker.All) if (c != null && c.isActiveAndEnabled && OnLand(c.transform.position)) cookers.Add(c);
            foreach (var k in Sink.All) if (k != null && k.isActiveAndEnabled && OnLand(k.transform.position) && Inside(k.transform.position + Vector3.up * 0.5f)) sinks.Add(k);
            foreach (var o in Openable.All)
            {
                if (o == null || !o.gameObject.activeInHierarchy || o.Model == null || !OnLand(o.transform.position)) continue;
                if (o.Model.Contains("fridge") || o.Model.Contains("icebox")) fridges.Add(o);
                else if (o.Model.Contains("pantry") || o.Model.StartsWith("kitchen_")) cupboards.Add(o);
            }
            // the sink and cooker nearest the pass first
            var pp = PassPoint;
            cookers.Sort((a, b) => (a.transform.position - pp).sqrMagnitude.CompareTo((b.transform.position - pp).sqrMagnitude));
            sinks.Sort((a, b) => (a.transform.position - pp).sqrMagnitude.CompareTo((b.transform.position - pp).sqrMagnitude));

            // tables at dining height, inside
            int tn = 0;
            foreach (var p in here.Where(p => Category(p.catalogueId) == "tables").OrderBy(p => (p.transform.position - door).sqrMagnitude))
            {
                var b = p.Bounds;
                float top = b.max.y - b.min.y;
                if (top < 0.6f || top > 1.05f || !Inside(b.center)) continue;
                tables.Add(new Table { p = p, number = ++tn, centre = new Vector3(b.center.x, b.max.y, b.center.z), topY = b.max.y });
            }
            // the seats drawn up to them
            var taken = new HashSet<Placed>();
            foreach (var p in here.Where(p => World.Seats.CanSitOn(p.catalogueId) && !NotADiningSeat.IsMatch(p.catalogueId)))
            {
                var b = p.Bounds;
                if (!Inside(b.center)) continue;
                Table best = null; float bestD = 0.75f;
                foreach (var t in tables)
                {
                    var tb = t.p.Bounds;
                    var c = new Vector3(Mathf.Clamp(b.center.x, tb.min.x, tb.max.x), 0, Mathf.Clamp(b.center.z, tb.min.z, tb.max.z));
                    float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(b.center.x, b.center.z)) - Mathf.Min(b.extents.x, b.extents.z);
                    if (d < bestD) { bestD = d; best = t; }
                }
                if (best == null || !taken.Add(p)) continue;
                var sh = World.Seats.Read(p.transform);
                Vector3 point = sh.ok ? p.transform.TransformPoint(sh.seat) : new Vector3(b.center.x, b.min.y + 0.45f, b.center.z);
                var to = best.centre - point; to.y = 0;
                if (to.sqrMagnitude < 1e-4f) to = Vector3.forward;
                var dir = to.normalized;
                var seat = new Seat
                {
                    p = p, table = best, point = point, yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg,
                    stand = new Vector3(point.x, b.min.y, point.z) - dir * 0.55f,
                };
                // the table edge in front of them, a little in from it: where their plate goes
                var tbb = best.p.Bounds;
                var edge = point + dir * 0.2f;
                for (float k = 0; k < 1.2f; k += 0.04f) { var q = point + dir * k; if (q.x > tbb.min.x && q.x < tbb.max.x && q.z > tbb.min.z && q.z < tbb.max.z) { edge = q; break; } }
                seat.place = new Vector3(edge.x, best.topY, edge.z) + dir * 0.2f;
                best.seats.Add(seat);
            }
            // a table nobody can sit at isn't one
            tables.RemoveAll(t => t.seats.Count == 0);
            int sn = 0;
            for (int i = 0; i < tables.Count; i++)
            {
                tables[i].number = i + 1;
                foreach (var st in tables[i].seats) { st.number = ++sn; seats.Add(st); }
            }
        }

        public Seat SeatOf(string key) => seats.FirstOrDefault(s => s.Key == key);

        public override string ToString() => $"{name}: {tables.Count} tables, {seats.Count} seats, {cookers.Count} stoves, {sinks.Count} sinks, {fridges.Count} fridges, pass {(pass != null ? "yes" : "no")}, rail {(rail != null ? "yes" : "no")}, door {(hasDoor ? "yes" : "no")}, cooks {string.Join("/", Ways())}";
    }
}

