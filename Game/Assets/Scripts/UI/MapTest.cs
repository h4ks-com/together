using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Town;
using UnityEngine;

namespace Together.UI
{
    /// <summary>-tg-maptest: the minimap, the big map and waypoints. The island's picture is painted and says what is
    /// where; people are on it and leave it when their name is hidden; waypoints follow what moves, go quiet with a
    /// hidden name, end on arriving, and never number more than six. Silent, one game, nothing of hers saved.</summary>
    public class MapTest : MonoBehaviour
    {
        public static string Role() => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-maptest") >= 0 ? "on" : null;
        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[MapTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static bool Like(Color32 a, Color32 b, int within = 14) => Mathf.Abs(a.r - b.r) <= within && Mathf.Abs(a.g - b.g) <= within && Mathf.Abs(a.b - b.b) <= within;
        static Color32 Dot(Vector2 xz)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt((xz.x - MapPaint.World.xMin) / MapPictures.Res), 0, MapPictures.FarW - 1), j = Mathf.Clamp(Mathf.FloorToInt((xz.y - MapPaint.World.yMin) / MapPictures.Res), 0, MapPictures.FarH - 1);
            return MapPictures.FarDots[j * MapPictures.FarW + i];
        }
        static string S(Color32 c) => $"({c.r}, {c.g}, {c.b})";

        IEnumerator Scan(string where)
        {
            yield return null; yield return null; Canvas.ForceUpdateCanvases(); yield return null;
            var wrong = new List<string>(); int seen = Look.Faults(wrong.Add);
            foreach (var w in wrong.Distinct().Take(20)) Debug.Log($"[MapTest] WRONG: {where}: {w}");
            _bad += wrong.Distinct().Count();
            Say(wrong.Count == 0, $"{where}: {seen} pieces of writing looked at, {wrong.Distinct().Count()} not of the game's look");
        }

        // ------------------------------------------------------------------ the way on foot (Town/FootWays.cs)

