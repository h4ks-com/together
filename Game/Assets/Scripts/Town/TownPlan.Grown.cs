using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The town as a village grows (drawn by Art/world/towns/grown.py, shipped as Resources/Town/grown.json): a few old roads that go
    /// round the hills, one short High Street, and everything else branching off them at T junctions and ending in closes, with
    /// footpaths between the closes and woods left standing. It takes the place of the quarters laid out by ruler (the centre's
    /// blocks, the harbour's and the beach's streets, the canals' grid, the old town's rings). What goes round stays: the tram, the
    /// cable cars, the lagoon boat and its landings, the three long footbridges; so do the harbour's basins and quays, the
    /// promenade along the beach, the fountain's square, the hilltop, the church, the big wheel and the balloon field.
    /// </summary>
    public partial class TownPlan
    {
        /// <summary>The drawn town, read on the game's own thread before the island is thought out. Null: the island as it was first made.</summary>
        public static string GrownText;
        public static void LoadGrown() { var t = Resources.Load<TextAsset>("Town/grown"); GrownText = t != null ? t.text : null; if (t != null) Resources.UnloadAsset(t); }
        bool _grow;

        void GrownTown()
        {
            var j = JObject.Parse(GrownText);
            // ---- what stays of the quarters
            Square(new Vector2(-1110, 1240), 84, 64, "city_fountain", "Fountain Square");
            places.Add(new Place { name = "the towers", alias = "city center downtown middle of town high street", at = new Vector2(-1060, 1200) });
            HarbourKept(new Vector2(-(float)j["light"][0], -(float)j["light"][1])); HilltopKept(); CoastKept(); CountrySide();
            places.Add(new Place { name = "the water meadows", alias = "the canals canal quarter canals meadows", at = new Vector2(-77, 890) });
            // (where the tram's stops were, the places keep their names)
            foreach (var (n, p) in new[] { ("Old Town Foot", new Vector2(-1010, 1600)), ("Market Street", new Vector2(-860, 1320)), ("Lagoon Side", new Vector2(-860, 960)), ("Harbor Gate", new Vector2(-1010, 560)), ("West Gardens", new Vector2(-1160, 840)), ("Towers", new Vector2(-1160, 1220)) }) places.Add(new Place { name = n, alias = "", at = p });
            var cable = lines.Find(l => l.id == "cable");
            places.Add(new Place { name = "the cable car station", alias = "cable car", at = cable.pts[0] + new Vector2(0, -7) });
            places.Add(new Place { name = "the hilltop", alias = "hill top view cable car station", at = cable.pts[1] + (cable.pts[1] - cable.pts[0]).normalized * 9 });
            Kirk(); Reindex();
            int kept = strips.Count;      // (what is paved so far is the town's own places: no house of the new roads stands on any of it)

            // ---- the roads: the old ones wide and flagged, the roads off them narrower, the oldest lanes cobbled, footpaths of sand
            var grown = new List<Strip>(); int lanes = 0; var ways = new List<(char kind, bool close, bool high, List<Vector2> pts)>();
            int ri = -1; var names = j["names"] as JArray;
            foreach (var r in j["roads"])
            {
                ri++; char kind = ((string)r[0])[0]; bool close = (int)r[1] == 1; int h0 = (int)r[2][0] / 2, h1 = (int)r[2][1] / 2; int n = (((JArray)r).Count - 3) / 2;
                float w = kind == 't' ? 4.4f : kind == 'r' ? 3.4f : kind == 'l' ? 2.8f : kind == 'w' ? 2.4f : 1.6f; var cover = kind == 'l' ? Cover.Cobble : kind == 'p' || kind == 'w' ? Cover.Sand : kind == 'r' && lanes++ % 4 == 3 ? Cover.Sand : Cover.Flag; Vector2 P(int i) => new Vector2(-(float)r[3 + i * 2], -(float)r[4 + i * 2]);
                for (int i = 0; i + 1 < n; i++)
                {
                    Vector2 a = P(i), b = P(i + 1); if (Ours(a) || Ours(b) || Shore((a + b) / 2) < 3f) continue;      // (not on the street's own land, and over water only a bridge goes)
                    var s = new Strip { a = a, b = b, w = h1 > h0 && i >= h0 && i <= h1 ? 8f : w, cover = cover }; strips.Add(s); grown.Add(s);
                }
                string name = names != null && ri < names.Count ? (string)names[ri] : ""; if (name.Length > 0 && n > 2)
                {
                    // its name: known as a place (its middle), and on a plate at its mouth, a second one at its far end if it is long and goes through
                    var mid = P(n / 2); if (!Ours(mid) && Shore(mid) > 3f) places.Add(new Place { name = name, alias = "", at = mid, road = true });
                    void Plate(Vector2 at, Vector2 d) { var o = new Vector2(-d.y, d.x); var q = at + d * 6.5f + o * (w / 2 + 0.55f); if (!Ours(q, -4) && Shore(q) > 4f) signs.Add((q, Ang(-d), name)); }
                    Plate(P(0), (P(1) - P(0)).normalized); if (!close && n > 14) Plate(P(n - 1), (P(n - 2) - P(n - 1)).normalized);
                }
                for (int i = 0; i < n; ) { var run = new List<Vector2>(); for (; i < n && !Ours(P(i)) && Shore(P(i)) >= 3f; i++) run.Add(P(i)); i++; if (run.Count > 1) ways.Add((kind, close && i > n, h1 > h0, run)); }
                if (close && n > 1 && !Ours(P(n - 1)) && Shore(P(n - 1)) > 12f) { var s = new Strip { a = P(n - 1), b = P(n - 1) + Vector2.right * 0.1f, w = 11f, cover = cover }; strips.Add(s); grown.Add(s); }      // (the round at the end of a close)
            }

            // ---- the houses, each with its front to its road
            int put = 0, asked = 0; var homes = new List<Building>(); var field0 = field; var deep = Together.World.Deep.There;
            foreach (var h in j["houses"])
            {
                asked++; string kind = (string)h[0]; var c = new Vector2(-(float)h[1], -(float)h[2]); float ang = Mathf.Repeat((float)h[3] + 180f, 360f); int w = Mathf.Clamp(Mathf.RoundToInt((float)h[4] / 3f), 2, 14), d = Mathf.Clamp(Mathf.RoundToInt((float)h[5] / 3f), 2, 10);
                if ((c - field0).magnitude < 62 || (c - ferris).magnitude < 44) continue; if (Together.World.Rail.Near(-c.x, -c.y, Mathf.Max((float)h[4], (float)h[5]) * 0.75f + 8f)) continue; float reach = Mathf.Sqrt(w * w + d * d) * 1.5f;
                if (deep && Together.World.Deep.Slab(-c.x, -c.y, reach + 2f)) continue;      // (not over a way down to the trains)
                bool on = false; for (int k = 0; k < kept && !on; k++) { var s = strips[k]; if (s.cover == Cover.None) continue; on = Seg(c, s.a, s.b) < s.w / 2 + Mathf.Min(w, d) * 1.5f + 1f; } if (on) continue;
                // houses of today as the land's villages have them (ShoreHouse), each its own length and depth: no city blocks
                float len = (float)h[4], dep = (float)h[5]; var (sk, fl, sh) = kind switch
                {
                    "shop" => (_rnd.Next(5) == 0 ? "bakehouse" : "row", 2, true),
                    "villa" => ("tallhouse", 2, false),
                    "bungalow" => ("cottage", 1, false),
                    "row" => ("row", 2, _rnd.Next(12) == 0),
                    "cottage" => (_rnd.Next(3) == 0 ? "flintcot" : "cottage", 1, false),
                    "semis" => ("gable", 2, false),
                    _ => (_rnd.Next(4) == 0 ? "cottage" : "gable", 2, false),
                };
                var b = new Building { id = "b" + _n++, style = Style.shore, kind = sk, era = 2025, x = c.x, y = c.y, ang = ang, l = len, t = dep, w = w, d = d, floors = fl, wall = _rnd.Next(64), accent = _rnd.Next(64), seed = _rnd.Next(10000), shop = sh };
                if (Problem(b) != null) continue; buildings.Add(b); Index(b); put++; homes.Add(b);
            }

            // ---- the pubs, the hall and the school (their ground was kept free of houses when the town was drawn)
            var sites = new List<(string kind, Vector2 c, float ang, float w, float d, Building b)>(); int pubs = 0; string[] pubNames = { "The Valeyard Arms", "The Seven Crows", "The Raven", "The Lamplighter", "The Heath Hen" };
            foreach (var h in j["sites"] ?? new JArray())
            {
                string kind = (string)h[0]; var c = new Vector2(-(float)h[1], -(float)h[2]); float ang = Mathf.Repeat((float)h[3] + 180f, 360f), sw = (float)h[4], sd = (float)h[5]; Building b = null; var f = Dir(ang);
                if (kind == "pub" || kind == "hall" || kind == "school")
                {
                    float len = kind == "school" ? 30f : sw, dep = kind == "school" ? 11f : sd; var at = kind == "school" ? c - f * (sd / 2 - 8f) : c;
                    b = new Building { id = "b" + _n++, style = Style.shore, kind = kind == "pub" ? "inn" : "hall", era = 2025, x = at.x, y = at.y, ang = ang, l = len, t = dep, w = Mathf.RoundToInt(len / 3f), d = Mathf.RoundToInt(dep / 3f), floors = kind == "school" ? 1 : 2, wall = _rnd.Next(64), accent = _rnd.Next(64), seed = _rnd.Next(10000), sign = kind == "pub" ? pubNames[pubs++ % pubNames.Length] : kind == "hall" ? "Village Hall" : "Heathside School" };
                    if (Problem(b) != null) b = null; else { buildings.Add(b); Index(b); }
                }
                sites.Add((kind, c, ang, sw, sd, b));
            }

            // ---- the woods, and nothing that grows or stands left on a new road
            int trees = 0; string[] wood = { "city_pine", "city_pine", "city_pine", "city_pine", "city_pine", "street_tree_birch", "street_tree_birch", "street_tree_birch", "street_tree_maple", "city_pine" };
            foreach (var t in j["trees"] ?? new JArray()) { var p = new Vector2(-(float)t[0], -(float)t[1]); if (Shore(p) < 10f) continue; if (Add(wood[(int)t[2] % wood.Length], p, R(0, 360)) != null) trees++; }
            var cells = new Dictionary<(int, int), List<Strip>>(); foreach (var s in grown) { var (cx, cy) = Cell((s.a + s.b) / 2); if (!cells.TryGetValue((cx, cy), out var l)) cells[(cx, cy)] = l = new List<Strip>(); l.Add(s); }
            props.RemoveAll(q =>
            {
                if (q.afloat || q.kind == "city_tram_stop" || q.kind == "city_fountain" || q.kind == "city_lighthouse" || q.kind == "city_ferris") return false; var (cx, cy) = Cell(q.P);
                for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (cells.TryGetValue((cx + i, cy + k), out var l)) foreach (var s in l) if (Seg(q.P, s.a, s.b) < s.w / 2 + (q.kind.Contains("tree") || q.kind == "city_pine" || q.kind == "city_cypress" ? 1.2f : 0.4f)) return true; return false;
            });
            buildings.RemoveAll(b => b.style != Style.church && (b.Centre - ferris).magnitude < b.Reach + 22); Reindex();
            props.RemoveAll(q => !q.afloat && Together.World.Rail.Near(-q.x, -q.y, q.kind.Contains("tree") || q.kind == "city_pine" ? 8.5f : 7f)); buildings.RemoveAll(b => b.style == Style.shore && Together.World.Rail.Near(-b.x, -b.y, 12f)); Reindex();
            int before = props.Count; var still = new HashSet<Building>(buildings); homes.RemoveAll(b => !still.Contains(b));
            bool Road(Vector2 p, float m) { if (Together.World.Rail.Near(-p.x, -p.y, 7f + m)) return true; var (cx, cy) = Cell(p); for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (cells.TryGetValue((cx + i, cy + k), out var l)) foreach (var s in l) if (Seg(p, s.a, s.b) < s.w / 2 + m) return true; return false; }
            Gardens(homes, Road); int gardens = props.Count - before; Furniture(ways, Road); Commons(sites, Road); props.RemoveAll(q => !q.afloat && Together.World.Rail.Near(-q.x, -q.y, 7f));
            OffTheRails();
            Debug.Log($"[Town] the town that grew: {grown.Count} lengths of road and path, {put} of {asked} houses stand, {trees} trees in its woods; {gardens} things in and round its gardens, {props.Count - before - gardens} along its roads");
            Clear();
        }

        /// <summary>Something long (a hedge, a fence) set out from a to b in lengths of two meters; never on a road, never through a house.</summary>
        int Along(string kind, Vector2 a, Vector2 b, System.Func<Vector2, float, bool> road)
        {
            float len = (b - a).magnitude; if (len < 1.4f) return 0; var d = (b - a) / len; bool hedge = kind == "street_hedge"; int n = hedge ? Mathf.Max(1, Mathf.RoundToInt(len / 2.2f)) : Mathf.Max(1, Mathf.FloorToInt(len / 2f + 0.2f));
            float each = hedge ? len / n : 2f, from = hedge ? 0 : (len - n * 2f) / 2; int put = 0; float yaw = Ang(d) + 90;
            for (int i = 0; i < n; i++) { var c = a + d * (from + (i + 0.5f) * each); if (road(c, 0.25f) || signs.Exists(q => (q.p - c).sqrMagnitude < 2.9f)) continue; if (Add(kind, c, yaw + (hedge && i % 2 == 1 ? 180 : 0)) != null) put++; }
            if (!hedge && put > 0) for (int i = 0; i <= n; i++) { var c = a + d * (from + i * 2f); if (!road(c, 0.2f)) Add("street_picket_post", c, yaw); }
            return put;
        }

        /// <summary>What a village house has round it: a front garden behind a hedge or a picket fence with a gap for the gate (or open to the lane),
        /// a hedge down one side and along the back, the bin by the side wall, a letter box at the gate, a tree or a clipped bush in front,
        /// and in the back garden a bench, a bird bath, a table and chairs, now and then a greenhouse or a washing line.</summary>
        void Gardens(List<Building> homes, System.Func<Vector2, float, bool> road)
        {
            foreach (var b in homes)
            {
                Vector2 c = b.Centre, f = Dir(b.ang), s = new Vector2(-f.y, f.x); float hw = b.l / 2, hd = b.t / 2; int r = _rnd.Next(100), r2 = _rnd.Next(100), r3 = _rnd.Next(100);
                if (b.shop) { if (r < 40) Add("street_bush_box", c + f * (hd + 0.8f) + s * (hw - 0.7f)); if (r < 40) Add("street_bush_box", c + f * (hd + 0.8f) - s * (hw - 0.7f)); if (r2 < 30) Add("shore_cafe_2025", c + f * (hd + 1.5f) + s * R(-hw * 0.6f, hw * 0.6f), b.ang + R(-20, 20)); continue; }
                float g = 1f; for (; g < 8f; g += 0.25f) if (road(c + f * (hd + g), 0.45f)) break; if (g >= 8f) g = 4.5f; g = Mathf.Min(g, 6.5f);
                float side = hw + R(1.1f, 1.8f); Vector2 fa = c + f * (hd + g) - s * side, fb = c + f * (hd + g) + s * side, mid = c + f * (hd + g) + s * R(-hw * 0.4f, hw * 0.4f);
                string edge = g < 1.8f ? null : r < 40 ? "street_hedge" : r < 64 ? "street_picket" : null;
                if (edge != null)
                {
                    Along(edge, fa, mid - s * 0.85f, road); Along(edge, mid + s * 0.85f, fb, road); Along(edge, fa, fa - f * (g + 0.6f), road);
                    if (r2 < 9) Add("street_gate", mid, b.ang); if (r2 >= 9 && r2 < 40) Add("mailbox", mid + s * 1.15f + f * 0.45f, b.ang);
                }
                else if (r2 < 22 && g >= 1.8f) Add("mailbox", mid + s * 1.15f - f * 0.3f, b.ang);
                if (r3 < 58) Add("wheelie_bin", c - s * (hw + 0.75f) + f * (hd - R(1f, 2.5f)), b.ang + (r3 % 2 == 0 ? 0 : 90));
                if (g > 2.6f)
                {
                    int t = _rnd.Next(100); var at = c + f * (hd + g * 0.55f) + s * (hw * R(0.45f, 0.9f)) * (t % 2 == 0 ? 1 : -1);
                    if (t < 16) Add(t < 7 ? "street_tree_cherry" : t < 12 ? "street_tree_birch" : "street_tree_maple", at, R(0, 360)); else if (t < 40) Add("street_bush_box", at, R(0, 360)); else if (t < 47) Add("street_bush_hydrangea", at, R(0, 360));
                }
                // the back garden
                float back = R(6f, 10f); Vector2 ba = c - f * (hd + back) - s * side, bb = c - f * (hd + back) + s * side; int q = _rnd.Next(100);
                if (q < 46) Along("street_hedge", ba, bb, road); if (q >= 30 && q < 62) Along("street_hedge", ba, ba + f * back, road);
                int u = _rnd.Next(100); var spot = c - f * (hd + R(2f, back - 1.5f)) + s * R(-hw * 0.8f, hw * 0.8f); float turn = b.ang + R(-30, 30);
                if (u < 12) Add("garden_bench", spot, turn + 180); else if (u < 20) Add("bird_bath", spot); else if (u < 31) Add("patio_set", spot, turn); else if (u < 34) Add("shore_greenhouse", spot, b.ang + 90); else if (u < 38) Add("shore_rotaryline", spot); else if (u < 43) Add("street_tree_cherry", spot, R(0, 360)); else if (u < 46) Add("bbq_grill", spot, turn);
            }
        }

        /// <summary>The ground a village shares: the green with its trees, seats and paths; small greens among the houses; playgrounds behind a
        /// low fence; allotments with their beds, sheds of glass and hens; the pub's garden, the hall's notice board, the school's yard.</summary>
        void Commons(List<(string kind, Vector2 c, float ang, float w, float d, Building b)> sites, System.Func<Vector2, float, bool> road)
        {
            string Near(Vector2 p) { string best = null; float d = 1e9f; foreach (var q in places) if (q.road) { float e = (q.at - p).sqrMagnitude; if (e < d) { d = e; best = q.name; } } return best ?? "the lane"; }
            void Put(string kind, Vector2 p, float rot = 0) { if (!road(p, 0.4f) && !Together.World.Rail.Near(-p.x, -p.y, 8f)) Add(kind, p, rot); }
            string[] green = { "street_tree_maple", "street_tree_cherry", "street_tree_birch", "street_tree_maple" };
            foreach (var (kind, c, ang, w, d, b) in sites)
            {
                Vector2 f = Dir(ang), s = new Vector2(-f.y, f.x); float hw = w / 2, hd = d / 2; Vector2 At(float u, float v) => c + s * u + f * v;
                void Fence(string what, float gate)
                {
                    Along(what, At(-hw, hd), At(-gate, hd), road); Along(what, At(gate, hd), At(hw, hd), road); Along(what, At(hw, hd), At(hw, -hd), road); Along(what, At(hw, -hd), At(-hw, -hd), road); Along(what, At(-hw, -hd), At(-hw, hd), road);
                }
                switch (kind)
                {
                    case "green":
                        if (w > 40)
                        {
                            places.Add(new Place { name = "the green", alias = "village green common park", at = c });
                            strips.Add(new Strip { a = At(-hw + 2, hd - 2), b = At(hw - 2, -hd + 2), w = 1.6f, cover = Cover.Sand }); strips.Add(new Strip { a = At(-hw + 2, -hd + 2), b = At(hw * 0.3f, hd - 2), w = 1.6f, cover = Cover.Sand });
                            for (float u = -hw + 3; u <= hw - 3; u += R(9f, 13f)) { Put(green[_rnd.Next(4)], At(u + R(-1, 1), hd - 3 + R(-1, 1)), R(0, 360)); Put(green[_rnd.Next(4)], At(u + R(-1, 1), -hd + 3 + R(-1, 1)), R(0, 360)); }
                            for (float v = -hd + 12; v <= hd - 12; v += R(9f, 13f)) { Put(green[_rnd.Next(4)], At(-hw + 3, v), R(0, 360)); Put(green[_rnd.Next(4)], At(hw - 3, v), R(0, 360)); }
                            for (int k = 0; k < 6; k++) { var p = At(Mathf.Cos(k * 1.047f + 0.4f) * hw * 0.62f, Mathf.Sin(k * 1.047f + 0.4f) * hd * 0.62f); Put("street_bench", p, Ang(c - p)); }
                            Put("shore_treebench", At(hw * 0.35f, -hd * 0.2f)); Put("street_tree_maple", At(hw * 0.35f, -hd * 0.2f)); Put("shore_fountain_2025", At(-hw * 0.3f, hd * 0.3f), ang); Put("shore_board_2025", At(0, hd - 1.2f), ang);
                            foreach (var (u, v) in new[] { (-1f, 1f), (1f, 1f), (1f, -1f), (-1f, -1f) }) Put("street_lamp_globe", At(u * (hw - 1.5f), v * (hd - 1.5f)), Ang(-(s * u + f * v)));
                            for (int k = 0; k < 3; k++) Put("shore_picnic", At(R(-hw * 0.5f, hw * 0.1f), R(-hd * 0.5f, 0)), R(0, 180));
                        }
                        else
                        {
                            int n = 3 + _rnd.Next(3); for (int k = 0; k < n; k++) Put(green[_rnd.Next(4)], At(R(-hw + 2, hw - 2), R(-hd + 2, hd - 2)), R(0, 360));
                            if (_rnd.Next(3) == 0) Put("shore_treebench", At(R(-3, 3), R(-2, 2))); else Put("street_bench", At(R(-4, 4), hd - 2.5f), ang); Put("shore_lamp_2025", At(hw - 1.5f, hd - 1f), ang + 180);
                            if (_rnd.Next(2) == 0) Put("street_bush_hydrangea", At(R(-hw + 2, hw - 2), -hd + 2.5f), R(0, 360));
                        }
                        break;
                    case "play":
                        places.Add(new Place { name = "the playground by " + Near(c), alias = "playground swings slide", at = At(0, hd + 1) }); Fence("street_picket", 1.2f);
                        Put("shore_swings_1975", At(-hw * 0.5f, -hd * 0.35f), ang + R(-12, 12)); Put("shore_slide_1975", At(hw * 0.45f, -hd * 0.2f), ang + 90 + R(-15, 15)); Put("shore_seesaw_1975", At(0, hd * 0.35f), ang + R(20, 70)); Put("shore_hoop_1995", At(hw - 2.5f, hd * 0.45f), ang + 180);
                        Put("shore_spacehopper", At(R(-3, 3), R(-2, 2)), R(0, 360)); Put("street_bench", At(-hw + 1.2f, hd * 0.3f), Ang(s)); Put("street_bench", At(hw - 4.5f, -hd + 1.2f), ang); Put("wheelie_bin", At(-2.2f, hd - 0.9f), ang); Put("street_tree_birch", At(-hw + 2.5f, -hd + 2.5f), R(0, 360));
                        break;
                    case "allot":
                        places.Add(new Place { name = "the allotments by " + Near(c), alias = "allotments vegetable gardens plots", at = At(0, hd + 1) }); Fence("street_picket", 1.4f);
                        strips.Add(new Strip { a = At(0, hd), b = At(0, -hd + 3), w = 1.4f, cover = Cover.Sand });
                        for (float v = hd - 5; v > -hd + 4; v -= R(6.5f, 8.5f)) for (int side = -1; side <= 1; side += 2) for (float u = 4.5f + R(0, 2); u < hw - 4; u += R(6.5f, 9f))
                        {
                            var p = At(side * u, v + R(-1, 1)); int k = _rnd.Next(20); float turn = ang + R(-6, 6);
                            if (k < 9) { Put("shore_beds_2025", p, turn + 90); } else if (k < 11) Put("shore_greenhouse", p, turn + 90); else if (k < 12) Put("shore_polytunnel", p, turn); else if (k < 13) Put("shore_henhouse", p, turn + 180); else if (k < 14) Put("shore_woodpile", p, turn); else if (k < 15) Put("shore_trough", p, turn); else if (k < 16) Put("shore_pump", p, turn); else if (k < 17) Put("street_tree_cherry", p, R(0, 360)); else if (k < 18) Put("shore_hayrack", p, turn); else if (k < 19) Put("garden_bench", p, turn + 180);
                        }
                        Put("shore_board_2025", At(2.4f, hd + 0.8f), ang); Put("wheelie_bin", At(-2.6f, hd - 1f), ang);
                        break;
                    case "pub":
                        if (b == null) break; places.Add(new Place { name = b.sign, alias = "pub inn tavern bar", at = At(0, hd + 2.5f) });
                        for (int k = 0; k < 4; k++) { var p = At(hw + 3f + (k % 2) * 3.4f, hd - 2.5f - (k / 2) * 4f); Put("shore_picnic", p, ang + R(-10, 10)); if (k % 2 == 0) Put("shore_parasol_2025", p + s * 1.7f - f * 2f); }
                        Along("street_picket", At(hw + 0.8f, hd + 0.3f), At(hw + 9f, hd + 0.3f), road); Put("street_lamp_lantern", At(-hw - 0.9f, hd + 1f), ang); Put("street_bush_box", At(-1.6f, hd + 0.7f)); Put("street_bush_box", At(1.6f, hd + 0.7f)); Put("shore_bikes_2025", At(-hw - 3f, hd - 2f), ang + 90);
                        break;
                    case "hall":
                        if (b == null) break; places.Add(new Place { name = "the village hall", alias = "hall community church hall", at = At(0, hd + 2.5f) });
                        Put("shore_board_2025", At(hw * 0.6f, hd + 1.4f), ang); Put("street_bench", At(-hw * 0.6f, hd + 0.9f), ang); Put("shore_bikes_2025", At(hw + 2.5f, hd - 2f), ang + 90); Put("street_lamp_lantern", At(-hw - 0.8f, hd + 1.2f), ang);
                        break;
                    case "school":
                        if (b == null) break; places.Add(new Place { name = "the school", alias = "school schoolyard primary school", at = At(0, hd + 1) }); Fence("street_picket", 1.5f);
                        Put("shore_hoop_1995", At(-hw + 5f, hd * 0.25f), ang + 90); Put("shore_hoop_1995", At(hw - 5f, hd * 0.25f), ang - 90); Put("shore_bikes_2025", At(-6f, hd - 2.5f), ang); Put("shore_bikes_2025", At(-10f, hd - 2.5f), ang);
                        for (int k = 0; k < 4; k++) Put("street_bench", At(-hw + 1.4f, hd - 6f - k * 5f), Ang(s)); for (int k = 0; k < 5; k++) Put(green[k % 4], At(hw - 2.5f, hd - 4f - k * 7.5f), R(0, 360));
                        Put("shore_board_2025", At(3f, hd + 0.8f), ang); Put("shore_seesaw_1975", At(hw * 0.4f, hd * 0.55f), ang + 30); Put("shore_fountain_2025", At(6f, -hd + 22f), ang);
                        break;
                }
            }
        }

        /// <summary>What stands along the lanes: lamps on alternating sides, a bench here and there, a post box where a road begins, racks for
        /// bicycles; at the end of a close a lamp, a bench and sometimes a seat round a tree; on the High Street lamps both sides, planters,
        /// tables outside, a notice board, a flower kiosk, a phone box, a drinking fountain and the recycling.</summary>
        void Furniture(List<(char kind, bool close, bool high, List<Vector2> pts)> ways, System.Func<Vector2, float, bool> road)
        {
            int nth = 0;
            foreach (var (kind, close, high, pts) in ways)
            {
                if (kind == 'w') { Walk(pts, road); continue; } if (kind == 'p') continue; nth++;
                float w = high ? 8f : kind == 't' ? 4.4f : kind == 'r' ? 3.4f : 2.8f, step = high ? 22f : kind == 'l' ? 34f : 44f, at = R(6f, 20f), bench = R(60f, 160f), run = 0; int sideN = _rnd.Next(2);
                string lamp = high ? "street_lamp_crook" : kind == 'l' ? "street_lamp_lantern" : kind == 't' ? "street_lamp_globe" : "shore_lamp_2025"; int extra = 0;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], d = pts[i + 1] - a; float len = d.magnitude; if (len < 0.1f) continue; d /= len; var o = new Vector2(-d.y, d.x);
                    for (; at < run + len; at += step)
                    {
                        float sgn = sideN++ % 2 == 0 ? 1 : -1; var p = a + d * (at - run);
                        Add(lamp, p + o * sgn * (w / 2 - 0.3f), Ang(-o * sgn)); if (high) Add(lamp, p - o * sgn * (w / 2 - 0.3f), Ang(o * sgn));
                        if (high) { Add("city_planter", p + d * 7 + o * sgn * (w / 2 - 0.7f)); int e = extra++; string x = e == 1 ? "shore_board_2025" : e == 2 ? "shore_bikes_2025" : e == 3 ? "shore_flowerkiosk_2025" : e == 4 ? "shore_phonebox_1955" : e == 5 ? "shore_fountain_2025" : e == 6 ? "shore_recycling_2025" : e == 7 ? "shore_bikes_2025" : e % 2 == 0 ? "street_bench" : null; if (x != null) Add(x, p + d * 11 - o * sgn * (w / 2 - 0.9f), Ang(o * sgn)); }
                    }
                    for (; bench < run + len; bench += R(150f, 320f)) { float sgn = _rnd.Next(2) == 0 ? 1 : -1; var p = a + d * (bench - run) + o * sgn * (w / 2 + 0.75f); if (!road(p, 0.3f)) Add("street_bench", p, Ang(-o * sgn)); }
                    if (i == 1 && !high && nth % 3 == 0) Add("street_postbox", a + o * (w / 2 + 0.35f), Ang(-o));
                    if (i == 2 && !high && nth % 14 == 5) Add("shore_bikes_2025", a + o * (w / 2 + 1.3f), Ang(-o));
                    run += len;
                }
                if (close && pts.Count > 2)
                {
                    Vector2 e = pts[pts.Count - 1], d = (e - pts[pts.Count - 2]).normalized, o = new Vector2(-d.y, d.x);
                    Add("shore_lamp_2025", e + d * 5.1f, Ang(-d)); if (nth % 5 == 0) Add("shore_treebench", e); else if (nth % 2 == 0) Add("street_bench", e + o * 5.0f, Ang(-o));
                }
            }
        }

        /// <summary>What stands along the walking trail from the home street to the station: a lantern every forty-five meters, now and then a bench with
        /// flowers beside it, and trees in blossom on either side wherever there is room for them (never on a road, in the water or in a house's way).</summary>
        /// <summary>The walk from the street to Valeyard Cross.</summary>
        public readonly List<Vector2> trail = new List<Vector2>();
        void Walk(List<Vector2> pts, System.Func<Vector2, float, bool> road)
        {
            trail.AddRange(pts);
            const float w = 2.4f; float lamp = 12f, bench = 70f, tree = 8f, run = 0; int side = 0, nth = 0; string[] trees = { "street_tree_cherry", "street_tree_birch", "street_tree_cherry", "street_tree_maple" }; int set = 0;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vector2 a = pts[i], d = pts[i + 1] - a; float len = d.magnitude; if (len < 0.1f) continue; d /= len; var o = new Vector2(-d.y, d.x);
                for (; lamp < run + len; lamp += 45f) { float s = side++ % 2 == 0 ? 1 : -1; var p = a + d * (lamp - run) + o * s * (w / 2 + 0.55f); if (!road(p, 0.2f) && Shore(p) > 2.5f && Add("street_lamp_lantern", p, Ang(-o * s)) != null) set++; }
                for (; bench < run + len; bench += 140f)
                {
                    float s = nth++ % 2 == 0 ? 1 : -1; var p = a + d * (bench - run) + o * s * (w / 2 + 0.8f); if (road(p, 0.4f)) { bench -= 128f; continue; }
                    if (Add("street_bench", p, Ang(-o * s)) == null) continue; set++; Add("street_flowerbed", p + d * 2.1f, Ang(-o * s)); Add(nth % 2 == 0 ? "street_bush_hydrangea" : "street_bush_box", p - d * 1.7f, R(0, 360));
                }
                for (; tree < run + len; tree += R(9f, 17f)) { float s = _rnd.Next(2) == 0 ? 1 : -1; var p = a + d * (tree - run) + o * s * (w / 2 + R(2.2f, 4.2f)); if (!road(p, 1.6f) && Shore(p) > 5f && Add(trees[_rnd.Next(trees.Length)], p, R(0, 360)) != null) set++; }
                run += len;
            }
            Debug.Log($"[Town] the walk from the home street to the station: {run:0} m, {set} lanterns, benches and trees along it");
        }

        /// <summary>The harbour as it stays: its two basins with their quays, sheds, cranes and landings; and the lighthouse, on the open shore.</summary>
        void HarbourKept(Vector2 light)
        {
            foreach (float y in new[] { 92f, 188f, 312f, 408f }) Path(Cover.Cobble, 16, new Vector2(-890, y), new Vector2(-590, y));
            Path(Cover.Cobble, 14, new Vector2(-887, 92), new Vector2(-887, 408));
            foreach (var (y, o) in new[] { (84f, -1f), (196f, 1f), (304f, -1f), (416f, 1f) })
            {
                var n = new Vector2(0, -o); float front = y;      // along the quays, looking at the water
                Row(o < 0 ? new Vector2(-870, front) : new Vector2(-620, front), o < 0 ? new Vector2(-620, front) : new Vector2(-870, front), n, Style.port, 5, 5, 8, 2, 4, 0.5f, 4);
                for (float x = -860; x < -620; x += 14) Add("city_bollard", new Vector2(x, y + (o < 0 ? 14.6f : -14.6f)));
                for (float x = -840; x < -640; x += 75) { Add("city_crane", new Vector2(x, y + (o < 0 ? 10 : -10)), o < 0 ? 90 : -90); Add("city_crates", new Vector2(x + 9, y + (o < 0 ? 4 : -4)), R(-20, 20)); Add("city_crates", new Vector2(x - 8, y + (o < 0 ? 3.4f : -3.4f)), R(-20, 110)); }
            }
            places.Add(new Place { name = "the harbor", alias = "port docks quay warehouses cranes", at = new Vector2(-884, 250) });
            // the light stands by the open sea: the spot nearest the drawn one that is some twenty meters in from the water
            var lh = light; float best = 1e9f; for (int a = 0; a < 24; a++) for (float r = 0; r <= 90; r += 3) { var p = light + Dir(a * 15) * r; float s = Shore(p); if (s > 18 && s < 30 && r < best) { best = r; lh = p; } }
            Vector2 sea = Vector2.zero; for (int a = 0; a < 24; a++) { var d = Dir(a * 15); sea -= d * Mathf.Clamp(Shore(lh + d * 40), -60, 60); } sea = sea.sqrMagnitude > 1 ? sea.normalized : Vector2.down;      // (which way the water lies)
            Add("city_lighthouse", lh, Ang(sea)); Path(Cover.Sand, 3, lh - sea * 5, lh - sea * 30);
            places.Add(new Place { name = "the lighthouse", alias = "lighthouse", at = lh - sea * 7 });
            for (int k = 0; k < 5; k++) props.Add(new Prop { id = "p" + props.Count, kind = "city_landing", x = -850 + k * 55, y = k % 2 == 0 ? 178.4f : 321.6f, rot = k % 2 == 0 ? -90 : 90, up = Street - 0.42f, afloat = true });
        }

        /// <summary>The top of the old town's hill: its little square with the statue, as it was.</summary>
        void HilltopKept()
        {
            var top = new Vector2(-1230, 2060);
            strips.Add(new Strip { a = top, b = top + Vector2.right * 0.1f, w = 60, cover = Cover.Cobble });
            Add("city_statue", top + new Vector2(0, 12), -90); for (int k = 0; k < 6; k++) { Add("city_bench_prom", top + Dir(k * 60 + 30) * 19, k * 60 + 30); Add("city_lamp_old", top + Dir(k * 60) * 22, k * 60 + 180); Add("city_cafe_set", top + Dir(k * 60 + 15) * 15, k * 25); }
            places.Add(new Place { name = "the old town", alias = "hilltop old town hill square old lanes", at = top + new Vector2(8, -6) });
        }

        /// <summary>Where a way of the town's own meets the railway on the level: a crossing for people on foot, square to the rails, with a path from either side leading to it (RailCross.cs).</summary>
        void OverTheRails(string name, List<Vector2> line, float w, Cover cover)
        {
            if (!Together.World.Rail.Go) return; var lp = Together.World.Rail.Loops[0]; int n = lp.p.Length; Vector2 Q(int i) { var p = lp.p[((i % n) + n) % n]; return new Vector2(-p.x, -p.z); }
            for (int k = 0; k + 1 < line.Count; k++) for (int i = 0; i < n; i++)
            {
                Vector2 a = line[k], e = line[k + 1] - a, q = Q(i), g = Q(i + 1) - q; if ((q - a).sqrMagnitude > 3600) continue; float den = e.x * g.y - e.y * g.x; if (Mathf.Abs(den) < 1e-4f) continue; var h = q - a; float t = (h.x * g.y - h.y * g.x) / den, u = (h.x * e.y - h.y * e.x) / den; if (t < 0 || t >= 1 || u < 0 || u >= 1) continue;
                if (lp.p[i].y - lp.ground[i] > 3f) continue; float s = (i + u) * lp.step; var c = a + e * t; var o = new Vector2(-g.y, g.x).normalized; if (Vector2.Dot(line[0] - c, o) < 0) o = -o; Together.World.Rail.Cross(name, s);
                foreach (int side in new[] { 1, -1 })
                {
                    var to = c; for (int m = side > 0 ? k : k + 1; m >= 0 && m < line.Count; m -= side) { to = line[m]; if (Mathf.Abs(Vector2.Dot(to - c, o)) > 17f) break; } Vector2 p0 = c + o * side * 6f, p1 = c + o * side * 13f;
                    foreach (var (x, y) in new[] { (p0, p1), (p1, to) }) { Path(cover, w, x, y); props.RemoveAll(r => !r.afloat && Seg(r.P, x, y) < w / 2 + 0.8f); }
                }
                return;
            }
        }
        /// <summary>Nothing paved lies under the rails: what comes near them ends before them (but for the crossings' own few steps).</summary>
        void OffTheRails()
        {
            if (!Together.World.Rail.Go) return; var lp = Together.World.Rail.Loops[0]; int n = lp.p.Length, cut = 0; var keep = new List<Strip>();
            foreach (var s in strips)
            {
                var mid = (s.a + s.b) / 2; float l = (s.b - s.a).magnitude; if (s.cover == Cover.None || s.cover == Cover.Grass || !Together.World.Rail.Near(-mid.x, -mid.y, l / 2 + s.w / 2 + 8f)) { keep.Add(s); continue; }
                bool Clear(Vector2 p) { float b = 1e9f; int at = 0; for (int i = 0; i < n; i++) { float dx = lp.p[i].x + p.x, dz = lp.p[i].z + p.y, d = dx * dx + dz * dz; if (d < b) { b = d; at = i; } } Vector3 q = lp.p[at], r = lp.p[(at + 1) % n], t = lp.p[(at + n - 1) % n]; if (q.y - lp.ground[at] > 3f) return true; var g = new Vector2(t.x - r.x, t.z - r.z).normalized; float off = Mathf.Abs((-p.x - q.x) * g.y - (-p.y - q.z) * g.x), along = l < 0.2f ? 1 : Mathf.Abs(Vector2.Dot((s.b - s.a) / l, g)); return off >= 5.9f + s.w / 2 * along; }
                int m = Mathf.Max(1, Mathf.CeilToInt(l)); int from = -1; var had = new List<(int, int)>(); for (int k = 0; k <= m + 1; k++) { bool ok = k <= m && Clear(Vector2.Lerp(s.a, s.b, k / (float)m)); if (ok && from < 0) from = k; if (!ok && from >= 0) { had.Add((from, k - 1)); from = -1; } }
                if (had.Count == 1 && had[0] == (0, m)) { keep.Add(s); continue; } cut++; foreach (var (i0, i1) in had) if (i1 > i0) keep.Add(new Strip { a = Vector2.Lerp(s.a, s.b, i0 / (float)m), b = Vector2.Lerp(s.a, s.b, i1 / (float)m), w = s.w, cover = s.cover, top = s.top });
            }
            if (cut == 0) return; strips.Clear(); strips.AddRange(keep); Debug.Log($"[Town] {cut} lengths of paving end before the railway");
        }

        /// <summary>The promenade along the beach, which follows the shore, with its palms, lamps, kiosks and parasols; the big wheel behind it.</summary>
        void CoastKept()
        {
            var line = new List<Vector2>();
            for (float y = 1400; y <= 2420; y += 20) { float x = 560; while (x > -500 && Shore(new Vector2(x, y)) < 52) x -= 2; line.Add(new Vector2(x, y)); }
            for (int pass = 0; pass < 3; pass++) for (int i = 1; i + 1 < line.Count; i++) line[i] = new Vector2((line[i - 1].x + line[i].x * 2 + line[i + 1].x) / 4, line[i].y);
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i], b = line[i + 1], d = (b - a).normalized, o = new Vector2(d.y, -d.x);
                Path(Cover.Flag, 11, a, b);
                Add("city_palm_a", a + o * 4.4f, R(0, 360)); Add(i % 2 == 0 ? "city_palm_b" : "city_palm_a", (a + b) / 2 - o * 4.6f, R(0, 360)); Add("city_lamp_prom", (a + b) / 2 + o * 4.2f, Ang(d)); if (i % 2 == 0) Add("city_bench_prom", a + d * 5 + o * 3.4f, Ang(o));
                if (i % 5 == 2) Add("city_kiosk", a - o * 3f + d * 5, Ang(o)); if (i % 6 == 3) Add("city_lifeguard", a + o * 26, Ang(o));
                for (int k = 0; k < 3; k++) Add("city_parasol_beach", a + d * R(0, 18) + o * R(12, 30), R(0, 360));
            }
            places.Add(new Place { name = "the beach", alias = "seaside promenade sand hotels", at = line[12] }); _coast = line;
            OverTheRails("The Promenade", line, 3.4f, Cover.Flag);
            var f = line[26]; var ferris = new Vector2(f.x - 118, f.y + 8);
            strips.Add(new Strip { a = ferris - new Vector2(22, 0), b = ferris + new Vector2(22, 0), w = 40, cover = Cover.Flag });
            Add("city_ferris", ferris, -90); this.ferris = ferris;
            places.Add(new Place { name = "the big wheel", alias = "ferris wheel funfair", at = ferris + new Vector2(0, -12) });
            for (int k = 0; k < 6; k++) Add("city_stall", ferris + new Vector2(-16 + k * 6.4f, -17), 90);
            places.Add(new Place { name = "the beach cable station", alias = "cable car", at = new Vector2(-250, 1952) });
        }
    }
}
