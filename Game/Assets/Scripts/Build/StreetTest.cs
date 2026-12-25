using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>Test (-tg-streettest): the street with nobody at the keys. The ground is probed all over for holes and
    /// for its heights (road, kerb, sidewalk, grass); every plot's edging, path and postbox, every house and its doors
    /// are counted; then the map is changed the ways the editor changes it (a plot with its house moved, a road
    /// branched off, bad places refused, a house designed on an empty plot, a house taken away) and looked at again.</summary>
    public class StreetTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what)
        {
            if (!ok) _bad++;
            Debug.Log("[StreetTest] " + (ok ? "ok: " : "WRONG: ") + what);
        }

        static bool Ground(Vector2 plan, out RaycastHit hit)
        {
            var from = PlanDoc.World(plan.x, plan.y, 60f);
            return Physics.Raycast(from, Vector3.down, out hit, 200f, ~0, QueryTriggerInteraction.Ignore);
        }

        static float GroundY(Vector2 plan) => Ground(plan, out var h) ? h.point.y : float.NaN;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            // (and the island, if there is one: until it stands only the street's own ground is laid, 32 m past its land)
            for (float t = 0; Together.Town.Town.One != null && !Together.Town.Town.Ready && t < 120f; t += Time.unscaledDeltaTime) yield return null;
            Street.Show(StreetDoc.Default());      // (the street a new game starts with, whatever this computer has saved)
            yield return null;
            Physics.SyncTransforms();
            var d = Street.Doc;
            Say(d != null && Street.Root != null, $"the street is standing: {Street.Fingerprint()}");
            if (d == null) { Debug.Log("[StreetTest] done, nothing to test"); yield break; }
            var root = Street.Root.transform;
            int chunks = root.Find("Ground").childCount, lamps = root.Find("Lamps").childCount;
            Say(chunks > 4, $"{chunks} pieces of land, {lamps} lamps, {root.Find("Things").childCount} trees and things, drains {(root.Find("Drains") != null ? "in" : "MISSING (no model?)")}");
            Say(lamps >= 6, "lamps stand along the road");

            // ---- heights across the road, at its middle
            var road = d.roads[0];
            var (mid, dir) = road.Along(road.Length * 0.37f);
            var n = new Vector2(-dir.y, dir.x);
            float yRoad = GroundY(mid), yGutter = GroundY(mid + n * (road.Half - 0.15f)), yKerb = GroundY(mid + n * (road.Half + 0.1f)), yWalk = GroundY(mid + n * (road.Half + 1f)), yGrass = GroundY(mid - n * (road.Half + 4f));
            Say(Mathf.Abs(yRoad - StreetDoc.RoadZ) < 0.005f && Mathf.Abs(yGutter - StreetDoc.RoadZ) < 0.005f, $"the road lies at {yRoad:0.000} (gutter {yGutter:0.000})");
            Say(Mathf.Abs(yKerb - StreetDoc.GroundZ) < 0.005f && Mathf.Abs(yWalk - StreetDoc.GroundZ) < 0.005f, $"curb top {yKerb:0.000}, sidewalk {yWalk:0.000}: a step of {(yWalk - yRoad) * 100:0} cm up from the road");
            Say(!float.IsNaN(yGrass), $"grass beyond the far sidewalk at {yGrass:0.000}");

            // ---- no holes: all over the mapped land and out into the hills
            var land = StreetBuilder.LastLand;
            var rnd = new System.Random(3);
            int holes = 0, probes = 0; float worst = 0, worstIsle = 0; Vector2 worstAt = default, worstIsleAt = default;
            var ext = land.ext; bool isle = Together.World.Ground.HasIsland;
            for (int i = 0; i < 4000; i++)
            {
                var p = new Vector2(Mathf.Lerp(land.ext.x0 - 60, land.ext.x1 + 60, (float)rnd.NextDouble()), Mathf.Lerp(land.ext.y0 - 60, land.ext.y1 + 60, (float)rnd.NextDouble()));
                probes++;
                if (!Ground(p, out var hit)) { holes++; if (holes < 6) Debug.Log($"[StreetTest] hole at {p}"); continue; }
                bool inHome = p.x > StreetDoc.Home.x0 && p.x < StreetDoc.Home.x1 && p.y > StreetDoc.Home.y0 && p.y < StreetDoc.Home.y1;
                if (inHome || hit.collider.GetComponentInParent<Placed>() != null || Street.PlotAt(p) != null) continue;
                if (Together.World.Ground.Is(hit.collider) && d.Field(p) > StreetDoc.Walk + 0.05f || hit.collider.transform.IsChildOf(root) && hit.collider.name.StartsWith("Land_"))      // (the lawns are the ground's own, World/Ground.cs; the paving the street's)
                {
                    // (with the island, the street's map rules from eight metres in from the edge of its land; across those eight
                    // metres the ground eases into the island's, and beyond them it is the island's: GroundTest and BridgeTest see to that)
                    float inside = Mathf.Min(Mathf.Min(p.x - ext.x0, ext.x1 - p.x), Mathf.Min(p.y - ext.y0, ext.y1 - p.y));
                    float want = land.Z(p), off = Mathf.Abs(hit.point.y - want);
                    if (isle && inside < 8f) { if (off > worstIsle) { worstIsle = off; worstIsleAt = p; } }
                    else if (off > worst) { worst = off; worstAt = p; }
                }
            }
            Say(holes == 0, $"{probes} probes of the ground: {holes} holes");
            Say(worst < 0.13f, $"the ground is where the map says, to {worst * 100:0.0} cm (worst at {worstAt}){(isle ? $"; from eight meters in from the edge of the street's land (nearer the edge, and beyond it, the island's ground: up to {worstIsle * 100:0} cm from the street's old hills, at {worstIsleAt})" : "")}");
            // the seam with the first house's garden, along its hedge
            int seam = 0;
            for (float x = StreetDoc.Home.x0 - 1; x <= StreetDoc.Home.x1 + 1; x += 0.9f)
                foreach (float y in new[] { StreetDoc.Home.y0 - 0.05f, StreetDoc.Home.y0 + 0.05f })
                    if (!Ground(new Vector2(x, y), out var h2) || h2.point.y < StreetDoc.GroundZ - 0.3f) seam++;
            Say(seam == 0, $"the sidewalk meets the yard along the front hedge with no gap ({seam} gaps)");
            var gate = StreetBuilder.HomeGate;
            Say(Mathf.Abs(d.Field(gate) - StreetDoc.Walk) < 0.3f, $"your front gate (x {gate.x:0.00}) opens onto the sidewalk ({d.Field(gate):0.00} m from the road's edge)");

            // ---- the plots
            foreach (var p in d.plots)
            {
                var holder = root.Find("Plot " + p.name);
                bool edging = holder != null && holder.Find("Edging_" + p.id) != null, path = holder != null && holder.GetComponentsInChildren<MeshRenderer>().Any(r => r.name.StartsWith("Path_"));
                bool box = holder != null && holder.Find("Postbox_" + p.id) != null;
                var house = Street.HouseOf(p.id);
                int doors = house != null ? house.GetComponentsInChildren<Door>().Length : 0;
                bool roof = house != null && house.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Roof_pitched");
                float reach = d.Field(p.Gate);
                bool ok = (p.edge == "none" || edging) && path && box && (p.house == null || (house != null && doors >= 5 && roof)) && reach < StreetDoc.Walk + 0.2f;
                Say(ok, $"{p.name} ({p.W:0}x{p.D:0} m, gate {p.face}, {p.edge}): edging {(edging ? "up" : "none")}, path {(path ? "laid" : "MISSING")}, mailbox {(box ? "in" : "MISSING")}, gate {reach:0.00} m from the road's edge" +
                        (p.house != null ? $"; house {(house != null ? "standing" : "MISSING")}, {doors} doors, pitched roof {(roof ? "on" : "MISSING")}" : p.shop ? "; the store" : "; no house"));
                if (house != null)
                {
                    var plan = p.shop ? Supermarket.Plan(p) : p.Doc; var r0 = plan.rooms[0];
                    float fy = GroundY(new Vector2((r0.x0 + r0.x1) / 2, (r0.y0 + r0.y1) / 2));
                    var room = HousePlan.At(PlanDoc.World((r0.x0 + r0.x1) / 2, (r0.y0 + r0.y1) / 2, 1f));
                    Say(fy > 2f && room != null, $"   its {r0.name}: roof over it at {fy:0.00}, known as \"{room?.FullName}\"");
                    var front = p.Front();
                    Say(front.HasValue, $"   front door at {(front.HasValue ? front.Value.ToString() : "none")}, in line with the gate at {p.Gate}");
                }
            }
            var names = Door.All.Select(x => x.name).ToList();
            Say(names.Distinct().Count() == names.Count, $"{names.Count} doors in the world, every one with a name of its own");
            Say(!HouseBuilder.Yours && YourHouse.Site == null, "your own house is as it was (the house as built)");

            // ---- the supermarket: everything on show, three things off the shelves, paid for at a till, bagged
            var shopT = root.GetComponentsInChildren<ShopFloor>(true).FirstOrDefault()?.transform;
            var floor = ShopFloor.Current;
            var goods = shopT != null ? shopT.GetComponentsInChildren<ShopGood>() : new ShopGood[0];
            var tills = shopT != null ? shopT.GetComponentsInChildren<ShopTill>() : new ShopTill[0];
            var homeGoods = goods.Where(g => g.id.StartsWith(Together.Cooking.Wares.Home)).ToArray();
            goods = goods.Where(g => !g.id.StartsWith(Together.Cooking.Wares.Home)).ToArray();
            int kinds = goods.Select(g => g.id).Distinct().Count(), all = Together.Cooking.Food.All.Count();
            Say(shopT != null && kinds >= all - 5 && tills.Length == 5 && floor != null && floor.aisles.Count == 6, $"the supermarket: {kinds} of {all} kinds of food on show ({goods.Length} things), {tills.Length} places to pay, {(floor != null ? floor.aisles.Count : 0)} aisles, {(floor != null ? floor.trolleys.Count : 0)} carts, name board {(shopT != null && shopT.Find("Name board") != null ? "up" : "MISSING")}");
            if (floor != null) foreach (var a in floor.aisles) Debug.Log($"[StreetTest]   aisle {a.number}: {a.name}, {goods.Concat(homeGoods).Count(g => g.where == "aisle " + a.number)} things on its shelves");
            if (floor != null) Debug.Log("[StreetTest]   by place: " + string.Join("; ", goods.GroupBy(g => g.where).Select(x => $"{x.Key} {x.Count()}")));
            if (goods.Length > 2 && tills.Length > 0)
            {
                int floating = 0; var floats = new List<string>();
                foreach (var g in goods)
                {
                    var rs = g.GetComponentsInChildren<Renderer>(); var gb = rs[0].bounds; foreach (var r in rs) gb.Encapsulate(r.bounds);
                    // (down from its middle to a little under its bottom: a shelf, a crate's floor, or what it is heaped on)
                    var under = Physics.RaycastAll(gb.center, Vector3.down, gb.extents.y + 0.1f, ~0, QueryTriggerInteraction.Ignore);
                    if (!under.Any(h => !h.collider.transform.IsChildOf(g.transform))) { floating++; if (floats.Count < 12) floats.Add(g.id + " (" + g.where + ")"); }
                }
                Say(floating <= goods.Length / 8, $"{goods.Length - floating} of {goods.Length} things on show rest on something" + (floats.Count > 0 ? "; not resting: " + string.Join(", ", floats) : ""));
                double had = Together.Cooking.Wallet.Mine;
                goods[0].Use(null); goods[goods.Length / 2].Use(null); goods[goods.Length - 1].Use(null);
                int gaps = floor != null ? floor.GapCount : 0;
                float owed = ShopBasket.Total; int before = Placed.All.Count;
                var till = tills.First(t => !t.self);
                till.Use(null);
                yield return new WaitForSeconds(1f);
                double after = Together.Cooking.Wallet.Mine;
                bool bag = Placed.All.Values.Any(pl => pl != null && pl.catalogueId == "paper_bag" && Vector3.Distance(pl.transform.position, till.bag) < 0.6f);
                Say(System.Math.Abs((had - after) - owed) < 0.005 && ShopBasket.Things.Count == 0 && bag && Placed.All.Count == before + 4, $"three things came to {Together.Cooking.Food.Money(owed)}: wallet {Together.Cooking.Food.Money(had)} -> {Together.Cooking.Food.Money(after)}, paper bag at the register {(bag ? "with" : "MISSING,")} {Placed.All.Count - before - 1} things in it, at height {till.bag.y:0.00}");
                // the bag picked up takes its shopping with it (Hands.TakeContents, as the hand does), then lets it go
                var bagP = Placed.All.Values.FirstOrDefault(pl => pl != null && pl.catalogueId == "paper_bag" && Vector3.Distance(pl.transform.position, till.bag) < 0.6f);
                if (bagP != null)
                {
                    var rid = new List<(Placed p, Transform parent)>(); var offs = new List<Collider>();
                    Together.Player.Hands.TakeContents(bagP, rid, offs);
                    Say(rid.Count == 3 && rid.All(r => r.p.transform.IsChildOf(bagP.transform)), $"picking up the paper bag takes the {rid.Count} things in it along");
                    foreach (var (r, parent) in rid) if (r != null) r.transform.SetParent(parent, true);
                    foreach (var c in offs) if (c != null) c.enabled = true;
                    // the bin: a bag with shopping in it is unpacked first; an empty one goes in
                    bool fullOk = Together.Cooking.Kitchen.Binnable(bagP, out var whyNot);
                    string ek = HouseLayout.NewKey();
                    HouseLayout.Apply(new HouseLayout.State { key = ek, id = "paper_bag", present = true, pos = floor.door - floor.inward * 6f, rot = Quaternion.identity }, true);
                    yield return null;
                    Placed.All.TryGetValue(ek, out var empty);
                    bool emptyOk = Together.Cooking.Kitchen.Binnable(empty, out _);
                    Say(!fullOk && whyNot != null && emptyOk, $"the trash can: a paper bag with shopping in it {(fullOk ? "WOULD GO IN" : "is refused (" + whyNot + ")")}; an empty one {(emptyOk ? "goes in" : "is REFUSED")}");
                    HouseLayout.Apply(new HouseLayout.State { key = ek, id = "paper_bag", present = false }, true);
                }
                int restocked = floor != null ? floor.Restock() : 0;
                Say(gaps == 3 && restocked == 3 && floor.GapCount == 0, $"taking them left {gaps} gaps on the shelves; filling the shelves put {restocked} back");
                // a trolley: taken from the row, pushed, let go of by the bay (back in the row)
                var stand = floor != null ? floor.trolleys.FirstOrDefault(t => t != null && t.gameObject.activeInHierarchy) : null;
                if (stand != null)
                {
                    // (trolleys left out by an earlier day are saved where they were: count only this one)
                    var outBefore = ShopTrolley.All.Where(x => x != null && x.gameObject.activeInHierarchy).ToList();
                    var standAt = stand.transform.position;
                    stand.Use(null);
                    yield return null;
                    var mine = ShopTrolley.Mine;
                    Say(mine != null && ShopBasket.Max == 60, $"took a cart from the row: {(mine != null ? "pushing it, room for " + ShopBasket.Max : "NOT pushing one")}");
                    if (mine != null)
                    {
                        mine.transform.position = standAt;      // (nobody really pushes it here: let go of it back by its row)
                        mine.LetGo();
                        yield return new WaitForSeconds(1f);
                        var outs = ShopTrolley.All.Where(x => x != null && x.gameObject.activeInHierarchy && !outBefore.Contains(x)).ToList();
                        string which = string.Join("; ", outs.Select(x => { var pl = x.GetComponent<Placed>(); return $"{(pl != null ? pl.key : x.name)} at {x.transform.position}"; }));
                        Say(ShopTrolley.Mine == null && mine == null && outs.Count == 0, $"let go of it by the bay: {(mine == null ? "back in the row" : "STILL OUT")}{(outs.Count > 0 ? "; out besides: " + which : "")} ({outBefore.Count} left out before, not counted)");
                    }
                }
                // a trolley left by the bay with a bag in it stays; the bag taken out, it goes back in the row by itself
                if (floor != null)
                {
                    string tk = HouseLayout.NewKey(), bk = HouseLayout.NewKey();
                    HouseLayout.Apply(new HouseLayout.State { key = tk, id = "sm_trolley", present = true, pos = floor.trolleyBay, rot = Quaternion.LookRotation(floor.inward) }, true);
                    yield return null;
                    Placed.All.TryGetValue(tk, out var tp);
                    var tt = tp != null ? (tp.GetComponent<ShopTrolley>() ?? tp.gameObject.AddComponent<ShopTrolley>()) : null;
                    bool made = tt != null;      // (asked now: once it is back in the row it is gone)
                    if (tt != null) HouseLayout.Apply(new HouseLayout.State { key = bk, id = "paper_bag", present = true, pos = tt.BagSpot, rot = tt.transform.rotation }, true);
                    float wait = ShopTrolley.ParkSeconds + 2.5f;
                    yield return new WaitForSeconds(wait);
                    bool stayed = tp != null && tp.gameObject.activeInHierarchy;
                    HouseLayout.Apply(new HouseLayout.State { key = bk, id = "paper_bag", present = false }, true);
                    yield return new WaitForSeconds(wait);
                    bool back = tp == null || !tp.gameObject.activeInHierarchy;
                    Say(made && stayed && back, $"a cart by the bay with a bag in it {(stayed ? "stays" : "WENT BACK with the bag in it")}; the bag taken out, {(back ? "it goes back in the row by itself" : "it is STILL OUT")}");
                    if (!back && tp != null) HouseLayout.Apply(new HouseLayout.State { key = tk, id = "sm_trolley", present = false }, true);
                }
                Debug.Log("[StreetTest] the store's guide:\n" + floor?.Guide());

                // ---- the Home section: homeware on aisle 6's shelves, furniture on the floor, rugs, things on the wall
                var W = Together.Cooking.Wares.Home;
                int shelfKinds = homeGoods.Where(g => g.where == "aisle 6").Select(g => g.id).Distinct().Count();
                var floorGoods = homeGoods.Where(g => g.where.StartsWith("the furniture corner")).ToList();
                var rugGoods = homeGoods.Where(g => g.where.StartsWith("the rugs")).ToList();
                var wallGoods = homeGoods.Where(g => g.where.StartsWith("on the right-hand wall")).ToList();
                Say(shelfKinds >= 100 && floorGoods.Count >= 25 && rugGoods.Count >= 2 && wallGoods.Count >= 5 && floor.aisles.Any(a => a.number == 6 && a.name == "Home"),
                    $"the Home section: {shelfKinds} kinds of homeware on aisle 6, {floorGoods.Count} pieces of furniture standing, {rugGoods.Count} rugs, {wallGoods.Count} things on the wall");
                Debug.Log("[StreetTest]   furniture: " + string.Join(", ", floorGoods.Take(40).Select(g => { var w = Together.Cooking.Wares.Get(g.id); return w.name + " " + Together.Cooking.Food.Money(w.price); })));
                Debug.Log("[StreetTest]   on aisle 6, a few: " + string.Join(", ", homeGoods.Where(g => g.where == "aisle 6").Select(g => g.id).Distinct().Take(30).Select(id => { var w = Together.Cooking.Wares.Get(id); return w.name + " " + Together.Cooking.Food.Money(w.price); })));
                int homeFloat = 0; var homeFloats = new List<string>();
                foreach (var g in homeGoods.Where(g => !wallGoods.Contains(g)))
                {
                    var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                    var gb = rs[0].bounds; foreach (var r in rs) gb.Encapsulate(r.bounds);
                    var under = Physics.RaycastAll(gb.center + Vector3.up * 0.05f, Vector3.down, gb.extents.y + 0.15f, ~0, QueryTriggerInteraction.Ignore);
                    if (!under.Any(h => !h.collider.transform.IsChildOf(g.transform))) { homeFloat++; if (homeFloats.Count < 10) homeFloats.Add(g.id.Replace(W, "") + " (" + g.where + ")"); }
                }
                Say(homeFloat <= homeGoods.Length / 10, $"{homeGoods.Length - homeFloat} of {homeGoods.Length} Home things rest on something" + (homeFloats.Count > 0 ? "; not resting: " + string.Join(", ", homeFloats) : ""));
                // (no two pieces of furniture stand in each other)
                int clash = 0; var clashes = new List<string>();
                for (int i = 0; i < floorGoods.Count; i++)
                    for (int k = i + 1; k < floorGoods.Count; k++)
                    {
                        var a = floorGoods[i].GetComponentInChildren<Collider>(); var b = floorGoods[k].GetComponentInChildren<Collider>();
                        if (a == null || b == null) continue;
                        var ab = a.bounds; ab.Expand(-0.04f);
                        if (ab.Intersects(b.bounds)) { clash++; if (clashes.Count < 6) clashes.Add(floorGoods[i].id.Replace(W, "") + " / " + floorGoods[k].id.Replace(W, "")); }
                    }
                Say(clash == 0, $"no two pieces of furniture stand in each other{(clash > 0 ? ": " + clash + ", " + string.Join("; ", clashes) : "")}");
                // a mug and a chair, paid for at a till: the mug in a paper bag, the chair on the floor by the till
                var mug = homeGoods.FirstOrDefault(g => Together.Cooking.Wares.Get(g.id).Bagged && g.id.Contains("mug")) ?? homeGoods.FirstOrDefault(g => Together.Cooking.Wares.Get(g.id).Bagged);
                var chair = floorGoods.FirstOrDefault(g => g.id.Contains("chair")) ?? floorGoods.FirstOrDefault();
                if (mug != null && chair != null)
                {
                    Together.Cooking.Wallet.Earn(Together.Net.NetGame.Instance.playerName, 50f, "the test");      // (enough for a chair)
                    yield return null;
                    double had2 = Together.Cooking.Wallet.Mine;
                    mug.Use(null); chair.Use(null);
                    float owed2 = ShopBasket.Total;
                    bool chairShows = chair.GetComponentsInChildren<Renderer>().Any(r => r.enabled);
                    var till2 = tills.Last(t => !t.self);
                    string chairModel = chair.id.Replace(W, ""), mugModel = mug.id.Replace(W, "");
                    till2.Use(null);
                    yield return new WaitForSeconds(1.5f);
                    double after2 = Together.Cooking.Wallet.Mine;
                    var bought = Placed.All.Values.Where(pl => pl != null && pl.catalogueId == chairModel && Vector3.Distance(pl.transform.position, till2.customer) < 4.5f).ToList();
                    var mugBag = Placed.All.Values.Any(pl => pl != null && pl.catalogueId == mugModel && Vector3.Distance(pl.transform.position, till2.bag) < 0.6f);
                    float chairY = bought.Count > 0 ? bought[0].Bounds.min.y : 99f;
                    Say(System.Math.Abs((had2 - after2) - owed2) < 0.005 && mugBag && bought.Count == 1 && Mathf.Abs(chairY - (floor.centre.y - 1f)) < 0.08f && chairShows,
                        $"a {Together.Cooking.Wares.Get(mug.id).name} and a {Together.Cooking.Wares.Get(chair.id).name} came to {Together.Cooking.Food.Money(owed2)} (wallet {Together.Cooking.Food.Money(had2)} -> {Together.Cooking.Food.Money(after2)}): the mug {(mugBag ? "in a paper bag at the register" : "NOT BAGGED")}, the chair {(bought.Count == 1 ? $"on the floor {Vector3.Distance(bought[0].transform.position, till2.customer):0.0} m from the register's customer side, its bottom {(chairY - (floor.centre.y - 1f)) * 100f:0} cm off the floor" : "MISSING (" + bought.Count + ")")}; the one on show {(chairShows ? "stays on show" : "WENT")}");
                    foreach (var pl in bought) HouseLayout.Apply(new HouseLayout.State { key = pl.key, id = pl.catalogueId, present = false }, true);
                }
                int unpriced = Together.Cooking.Wares.AllSold().Count(id => Together.Cooking.Wares.PriceOf(id) <= 0f);
                var sample = new[] { "mug", "dining_chair_wood", "sofa_01", "bed_double", "wardrobe_double", "lamp_floor_paper", "tv_flat", "plant_monstera" };
                Say(unpriced == 0, $"every one of the {Together.Cooking.Wares.AllSold().Count()} things for sale has a price: " + string.Join(", ", sample.Select(id => $"{Together.Cooking.Wares.NameOf(id)} {Together.Cooking.Food.Money(Together.Cooking.Wares.PriceOf(id))}")));
            }

            // ---- which way the models face
            foreach (var id in new[] { "street_postbox", "street_gate", d.lamp, "street_lamp_crook" })
            {
                var prefab = StreetBuilder.Prefab(id);
                if (prefab == null) { Say(false, $"no model for {id}"); continue; }
                bool marked = prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name.EndsWith("__at_front"));
                Debug.Log($"[StreetTest] {id}: front mark {(marked ? "found" : "none (taken as forward)")}");
            }
            var pb = root.Find("Plot " + d.plots[0].name)?.Find("Postbox_" + d.plots[0].id);
            if (pb != null)
            {
                var mark = pb.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("__at_front"));
                var want = PlanDoc.World(d.plots[0].Out.x, d.plots[0].Out.y, 0).normalized;
                if (mark != null) { var f = mark.position - pb.position; f.y = 0; Say(Vector3.Dot(f.normalized, want) > 0.9f, $"the mailbox on {d.plots[0].name} faces the road ({Vector3.Dot(f.normalized, want):0.00})"); }
            }

            // ---- changing the map, as the editor does
            float t0 = Time.realtimeSinceStartup;
            var e = Street.Editable();
            var moved = e.plots.First(p => p.house != null);
            string movedId = moved.id; var was = Street.HouseOf(movedId).GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Roof_pitched").bounds.center;
            moved.x0 -= 1.5f; moved.x1 -= 1.5f; var plan2 = PlanDoc.FromJson(moved.house); plan2.Shift(-1.5f, 0); moved.house = plan2.ToJson();
            Say(e.Problem(moved) == null, $"moving {moved.name} 1.5 m along: {e.Problem(moved) ?? "allowed"}");
            Street.Commit(e);
            yield return null;
            var now = Street.HouseOf(movedId).GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Roof_pitched").bounds.center;
            Say(Mathf.Abs((now.x - was.x) - 1.5f) < 0.01f, $"its house went with it ({now.x - was.x:0.00} m in the world), rebuilt in {(Time.realtimeSinceStartup - t0) * 1000:0} ms with the street");

            e = Street.Editable();
            var bad = new StreetDoc.Road { id = "x", pts = { new Vector2(10, -40), new Vector2(10, 10) } };
            e.roads.Add(bad);
            Say(e.Problem(bad) != null, $"a road through your yard: {e.Problem(bad) ?? "ALLOWED"}");
            e.roads.Remove(bad);
            var onRoad = new StreetDoc.Plot { id = "y", x0 = 0, y0 = -25, x1 = 12, y1 = -12 };
            Say(e.Problem(onRoad) != null, $"a plot across the road: {e.Problem(onRoad) ?? "ALLOWED"}");
            // a side road off the far side of the lane, past the last plot, with a dead end
            float yc = road.pts[0].y;
            var side = new StreetDoc.Road { id = e.NewId("road"), w = 5f, bulbB = true, pts = { new Vector2(74, yc), new Vector2(74, yc - 30), new Vector2(86, yc - 44) } };
            e.roads.Add(side);
            Say(e.Problem(side) == null, $"a side road with a bend and a dead end: {e.Problem(side) ?? "allowed"}");
            var np = new StreetDoc.Plot { id = e.NewId("plot"), name = "Number 12", x0 = 54, y0 = yc - 44, x1 = 69.5f, y1 = yc - 25 };
            e.FaceRoad(np);
            Say(e.Problem(np) == null, $"a new plot beside it: {e.Problem(np) ?? "allowed"}, gate to the {np.face}");
            e.plots.Add(np);
            t0 = Time.realtimeSinceStartup;
            Street.Commit(e);
            yield return null;
            Physics.SyncTransforms();
            float ms = (Time.realtimeSinceStartup - t0) * 1000;
            d = Street.Doc;
            float yJ = GroundY(new Vector2(74, yc - 3.5f)), yEnd = GroundY(new Vector2(86, yc - 44)), yBulbEdge = GroundY(new Vector2(86 + 5.5f, yc - 44));
            Say(Mathf.Abs(yJ - StreetDoc.RoadZ) < 0.005f, $"the junction is road all the way across (no curb through it): {yJ:0.000}; rebuilt in {ms:0} ms");
            Say(Mathf.Abs(yEnd - StreetDoc.RoadZ) < 0.005f && Mathf.Abs(yBulbEdge - StreetDoc.RoadZ) < 0.005f, $"the dead end has its turning circle (road 5.5 m out from the end: {yBulbEdge:0.000})");

            // ---- a house designed on the new plot with the floor plan tools' own steps
            YourHouse.Work(np.id);
            var site = YourHouse.Editable();
            Say(YourHouse.Site == np.id && site.rooms.Count == 0 && PlanDoc.Plot.x0 > 54, $"the floor plan tools are on {np.name}: land {PlanDoc.Plot.x0:0.00}..{PlanDoc.Plot.x1:0.00}, {site.rooms.Count} rooms yet");
            var ra = PlanOps.NewRoom(site, site.storeys[0].id, 57, yc - 40, 63, yc - 35);
            var rb = PlanOps.NewRoom(site, site.storeys[0].id, 57, yc - 35, 60, yc - 32);
            var door = PlanOps.Make(site, "door", ra, np.face, np.face == 'N' || np.face == 'S' ? 61.5f : yc - 37.5f, false);
            door.id = site.NewId("door_");
            site.openings.Add(door);
            string cant = PlanOps.CantPlace(site, door), wrong = PlanOps.Problem(site);
            YourHouse.Commit(site, true);
            yield return null;
            var built = Street.HouseOf(np.id);
            Say(built != null && cant == null && wrong == null, $"two rooms and a front door drawn (L-shaped): door {cant ?? "fine"}, plan {wrong ?? "fine"}; house {(built != null ? "standing" : "MISSING")}; names {ra.id}, {rb.id}, {door.id}");
            if (built != null)
            {
                var roof = built.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.name == "Roof_pitched");
                Say(roof != null && roof.sharedMesh.triangles.Length / 3 >= 12, $"its roof: {(roof != null ? roof.sharedMesh.triangles.Length / 3 : 0)} faces over the L, top at {(roof != null ? roof.GetComponent<Renderer>().bounds.max.y : 0):0.00}");
                Say(Street.Plot(np.id).Front().HasValue, $"the path runs to its door at {Street.Plot(np.id).Front()}");
            }
            YourHouse.Work(null);
            Say(YourHouse.Site == null && PlanDoc.Plot.x0 < -13 && !YourHouse.On, "the tools are back on your own house, untouched");
            Street.SetHouse(np.id, null);
            yield return null;
            Say(Street.HouseOf(np.id) == null && Street.Plot(np.id) != null, "the house taken away again; the plot stays");
            names = Door.All.Select(x => x.name).ToList();
            Say(names.Distinct().Count() == names.Count, $"{names.Count} doors, still each its own");
            Debug.Log($"[StreetTest] the street now: {Street.Fingerprint()}");
            Debug.Log($"[StreetTest] done, {_bad} wrong");
        }
    }
}