        static Vector2 Plan2(Vector2 xz) => new Vector2(-xz.x, -xz.y);
        static float Long(IList<Vector2> r) { float l = 0; if (r != null) for (int i = 1; i < r.Count; i++) l += (r[i] - r[i - 1]).magnitude; return l; }
        static float Long(Vector3[] c) { float l = 0; if (c != null) for (int i = 1; i < c.Length; i++) l += (c[i] - c[i - 1]).magnitude; return l; }
        /// <summary>The first house on a plot that a way (points of the world, x and z) goes through, other than one it
        /// begins or ends in; null if none.</summary>
        static string Through(IList<Vector2> xz)
        {
            if (xz == null || xz.Count < 2 || Street.Doc == null) return null;
            Vector2 a = Plan2(xz[0]), b = Plan2(xz[xz.Count - 1]);
            foreach (var p in Street.Doc.plots)
            {
                var plan = p.shop ? Supermarket.Plan(p) : p.Doc; if (plan == null || plan.storeys.Count == 0) continue;
                var ground = plan.storeys.OrderBy(q => Mathf.Abs(q.z)).First(); var rooms = plan.RoomsOn(ground.id).Where(r => !r.Outdoor).ToList();
                if (rooms.Any(r => r.Contains(a.x, a.y, -1f) || r.Contains(b.x, b.y, -1f))) continue;
                for (int i = 1; i < xz.Count; i++)
                {
                    Vector2 u = Plan2(xz[i - 1]), v = Plan2(xz[i]); int n = Mathf.Max(1, Mathf.CeilToInt((v - u).magnitude / 0.25f));
                    for (int k = 0; k <= n; k++) { var c = Vector2.Lerp(u, v, k / (float)n); if (rooms.Any(r => r.Contains(c.x, c.y, 0.3f))) return $"{p.name} at ({c.x:0.0}, {c.y:0.0})"; }
                }
            }
            return null;
        }
        /// <summary>What stands in a way's line (its corners in the world), at shin and at chest height: a wall, a fence, a
        /// hedge. Doors and gates open, people move, and the ground is the ground. Null if nothing.</summary>
        static string Blocked(Vector3[] c)
        {
            if (c == null) return "no way";
            for (int i = 1; i < c.Length; i++)
                foreach (float up in new[] { 0.45f, 1.0f })
                {
                    Vector3 p = c[i - 1] + Vector3.up * up, q = c[i] + Vector3.up * up; float l = (q - p).magnitude; if (l < 0.01f) continue;
                    foreach (var h in Physics.RaycastAll(p, (q - p) / l, l, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        var col = h.collider; if (h.normal.y > 0.6f) continue;
                        if (col.GetComponentInParent<Together.World.Door>() != null || col.GetComponentInParent<Openable>() != null || col.GetComponentInParent<CharacterController>() != null || col.GetComponentInParent<Animator>() != null) continue;
                        if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;
                        return $"'{col.name}' between corners {i - 1} and {i}, {up} m up at ({h.point.x:0.0}, {h.point.y:0.0}, {h.point.z:0.0})";
                    }
                }
            return null;
        }
        static Vector3 OnGround(Vector2 plan)
        {
            var w = PlanDoc.World(plan.x, plan.y, StreetDoc.GroundZ);
            if (Physics.Raycast(w + Vector3.up * 3f, Vector3.down, out var h, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) w.y = h.point.y;
            return w;
        }
        static int Steps(IList<Vector2> plan, PlanDoc.Rect4 r)
        {
            int inside = 0; if (plan == null) return 0;
            for (int i = 1; i < plan.Count; i++) { int n = Mathf.Max(1, Mathf.CeilToInt((plan[i] - plan[i - 1]).magnitude / 2f)); for (int k = 0; k <= n; k++) { var c = Vector2.Lerp(plan[i - 1], plan[i], k / (float)n); if (c.x > r.x0 + 0.5f && c.x < r.x1 - 0.5f && c.y > r.y0 + 0.5f && c.y < r.y1 - 0.5f) inside++; } }
            return inside;
        }

        IEnumerable WaysOnFoot(Together.Player.FirstPersonController me, Together.Town.Town town, MiniMap mm, Vector3 spot, List<Vector2> route)
        {
            var land = town.Land; var sw = new System.Diagnostics.Stopwatch();
            Say(FootWays.Ready && Waypoints.RouteKind == 1, $"on the street's land it is read off a map of the street, drawn when the waypoint was set ({FootWays.Shapes} shapes; gathering them held the game up {FootWays.GatherMs:0} ms; the lawns' shape has been made {Together.World.Ground.NavMade} time(s) for the {(Npc.MapReady ? "two maps" : "one map")})");
            if (!FootWays.Ready || Street.Doc == null) yield break;
            string thru = Through(route); var straight = route != null ? new List<Vector2> { route[0], route[route.Count - 1] } : null;
            Say(route != null && thru == null, $"it goes through no house on the way ({Long(route):0} m; {(thru ?? "none")}; the straight line, {Long(straight):0} m, would go through: {Through(straight) ?? "none"})");

            // a fence or a hedge between two spots a few steps apart: round by the gate
            bool tried = false;
            foreach (var p in Street.Doc.plots)
            {
                if (tried) break; if (p.shop || p.edge == "none") continue;
                foreach (char side in "NSEW")
                {
                    if (side == p.face) continue;
                    Vector2 mid = side == 'N' ? new Vector2((p.x0 + p.x1) / 2, p.y1) : side == 'S' ? new Vector2((p.x0 + p.x1) / 2, p.y0) : side == 'E' ? new Vector2(p.x1, (p.y0 + p.y1) / 2) : new Vector2(p.x0, (p.y0 + p.y1) / 2);
                    Vector2 outw = side == 'N' ? Vector2.up : side == 'S' ? Vector2.down : side == 'E' ? Vector2.right : Vector2.left;
                    Vector3 a = OnGround(mid + outw * 1.6f), b = OnGround(mid - outw * 1.6f);
                    if (!FootWays.OnStreet(a) || !FootWays.OnStreet(b)) continue;
                    if (!FootWays.Near(a, 0.6f, out var ha) || !FootWays.Near(b, 0.6f, out var hb)) continue;
                    if (new Vector2(ha.x - a.x, ha.z - a.z).magnitude > 0.4f || new Vector2(hb.x - b.x, hb.z - b.z).magnitude > 0.4f) continue;
                    if (Blocked(new[] { a, b }) == null) continue;      // (nothing between them here)
                    tried = true; sw.Restart(); var c = FootWays.Along(a, b, out bool whole); sw.Stop();
                    string hit = Blocked(c);
                    Say(c != null && whole && Long(c) > 5f && hit == null, $"two spots {(a - b).magnitude:0.0} m apart with {p.name}'s {(p.edge == "hedge" ? "hedge" : "fence")} between them: the way goes round, {Long(c):0} m in {(c == null ? 0 : c.Length)} corners, through {(hit ?? "nothing that stands")} (worked out in {sw.Elapsed.TotalMilliseconds:0.00} ms)");
                    break;
                }
            }
            if (!tried) Debug.Log("[MapTest] (no fenced plot on this street to try the way round a fence on)");

            // into the big house, which is always in this map (and in the street's people's only while one of them lives there)
            var big = Npc.BigDoc;
            if (big != null && big.rooms.Count > 0 && big.storeys.Count > 0)
            {
                var gs = big.storeys.OrderBy(q => Mathf.Abs(q.z)).First(); var room = big.RoomsOn(gs.id).Where(r => !r.Outdoor).OrderByDescending(r => r.W * r.D).FirstOrDefault();
                if (room != null)
                {
                    var inRoom = PlanDoc.World((room.x0 + room.x1) / 2, (room.y0 + room.y1) / 2, gs.z + 0.1f);
                    sw.Restart(); var c = FootWays.Along(spot, inRoom, out bool whole); sw.Stop(); string hit = Blocked(c);
                    float off = c == null ? 99 : new Vector2(c[c.Length - 1].x - inRoom.x, c[c.Length - 1].z - inRoom.z).magnitude;
                    Say(c != null && whole && off < 2.5f && hit == null, $"from the road's end the way goes into the big house, to the middle of its {room.name} ({Long(c):0} m in {(c == null ? 0 : c.Length)} corners, ending {off:0.0} m from the middle; through {(hit ?? "nothing that stands")}; worked out in {sw.Elapsed.TotalMilliseconds:0.00} ms)");
                }
                // (upstairs, where the lawn under the house is out of reach: under the ground floor it is in everybody's map)
                var up = big.storeys.Where(q => q.z > gs.z + 2f).OrderBy(q => q.z).FirstOrDefault(); var upRoom = up == null ? null : big.RoomsOn(up.id).Where(r => !r.Outdoor).OrderByDescending(r => r.W * r.D).FirstOrDefault();
                if (upRoom != null)
                {
                    var inUp = PlanDoc.World((upRoom.x0 + upRoom.x1) / 2, (upRoom.y0 + upRoom.y1) / 2, up.z + 0.1f);
                    bool own = FootWays.Near(inUp, 1.5f, out var oh) && Mathf.Abs(oh.y - inUp.y) < 1f, walkers = UnityEngine.AI.NavMesh.SamplePosition(inUp, out _, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                    bool lived = NpcDoc.All.Any(q => q.home == NpcDoc.Big);
                    Say(own && (lived || !walkers), $"that map is the way's alone: a spot upstairs in the big house ({upRoom.name}) is on it ({own}), and nobody who asks for ground to walk on finds it there ({!walkers}; somebody of the street lives in the big house: {lived})");
                    var c = FootWays.Along(spot, inUp, out bool whole);
                    Say(c != null && whole && Mathf.Abs(c[c.Length - 1].y - inUp.y) < 1f, $"and the way goes up its stairs to there ({Long(c):0} m in {(c == null ? 0 : c.Length)} corners, whole: {whole})");
                }
            }

            // out in the town: off the street's land at a spot the map reaches, then by the town's streets
            Vector2 mine = PlanDoc.Plan(me.transform.position); var rect = FootWays.Land.Value;
            var place = town.Plan.places.Where(q => !FootWays.OnStreet(PlanDoc.World(q.at.x, q.at.y, 0)) && land.Walkable(q.at) && (q.at - mine).magnitude > 200f).OrderBy(q => (q.at - mine).magnitude).FirstOrDefault();
            if (place == null) { Say(false, "a place out in the town to set a waypoint on"); yield break; }
            var far = PlanDoc.World(place.at.x, place.at.y, Mathf.Max(land.At(place.at), TownPlan.Sea));
            int had = Waypoints.Routes; var wt = Waypoints.OnSpot(far, "a place in town", false);
            float until = Time.realtimeSinceStartup + 30f; while (Time.realtimeSinceStartup < until && !(Waypoints.Routes != had && Waypoints.RouteKind == 2)) yield return null;
            yield return null;
            var r2 = Waypoints.Route; var p2 = r2?.Select(Plan2).ToList(); var e = Street.Doc.Extent(4f);
            int left = p2 == null ? -1 : p2.FindIndex(q => q.x < e.x0 || q.x > e.x1 || q.y < e.y0 || q.y > e.y1);
            int back = left < 0 ? 0 : Steps(p2.Skip(left).ToList(), rect);
            Say(r2 != null && Waypoints.RouteKind == 2 && (r2[0] - MapPaint.XZ(me.transform.position)).magnitude < 3f && (r2[r2.Count - 1] - MapPaint.XZ(far)).magnitude < 9f && left > 0 && back == 0 && Through(r2) == null,
                $"a waypoint on {place.name}, {(place.at - mine).magnitude:0} m off in the town: the way ({Long(r2):0} m, {(r2 == null ? 0 : r2.Count)} corners, kind {Waypoints.RouteKind}) leaves the street's land after {left} corners and does not come back onto it ({back} steps), through no house ({Through(r2) ?? "none"})");
            Say(mm.View.line.Count >= 2, $"and it is drawn on the minimap ({mm.View.line.Count} points)");
            Waypoints.Remove(wt, null);

            // and the other way about: from out in the town onto the street's land
            var home = me.transform.position; me.transform.position = far; yield return null;
            had = Waypoints.Routes; var wb = Waypoints.OnSpot(spot, "the road's end", false);
            until = Time.realtimeSinceStartup + 30f; while (Time.realtimeSinceStartup < until && !(Waypoints.Routes != had && Waypoints.RouteKind == 3)) yield return null;
            yield return null;
            var r3 = Waypoints.Route; var p3 = r3?.Select(Plan2).ToList();
            int onto = p3 == null ? -1 : p3.FindIndex(q => q.x > e.x0 && q.x < e.x1 && q.y > e.y0 && q.y < e.y1);
            int before = onto <= 0 ? 0 : Steps(p3.Take(onto).ToList(), rect);
            Say(r3 != null && Waypoints.RouteKind == 3 && (r3[0] - MapPaint.XZ(far)).magnitude < 9f && (r3[r3.Count - 1] - MapPaint.XZ(spot)).magnitude < 3f && onto > 0 && before == 0 && Through(r3) == null,
                $"standing out there with a waypoint on the road's end: the way ({Long(r3):0} m, {(r3 == null ? 0 : r3.Count)} corners, kind {Waypoints.RouteKind}) comes onto the street's land at corner {onto}, not before ({before} steps), through no house ({Through(r3) ?? "none"})");
            Waypoints.Remove(wb, null); me.transform.position = home; yield return null;

            // right across: the town's way goes round the street's land
            foreach (var (u, v) in new[] { (new Vector2(e.x0 - 14, (e.y0 + e.y1) / 2), new Vector2(e.x1 + 14, (e.y0 + e.y1) / 2)), (new Vector2((e.x0 + e.x1) / 2, e.y0 - 14), new Vector2((e.x0 + e.x1) / 2, e.y1 + 14)) })
            {
                if (!land.Walkable(u) || !land.Walkable(v)) continue;
                sw.Restart(); var round = land.Route(u, v, FootWays.Land); sw.Stop(); var plain = land.Route(u, v);
                Say(round != null && Steps(round, rect) == 0, $"from one side of the street's land to the other, the town's way goes round it ({Long(round):0} m, {Steps(round, rect)} steps on it, worked out in {sw.ElapsedMilliseconds} ms; knowing nothing of the street it is {Long(plain):0} m with {Steps(plain, rect)} steps on it)");
                break;
            }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Look.Testing = true; MiniMap.ForTest = true; NetGame.AutoWalkPaused = true;
            MiniMap.SetForTest(MiniMap.NorthUp, false);
            float until = Time.realtimeSinceStartup + 150f;
            while (Time.realtimeSinceStartup < until && (!Together.Town.Town.Ready || Media.Radio.LocalPlayer() == null || MiniMap.One == null)) yield return null;
            var me = Media.Radio.LocalPlayer(); var town = Together.Town.Town.One; var net = NetGame.Instance;
            Say(me != null && town != null && Together.Town.Town.Ready && MiniMap.One != null, "the island, the player and the map are there");
            if (me == null || town == null || MiniMap.One == null) { Debug.Log($"[MapTest] done: {_bad + 1} wrong"); yield break; }
            yield return new WaitForSeconds(6f);

            // ---- the island's picture
            until = Time.realtimeSinceStartup + 90f; var sw = System.Diagnostics.Stopwatch.StartNew();
            while (Time.realtimeSinceStartup < until && MapPictures.Far == null) yield return null;
            Say(MapPictures.Far != null, $"the island's picture is painted ({MapPictures.FarW} x {MapPictures.FarH} dots, there {sw.ElapsedMilliseconds} ms after it was first looked for)");
            if (MapPictures.Far != null)
            {
                var sea = Dot(new Vector2(MapPaint.World.xMin + 40, MapPaint.World.yMin + 40));
                Say(sea.b > sea.r + 40 && sea.b > sea.g + 20, $"far out, the picture is sea {S(sea)}");
                var h = StreetDoc.Home; bool mine = false, lawn = false;
                for (float x = h.x0; x < h.x1 && !(mine && lawn); x += 1f) for (float y = h.y0; y < h.y1; y += 1f) { var c = Dot(MapPaint.XZ(new Vector2(x, y))); if (Like(c, MapPaint.Mine, 6)) mine = true; if (Like(c, MapPaint.Lawn, 6)) lawn = true; }
                Say(mine && lawn, $"home is on it: the house in its own pink ({mine}), on its lawn ({lawn})");
                var road = Street.Doc != null ? Street.Doc.roads.FirstOrDefault(r => r.pts.Count > 1) : null;
                if (road != null) { var c = Dot(MapPaint.XZ((road.pts[0] + road.pts[1]) / 2)); Say(Like(c, MapPaint.Road, 10), $"the street's road is on it {S(c)}"); }
                else Say(false, "the street has a road to look for");
                var b = town.Plan.buildings.FirstOrDefault(x => x.w >= 4 && x.d >= 4 && x.style == TownPlan.Style.tall);
                if (b != null) { var c = Dot(MapPaint.XZ(b.Centre)); var g = Dot(MapPaint.XZ(b.Centre + b.Out * (b.D / 2 + 5))); Say(!Like(c, MapPaint.Grass, 20) && !Like(c, g, 8) && c.b > c.r, $"a tower of the centre is on it {S(c)}, not like the paving at its door {S(g)}"); }
                var hill = Dot(MapPaint.XZ(new Vector2(-1230, 2060))); Say(hill.b < hill.r + 30, $"the old town's hilltop is land {S(hill)}");
                var canal = Dot(MapPaint.XZ(new Vector2(-300, 1000))); Say(canal.b > canal.r + 40, $"a canal is water {S(canal)}");
            }

            // ---- the minimap, bottom left
            var mm = MiniMap.One; yield return null; yield return null;
            Say(mm.Shown && mm.View != null, "the minimap is showing");
            if (mm.View == null) { Debug.Log($"[MapTest] done: {_bad + 1} wrong"); yield break; }
            var corners = new Vector3[4]; mm.View.window.GetWorldCorners(corners);
            Say(corners[2].x < Screen.width * 0.3f && corners[2].y < Screen.height * 0.36f && corners[0].x >= 0 && corners[0].y >= 0, $"it sits at the bottom left ({corners[0].x:0}, {corners[0].y:0}) to ({corners[2].x:0}, {corners[2].y:0}) of {Screen.width} x {Screen.height}");
            Say(MiniMap.ChatLift > 100f, $"the chat is lifted over it ({MiniMap.ChatLift:0} of 720)");
            until = Time.realtimeSinceStartup + 20f; while (Time.realtimeSinceStartup < until && !mm.View.Tile.Has) yield return null;
            Say(mm.View.Tile.Has, $"a closer piece of the picture is painted round me ({mm.View.Tile.span:0} m across)");
            Say(mm.View.Shows("me") && mm.View.HasPicture, "the island's picture is in it, and I am on it");
            // (pictures for her to look at, when a folder is given: never looked at by the test)
            var args = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(args, "-tg-mapshots"); string shots = ai >= 0 && ai + 1 < args.Length ? args[ai + 1] : null;
            if (shots != null && MapPictures.Far != null) { try { System.IO.Directory.CreateDirectory(shots); System.IO.File.WriteAllBytes(System.IO.Path.Combine(shots, "island.png"), MapPictures.Far.EncodeToPNG()); if (mm.View.Tile.Has) System.IO.File.WriteAllBytes(System.IO.Path.Combine(shots, "near_me.png"), mm.View.Tile.tex.EncodeToPNG()); } catch (Exception e) { Debug.Log("[MapTest] no pictures: " + e.Message); } }
            yield return Scan("in play, the minimap up");

            // ---- people
            var pos = me.transform.position;
            var bee = net != null ? net.TestPerson("Bee") : null;
            if (bee == null) { Say(false, "a second person for the test"); Debug.Log($"[MapTest] done: {_bad} wrong"); yield break; }
            void Stand(Vector3 at) { bee.SetTarget(at, 0, 0, false); bee.HereNow(); bee.transform.position = at; }
            Stand(pos + new Vector3(0, 0, 20)); yield return null; yield return null;
            var at0 = mm.View.WhereIs("pl77");
            Say(MapMarks.Seen.Any(d => d.name == "Bee") && mm.View.Shows("pl77") && at0.y > 10 && Mathf.Abs(at0.x) < 4, $"Bee, twenty meters north, is a mark above the middle ({at0.x:0}, {at0.y:0})");
            Stand(pos + new Vector3(20, 0, 0)); yield return null; yield return null; at0 = mm.View.WhereIs("pl77");
            Say(at0.x > 10 && Mathf.Abs(at0.y) < 4, $"to the east, a mark to the right ({at0.x:0}, {at0.y:0})");
            Stand(pos + new Vector3(900, 0, 0)); yield return null; yield return null;
            Say(!mm.View.Shows("pl77") && MapMarks.Seen.Any(d => d.name == "Bee"), "far off, they are off the small map's edge (still on the big one's list)");
            int there = Npc.All.Count(n => n != null && n.Present), marked = MapMarks.Seen.Count(d => d.shape == "diamond");
            Say(there == marked, $"the street's people who are about are all marked ({marked} of {there})");
            Stand(pos + new Vector3(0, 0, 20)); yield return null; yield return null;

            // ---- a hidden name is off the map
            Func<byte, bool> hide = id => id == 77;
            NameRule.Add("in a test", hide); yield return null; yield return null;
            Say(NameRule.Hidden(77) && !MapMarks.Seen.Any(d => d.name == "Bee") && !mm.View.Shows("pl77"), "with their name hidden, Bee is on no map");
            Say(Waypoints.On(bee.transform, "Bee", 77) == null && Waypoints.All.Count == 0, "and cannot be marked");
            NameRule.Remove(hide); yield return null; yield return null;
            Say(!NameRule.Hidden(77) && mm.View.Shows("pl77"), "their name back, so are they");

            // ---- a waypoint on somebody follows them, and goes quiet with their name
            var w = Waypoints.On(bee.transform, "Bee", 77); yield return null; yield return null;
            if (shots != null) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shots, "screen_minimap.png")); yield return null; yield return null; }
            Say(w != null && Waypoints.Current == w && mm.View.Shows(w.Key) && mm.PinsShown == 1 && mm.Says.StartsWith("Bee"), $"a waypoint on Bee: a pin on the map, a marker on the screen, and the line says '{mm.Says}'");
            Stand(pos + new Vector3(30, 0, 30)); yield return null; yield return null;
            Say(w != null && (w.spot - bee.transform.position).magnitude < 0.2f, "Bee moves and the waypoint is where they are");
            NameRule.Add("in a test", hide); yield return null; yield return null;
            Say(w != null && w.quiet && !mm.View.Shows(w.Key) && mm.PinsShown == 0 && mm.Says == "" && Waypoints.Current == null && (w.beam == null || !w.beam.activeSelf), $"their name hidden: the waypoint is quiet (no pin, no marker, no beam, nothing said: '{mm.Says}')");
            var held = w != null ? w.spot : Vector3.zero; Stand(pos + new Vector3(-40, 0, 10)); yield return null; yield return null;
            Say(w != null && (w.spot - held).magnitude < 0.01f, "and while it is quiet it does not learn where they have gone");
            NameRule.Remove(hide); yield return null; yield return null;
            Say(w != null && !w.quiet && mm.View.Shows(w.Key) && (w.spot - bee.transform.position).magnitude < 0.2f, "their name back: the waypoint is back, on them");
            Waypoints.Remove(w); yield return null;
            Say(Waypoints.All.Count == 0, "taken away");

            // ---- a waypoint on a spot: the way to it, and arriving
            var road2 = Street.Doc != null ? Street.Doc.roads.FirstOrDefault(r => r.pts.Count > 1) : null;
            Vector3 spot = road2 != null ? PlanDoc.World(road2.pts[road2.pts.Count - 1].x, road2.pts[road2.pts.Count - 1].y, StreetDoc.GroundZ) : pos + new Vector3(60, 0, 0);
            int had = Waypoints.Routes; var ws = Waypoints.OnSpot(spot);
            until = Time.realtimeSinceStartup + 20f; while (Time.realtimeSinceStartup < until && Waypoints.Routes == had) yield return null;
            yield return null; yield return null;
            var route = Waypoints.Route;
            Say(route != null && route.Count >= 2 && (route[route.Count - 1] - MapPaint.XZ(spot)).magnitude < 9f, $"the way on foot to a spot {(spot - pos).magnitude:0} m off is worked out ({(route == null ? 0 : route.Count)} corners; called '{ws.name}')");
            Say(mm.View.line.Count >= 2, $"and drawn on the minimap ({mm.View.line.Count} points)");
            foreach (var step in WaysOnFoot(me, town, mm, spot, route)) yield return step;
            Waypoints.Remove(ws);
            var here = Waypoints.OnSpot(pos + new Vector3(1.5f, 0, 0)); yield return null; yield return null;
            Say(!Waypoints.All.Contains(here), "a waypoint on the spot I am standing at ends: I am there");
            for (int i = 0; i < 9; i++) Waypoints.OnSpot(pos + new Vector3(100 + i * 20, 0, 50), "spot " + i, false);
            Say(Waypoints.All.Count == Waypoints.Most && Waypoints.All[0].name == "spot 3" && Waypoints.All.Select(x => x.colour).Distinct().Count() == Waypoints.Most, $"nine set, the newest six are kept, each a color of its own ({Waypoints.All.Count})");
            yield return null; yield return null;
            Say(mm.PinsShown == Waypoints.Most, $"each has its marker on the screen ({mm.PinsShown})");
            Waypoints.Clear(); Say(Waypoints.All.Count == 0, "cleared");
            Say(!Waypoints.Share(Waypoints.OnSpot(pos + new Vector3(50, 0, 0), null, false)), "alone, sharing sends nothing"); Waypoints.Clear(false);

            // ---- marking what is looked at
            var cam = Camera.main;
            if (cam != null)
            {
                Waypoints.MarkLook(me.transform, cam); int n1 = Waypoints.All.Count; var first = n1 > 0 ? Waypoints.All[0] : null;
                if (n1 == 1 && !first.moving) { Waypoints.MarkLook(me.transform, cam); Say(Waypoints.All.Count == 0, $"the mark key puts a waypoint where I look ('{first.name}', {(first.spot - cam.transform.position).magnitude:0.0} m off) and on the same spot again takes it away"); }
                else Say(n1 <= 1, $"the mark key, looking at {(n1 == 0 ? "nothing" : first.name)}: {n1} waypoint(s)");
                Waypoints.Clear(false);
            }

            // ---- the big map
            Stand(pos + new Vector3(0, 0, 25)); yield return null;
            BigMap.Open(me); yield return null; yield return null; yield return null;
            var big = BigMap.Now;
            Say(big != null && me.inputCaptured && !mm.Shown, "the big map opens; the small one steps aside");
            if (big != null)
            {
                Say(big.Rows.Contains("Bee") && big.Rows.Contains("Home") && big.Rows.Count > 8, $"its list names Bee, home and the places ({big.Rows.Count} rows: {string.Join(", ", big.Rows.Take(9))}...)");
                Say(big.View.Shows("me") && big.View.Shows("pl77"), "I and Bee are marked on it");
                big.Click(big.View.ToWindow(MapPaint.XZ(bee.transform.position))); yield return null;
                var wb = Waypoints.Of(bee.transform); Say(wb != null, "a click on Bee's mark sets a waypoint that follows them"); yield return null; yield return null;
                if (wb != null) { big.Click(big.View.ToWindow(MapPaint.XZ(wb.spot)) + new Vector2(0, 12)); Say(Waypoints.All.Count == 0, "a click on the waypoint takes it away"); }
                big.Click(big.View.ToWindow(MapPaint.XZ(pos) + new Vector2(70, 40))); yield return null;
                Say(Waypoints.All.Count == 1 && !Waypoints.All[0].moving, $"a click on open ground sets one there ('{(Waypoints.All.Count > 0 ? Waypoints.All[0].name : "")}')");
                yield return null; yield return null;
                Say(big.Rows.Count > 0 && big.Rows[0] != "Home", $"and the list begins with the waypoints ({big.Rows.FirstOrDefault()})");
                yield return Scan("the big map");
                if (shots != null) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shots, "screen_big_map.png")); yield return null; yield return null; }
                BigMap.Shut(); yield return null; yield return null; yield return null;
                Say(BigMap.Now == null && !me.inputCaptured && mm.Shown, "shut: the game has the keys again and the small map is back");
            }
            Waypoints.Clear(false);

            // ---- the settings
            MiniMap.SetForTest(MiniMap.Off, false); yield return null; yield return null;
            Say(!mm.Shown && MiniMap.ChatLift == 0, "switched off in the settings, it is gone and the chat is back down");
            MiniMap.SetForTest(MiniMap.Turning, true); yield return null; yield return null;
            var r = mm.View.window.rect; float yaw = cam != null ? cam.transform.eulerAngles.y : 0;
            Say(mm.Shown && mm.View.round && Mathf.Abs(r.width - r.height) < 1f && Mathf.Abs(Mathf.DeltaAngle(mm.View.turn, yaw)) < 0.5f, $"round, and turning with me (turned {mm.View.turn:0}°, I face {yaw:0}°)");
            Say(Player.Controls.All.Any(a => a.id == "map") && Player.Controls.All.Any(a => a.id == "waypoint") && Player.Controls.All.Any(a => a.id == "waypoint_clear"), "the map, the mark and the clear keys are in the controls");
            Say(HelpBook.Find("waypoint").Any(), "the help has a page about it");
            Debug.Log($"[MapTest] done: {_bad} wrong");
        }
    }
}
