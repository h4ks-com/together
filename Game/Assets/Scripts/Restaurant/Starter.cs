using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// A starter restaurant for a plot of the street, in one click: a building with a dining room at the front, a kitchen
    /// behind it (with a hatch to pass plates through) and a store room, then furnished with ordinary catalogue things
    /// (tables with chairs and places laid, flowers, lamps, pictures; the kitchen's fridge, cupboards, sink, cooker and
    /// stove, boards, pans, plates; the Open sign in the front window, the name board over the door, the ticket rail).
    /// All of it is changed afterwards in build mode like any house, and the restaurant is read from whatever is there.
    /// </summary>
    public static class Starter
    {
        const float W = 10, D = 10, H = 2.8f;

        static readonly string[] Names =
        {
            "The Copper Ladle", "Bramble & Thyme", "The Little Larder", "Hearth & Honey", "The Tin Spoon", "Saffron Lane Kitchen",
            "The Gingham Table", "Pickle & Plum", "The Rolling Pin", "Marigold Kitchen", "The Wren's Nest", "Clove & Cobble",
        };

        /// <summary>Why a plot can't take one (null: it can).</summary>
        public static string Fits(StreetDoc.Plot p)
        {
            if (p == null) return "Choose a plot first.";
            if (p.shop) return "That's the store's plot.";
            if (p.house != null) return "There's a house on this plot already: take it away first, or put the sign in it.";
            bool ns = p.face == 'N' || p.face == 'S';
            float across = ns ? p.W : p.D, deep = ns ? p.D : p.W;
            if (across < W + 0.5f || deep < D + 2f) return $"The plot is too small for a restaurant ({across:0.#} by {deep:0.#} m; it needs {W + 0.5f:0.#} by {D + 2f:0.#}).";
            // nothing of somebody's is built over: what stands where the building and its doorstep would go must be moved first
            // (a plot of the street as it is; a plot only being thought about has no things yet)
            if (p.id != null && Street.Doc != null && Street.Doc.plots.Any(x => x.id == p.id))
            {
                int n = InTheWay(p).Count;
                if (n > 0) return n == 1 ? "Something is standing where the restaurant would go. Move it off that part of the plot first." : $"{n} things are standing where the restaurant would go. Move them off that part of the plot first.";
            }
            return null;
        }

        /// <summary>What stands where the building (and a meter round it) would go on a plot.</summary>
        public static List<Together.Build.Placed> InTheWay(StreetDoc.Plot p)
        {
            var f = FrameOf(p); Vector2 a = f.M(-1f, -1f), b = f.M(W + 1f, D + 1f);
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
            var l = new List<Together.Build.Placed>();
            foreach (var t in Together.Build.Placed.All.Values)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var q = PlanDoc.Plan(t.transform.position); if (q.x > x0 && q.x < x1 && q.y > y0 && q.y < y1) l.Add(t);
            }
            return l;
        }

        /// <summary>(u across the front, v back from it, in metres from the building's front left corner) on the map.</summary>
        struct Frame
        {
            public StreetDoc.Plot p; public float side, setback;
            public Vector2 M(float u, float v)
            {
                u += side; v += setback;
                switch (p.face)
                {
                    case 'S': return new Vector2(p.x0 + u, p.y0 + v);
                    case 'N': return new Vector2(p.x1 - u, p.y1 - v);
                    case 'W': return new Vector2(p.x0 + v, p.y1 - u);
                    default: return new Vector2(p.x1 - v, p.y0 + u);
                }
            }
            public Vector2 Dir(float du, float dv) => (M(du, dv) - M(0, 0)).normalized;
        }

        static Frame FrameOf(StreetDoc.Plot p)
        {
            bool ns = p.face == 'N' || p.face == 'S';
            float across = ns ? p.W : p.D, deep = ns ? p.D : p.W;
            return new Frame { p = p, setback = PlanDoc.Snap(Mathf.Clamp((deep - D) * 0.4f, 1.5f, 4f)), side = PlanDoc.Snap((across - W) / 2) };
        }

        /// <summary>Puts the building on the plot (in a street being edited) and names it.</summary>
        public static void Plan(StreetDoc.Plot p, StreetDoc doc)
        {
            var f = FrameOf(p);
            var d = new PlanDoc { shaftStoreys = 0, shaft = new float[] { 0, 0, 0, 0 }, tag = p.id + "_", next = 1 };
            d.storeys.Add(new PlanDoc.Storey { id = p.id + "_G", name = Floors.Name(0), z = 0, h = H });
            string st = d.storeys[0].id;
            bool ns = p.face == 'N' || p.face == 'S';
            void Room(string name, float u0, float v0, float u1, float v1, string floor, string walls)
            {
                Vector2 a = f.M(u0, v0), b = f.M(u1, v1);
                d.rooms.Add(new PlanDoc.Room
                {
                    id = d.NewId("R"), name = name, storey = st, kind = "room", x0 = PlanDoc.Snap(Mathf.Min(a.x, b.x)), y0 = PlanDoc.Snap(Mathf.Min(a.y, b.y)), x1 = PlanDoc.Snap(Mathf.Max(a.x, b.x)), y1 = PlanDoc.Snap(Mathf.Max(a.y, b.y)),
                    floor = floor, wall = walls,
                });
            }
            void Open(string kind, bool alongU, float line, float at, float w, float zb = 0, float zt = 2.1f, int mullions = 0)
            {
                Vector2 c = alongU ? f.M(at, line) : f.M(line, at);
                bool wallAlongX = alongU == ns;
                d.openings.Add(new PlanDoc.Opening
                {
                    id = d.NewId(kind + "_"), storey = st, kind = kind, axis = wallAlongX ? 'y' : 'x', pos = PlanDoc.Snap(wallAlongX ? c.y : c.x), at = wallAlongX ? c.x : c.y, w = w, zb = zb, zt = zt, mullions = mullions,
                });
            }
            Room("Dining room", 0, 0, W, 6, "floor_honey", "wall_cream");
            Room("Kitchen", 0, 6, 7, D, "floor_tiles", "wall_cream");
            Room("Store room", 7, 6, W, D, "floor_tiles", "wall_cream");
            Open("door", true, 0, 5, 1.1f);                           // the front door
            Open("window", true, 0, 2.2f, 2.4f, 0.6f, 2.3f, 2);       // the front windows
            Open("window", true, 0, 7.8f, 2.4f, 0.6f, 2.3f, 2);
            Open("window", false, 0, 3f, 1.6f, 0.8f, 2.2f, 1);        // the sides of the dining room
            Open("window", false, W, 3f, 1.6f, 0.8f, 2.2f, 1);
            Open("door", true, 6, 6.2f, 0.9f);                        // dining room to kitchen
            Open("open", true, 6, 3f, 1.8f, 1.0f, 2.0f);              // the hatch the plates come through
            Open("door", false, 7, 8f, 0.85f);                        // kitchen to store room
            Open("door", true, D, 8.5f, 0.9f);                        // the back door, from the store room
            Open("window", true, D, 3.5f, 1.6f, 1.1f, 2.1f, 1);       // over the kitchen worktop
            p.house = d.ToJson();
            var taken = new HashSet<string>(doc.plots.Select(x => x.name));
            var free = Names.Where(n => !taken.Contains(n)).ToList();
            p.name = free.Count > 0 ? free[Random.Range(0, free.Count)] : "The Corner Kitchen";
            p.wall = "E9CDB8"; p.roof = "6F5A52";
        }

        /// <summary>Furnishes the plot's restaurant once its building stands (the host's game).</summary>
        public static void Furnish(string plotId)
        {
            if (Restaurants.Instance != null) Restaurants.Instance.StartCoroutine(Furnishing(plotId));
        }

        /// <summary>Plan, build and furnish in one go (the test; the street editor's button does the same in two steps).</summary>
        public static string Put(string plotId)
        {
            var doc = Street.Editable();
            var p = doc.plots.FirstOrDefault(x => x.id == plotId);
            string why = Fits(p);
            if (why != null) return why;
            Plan(p, doc);
            if (!Street.Commit(doc)) return "Only the host can change the street.";
            Furnish(plotId);
            return null;
        }

        /// <summary>Things placed by the last furnishing (the test reads them).</summary>
        public static readonly List<string> Things = new List<string>();
        public static bool Furnished;

        static IEnumerator Furnishing(string plotId)
        {
            Furnished = false;
            Things.Clear();
            for (int i = 0; i < 300 && Street.HouseOf(plotId) == null; i++) yield return null;
            yield return null; yield return null;
            Physics.SyncTransforms();
            var p = Street.Doc?.plots.FirstOrDefault(x => x.id == plotId);
            if (p == null || Street.HouseOf(plotId) == null) { Debug.LogWarning("[Restaurant] the starter restaurant's building didn't appear"); yield break; }
            var f = FrameOf(p);
            float floor = FloorAt(f, 5f, 3f);
            Vector3 At(float u, float v, float z = 0) { var m = f.M(u, v); return PlanDoc.World(m.x, m.y, floor + z); }
            Quaternion Facing(string id, float du, float dv) => Quaternion.Euler(0, YawTo(id, f.Dir(du, dv)), 0);
            void Put(string id, float u, float v, float z, float du, float dv) => Place(id, At(u, v, z), Facing(id, du, dv));
            const float wall = 0.04f + 0.02f;      // (half a wall, and a little air)

            // ---- the dining room: tables with chairs drawn up
            var tables = new List<(string id, float u, float v, float r, bool square)>
            {
                ("round_wooden_table_02", 1.55f, 1.45f, 0.4f, false), ("round_wooden_table_02", 8.45f, 1.45f, 0.4f, false), ("round_wooden_table_02", 5f, 3.1f, 0.4f, false),
                ("dining_table_square", 2.2f, 4.3f, 0.6f, true), ("dining_table_square", 7.8f, 4.3f, 0.6f, true),
            };
            var places = new List<(Vector3 at, Vector2 toward)>();
            foreach (var t in tables)
            {
                Put(t.id, t.u, t.v, 0, 0, -1);
                var dirs = t.square ? new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1) } : (t.u == 5f ? new[] { new Vector2(0, -1), new Vector2(0, 1) } : new[] { new Vector2(-1, 0), new Vector2(1, 0) });
                foreach (var dv in dirs)
                {
                    float out_ = t.r + 0.28f;
                    float cu = t.u + dv.x * out_, cv = t.v + dv.y * out_;
                    Put("dining_chair_cafe", cu, cv, 0, -dv.x, -dv.y);      // (a chair faces the table)
                    places.Add((At(t.u + dv.x * (t.r - 0.17f), t.v + dv.y * (t.r - 0.17f)), dv));
                }
            }
            // ---- the kitchen, along its back wall; the pass under the hatch; the ticket rail beside it
            float back = D - wall;
            Put("fridge_retro", 0.42f, back - 0.755f / 2, 0, 0, -1);
            Put("kitchen_run_long", 0.82f + 1.65f, back - 0.648f / 2, 0, 0, -1);
            Put("kitchen_sink_unit", 4.17f + 0.52f, back - 0.648f / 2, 0, 0, -1);
            Put("cooker_house", 5.25f + 0.31f, back - 0.678f / 2, 0, 0, -1);
            Put("stove_retro", 5.93f + 0.46f, back - 0.688f / 2, 0, 0, -1);
            Put(Site.PassId, 3f, 6f + wall + 0.27f, 0, 0, -1);
            Put(Site.RailId, 4.75f, 6f + wall + 0.023f, 1.5f, 0, 1);
            Put("trash_can", 6.72f, 6.3f, 0, 0, 1);
            // the store room
            Put("pantry_tall", W - wall - 0.494f / 2, 7.15f, 0, -1, 0);
            Put("steel_frame_shelves_02", W - wall - 0.502f / 2, 9.1f, 0, -1, 0);
            // ---- outside and in the window: the name board, the Open sign, the menu board
            Put(Site.FasciaId, 5f, -0.075f, 2.2f, 0, -1);
            Put(Site.SignId, 7.8f, 0.42f, 0, 0, -1);
            Put("standing_chalkboard_01", 6.7f, -1.1f, FloorAt(f, 6.7f, -1.1f) - floor, 0, -1);      // (the garden is lower than the floor)
            // ---- warmth: plants, lamps over the tables, pictures, a clock, a coat stand by the door
            Put("plant_monstera", 9.4f, 5.4f, 0, -1, -1);
            Put("plant_monstera", 0.6f, 5.4f, 0, 1, -1);
            Put("coat_stand", 3.85f, 0.35f, 0, 0, 1);
            foreach (var t in tables) Put("lamp_pendant_rattan", t.u, t.v, H - 0.52f, 0, -1);
            Put("frame_wall_landscape", wall, 4.3f, 1.55f, 1, 0);
            Put("frame_wall_portrait", W - wall, 4.3f, 1.55f, -1, 0);
            Put("clock_wall", 5f, 6f - wall, 2.0f, 0, -1);
            Put("frame_wall_round", 1.7f, 6f - wall, 1.6f, 0, -1);
            Put("hanging_picture_frame_02", 8.1f, 6f - wall, 1.6f, 0, -1);
            yield return null; yield return null; yield return null;
            if (TakenBack(plotId)) yield break;
            Physics.SyncTransforms();

            // ---- small things, once the big ones are there (rings, worktops and shelves found)
            Cooker cooker = Cooker.All.Where(c => c != null && Street.PlotAt(c.transform.position) == p).OrderBy(c => c.RingCount).LastOrDefault();
            Cooker stove = Cooker.All.FirstOrDefault(c => c != null && c != cooker && Street.PlotAt(c.transform.position) == p);
            if (cooker != null && cooker.RingCount > 0) Place("cook_pan", cooker.RingPoint(0), cooker.transform.rotation);
            if (cooker != null && cooker.RingCount > 2) Place("cook_pan", cooker.RingPoint(2), cooker.transform.rotation);
            if (stove != null && stove.RingCount > 0) Place("cook_pot", stove.RingPoint(0), stove.transform.rotation);
            if (stove != null && stove.RingCount > 1) Place("cook_pot", stove.RingPoint(1), stove.transform.rotation);
            float top = floor + 0.94f;
            float runV = back - 0.648f / 2 + 0.05f;
            Place("cook_board", At(1.35f, runV, top - floor), Facing("cook_board", 0, -1));
            Place("cook_board", At(2.0f, runV, top - floor), Facing("cook_board", 0, -1));
            Place("cook_dish", At(2.75f, runV, top - floor), Facing("cook_dish", 0, -1));
            for (int i = 0; i < 6; i++) Place("cook_plate", At(3.3f, runV, top - floor + 0.021f * i), Facing("cook_plate", 0, -1));
            for (int i = 0; i < 6; i++) Place("cook_plate", At(3.62f, runV, top - floor + 0.021f * i), Facing("cook_plate", 0, -1));
            for (int i = 0; i < 4; i++) Place("cook_bowl", At(3.95f, runV, top - floor + 0.045f * i), Facing("cook_bowl", 0, -1));
            // places laid: a knife and fork either side, a glass above
            foreach (var (at, toward) in places)
            {
                var t3 = Dir3(f, -toward.x, -toward.y);
                var side = Vector3.Cross(Vector3.up, t3).normalized;
                float tableTop = TopAt(at);
                Place("fork", new Vector3(at.x, tableTop, at.z) + side * 0.17f + t3 * 0.02f, Quaternion.LookRotation(t3, Vector3.up) * Quaternion.Euler(0, 90, 0));
                Place("table_knife", new Vector3(at.x, tableTop, at.z) - side * 0.17f + t3 * 0.02f, Quaternion.LookRotation(t3, Vector3.up) * Quaternion.Euler(0, 90, 0));
                Place("glass_tumbler", new Vector3(at.x, tableTop, at.z) - side * 0.16f + t3 * 0.16f, Quaternion.identity);
            }
            foreach (var t in tables)
            {
                var c = At(t.u, t.v);
                Place(t.square ? "flowers_tulips" : "candles_set", new Vector3(c.x, TopAt(c), c.z), Quaternion.Euler(0, Random.Range(0f, 360f), 0));
            }
            yield return null; yield return null;
            if (TakenBack(plotId)) yield break;
            Physics.SyncTransforms();
            // ---- the larder: what the whole menu needs
            var sign = Together.Build.Placed.All.Values.FirstOrDefault(x => x != null && x.catalogueId == Site.SignId && Street.PlotAt(x.transform.position) == p);
            var s = sign != null ? Site.Read(sign) : null;
            int stocked = s != null ? Larder.TopUp(s, Menu.All.Where(m => m.ok).ToList(), 3) : 0;
            Furnished = true;
            Debug.Log($"[Restaurant] a starter restaurant, {p.name}, stands on {p.id}: {Things.Count} things placed, {stocked} in the larder; {(s != null ? s.ToString() : "its sign isn't read")}");
        }

        /// <summary>Undone while it was still being furnished: what was placed goes again.</summary>
        static bool TakenBack(string plotId)
        {
            if (Street.Doc?.plots.FirstOrDefault(x => x.id == plotId)?.house != null) return false;
            foreach (var k in Things) if (Placed.All.TryGetValue(k, out var p) && p != null && p.gameObject.activeInHierarchy) HouseLayout.Apply(new HouseLayout.State { key = k, id = p.catalogueId, present = false }, true);
            Things.Clear();
            return true;
        }

        static Vector3 Dir3(Frame f, float du, float dv) { var m = f.Dir(du, dv); return new Vector3(-m.x, 0, -m.y).normalized; }

        /// <summary>The floor's height at a spot of the building (its floor as built).</summary>
        static float FloorAt(Frame f, float u, float v)
        {
            var m = f.M(u, v);
            var at = PlanDoc.World(m.x, m.y, 1.5f);
            return Physics.Raycast(at, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
        }

        /// <summary>The top of whatever stands under a spot (a table).</summary>
        static float TopAt(Vector3 at)
        {
            Physics.SyncTransforms();
            return Physics.Raycast(new Vector3(at.x, at.y + 1.6f, at.z), Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y + 0.002f : at.y + 0.75f;
        }

        static void Place(string id, Vector3 pos, Quaternion rot)
        {
            if (Resources.Load<GameObject>("Catalogue/" + id) == null) { Debug.LogWarning("[Restaurant] the starter wants a " + id + ", which isn't in the catalog"); return; }
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = pos, rot = rot }, true);
            Things.Add(key);
        }

        /// <summary>The turn that points a catalogue model's front (its "front" mark, else +z) along a direction on the map.</summary>
        public static float YawTo(string id, Vector2 mapDir)
        {
            var w = new Vector3(-mapDir.x, 0, -mapDir.y);
            var prefab = Resources.Load<GameObject>("Catalogue/" + id);
            float own = 0;
            if (prefab != null)
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("__at_front")) { var l = prefab.transform.InverseTransformPoint(t.position); l.y = 0; if (l.sqrMagnitude > 1e-6f) { own = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; break; } }
            return Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg - own;
        }
    }
}
