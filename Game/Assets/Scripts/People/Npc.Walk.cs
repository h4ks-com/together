using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Collections;
using System.Threading.Tasks;
using System.Text;
using Together.Cooking;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>
    /// The people on foot. Each lives somewhere (a house on the street, or away off the end of it) and may work
    /// somewhere: the game that decides (the host's) draws one map of the street, the store and the houses from what
    /// stands there, and walks every one of them along it, doors opening ahead of them as they do for anyone. Everyone
    /// else's game is told where they are.
    /// </summary>
    public partial class Npc
    {
        // ------------------------------------------------------------------ where they live and work

        /// <summary>The houses on the street somebody could live in.</summary>
        public static List<StreetDoc.Plot> Houses()
        {
            var doc = Street.Doc;
            return doc == null ? new List<StreetDoc.Plot>() : doc.plots.Where(p => !p.shop && p.Doc != null && p.Doc.rooms.Count > 0).ToList();
        }

        /// <summary>The house on the street somebody lives in: the one chosen for them; for someone whose home was
        /// never chosen (the store's two, from before), the free house nearest the store. Null: they live off the street.</summary>
        public static StreetDoc.Plot HomeOf(NpcData p)
        {
            var doc = Street.Doc;
            if (p == null || doc == null || string.IsNullOrEmpty(p.home)) return null;
            if (p.home == NpcDoc.Big) return BigPlot;
            var houses = Houses();
            if (p.home.StartsWith("plot:", StringComparison.Ordinal)) { string id = p.home.Substring(5); return houses.FirstOrDefault(x => x.id == id); }
            if (p.home != NpcDoc.Nearest || houses.Count == 0) return null;
            var shop = doc.plots.FirstOrDefault(x => x.shop);
            var chosen = new HashSet<string>(NpcDoc.All.Where(x => x.home.StartsWith("plot:", StringComparison.Ordinal)).Select(x => x.home.Substring(5)));
            var free = houses.Where(x => !chosen.Contains(x.id)).ToList();
            if (free.Count == 0) free = houses;
            free = free.OrderBy(x => shop != null ? (x.Centre - shop.Centre).sqrMagnitude : 0f).ToList();
            int at = Mathf.Max(0, NpcDoc.All.Where(x => x.home == NpcDoc.Nearest).ToList().FindIndex(x => x.id == p.id));
            return free[at % free.Count];
        }

        StreetDoc.Plot _home, _workPlot;
        Hours _hours;
        float _homeAt;

        /// <summary>(looked up a couple of times a second at most: where they live, where they work, their hours today)</summary>
        void Homes()
        {
            if (Time.time < _homeAt) return;
            _homeAt = Time.time + 2f;
            _home = HomeOf(who);
            _workPlot = NpcDoc.PlotOf(who.work);
            _hours = HoursOf(who, NpcClock.Day);
        }

        public StreetDoc.Plot HomePlot() { Homes(); return _home; }
        /// <summary>The plot on the street they work at (the store's, a restaurant's, a house's), or null.</summary>
        public StreetDoc.Plot WorkPlot() { Homes(); return _workPlot; }
        Hours MyHours() { Homes(); return _hours; }
        public string HomeName() { var p = HomePlot(); var t = p == null ? TownOf(who.home) : null; return p != null ? p.name : t != null ? Together.Town.Opened.NameOf(t) + ", in the town" : "off the street"; }

        static PlanDoc.Room RoomOf(StreetDoc.Plot plot, Vector2 m)
        {
            var doc = plot?.Doc;
            if (doc == null || doc.storeys.Count == 0) return null;
            var ground = doc.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
            var r = doc.RoomAt(ground.id, m.x, m.y);
            return r != null && !r.Outdoor ? r : null;
        }

        /// <summary>The room of a house a spot is in (on its ground floor), or null.</summary>
        internal static PlanDoc.Room RoomIn(StreetDoc.Plot plot, Vector3 world) => RoomOf(plot, PlanDoc.Plan(world));

        /// <summary>Is a spot inside one of the houses on the street (or the big house)?</summary>
        internal static bool InSomeonesHouse(Vector3 world)
        {
            var doc = Street.Doc;
            if (doc == null) return false;
            var m = PlanDoc.Plan(world);
            var plot = doc.plots.FirstOrDefault(p => !p.shop && p.Contains(m));
            if (plot != null && RoomOf(plot, m) != null) return true;
            var big = StreetDoc.Home;
            return m.x > big.x0 && m.x < big.x1 && m.y > big.y0 && m.y < big.y1;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static float FlatDistance(Vector3 a, Vector3 b) => Vector3.Distance(Flat(a), Flat(b));

        /// <summary>Where in the shop a spot is, in words: at a till, at the deli counter, in an aisle, in the stock room.</summary>
        internal static string ShopSpot(Vector3 p, bool yours)
        {
            var f = ShopFloor.Current;
            if (f == null) return "in the store";
            string shop = yours ? "the store" : "your store";
            float depth = Vector3.Dot(p - f.door, f.inward);
            if (depth > Supermarket.Sales + 0.2f) return "in the stock room at the back of " + shop;
            foreach (var t in f.tills) if (t != null && !t.self && FlatDistance(p, t.cashier) < 0.9f) return $"at register {t.number} of {shop}" + (t.number == 1 && !yours ? " (behind the counter)" : "");
            if (FlatDistance(p, f.counter) < 1.2f) return "behind the deli counter of " + shop;
            foreach (var a in f.aisles)
            {
                var along = a.end - a.start; along.y = 0;
                float k = Vector3.Dot(Flat(p - a.start), along.normalized);
                if (k < 0 || k > along.magnitude) continue;
                var side = Flat(p - a.start) - along.normalized * k;
                if (side.magnitude < 1.1f) return $"in aisle {a.number} ({a.name}) of {shop}";
            }
            if (FlatDistance(p, f.trolleyBay) < 2.5f) return "at the cart bay outside " + shop;
            return "on the floor of " + shop;
        }

        /// <summary>A spot, said as this person would say it.</summary>
        string WhereIs(Vector3 world)
        {
            if (_town != null) return TownWhere(world);
            if (floor != null && InShopAt(world)) return ShopSpot(world, !StoreStaff);
            var doc = Street.Doc;
            if (doc == null) return "somewhere";
            string store = StoreStaff ? "your store" : "the store";
            var m = PlanDoc.Plan(world);
            var plot = doc.plots.FirstOrDefault(p => p.Contains(m));
            var home = HomePlot();
            if (IsBig(home) && plot == null && home.Contains(m))
            {
                var room = BigRoomAt(world);
                return room != null ? "at home, in the " + room.name.ToLowerInvariant() + " of the big house" : "in the yard at home, at the big house";
            }
            if (plot != null && plot == home)
            {
                var room = RoomOf(plot, m);
                return room != null ? "at home, in your " + room.name.ToLowerInvariant() : "in your own front yard";
            }
            if (plot != null && plot.shop) return "just outside " + store;
            if (plot != null)
            {
                string called = plot == WorkPlot() ? plot.name + " (where you work)" : plot.name;
                return RoomOf(plot, m) != null ? "inside " + called : "in the yard of " + called;
            }
            var big = StreetDoc.Home;
            if (m.x > big.x0 && m.x < big.x1 && m.y > big.y0 && m.y < big.y1) return "at the big house, where " + Net.playerName + " lives";
            var near = doc.plots.OrderBy(p => (p.Centre - m).sqrMagnitude).FirstOrDefault();
            return near != null ? "out on the street, near " + (near.shop ? store : near == home ? "your own house" : near.name) : "out on the street";
        }

        string WhereAmI() => !_placed ? "nowhere yet" : _rail != null && !_offStreet ? RailWhere() : _offStreet ? "away, off the street" : _far != null ? "out on the land, walking to " + _far.what : OutThere ? RideWhere() : WhereIs(_pos);
        /// <summary>For a test and the console: where they are, in words.</summary>
        public string WhereNow => WhereAmI();

        // ------------------------------------------------------------------ the map they walk by

        static NavMeshData _mapData;
        static NavMeshDataInstance _mapInst;
        static AsyncOperation _mapOp;
        static bool _mapReady;
        static float _mapDirtyAt = -1f, _mapAsked;
        /// <summary>Is the map of the street drawn?</summary>
        internal static bool MapReady => _mapReady;

        /// <summary>The street, the shop or a house has changed: the map is drawn again shortly.</summary>
        public static void MapDirty()
        {
            _mapDirtyAt = Time.time + 1.5f;
            _shopDoorsAt = 0;
            foreach (var n in All) if (n != null) n._homeAt = 0;
            Together.Town.FootWays.Dirty();      // (the map the way to a waypoint is read off follows the same changes)
        }

        static void MapUpdate()
        {
            BigHook();
            if (_gathering != null)      // (the shapes for it are being gathered, a little a frame: with the big house in it there are thousands)
            {
                if (_mapDirtyAt >= 0 || Street.Doc == null || Street.Root == null) { _gathering = null; if (_mapDirtyAt < 0) _mapDirtyAt = Time.time; }      // (something has changed meanwhile: anew, shortly)
                else if (_gathering.Go(UI.LoadingScreen.Up ? 40f : 2f)) { var g = _gathering; _gathering = null; HandOver(g); }
                return;
            }
            if (_mapOp != null)
            {
                if (!_mapOp.isDone) return;
                _mapOp = null;
                _mapReady = true;
                _mapHasBig = _mapWantsBig;
                _mapVersion++;
                Debug.Log($"[People] the map of the street is drawn ({(Time.realtimeSinceStartup - _mapAsked) * 1000f:0} ms)");
                return;
            }
            // (somebody has been given the big house as their home, or the last of them has left it: the People screen, a marriage)
            if (_mapReady && _mapDirtyAt < 0 && Decides && BigInUse != _mapHasBig) MapDirty();
            if (_mapDirtyAt < 0 || Time.time < _mapDirtyAt || Street.Doc == null || Street.Root == null) return;
            if (!Together.World.Ground.NavReady(StreetBounds())) return;      // (the lawns' shape is being worked out, off to one side: a frame or two more)
            _mapDirtyAt = -1f;
            _mapWantsBig = BigInUse; _gathering = new Shapes(_mapWantsBig);
        }
        static Shapes _gathering;

        /// <summary>The shapes of the street for a map to walk by: the street's own, the houses on its plots and the
        /// lawns; and, asked for, the big house and its yard. The street's people walk by a map drawn from these, and
        /// the way shown to a waypoint is read off another (Town/FootWays.cs).</summary>
        internal sealed class Shapes
        {
            public readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>(); public Bounds bounds; public int house, yard; public string took = "";
            /// <summary>How long it held a frame up at most, and all in all (milliseconds).</summary>
            public float Longest, Whole; readonly IEnumerator _work;
            public Shapes(bool big) { _work = StreetShapes(big, this); }
            /// <summary>Goes on with it for so long. True: they are all there.</summary>
            public bool Go(float ms)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); bool more; do more = _work.MoveNext(); while (more && sw.Elapsed.TotalMilliseconds < ms);
                float t = (float)sw.Elapsed.TotalMilliseconds; Longest = Mathf.Max(Longest, t); Whole += t; return !more;
            }
        }
        static IEnumerator StreetShapes(bool big, Shapes got)
        {
            double tStreet, tBig; var sources = got.sources;
            // (root by root in the order they hang there, a few things and then a look at the clock)
            IEnumerator Take(GameObject root)
            {
                if (root == null) yield break; int n = 0;
                var parts = new List<(Transform t, bool whole)> { (root.transform, false) }; foreach (Transform t in root.transform) { bool many = t.childCount > 40; parts.Add((t, !many)); if (many) foreach (Transform u in t) parts.Add((u, true)); }
                foreach (var (part, whole) in parts) if (part != null) foreach (var c in whole ? part.GetComponentsInChildren<Collider>(true) : part.GetComponents<Collider>())
                {
                    if (++n % 8 == 0) yield return null;
                    if (c == null || c.isTrigger) continue;
                    if (c.GetComponentInParent<Door>() != null || c.GetComponentInParent<ShopGood>() != null) continue;      // doors open; goods are on shelves
                    // (the shop's sliding doors and the stock room's swing doors open too: their leaves are no wall)
                    var o = c.GetComponentInParent<Openable>();
                    if (o != null && (o.Model == "sm_sliding_doors" || o.Model == "sm_swing_doors") && o.Parts.Any(p => p.t != null && c.transform.IsChildOf(p.t))) continue;
                    var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                    if (c is MeshCollider mc && mc.sharedMesh != null)
                    {
                        if (mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                        else
                        {
                            // (a model whose shape can't be read: the box round it)
                            var b = mc.sharedMesh.bounds;
                            s.shape = NavMeshBuildSourceShape.Box; s.size = b.size;
                            s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(b.center);
                        }
                    }
                    else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                    else if (c is SphereCollider sc) { s.shape = NavMeshBuildSourceShape.Box; s.size = Vector3.one * sc.radius * 2f; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(sc.center); }
                    else if (c is CapsuleCollider cc)
                    {
                        var size = Vector3.one * cc.radius * 2f; size[cc.direction] = Mathf.Max(cc.height, cc.radius * 2f);
                        s.shape = NavMeshBuildSourceShape.Box; s.size = size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(cc.center);
                    }
                    else continue;
                    sources.Add(s);
                }
            }
            var w = Take(Street.Root); while (w.MoveNext()) yield return null;
            foreach (var p in Street.Doc.plots.ToList()) { w = Take(Street.HouseOf(p.id)); while (w.MoveNext()) yield return null; }
            tStreet = got.Whole;
            if (big)
            {
                int before = sources.Count;
                w = Take(GameObject.Find("House_Outside")); while (w.MoveNext()) yield return null;
                got.yard = sources.Count - before; before = sources.Count;
                w = TakeBig(sources); while (w.MoveNext()) yield return null;
                got.house = sources.Count - before;
            }
            tBig = got.Whole - tStreet;
            got.bounds = StreetBounds();
            while (!Together.World.Ground.NavReady(got.bounds)) yield return null;
            Together.World.Ground.NavSources(sources, got.bounds);      // (the lawns: the ground's own, World/Ground.cs)
            got.took = $"the street about {tStreet:0} ms, the big house {tBig:0} ms";
        }

        /// <summary>The box a map of the street is drawn in: the street's land, from under the ground to over the roofs.</summary>
        internal static Bounds StreetBounds()
        {
            var e = Street.Doc.Extent(4f);
            return new Bounds(PlanDoc.World((e.x0 + e.x1) / 2, (e.y0 + e.y1) / 2, 2f), new Vector3(e.x1 - e.x0, 14f, e.y1 - e.y0));
        }
        static void HandOver(Shapes g)
        {
            // the big house itself is in it when one of them lives there (People/Npc.BigHome.cs)
            var sources = g.sources; var bounds = g.bounds;
            if (_mapWantsBig) Debug.Log($"[People] the big house is in the map: {g.house} shapes of the house, {g.yard} of its yard");
            var e = Street.Doc.Extent(4f);
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.22f;
            settings.agentHeight = 1.5f;
            settings.agentClimb = 0.38f;
            settings.agentSlope = 50f;
            if (_mapData == null) _mapData = new NavMeshData(settings.agentTypeID);
            if (!_mapInst.valid) _mapInst = NavMesh.AddNavMeshData(_mapData);
            _mapAsked = Time.realtimeSinceStartup;
            _mapOp = NavMeshBuilder.UpdateNavMeshDataAsync(_mapData, settings, sources, bounds);
            Debug.Log($"[People] drawing the map of the street: {sources.Count} shapes over {e.x1 - e.x0:0} by {e.y1 - e.y0:0} m, gathered in {g.Whole:0} ms, {g.Longest:0.0} of them in one frame at most");
        }

        static float SegDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l = ab.sqrMagnitude;
            float t = l < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Where the street leads away: someone with no house on it comes and goes from here (the sidewalk at
        /// the open end of a road nearest a spot; a road that ends in a turning circle leads nowhere).</summary>
        internal static Vector3? StreetEnd(Vector3 from)
        {
            var doc = Street.Doc;
            if (doc == null || !_mapReady) return null;
            Vector3? best = null; float bestScore = float.MaxValue;
            foreach (var r in doc.roads)
            {
                if (r.pts.Count < 2) continue;
                for (int e = 0; e < 2; e++)
                {
                    bool bulb = e == 0 ? r.bulbA : r.bulbB;
                    var p = e == 0 ? r.pts[0] : r.pts[r.pts.Count - 1];
                    var q = e == 0 ? r.pts[1] : r.pts[r.pts.Count - 2];
                    // (an end that meets another road is a corner, not a way out)
                    bool joins = false;
                    foreach (var o in doc.roads)
                    {
                        if (o == r) continue;
                        for (int i = 1; i < o.pts.Count && !joins; i++) joins = SegDistance(p, o.pts[i - 1], o.pts[i]) < o.Half + 2f;
                    }
                    if (joins) continue;
                    var dir = (p - q).normalized;
                    var side = new Vector2(-dir.y, dir.x);
                    foreach (float s in new[] { 1f, -1f })
                    {
                        var m = p - dir * 1.2f + side * s * (r.Half + StreetDoc.Walk * 0.5f);
                        if (!NavMesh.SamplePosition(PlanDoc.World(m.x, m.y, 0.05f), out var hit, 3f, NavMesh.AllAreas)) continue;
                        float score = FlatDistance(hit.position, from) + (bulb ? 1000f : 0f);
                        if (score < bestScore) { bestScore = score; best = hit.position; }
                    }
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ places they know

        internal class Place { public string name, also = ""; public Vector3 at; public Vector3? look; public bool exact, listed = true; }

        static Vector3 OnGround(Vector2 m) => PlanDoc.World(m.x, m.y, 0.05f);

        /// <summary>A spot in the stock room (along: across the room from its middle).</summary>
        internal static Vector3 StockSpot(ShopFloor f, float along) => f.stockroom + Vector3.Cross(Vector3.up, f.inward).normalized * along;

        /// <summary>The places in the shop anyone who works there knows: the tills, the deli counter, the aisles, the
        /// stock room, the doorway and the trolley bay, and the shelf of everything sold.</summary>
        internal static List<Place> ShopPlaces(bool shelves = true)
        {
            var list = new List<Place>();
            var f = ShopFloor.Current;
            if (f == null) return list;
            float y = f.keeperAt.y;
            Vector3 On(Vector3 p) => new Vector3(p.x, y, p.z);
            foreach (var t in f.tills.Where(t => t != null && !t.self).OrderBy(t => t.number))
                list.Add(new Place
                {
                    name = t.number == 1 ? "register 1 (behind the counter)" : "till " + t.number,
                    also = t.number == 1 ? "counter behind the counter my register the register work registers checkout" : "registers checkout second register other register register " + t.number,
                    at = t.cashier, look = t.cashier + t.faces * 2f, exact = true,
                });
            if (f.counter != Vector3.zero) list.Add(new Place { name = "the deli counter", also = "deli counter behind the deli meat cheese", at = f.counter, look = f.counter + f.counterFaces * 2f, exact = true });
            foreach (var a in f.aisles)
                list.Add(new Place { name = $"aisle {a.number}, {a.name}", also = "aisle " + a.number + " " + a.id, at = On((a.start + a.end) / 2f), look = On(a.end) });
            list.Add(new Place { name = "the stock room", also = "stockroom store room back room out the back", at = StockSpot(f, 0f), look = StockSpot(f, 0f) + f.inward });
            list.Add(new Place { name = "the store floor", also = "floor middle of the store", at = On(f.centre) });
            list.Add(new Place { name = "the store doorway", also = "shop door doorway entrance", at = On(f.door) + f.inward * 0.9f, look = f.door - f.inward * 3f });
            list.Add(new Place { name = "outside the store", also = "outside out front sidewalk", at = On(f.door) - f.inward * 1.8f, look = f.door - f.inward * 6f });
            list.Add(new Place { name = "the cart bay", also = "carts cart bay parking lot", at = On(f.trolleyBay) - f.inward * 1.2f, look = f.trolleyBay });
            if (!shelves) return list;
            // the shelf of each thing sold: standing in front of it
            var seen = new HashSet<string>();
            foreach (var g in f.All)
            {
                var item = Wares.Get(g.id);
                if (item == null || !seen.Add(g.id)) continue;
                list.Add(new Place { name = "the " + item.name, also = "shelf " + item.id.Replace(Wares.Home, ""), at = On(g.stand), look = g.transform.position, listed = false });
            }
            return list;
        }

        /// <summary>The place best called by these words, of a list.</summary>
        internal static Place FindIn(List<Place> places, string what)
        {
            what = (what ?? "").Trim().ToLowerInvariant();
            if (what.Length == 0) return null;
            var exact = places.FirstOrDefault(p => p.name.ToLowerInvariant() == what);
            if (exact != null) return exact;
            var words = what.Split(new[] { ' ', ',', '.', '\'', ':' }, StringSplitOptions.RemoveEmptyEntries).Where(w => (w.Length >= 3 || char.IsDigit(w[0])) && w != "the" && w != "your" && w != "own").ToList();
            Place best = null; float bestScore = 0;
            foreach (var p in places)
            {
                string n = p.name.ToLowerInvariant(), a = (p.also ?? "").ToLowerInvariant();
                float score = 0;
                if (n.Contains(what) || what.Contains(n)) score += 3;
                foreach (var w in words)
                {
                    bool digit = char.IsDigit(w[0]);
                    bool inName = digit ? System.Text.RegularExpressions.Regex.IsMatch(n, @"\b" + w + @"\b") : n.Contains(w);
                    bool inAlso = digit ? System.Text.RegularExpressions.Regex.IsMatch(a, @"\b" + w + @"\b") : a.Contains(w);
                    if (inName) score += 1f; else if (inAlso) score += 0.8f;
                }
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return bestScore >= 0.8f ? best : null;
        }

        /// <summary>The ground-floor rooms of a house on the street, as places (each room's middle).</summary>
        static IEnumerable<(PlanDoc.Room room, Vector3 at)> RoomsOf(StreetDoc.Plot plot)
        {
            var hd = plot?.Doc;
            if (hd == null || hd.storeys.Count == 0) yield break;
            var ground = hd.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
            foreach (var r in hd.RoomsOn(ground.id).Where(r => !r.Outdoor).OrderBy(r => r.kind == "hall" ? 1 : 0))
                yield return (r, PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, ground.z + 0.05f));
        }

        /// <summary>Their own house: its rooms, its front door and its gate.</summary>
        List<Place> HomePlaces()
        {
            var list = new List<Place>();
            var home = HomePlot();
            if (home == null) return list;
            if (IsBig(home)) { BigPlaces(list); return list; }
            bool first = true;
            foreach (var (r, at) in RoomsOf(home))
            {
                list.Add(new Place { name = "your " + r.name.ToLowerInvariant() + " at home", also = first ? "home my house my home indoors" : "", at = at });
                first = false;
            }
            var fd = home.Front();
            if (fd.HasValue) list.Add(new Place { name = "your own front door", also = "front door doorstep", at = OnGround(fd.Value + home.Out * 1.1f), look = OnGround(fd.Value + home.Out * 6f) });
            list.Add(new Place { name = "your own front gate", also = "my gate front gate", at = OnGround(home.Gate + home.Out * 0.9f), look = OnGround(home.Gate + home.Out * 6f) });
            return list;
        }

        /// <summary>Where they work, when it is a building on the street other than the store: its rooms and its gate.</summary>
        List<Place> WorkPlaces()
        {
            var list = new List<Place>();
            var work = WorkPlot();
            if (work == null || work.shop || work == HomePlot()) return list;
            bool first = true;
            foreach (var (r, at) in RoomsOf(work))
            {
                list.Add(new Place { name = "the " + r.name.ToLowerInvariant() + " at work", also = first ? "work my work where i work " + work.name : "", at = at });
                first = false;
            }
            list.Add(new Place { name = "the gate at work", also = "work gate " + work.name, at = OnGround(work.Gate + work.Out * 0.9f), look = OnGround(work.Centre) });
            return list;
        }

        /// <summary>The gates along the street (every plot's, and the big house's): where a walk or a round goes.</summary>
        internal static List<Place> Gates(StreetDoc.Plot notThis = null, StreetDoc.Plot norThis = null)
        {
            var list = new List<Place>();
            var doc = Street.Doc;
            if (doc == null) return list;
            foreach (var p in doc.plots)
            {
                if (p.shop || p == notThis || p == norThis) continue;
                list.Add(new Place { name = "the gate of " + p.name, also = p.name, at = OnGround(p.Gate + p.Out * 0.9f), look = OnGround(p.Centre) });
            }
            var big = StreetDoc.Home;
            var gate = StreetBuilder.HomeGate + Vector2.down * 1.0f;
            list.Add(new Place { name = "the gate of the big house", also = "big house " + (Net != null ? Net.playerName : "") + " house their house next door neighbors", at = OnGround(gate), look = OnGround(new Vector2(gate.x, big.y0 + 6f)) });
            return list;
        }

        List<Place> Places()
        {
            var list = new List<Place>();
            // (in the town: the people near, and the building they are at; the street is a journey away)
            if (_town != null)
            {
                foreach (var b in Everybody())
                {
                    if (b.at == null || FlatDistance(b.at.position, _pos) > 40f) continue;
                    var from = Flat(_pos - b.at.position);
                    list.Add(new Place { name = b.name, at = b.at.position + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.2f, look = b.at.position, listed = false });
                }
                list.AddRange(TownPlaces());
                return list;
            }
            // people: up to them, an arm's length short
            foreach (var b in Everybody())
            {
                if (b.at == null) continue;
                var from = Flat(_pos - b.at.position);
                var stand = b.at.position + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.2f;
                list.Add(new Place { name = b.name, at = stand, look = b.at.position, listed = false });
            }
            foreach (var n in All)
            {
                if (n == null || n == this || !n.Present) continue;
                var from = Flat(_pos - n._pos);
                list.Add(new Place { name = n.Name, also = n.StoreStaff && StoreStaff ? "co-worker" : "", at = n._pos + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.2f, look = n._pos, listed = false });
            }
            list.AddRange(ShopPlaces(StoreStaff));
            list.AddRange(HomePlaces());
            list.AddRange(WorkPlaces());
            var work = WorkPlot();
            list.AddRange(Gates(HomePlot(), work != null && !work.shop ? work : null));
            return list;
        }

        Place FindPlace(string what) => FindIn(Places(), what);

        // ------------------------------------------------------------------ walking

        Vector3 _pos;
        float _yaw;
        bool _placed, _offStreet, _leaving;
        /// <summary>Where they stand (as this game last heard).</summary>
        public Vector3 Position => _pos;
        /// <summary>Away from the street just now (at a home or a job that isn't on it): nowhere to be seen.</summary>
        public bool OffStreet => _offStreet;
        List<Vector3> _route;
        int _routeAt;
        string _goingTo, _station, _errand;      // (_errand: where the day or the work has sent them, quietly)
        Vector3? _lookAfter;
        Transform _following; string _followingName; float _followUntil, _followCheck;
        int _doorsOpened;
        internal const float WalkSpeed = 1.35f;
        /// <summary>How much faster than life a test goes (walking, and the pauses in work).</summary>
        internal static float Hurry => Testing ? 6f : 1f;
        float Pace => WalkSpeed * Hurry;
        bool Walking => _route != null;
        bool AtCounter => floor != null && _placed && FlatDistance(_pos, floor.keeperAt) < 0.6f;

        /// <summary>Where they are when the world starts: wherever their day has them just now (at home, at work, or
        /// away off the street).</summary>
        void PlaceAtStart()
        {
            if (_placed || !_mapReady || Street.Doc == null) return;
            if (StoreStaff && floor == null) return;
            var at = StartSpot(out string station, out float yaw);
            if (at.HasValue && NavMesh.SamplePosition(at.Value, out var hit, 3f, NavMesh.AllAreas))
            {
                _pos = station == "counter" ? at.Value : hit.position;
                _yaw = yaw; _station = station; _offStreet = false;
            }
            else
            {
                // (nowhere on the street is theirs just now: away, to walk on when the day brings them)
                _pos = StreetEnd(floor != null ? floor.door : Vector3.zero) ?? (floor != null ? floor.door - floor.inward * 2.5f : Vector3.zero);
                _yaw = 0; _station = null; _offStreet = true;
            }
            _placed = true;
            _routineAt = Time.time + UnityEngine.Random.Range(0f, 1f);
            Debug.Log($"[People] {Name} starts {WhereAmI()}; home is {HomeName()}{(who.job != NpcDoc.Jobs.None ? "; " + NpcDoc.Jobs.Said(who.job).ToLowerInvariant() + (who.work.Length > 0 ? " at " + NpcDoc.PlaceName(who.work) : "") : "")}");
        }

        bool Route(Vector3 target, bool exact, out float length, out bool part)
        {
            length = 0; part = false;
            if (!_mapReady || _offStreet || _atTable) return false;
            if (!NavMesh.SamplePosition(_pos, out var a, 3f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(target, out var b, 3f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid || path.corners.Length == 0) return false;
            part = path.status == NavMeshPathStatus.PathPartial;
            var corners = path.corners.ToList();
            // (the last step to the very spot: behind the counter is a tight place)
            if (exact && !part && FlatDistance(corners[corners.Count - 1], target) < 1.5f) corners.Add(target);
            for (int i = 1; i < corners.Count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            length += Vector3.Distance(_pos, corners[0]);
            _route = corners; _routeAt = 0; _leaving = false; _townLeaving = false; _seated = false;
            return true;
        }

        /// <summary>Sets off for a place they know by name (or a person). The answer is what they are told.</summary>
        string GoToPlace(string what)
        {
            if (!_placed || _offStreet) return "you aren't anywhere just now: you are on your way";
            if (_atTable) return "you are a customer at a restaurant just now: you can go where you like once you have eaten and left";
            if (_far != null) return $"you are out on the land, walking to {_far.what}: you can go elsewhere once you are there";
            if (OnRailway) return $"you are {RailWhere()}: you can't walk off from here just now";
            if (OutThere) return $"you are out for a ride ({RideWhere()}): you are home again by and by";
            if (!_mapReady) return "you can't find your way just now (your map of the street is still being drawn); try again in a moment";
            var p = FindPlace(what);
            if (p == null) return "you don't know anywhere called that. Places you know: " + string.Join("; ", Places().Where(x => x.listed).Select(x => x.name)) + (StoreStaff ? "; anything the store sells (its shelf)" : "") + "; anyone near you by name";
            _following = null;
            if (FlatDistance(_pos, p.at) < 0.45f && Mathf.Abs(_pos.y - p.at.y) < 1f) { _lookAfter = p.look; return "you are already there"; }
            if (!Route(p.at, p.exact, out float len, out bool part)) return "there is no way to walk there from where you are";
            _goingTo = p.name; _lookAfter = p.look; _station = null; _errand = null;
            if (Engaged || Testing) Debug.Log($"[People] {Name} sets off for {p.name}: {len:0.0} m{(part ? " (part of the way)" : "")}");
            return $"you set off for {p.name}: about {len:0} m, {Mathf.Max(1, Mathf.RoundToInt(len / WalkSpeed))} seconds' walk{(part ? " (you can only get part of the way there)" : "")}. You will be told when you arrive; you can talk as you walk.";
        }

        string Follow(string w)
        {
            var b = Everybody().FirstOrDefault(x => string.Equals(x.name, (w ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (b.at == null) return (w ?? "they") + " isn't anywhere you can see";
            if (!_mapReady || _offStreet) return "you can't find your way just now; try again in a moment";
            if (_far != null) return $"you are out on the land, walking to {_far.what}: you can go elsewhere once you are there";
            if (OnRailway) return $"you are {RailWhere()}: you can't walk off from here just now";
            if (OutThere) return $"you are out for a ride ({RideWhere()}): you go home by train by and by";
            _following = b.at; _followingName = b.name; _followUntil = Time.time + 180f; _followCheck = 0; _station = null;
            return $"you walk along with {b.name} (for a few minutes, or until you go somewhere else or stop)";
        }

        string StopWalking()
        {
            bool was = Walking || _following != null;
            _route = null; _goingTo = null; _following = null; _leaving = false; _townLeaving = false;
            return was ? $"you stop where you are ({WhereAmI()})" : "you were already standing still";
        }

        void Arrived()
        {
            if (_goingToEat) { _route = null; _goingTo = null; _goingToEat = false; var eat = _eatArrived; _eatArrived = null; eat?.Invoke(this); return; }
            string where = _goingTo;
            _route = null; _goingTo = null; _errand = null;
            if (_townLeaving) { TownGone(); return; }
            if (_leaving)
            {
                // the end of the street: gone from it, until the day brings them back (from the town, a journey later)
                // (whoever has somewhere to go out on the land walks on from here in plain sight: see FarBegin)
                _leaving = false; _offStreet = true;
                if (TownPerson) { _townDueAt = 0; FarHold(); } else if (_outing != null || _coast || Conductor) FarHold();
                if (Testing) Debug.Log($"[People] {Name} has gone off the street");
                return;
            }
            if (who.job == NpcDoc.Jobs.Keeper && floor != null && FlatDistance(_pos, floor.keeperAt) < 0.3f) _station = "counter";
            if (_arriveEmote != null) { Emote(_arriveEmote); _arriveEmote = null; }
            if (where == null) return;       // (keeping up with someone, or the day's own errand: nothing to report)
            if (Engaged || Testing) Debug.Log($"[People] {Name} arrived at {where}: {WhereAmI()}; {_doorsOpened} doors opened so far");
            bool quiet = _quietArrival; _quietArrival = false;
            Notice($"You have arrived at {where}: you are now {WhereAmI()}.", !quiet);
        }

        /// <summary>Walks to the end of the street and away (to a home or a job that isn't on it).</summary>
        void LeaveStreet()
        {
            if (_offStreet || _leaving) return;
            var end = StreetEnd(_pos);
            if (!end.HasValue || !Route(end.Value, false, out _, out _)) { _route = null; _offStreet = true; return; }
            _goingTo = null; _errand = "off along the street"; _lookAfter = null; _station = null; _following = null;
            _leaving = true;
        }

        /// <summary>Back onto the street from wherever they were: they walk on at its end.</summary>
        bool ComeOn()
        {
            if (!_offStreet) return true;
            var end = StreetEnd(floor != null ? floor.door : _pos);
            if (!end.HasValue) return false;
            // from somewhere out on the land (the town, a station): on foot, all the way, and on the street when they get there
            if (!FarFailed && FlatDistance(_pos, end.Value) > 3f && FarBegin(end.Value, "the street")) return false;
            _pos = end.Value; _offStreet = false; _route = null; _leaving = false;
            return true;
        }

        // ------------------------------------------------------------------ on foot over the land
        // Between the street, the town's buildings and the ways down to the underground lies open land, and they
        // cross it on foot, seen all the way. (They used to be taken off the map at one end and put down at the
        // other a while later.)

        sealed class Far { public Task<List<Vector2>> asked; public List<Vector3> way; public int i; public Vector3 to; public string what; public float since; public Action then; }
        Far _far;
        float _farHoldAt = -100f, _farFailedAt = -100f;
        /// <summary>Standing where one way ends and the next begins (the street's end, a doorstep, the top of the
        /// station stairs), about to walk on: seen, though the street's day counts them as off it.</summary>
        bool FarHeld => Time.time - _farHoldAt < 10f;
        void FarHold() => _farHoldAt = Time.time;
        /// <summary>No way over the land was found just now: the old way will have to do this once.</summary>
        bool FarFailed => Time.time - _farFailedAt < 30f;

        /// <summary>Sets off over the land to a spot. False: there is no land to ask.</summary>
        bool FarBegin(Vector3 to, string what, Action then = null)
        {
            var land = Together.Town.Town.One?.Land;
            if (land == null) { _farFailedAt = Time.time; Debug.Log($"[People] {Name} finds no way over the land to {what}: there is no land to ask"); return false; }
            // (a long way, and a station of the underground near both ends: down there, through by train, and on on foot from where they come up)
            if (_outing == null && Deep.There && DeepRoad.One != null && (!StoreStaff || _rideTest))
            {
                var trip = Deep.Quicker(_pos, to, FlatDistance(_pos, to) * 1.25f, WalkSpeed, out _, true);
                if (trip != null) { _outing = new Outing { from = trip.On, to = trip.Off, trip = trip, step = Trek.Away, back = true, via = what, since = Time.time }; _offStreet = false; _town = null; _farHoldAt = -100f; _route = null; _leaving = _townLeaving = false; _station = null; _following = null; _goingTo = null; Note($"[On the way to {what} you take {trip.Words}.]"); Debug.Log($"[People] {Name} takes {trip.Words} to {what}"); return true; }
            }
            var a = PlanDoc.Plan(_pos); var b = PlanDoc.Plan(to);
            _far = new Far { to = to, what = what, since = Time.time, then = then, asked = Trail(land, a, b) ?? Task.Run(() => land.Route(a, b, null)) };
            _offStreet = false; _farHoldAt = -100f; _route = null; _leaving = false; _townLeaving = false; _station = null; _following = null; _goingTo = null;
            Debug.Log($"[People] {Name} sets off on foot over the land to {what}, {FlatDistance(_pos, to):0} m off as the crow flies");
            return true;
        }

        /// <summary>Between the street and Valeyard Cross they go by the Station Walk, as anybody would.</summary>
        static Task<List<Vector2>> Trail(Together.Town.TownLand land, Vector2 a, Vector2 b)
        {
            var t = Together.Town.Town.One?.Plan?.trail; if (t == null || t.Count < 10) return null; Vector2 first = t[0], last = t[t.Count - 1]; bool out_ = (b - last).magnitude < 70f && (a - first).magnitude < 260f, home = (a - last).magnitude < 70f && (b - first).magnitude < 260f; if (!out_ && !home) return null;
            var way = new List<Vector2>(t); if (home) way.Reverse(); int k = 0; float best = 1e9f; for (int i = 0; i < way.Count; i++) { float d = ((home ? b : a) - way[i]).sqrMagnitude; if (d < best) { best = d; k = i; } }
            return Task.Run(() =>
            {
                if (out_) { var to = land.Route(a, way[k], null); if (to == null) return land.Route(a, b, null); to.AddRange(way.Skip(k + 1)); to.Add(b); return to; }
                var on = land.Route(way[k], b, null); if (on == null) return land.Route(a, b, null); var l = new List<Vector2> { a }; l.AddRange(way.Take(k)); l.AddRange(on); return l;
            });
        }
        float _seenAt; bool _unseen;
        /// <summary>Nobody anywhere near who could see them (then a long way over the land goes by quickly).</summary>
        bool Unseen
        {
            get
            {
                if (Time.time < _seenAt) return _unseen; _seenAt = Time.time + 0.5f; _unseen = (Together.Fly.Drone.Eye - _pos).sqrMagnitude > 150f * 150f; if (_unseen) foreach (var b in Everybody()) if (b.at != null && FlatDistance(b.at.position, _pos) < 150f) { _unseen = false; break; } return _unseen;
            }
        }

        /// <summary>A step of it. 0: on the way (or the way is still being found); 1: there; -1: no way.</summary>
        int FarStep(float dt, out float speed)
        {
            speed = 0f; var f = _far; if (f == null) return -1;
            if (f.asked != null)
            {
                if (!f.asked.IsCompleted) { if (Time.time - f.since < 30f) return 0; }
                var got = f.asked.IsCompleted && !f.asked.IsFaulted ? f.asked.Result : null;
                string why = !f.asked.IsCompleted ? "the way took too long to find" : f.asked.IsFaulted ? "finding it went wrong (" + f.asked.Exception?.GetBaseException().Message + ")" : got == null ? "none was found" : "it has no steps";
                f.asked = null;
                if (got == null || got.Count < 2) { _far = null; _farFailedAt = Time.time; Debug.Log($"[People] {Name} finds no way over the land to {f.what}: {why}"); return -1; }
                f.way = got.Skip(1).Select(p => PlanDoc.World(p.x, p.y, 0)).ToList();
                if (FlatDistance(f.way[f.way.Count - 1], f.to) > 0.3f) f.way.Add(f.to);
                Debug.Log($"[People] {Name} has a way over the land to {f.what}: {f.way.Count} corners");
            }
            if (Engaged || _thinking) { Face(dt); return 0; }
            if (f.i < f.way.Count) { speed = StepTo(f.way[f.i], dt, true, out bool there, Unseen ? 10f : 1f); if (there) f.i++; return 0; }
            Debug.Log($"[People] {Name} has walked over the land to {f.what} in {Time.time - f.since:0} s");
            _far = null;
            return 1;
        }

        void Walk()
        {
            if (!_placed)
            {
                PlaceAtStart();
                if (!_placed) return;
            }
            float dt = Time.deltaTime; if (Railed(dt)) return; if (Riding(dt)) return;      // (out by the underground: Npc.Deep.cs)
            if (_far != null)      // (on foot over the land)
            {
                var then = _far.then; int f = FarStep(dt, out float pace);
                _speedNow = Mathf.Lerp(_speedNow, pace, 1f - Mathf.Exp(-12f * dt));
                if (f > 0) then?.Invoke(); else if (f < 0) _offStreet = true;
                return;
            }
            if (_offStreet) { _route = null; _speedNow = 0f; return; }
            // (the shop was built again a little way off: whoever is at the counter is at the counter)
            if (_station == "counter" && floor != null && !Walking && FlatDistance(_pos, floor.keeperAt) > 0.02f) _pos = floor.keeperAt;

            if (_following != null)
            {
                if (Time.time > _followUntil) { _following = null; Notice($"You have stopped walking along with {_followingName}.", false); }
                else if (Time.time > _followCheck)
                {
                    _followCheck = Time.time + 0.7f;
                    float d = FlatDistance(_pos, _following.position);
                    if (d > 2.2f)
                    {
                        var from = Flat(_pos - _following.position).normalized;
                        Route(_following.position + from * 1.3f, false, out _, out _);
                        _goingTo = null; _lookAfter = null;
                    }
                }
            }

            float speed = 0f;
            if (_route != null)
            {
                var target = _route[_routeAt];
                var flat = Flat(target - _pos);
                if (flat.magnitude < 0.06f)
                {
                    _pos.y = target.y;
                    if (++_routeAt >= _route.Count) Arrived();
                }
                else
                {
                    var dir = flat.normalized;
                    var want = dir * WalkSpeed;
                    bool hold = false, back = false;
                    foreach (var d in Door.All)
                    {
                        if (d == null || d.worksAnother != null || !d.InTheWay(_pos, want)) continue;
                        if (d.State != 0) { if (d.WaitFor(_pos, out bool b)) { hold = true; back |= b; } continue; }
                        if (d.locked && HasKey(d))      // their own door: they have the key
                        {
                            Net.SetDoorLock(d, false);
                            if (LivesBig && !_bigUnlocked.Contains(d)) _bigUnlocked.Add(d);      // (the players' own door: locked again behind them, BigTick)
                            if (_town != null && !_townUnlocked.Contains(d)) _townUnlocked.Add(d);      // (locked again behind them: TownLocks)
                        }
                        if (d.locked || !d.WalkThrough)
                        {
                            _route = null; _goingTo = null; _following = null; _errand = null; _leaving = false; _townLeaving = false;
                            _blockedAt = Time.time;
                            Notice($"A locked door is in your way: you have stopped, {WhereAmI()}.", true);
                            break;
                        }
                        if (Time.time - d.askedAt > 0.6f) { Net.RequestDoor(d, d.StateWanted(_pos)); _doorsOpened++; }
                        hold = true;
                    }
                    if (_route != null && hold && back) { _pos -= dir * (WalkSpeed * 0.6f * dt); speed = WalkSpeed * 0.6f; }      // (a step back, out of the way of a door that opens towards them)
                    if (_route != null && !hold)
                    {
                        float step = Mathf.Min(Pace * dt, flat.magnitude);
                        _pos += dir * step;
                        _pos.y = Mathf.MoveTowards(_pos.y, target.y, Pace * dt);
                        speed = WalkSpeed;
                        _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(dir).eulerAngles.y, 1f - Mathf.Exp(-10f * dt));
                    }
                }
            }
            if (_route == null) Face(dt);
            _speedNow = Mathf.Lerp(_speedNow, speed, 1f - Mathf.Exp(-12f * dt));
            // (a door they are standing in is not shut on them: the game that decides shuts doors nobody is at)
            if (Time.frameCount % 6 == who.num % 6)
                foreach (var d in Door.All) if (d != null && d.State != 0 && d.SomeoneAt(_pos)) d.clearSince = -1f;
        }

        /// <summary>Standing: turned to whoever they are talking with, else whoever is close, else the way the place faces.</summary>
        void Face(float dt)
        {
            // standing: turned to whoever they are talking with, else whoever is close, else the way the place faces
            Transform to = null; float best = 99f;
            foreach (var t in Everybody())
            {
                if (t.at == null) continue;
                float d = FlatDistance(t.at.position, _pos);
                bool with = t.name == _talkingWith && Time.time < _talkingUntil;
                if (d > (with ? 9f : StoreStaff && InShopAt(_pos) && InShop(t.at) ? 7f : 3.5f)) continue;
                if (with) d -= 50f;
                if (d < best) { best = d; to = t.at; }
            }
            Vector3? look = to != null ? to.position : _lookAfter;
            if (Time.time < _workUntil && best > -10f) look = _workAt;      // (their work, unless somebody is talking with them)
            if (look.HasValue)
            {
                var d = Flat(look.Value - _pos);
                if (d.sqrMagnitude > 0.04f) _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(d).eulerAngles.y, 1f - Mathf.Exp(-3f * dt));
            }
        }

        float _speedNow, _blockedAt = -99f;

        // ------------------------------------------------------------------ everyone else's game is told where they are

        Vector3 _sentPos; float _sentYaw; int _sentFlags = -1;
        static float _sentAt = -9f, _sentSure = -9f;
        Vector3 _tPos; float _tYaw, _tSpeed; bool _tHave;

        int Flags => (_offStreet && !FarHeld ? 1 : 0) | (_seated ? 2 : 0) | (_in != null ? 4 : 0);
        // (in a train: where in it)
        Vector3 ToldAt => _in != null ? _inAt : _pos; float ToldYaw => _in != null ? _inYaw : _yaw;

        /// <summary>All of them in one telling: those who have moved, ten times a second; everyone, now and then, for
        /// certain (someone may have just come in).</summary>
        static void SendWhere()
        {
            if (Net == null || !Net.InRoom) return;
            bool sure = Time.time - _sentSure > 1.5f;
            if (!sure && Time.time - _sentAt < 0.1f) return;
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            foreach (var n in All)
            {
                if (n == null || !n.Here || !n._placed) continue;
                bool moved = (n.ToldAt - n._sentPos).sqrMagnitude > 0.0001f || Mathf.Abs(Mathf.DeltaAngle(n.ToldYaw, n._sentYaw)) > 0.5f || n._sentFlags != n.Flags;
                if (!moved && !sure) continue;
                n._sentPos = n.ToldAt; n._sentYaw = n.ToldYaw; n._sentFlags = n.Flags; var at = n.ToldAt;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(n.who.num).Append(',').Append(at.x.ToString("0.00", c)).Append(',').Append(at.y.ToString("0.00", c)).Append(',').Append(at.z.ToString("0.00", c)).Append(',')
                    .Append(n.ToldYaw.ToString("0", c)).Append(',').Append(n._speedNow.ToString("0.0", c)).Append(',').Append(n.Flags); if (n._in != null) sb.Append(',').Append(n._in);
            }
            _sentAt = Time.time;
            if (sure) _sentSure = Time.time;
            if (sb.Length > 0) Net.SendEnvelope(NetGame.Everyone, "npc.at", sb.ToString(), null, !sure);
        }

        static void HeardWhere(string header)
        {
            var c = CultureInfo.InvariantCulture;
            foreach (var one in (header ?? "").Split(';'))
            {
                var p = one.Split(',');
                if (p.Length < 7 || !int.TryParse(p[0], out int num)) continue;
                var n = ByNum(num);
                if (n == null) continue;
                if (!float.TryParse(p[1], NumberStyles.Float, c, out float x) || !float.TryParse(p[2], NumberStyles.Float, c, out float y) || !float.TryParse(p[3], NumberStyles.Float, c, out float z)
                    || !float.TryParse(p[4], NumberStyles.Float, c, out float yaw) || !float.TryParse(p[5], NumberStyles.Float, c, out float speed) || !int.TryParse(p[6], out int flags)) continue;
                n._tPos = new Vector3(x, y, z); n._tYaw = yaw; n._tSpeed = Mathf.Clamp(speed, 0f, 3f);
                n._offStreet = (flags & 1) != 0; n._seated = (flags & 2) != 0; string train = (flags & 4) != 0 && p.Length > 7 ? p[7] : null;
                if (train != n._in) { n._in = train; var c2 = Together.Fly.Craft.Find(train); if (c2 != null && n._tHave) { n._inAt = c2.ToLocal(n._pos); n._inYaw = n._yaw - c2.TurnAt(n._inAt); if ((n._inAt - n._tPos).sqrMagnitude > 25f) n._inAt = n._tPos; } else n._inAt = n._tPos; }
                if (!n._tHave) { n._tHave = true; n._pos = n._tPos; n._yaw = n._tYaw; }
            }
        }

        /// <summary>In a guest's game: they are where the host's game says, moving smoothly between tellings.</summary>
        void FollowHost()
        {
            _placed = _tHave;
            if (!_tHave) return;
            float dt = Time.deltaTime; var craft = _in != null ? Together.Fly.Craft.Find(_in) : null;
            if (craft != null) { _inAt = Vector3.Lerp(_inAt, _tPos, 1f - Mathf.Exp(-10f * dt)); _inYaw = Mathf.LerpAngle(_inYaw, _tYaw, 1f - Mathf.Exp(-10f * dt)); _pos = craft.ToWorld(_inAt); _yaw = craft.TurnAt(_inAt) + _inYaw; _speedNow = Mathf.Lerp(_speedNow, _tSpeed, 1f - Mathf.Exp(-12f * dt)); return; }
            if (_in != null) return;
            _pos = (_tPos - _pos).sqrMagnitude > 25f ? _tPos : Vector3.Lerp(_pos, _tPos, 1f - Mathf.Exp(-10f * dt));
            _yaw = Mathf.LerpAngle(_yaw, _tYaw, 1f - Mathf.Exp(-10f * dt));
            _speedNow = Mathf.Lerp(_speedNow, _tSpeed, 1f - Mathf.Exp(-12f * dt));
        }
    }
}
