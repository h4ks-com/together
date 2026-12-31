using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>-tg-restauranttest (with -tg-dinersdir, a folder of avatars for the customers): the restaurant, silent, on
    /// a street of the test's own (saving is off). A starter restaurant goes on an empty plot and is read; every dish on
    /// its menu is cooked for real in its kitchen; a Rush and a Relaxed shift run from open to close; customers walk in,
    /// sit, order, eat, pay and go without going through walls; right, wrong, burnt and half-cooked plates are judged;
    /// someone loses patience; a chair and a table are moved from under customers; a plate is knocked off mid-meal;
    /// closing mid-meal; a guest who joined over the relay serves one; the money adds up and is paid once.</summary>
    public class RestaurantTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[RestaurantTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        static void Note(string what) => Debug.Log("[RestaurantTest] " + what);

        Restaurants R => Restaurants.Instance;
        Site site;
        string me;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            UI.Toasts.Quiet = true;
            Application.targetFrameRate = 60;
            yield return new WaitForSeconds(8f);
            var net = NetGame.Instance;
            me = net != null ? net.playerName : "Player";
            NetGame.AutoWalkPaused = true; World.Door.Tell = true;

            // ---- a starter restaurant on an empty plot
            var doc = Street.Doc;
            Say(doc != null && Street.Root != null, "the street is built");
            if (doc == null) { Debug.Log("[RestaurantTest] done: no street"); yield break; }
            var plot = doc.plots.FirstOrDefault(p => Starter.Fits(p) == null);
            if (plot == null)
            {
                // (none empty: one of the test street's cottages is taken away)
                var e = Street.Editable();
                var c = e.plots.First(p => !p.shop && p.house != null && Starter.Fits(new StreetDoc.Plot { face = p.face, x0 = p.x0, y0 = p.y0, x1 = p.x1, y1 = p.y1 }) == null);
                BuildMode.Instance.TestHouseOut(c.id);      // (the house and what is in it; only in this test's own game)
                yield return new WaitForSeconds(1.5f);
                plot = Street.Doc.plots.First(p => p.id == c.id);
                // (what still stands in the way there, in this test's own game, is put aside too: nothing is saved)
                foreach (var t in Starter.InTheWay(plot)) HouseLayout.Apply(new HouseLayout.State { key = t.key, id = t.catalogueId, present = false }, true);
                yield return new WaitForSeconds(0.5f);
            }
            Note($"plot {plot.id} ({plot.name}, {plot.W:0.#} by {plot.D:0.#} m, facing {plot.face})");
            // (what stood on the plot before the restaurant is not the restaurant's: it is not counted as left behind later)
            var stoodBefore = new HashSet<string>(Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && plot.Contains(PlanDoc.Plan(p.transform.position))).Select(p => p.key));
            string said = Starter.Put(plot.id);
            Say(said == null, "the starter restaurant goes on the empty plot" + (said != null ? ": " + said : ""));
            for (float t = 0; t < 40f && !Starter.Furnished; t += 0.5f) yield return new WaitForSeconds(0.5f);
            plot = Street.Doc.plots.First(p => p.id == plot.id);
            Say(Starter.Furnished && Starter.Things.Count > 60, $"furnished: {Starter.Things.Count} things placed, named {plot.name}");
            var missing = Starter.Things.Where(k => !Placed.All.TryGetValue(k, out var p) || p == null).Count();
            Say(missing == 0, $"every thing placed is there ({missing} missing)");
            var sign = Placed.All.Values.FirstOrDefault(p => p != null && p.catalogueId == Site.SignId && Street.PlotAt(p.transform.position) == plot);
            yield return new WaitForSeconds(1.5f);
            Say(sign != null && sign.GetComponent<OpenSign>() != null, "the Open sign stands there and works as one");
            site = sign != null ? Site.Read(sign) : null;
            Say(site != null, "the restaurant is recognized from its sign: " + site);
            if (site == null) { Debug.Log("[RestaurantTest] done: no restaurant"); yield break; }
            Say(site.tables.Count == 5 && site.seats.Count == 14, $"{site.tables.Count} tables and {site.seats.Count} seats found from what is placed");
            Say(site.cookers.Count >= 2 && site.sinks.Count >= 1 && site.fridges.Count >= 1, $"the kitchen: {site.cookers.Count} stoves, {site.sinks.Count} sinks, {site.fridges.Count} fridges, {site.cupboards.Count} cupboards");
            Say(site.pass != null && site.rail != null && site.fascia != null && site.hasDoor, "the pass, the ticket rail, the name board and the front door");
            Say(site.seats.All(s => site.Inside(s.point)) && site.seats.All(s => s.place.y > site.floorY + 0.6f), "every seat is inside, with its place on a table top");
            // things stand on what they should (nothing floating or sunk)
            int floating = 0;
            foreach (var k in Starter.Things)
            {
                if (!Placed.All.TryGetValue(k, out var p) || p == null || p.catalogueId.StartsWith("lamp_pendant") || p.catalogueId.StartsWith("frame_") || p.catalogueId.StartsWith("hanging_") || p.catalogueId == "clock_wall" || p.catalogueId == Site.FasciaId || p.catalogueId == Site.RailId) continue;
                var b = p.Bounds;
                if (!Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.down, out var hit, 0.4f, ~0, QueryTriggerInteraction.Ignore) || hit.distance > 0.12f) { floating++; if (floating <= 4) Note($"  {p.catalogueId} at {p.transform.position} doesn't stand on anything ({(hit.collider != null ? hit.distance.ToString("0.00") : "nothing below")}); from 1.6 m over it, down: " + string.Join("; ", Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 1.6f, b.center.z), Vector3.down, 3.2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(6).Select(h => $"{(h.collider.GetComponentInParent<Placed>() != null ? h.collider.GetComponentInParent<Placed>().catalogueId : h.collider.name)} at {h.point.y:0.00}"))); }
            }
            Say(floating == 0, $"things stand on the floor, tables and worktops ({floating} not)");

            // ---- the menu: every dish cooked for real in this kitchen
            var menu = Menu.For(site);
            Say(menu.Count >= 8, $"the menu has {menu.Count} dishes: {string.Join(", ", menu.Select(m => m.name + " " + Food.Money(m.price)))}");
            Say(menu.All(m => m.price >= 4.5f && m.price <= 16f && m.price > m.cost * 1.5f), "prices are sensible next to the store's (" + string.Join(", ", menu.Select(m => $"{m.name} {Food.Money(m.cost)}→{Food.Money(m.price)}")) + ")");
            foreach (var dish in menu)
            {
                string key = null;
                yield return Cook(dish.name, "right", k => key = k);
                var st = key != null ? Kitchen.Of(key) : null;
                var v = st != null ? Menu.Judge(st, dish.name, out float q, out string named) : Menu.Verdict.Empty;
                Say(v == Menu.Verdict.Right, $"cooked in the restaurant's kitchen: {dish.name} → \"{(st != null ? Menu.NameOf(st) : "-")}\", {v}");
                if (key != null) Clear(key);
            }

            // ---- no looks: the sign says what is missing, and nothing opens
            var pool = Looks.Pool.ToList();
            Looks.ForgetForTest();
            string refusal = R.OpenShift(sign.key, Shift.Rush, me);
            Say(refusal != null && refusal.Contains(".vrm") && R.shift == null, "with no avatars for customers, no shift opens: \"" + refusal + "\"");
            Looks.ForgetForTest();
            Looks.Choose();
            for (float t = 0; t < 20f && Looks.Pool.Count == 0; t += 0.5f) yield return new WaitForSeconds(0.5f);
            Say(Looks.Pool.Count > 0, $"{Looks.Pool.Count} looks for customers from the test's folder");

            // the host stands in the kitchen (working there)
            StandAt(Kitchen3());

            // ================================================================ a Rush
            Restaurants.RushLength = 240f;
            double walletBefore = Wallet.Mine;
            int resultsBefore = Restaurants.Results.Count;
            refusal = R.OpenShift(sign.key, Shift.Rush, me);
            Say(refusal == null && R.shift != null && R.shift.IsRush, "a Rush shift opens" + (refusal != null ? ": " + refusal : ""));
            if (R.shift == null) { Debug.Log("[RestaurantTest] done: no shift"); yield break; }
            R.shift.nextDinerAt = Time.time + 9999f;      // (the test sends customers in itself)
            for (float t = 0; t < 20f && !R.map.Ready; t += 0.25f) yield return new WaitForSeconds(0.25f);
            Say(R.map.Ready, "the customers' map of the restaurant is drawn");
            Diner.WallCrossings = 0; Diner.Steps = 0;
            float cookedBefore = 0;
            {
                // the kitchen goes three times as fast in a rush
                var pan = Pan("fry");
                var food = FindFood("egg");
                if (pan != null && food != null)
                {
                    Clear(pan.Key);
                    Kitchen.Do("add", new JObject { ["f"] = food.key, ["k"] = pan.Key });
                    yield return null;
                    int ring = RingOf(pan, out var cooker);
                    Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = ring, ["on"] = true });
                    float start = Kitchen.Of(pan.Key).bits.FirstOrDefault()?.cook ?? 0;
                    yield return new WaitForSeconds(3f);
                    cookedBefore = (Kitchen.Of(pan.Key).bits.FirstOrDefault()?.cook ?? 0) - start;
                    Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = ring, ["on"] = false });
                    Clear(pan.Key);
                }
            }

            // -- 1: wrong, burnt and half-cooked plates; then knocked off mid-meal; then the right one
            var d1 = Spawned();
            yield return UntilPhase(d1, Diner.Phase.Waiting, 90f);
            Say(d1 != null && d1.phase == Diner.Phase.Waiting && d1.Seated && d1.dish != null, $"{d1?.dinerName} came in off the street, sat at table {d1?.tableNumber} and ordered the {d1?.dish}");
            if (d1 == null || d1.phase != Diner.Phase.Waiting) { Finish(); yield break; }
            var seat = site.SeatOf(d1.seatKey) ?? R.site.SeatOf(d1.seatKey);
            Say(seat != null && Vector3.Distance(d1.Position, seat.point) < 0.05f, "they sit on their chair's seat");
            Say(Restaurants.View != null && (Restaurants.View["d"] as JArray).Any(x => (string)x["dish"] == d1.dish), "their order is on the tickets");
            string other = menu.First(m => m.name != d1.dish && m.way == "fry").name;
            string wrong = null; yield return Cook(other, "right", k => wrong = k);
            yield return Serve(wrong, seat);
            yield return new WaitForSeconds(2f);
            Say(d1.phase == Diner.Phase.Waiting && R.shift.sentBack == 1, $"a {other} for someone who ordered the {d1.dish} is sent back (sent back {R.shift.sentBack})");
            Take(wrong);
            string burnt = null; yield return Cook(d1.dish, "burnt", k => burnt = k);
            Note($"  the burnt plate: {Menu.NameOf(Kitchen.Of(burnt))}");
            yield return Serve(burnt, seat);
            yield return new WaitForSeconds(2f);
            Say(d1.phase == Diner.Phase.Waiting && R.shift.sentBack == 2, $"a burnt {d1.dish} is sent back");
            Take(burnt);
            string half = null; yield return Cook(d1.dish, "half", k => half = k);
            Note($"  the half-cooked plate: {Menu.NameOf(Kitchen.Of(half))}, quality {Food.Quality(Kitchen.Of(half)):0.00}");
            yield return Serve(half, seat);
            yield return new WaitForSeconds(2f);
            var dishP = Menu.Get(d1.dish);
            Say(d1.phase == Diner.Phase.Eating && d1.poor && Mathf.Abs(d1.price - Mathf.Round(dishP.price * 0.5f * 10f) / 10f) < 0.01f && d1.tip == 0, $"a half-cooked {d1.dish} is eaten, at half price ({Food.Money(d1.price)}) and no tip");
            // knocked off the table mid-meal
            yield return new WaitForSeconds(3f);
            Move(half, seat.place + Vector3.down * (seat.place.y - site.floorY) + (seat.stand - seat.point).normalized * 0.4f);
            yield return new WaitForSeconds(1.5f);
            Say(d1.phase == Diner.Phase.Waiting && d1.plateKey == null && R.shift.served == 0, "a plate knocked off the table mid-meal stops counting as served: they wait again");
            Take(half);
            string right = null; yield return Cook(d1.dish, "right", k => right = k);
            yield return Serve(right, seat);
            yield return new WaitForSeconds(2f);
            Say(d1.phase == Diner.Phase.Eating && !d1.poor && d1.tip > 0, $"the right {d1.dish} is eaten: {Food.Money(d1.price)} and a tip of {Food.Money(d1.tip)}");
            yield return UntilGone(d1, 90f);
            Say(d1 == null, "they ate up, paid and walked out to the street");
            var washed = Placed.All.TryGetValue(right, out var rp) && rp != null && site.sinks.Count > 0 && Vector3.Distance(rp.transform.position, site.sinks[0].Basin) < 0.6f && Kitchen.Of(right).dirty;
            Say(washed, "their dirty plate came back to the sink to be washed");
            Say(R.shift.served == 1 && R.shift.takings > 0, $"one served, {Food.Money(R.shift.takings)} taken, {Food.Money(R.shift.tips)} in tips");

            // -- 2: someone loses patience
            var d2 = Spawned();
            yield return UntilPhase(d2, Diner.Phase.Waiting, 90f);
            if (d2 != null) { d2.patience = 3f; }
            yield return UntilGone(d2, 60f);
            Say(R.shift.walkedOut == 1, $"a customer who waited too long walks out ({R.shift.walkedOut} walked out, streak {R.shift.streak})");

            // -- 3: their chair taken away while they wait; 4: their table moved
            var d3 = Spawned();
            yield return UntilPhase(d3, Diner.Phase.Waiting, 90f);
            if (d3 != null && d3.seatKey != null)
            {
                string chair = d3.seatKey;
                if (Placed.All.TryGetValue(chair, out var cp) && cp != null)      // (taken away altogether, in the test's own street)
                    HouseLayout.Apply(new HouseLayout.State { key = chair, id = cp.catalogueId, present = false, pos = cp.transform.position, rot = cp.transform.rotation }, true);
                yield return new WaitForSeconds(3f);
                Say(d3 != null && d3.seatKey != chair && (d3.phase == Diner.Phase.ToSeat || d3.phase == Diner.Phase.Waiting || d3.phase == Diner.Phase.Queueing) && d3.dish != null, $"a chair taken from under a waiting customer: they get up and find another seat ({d3?.phase}, table {d3?.tableNumber}), still waiting for the {d3?.dish}");
                yield return UntilPhase(d3, Diner.Phase.Waiting, 30f);
                Say(d3 != null && d3.Seated && d3.phase == Diner.Phase.Waiting, "and sit down again");
            }
            var d4 = Spawned();
            yield return UntilPhase(d4, Diner.Phase.Waiting, 90f);
            if (d4 != null && d4.seatKey != null)
            {
                var s4 = R.site.SeatOf(d4.seatKey);
                var table = s4.table.p;
                Move(table.key, table.transform.position + (site.door - table.transform.position).normalized * 0f + Vector3.Cross(Vector3.up, site.outward) * 1.4f);
                yield return new WaitForSeconds(3f);
                Say(d4 != null && d4.dish != null && d4.phase != Diner.Phase.Leaving, $"a table moved from in front of a customer: they cope ({d4?.phase}, table {d4?.tableNumber})");
                yield return UntilPhase(d4, Diner.Phase.Waiting, 30f);
            }
            // serve both so they pay
            foreach (var d in new[] { d3, d4 })
            {
                if (d == null || d.phase != Diner.Phase.Waiting || !d.Seated) continue;
                var s = R.site.SeatOf(d.seatKey);
                string k = null; yield return Cook(d.dish, "right", x => k = x);
                yield return Serve(k, s);
            }
            yield return new WaitForSeconds(3f);
            Say(new[] { d3, d4 }.All(d => d == null || d.phase == Diner.Phase.Eating || d.phase == Diner.Phase.Leaving), "both are served after all");
            // the clock runs out (shortened): those eating finish, then the money is shared
            Note($"waiting for the rush to end ({R.shift.Left:0} s left)");
            R.shift.length = Time.time - R.shift.started + 2f;
            for (float t = 0; t < 120f && R.shift != null; t += 0.5f) yield return new WaitForSeconds(0.5f);
            Say(R.shift == null && Restaurants.Results.Count == resultsBefore + 1, "the rush ends by the clock, and its card is shown once");
            CheckMoney(walletBefore, "rush");
            Say(Diner.WallCrossings == 0 && Diner.Steps > 200, $"customers walked {Diner.Steps} steps and went through a wall {Diner.WallCrossings} times");
            Say(cookedBefore > 0.05f, $"cooking in a rush is faster (an egg cooked {cookedBefore:0.00} in 3 s)");

            // ================================================================ Relaxed, closed mid-meal
            walletBefore = Wallet.Mine;
            resultsBefore = Restaurants.Results.Count;
            refusal = R.OpenShift(sign.key, Shift.Relaxed, me);
            Say(refusal == null && R.shift != null && !R.shift.IsRush && R.shift.length == 0, "a Relaxed shift opens, with no clock");
            if (R.shift == null) { Finish(); yield break; }
            R.shift.nextDinerAt = Time.time + 9999f;
            Say(R.shift.FoodPatience >= 600f && R.shift.CookSpeed == 1f, $"relaxed customers are patient ({R.shift.FoodPatience:0} s) and the kitchen goes at its real pace");
            for (float t = 0; t < 20f && !R.map.Ready; t += 0.25f) yield return new WaitForSeconds(0.25f);
            var e1 = Spawned();
            var e2 = Spawned();
            yield return UntilPhase(e1, Diner.Phase.Waiting, 120f);
            yield return UntilPhase(e2, Diner.Phase.Waiting, 120f);
            if (e1 != null && e1.phase == Diner.Phase.Waiting)
            {
                string k = null; yield return Cook(e1.dish, "right", x => k = x);
                yield return Serve(k, R.site.SeatOf(e1.seatKey));
                yield return new WaitForSeconds(2f);
            }
            Say(e1 != null && e1.phase == Diner.Phase.Eating, $"{e1?.dinerName} is eating the {e1?.dish}");
            // the guest joins (test_restaurant.sh starts one) and serves the other
            Note("waiting for a guest to join");
            for (float t = 0; t < 120f && !(net.InRoom && net.Players.Any(p => p.Key != net.MyId)); t += 0.5f) yield return new WaitForSeconds(0.5f);
            var guest = net.InRoom ? net.Players.FirstOrDefault(p => p.Key != net.MyId).Value : null;
            Say(guest != null, "a guest joined over the relay: " + guest);
            if (guest != null && e2 != null && e2.phase == Diner.Phase.Waiting)
            {
                string k = null; yield return Cook(e2.dish, "right", x => k = x);
                // left on the pass for the guest to take
                var pass = site.PassPoint;
                Move(k, new Vector3(pass.x, site.pass != null ? site.pass.Bounds.max.y + 0.002f : pass.y, pass.z));
                Note($"plate {k} ({e2.dish}) is on the pass for the guest");
                for (float t = 0; t < 90f && e2 != null && e2.phase == Diner.Phase.Waiting; t += 0.5f) yield return new WaitForSeconds(0.5f);
                Say(e2 != null && e2.phase == Diner.Phase.Eating && e2.server == guest, $"the guest served {e2?.dinerName} the {e2?.dish} (served by {e2?.server})");
            }
            // closed while they eat
            yield return new WaitForSeconds(2f);
            var e3 = Spawned();
            yield return new WaitForSeconds(6f);
            R.CloseShift(me + " closed up");
            yield return new WaitForSeconds(1f);
            Say(R.shift != null && R.shift.closing && (e3 == null || e3.phase == Diner.Phase.Leaving) && (e1 == null || e1.phase == Diner.Phase.Eating || e1.phase == Diner.Phase.Leaving), "closed mid-meal: newcomers are sent away, those eating carry on");
            for (float t = 0; t < 300f && R.shift != null; t += 0.5f) yield return new WaitForSeconds(0.5f);
            Say(R.shift == null && Restaurants.Results.Count == resultsBefore + 1, "the relaxed shift finished once everyone had eaten");
            CheckMoney(walletBefore, "relaxed");
            if (guest != null) Say(Restaurants.Results.Last()["workers"].Any(w => (string)w["n"] == guest && (float)w["p"] > 0), "the guest who served was paid a share");
            Say(Diner.WallCrossings == 0, $"no customer went through a wall ({Diner.Steps} steps)");

            // ---- the street editor: the house away, a restaurant by the button, undone and done again
            var bm = BuildMode.Instance;
            string pid = plot.id;
            int On() => Placed.All.Values.Count(p => p != null && p.gameObject.activeInHierarchy && !stoodBefore.Contains(p.key) && Street.Doc.plots.First(x => x.id == pid).Contains(PlanDoc.Plan(p.transform.position)));
            int full = On();
            bm.TestHouseOut(pid);
            yield return new WaitForSeconds(1.5f);
            int bare = On();
            Say(bare == 0, $"the house taken away: its {full} things go with it ({bare} left on the plot)");
            if (bare > 0) Debug.Log("[RestaurantTest]   left: " + string.Join(", ", Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && !stoodBefore.Contains(p.key) && Street.Doc.plots.First(x => x.id == pid).Contains(PlanDoc.Plan(p.transform.position))).Take(24).Select(p => $"{p.catalogueId} {p.key} at {p.transform.position}")));
            bm.TestStarter(pid);
            for (float t = 0; t < 40f && !Starter.Furnished; t += 0.5f) yield return new WaitForSeconds(0.5f);
            yield return new WaitForSeconds(1f);
            int put = On();
            Say(Starter.Furnished && put > 60, $"the street editor's button puts one there, furnished ({put} things)");
            bm.TestStreetUndo(false);
            yield return new WaitForSeconds(1.5f);
            Say(On() == 0 && Street.Doc.plots.First(x => x.id == pid).house == null, $"Ctrl+Z takes it all away again ({On()} left)");
            bm.TestStreetUndo(true);
            yield return new WaitForSeconds(2f);
            Say(On() == put && Street.Doc.plots.First(x => x.id == pid).house != null, $"Ctrl+Y brings it all back ({On()} of {put})");
            Finish();
        }

        void Finish() => Debug.Log(_bad == 0 ? "[RestaurantTest] done: everything right" : $"[RestaurantTest] done: {_bad} wrong");

        void CheckMoney(double before, string kind)
        {
            var card = Restaurants.Results.LastOrDefault();
            if (card == null) { Say(false, "no results card"); return; }
            float takings = (float)card["takings"], tips = (float)card["tips"], costs = (float)card["costs"], net = (float)card["net"];
            float shared = (card["workers"] as JArray).Sum(w => (float)w["p"]);
            Say(Mathf.Abs(Mathf.Max(0, takings + tips - costs) - net) < 0.011f && Mathf.Abs(shared - net) < 0.011f, $"{kind}: takings {Food.Money(takings)} + tips {Food.Money(tips)} - ingredients {Food.Money(costs)} = {Food.Money(net)}, shared {Food.Money(shared)} among {(card["workers"] as JArray).Count}");
            float mine = (card["workers"] as JArray).Where(w => (string)w["n"] == me).Select(w => (float)w["p"]).FirstOrDefault();
            Say(Mathf.Abs((float)(Wallet.Mine - before) - mine) < 0.011f, $"{kind}: my bank went up by my share exactly once ({Food.Money(Wallet.Mine - before)}, share {Food.Money(mine)})");
            int lines = Wallet.MyLog.Count(e => e.why != null && e.why.Contains($"{kind} shift at"));
            Say(lines >= 1, $"{kind}: the payment is in my bank's log ({lines} line(s) so far)");
        }

        // ------------------------------------------------------------------ customers

        Diner Spawned()
        {
            int before = R.shift != null ? R.shift.nextId : 0;
            R.SpawnNow();
            return R.DinerAt(before);
        }

        IEnumerator UntilPhase(Diner d, Diner.Phase p, float secs)
        {
            for (float t = 0; t < secs && d != null && d.phase != p; t += 0.25f) yield return new WaitForSeconds(0.25f);
            if (d != null && d.phase == p && p == Diner.Phase.Waiting) for (float t = 0; t < 10f && d != null && !d.Seated; t += 0.25f) yield return new WaitForSeconds(0.25f);
        }

        IEnumerator UntilGone(Diner d, float secs)
        {
            for (float t = 0; t < secs && d != null; t += 0.25f) yield return new WaitForSeconds(0.25f);
        }

        // ------------------------------------------------------------------ the kitchen, used as anyone would

        Vector3 Kitchen3() { var c = site.cookers.FirstOrDefault(); return c != null ? c.transform.position - c.transform.forward * -1.1f : site.PassPoint; }

        void StandAt(Vector3 at)
        {
            var p = Media.Radio.LocalPlayer();
            if (p == null) return;
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
            p.transform.position = at + Vector3.up * 0.02f;
        }

        Placed FindFood(string id) => Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && p.catalogueId == "food_" + id && site.OnLand(p.transform.position))
            .OrderBy(p => p.key).FirstOrDefault();

        Vessel Pan(string way) => Vessel.All.FirstOrDefault(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && site.OnLand(v.transform.position)
            && (way == "fry" ? v.kind == Vessel.Kind.Pan : way == "boil" ? v.kind == Vessel.Kind.Pot : v.kind == Vessel.Kind.Dish));

        Vessel CleanPlate() => Vessel.All.Where(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && v.kind == Vessel.Kind.Plate && site.OnLand(v.transform.position)
            && v.S.bits.Count == 0 && !v.S.dirty && !R_Uses(v.Key) && Mathf.Abs(v.transform.position.y - (site.floorY + 0.94f)) < 0.2f).OrderBy(v => v.transform.position.y).LastOrDefault();

        bool R_Uses(string key) => R.diners.Values.Any(d => d != null && d.plateKey == key);

        int RingOf(Vessel v, out Cooker cooker)
        {
            foreach (var c in site.cookers) { int i = c.RingNear(v.transform.position, 0.16f); if (i >= 0) { cooker = c; return i; } }
            cooker = site.cookers.First();
            return 0;
        }

        static void Clear(string key)
        {
            var s = Kitchen.Of(key);
            s.bits.Clear(); s.portions?.Clear(); s.dish = null; s.bites = s.bitesOf = 0; s.dirty = false; s.water = 0; s.method = ""; s.quality = 0;
            Kitchen.Touched(key);
        }

        void Move(string key, Vector3 to)
        {
            if (!Placed.All.TryGetValue(key, out var p) || p == null) return;
            HouseLayout.Apply(new HouseLayout.State { key = key, id = p.catalogueId, present = true, pos = to, rot = p.transform.rotation }, true);
        }

        void Take(string key)
        {
            if (key == null || !Placed.All.TryGetValue(key, out var p) || p == null) return;
            Clear(key);
            var spot = site.WashSpot(0) + Vector3.up * 0.05f;
            Move(key, new Vector3(spot.x, spot.y, spot.z));
        }

        IEnumerator Serve(string plate, Site.Seat s)
        {
            if (plate == null || s == null) yield break;
            Move(plate, new Vector3(s.place.x, s.table.topY + 0.002f, s.place.z));
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>Cooks a dish as a player would: ingredients from the larder chopped on the board, into the pan (or the
        /// pot, filled at the tap; or the oven dish, into the oven), the ring lit, heated until it is done (or less, or
        /// more), and served onto a clean plate. Calls back with the plate.</summary>
        IEnumerator Cook(string name, string how, System.Action<string> done)
        {
            var dish = Menu.Get(name);
            var pan = Pan(dish.way);
            var plate = CleanPlate();
            if (pan == null || plate == null) { Note($"  can't cook {name}: {(pan == null ? "no " + dish.way + " vessel" : "no clean plate")}"); done(null); yield break; }
            Clear(pan.Key);
            Vector3 home = pan.transform.position; var homeRot = pan.transform.rotation;
            if (dish.way == "boil" && site.sinks.Count > 0)
            {
                var sink = site.sinks[0];
                Move(pan.Key, sink.Basin + Vector3.up * 0.01f);
                yield return null;
                Kitchen.Do("tap", new JObject { ["s"] = sink.Key, ["on"] = true });
                for (float t = 0; t < 30f && Kitchen.Of(pan.Key).water < 0.6f; t += 0.25f) yield return new WaitForSeconds(0.25f);
                Kitchen.Do("tap", new JObject { ["s"] = sink.Key, ["on"] = false });
                Move(pan.Key, home);
                yield return null;
            }
            // everything got ready first (as a cook would), then into the pan slowest first, so that it is all done together
            var ready = new List<(string key, string id, float t)>();
            foreach (var id in dish.goes)
            {
                var food = FindFood(id);
                if (food == null) { Larder.TopUp(site, new List<Menu.Dish> { dish }, 2); yield return null; food = FindFood(id); }
                if (food == null) { Note($"  no {id} in the larder for {name}"); done(null); yield break; }
                var ing = Cooking.Food.Get(food.catalogueId);
                string fk = food.key; bool cut = Cooking.Food.IsChopped(food.catalogueId);
                if (ing != null && ing.chops && ing.uses == 1 && !cut)
                {
                    var at = food.transform.position;
                    for (int i = 0; i < 4; i++) { Kitchen.Do("chop", new JObject { ["f"] = fk }); yield return null; }
                    yield return null;
                    var bits = Placed.All.Values.Where(p => p != null && p.catalogueId == "food_bits~" + id).OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
                    if (bits == null) { Note($"  chopping {id} left nothing to cook"); done(null); yield break; }
                    fk = bits.key; cut = true;
                }
                float secs = ing == null ? 10f : ing.Seasoning ? 0f : Mathf.Max(3f, ing.seconds * (cut ? 1f : 1.6f));
                ready.Add((fk, id, secs));
            }
            ready = ready.OrderByDescending(r => r.t).ToList();
            float longest = Mathf.Max(1f, ready[0].t);
            string firstId = ready[0].id;
            int added = 0;
            void AddDue(float firstCook)
            {
                while (added < ready.Count && (added == 0 || how != "right" || firstCook >=1f - ready[added].t / longest - 0.02f))
                {
                    Kitchen.Do("add", new JObject { ["f"] = ready[added].key, ["k"] = pan.Key });
                    added++;
                }
            }
            AddDue(0f);
            yield return null;
            Cooker cooker = null; int ring = 0;
            bool oven = dish.way == "bake";
            if (oven)
            {
                cooker = site.cookers.FirstOrDefault(c => c.GetComponent<Openable>() != null && c.GetComponent<Openable>().Insides.Count > 0 && c.RingCount > 1);
                if (cooker == null) { Note("  no oven"); done(null); yield break; }
                var box = cooker.GetComponent<Openable>().Insides[0];
                Move(pan.Key, cooker.transform.TransformPoint(new Vector3(box.center.x, box.min.y + 0.005f, box.center.z)));
                yield return null;
            }
            else
            {
                ring = RingOf(pan, out cooker);
                Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = ring, ["on"] = true });
            }
            var s = Kitchen.Of(pan.Key);
            for (int step = 0; step < 900; step++)
            {
                if (oven) pan.Heat(0.5f, true); else cooker.Heat(0.5f);
                if (step % 10 == 0 && !oven) Kitchen.Do("stir", new JObject { ["k"] = pan.Key });
                var firstBits = s.bits.Where(b => b.id == firstId).ToList();
                if (added < ready.Count) { AddDue(firstBits.Count > 0 ? firstBits.Min(b => b.cook) : 1f); if (step % 20 == 0) yield return null; if (added < ready.Count) continue; }
                var body = s.bits.Where(b => Cooking.Food.Get(b.id) == null || !Cooking.Food.Get(b.id).Seasoning).ToList();
                if (body.Count == 0) break;
                float min = body.Min(b => b.cook), mean = body.Average(b => b.cook);
                if (how == "right" && min >= 0.95f) break;
                if (how == "half" && mean >= 0.45f) break;
                if (how == "burnt" && Cooking.Food.Doneness(s) == 2) break;
                if (step % 20 == 0) yield return null;
            }
            if (!oven) Kitchen.Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = ring, ["on"] = false });
            Kitchen.Do("serve", new JObject { ["k"] = pan.Key, ["to"] = plate.Key });
            yield return null;
            Clear(pan.Key);
            if (oven) Move(pan.Key, home);
            done(plate.Key);
        }
    }

    /// <summary>-tg-restaurantguest: a guest in the restaurant test's room. They see the customers the host's game runs
    /// (moving, sitting), take the plate left on the pass and put it in front of the one waiting for it.</summary>
    public class RestaurantGuestTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[RestaurantGuestTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            UI.Toasts.Quiet = true;
            var net = NetGame.Instance;
            for (float t = 0; t < 90f && (net == null || !net.InRoom); t += 0.5f) { yield return new WaitForSeconds(0.5f); net = NetGame.Instance; }
            Say(net != null && net.InRoom && !net.IsHost, "joined the host's room");
            NetGame.AutoWalkPaused = true;
            var R = Restaurants.Instance;
            for (float t = 0; t < 200f && !(Restaurants.Open && R.diners.Count > 0); t += 0.5f) yield return new WaitForSeconds(0.5f);
            Say(Restaurants.Open && R.diners.Count > 0, $"the restaurant is open here too, with {R.diners.Count} customers");
            if (!Restaurants.Open) { Debug.Log("[RestaurantGuestTest] done: nothing open"); yield break; }
            // seen moving and sitting
            var first = R.diners.Values.First(d => d != null);
            yield return new WaitForSeconds(2f);
            var seated = R.diners.Values.Count(d => d != null && d.Seated);
            Say(R.diners.Values.All(d => d != null && d.Position != Vector3.zero), $"every customer is somewhere ({string.Join(", ", R.diners.Values.Where(d => d != null).Select(d => d.dinerName + " at " + d.Position.ToString("F1") + " " + d.phase))}); {seated} seated");
            // the one waiting for food, and their plate on the pass
            Diner waiting = null; Vessel plate = null; Site site = null;
            for (float t = 0; t < 150f; t += 0.5f)
            {
                site = Restaurants.OpenSite;
                waiting = R.diners.Values.FirstOrDefault(d => d != null && d.phase == Diner.Phase.Waiting && d.Seated && d.dish != null);
                if (waiting != null && site != null)
                    plate = Vessel.All.FirstOrDefault(v => v != null && v.Key != null && v.Dishware && v.S.bits.Count > 0 && Menu.NameOf(v.S) != null && Menu.Judge(v.S, waiting.dish, out _, out _) == Menu.Verdict.Right
                        && (v.transform.position - site.PassPoint).magnitude < 1.2f);
                if (plate != null) break;
                yield return new WaitForSeconds(0.5f);
            }
            Say(plate != null, $"the {waiting?.dish} for {waiting?.dinerName} is on the pass, as this game knows it");
            if (plate == null || site == null) { Debug.Log("[RestaurantGuestTest] done: " + _bad + " wrong"); yield break; }
            var seat = site.SeatOf(waiting.seatKey);
            Say(seat != null, "their seat is known here (table " + waiting.tableNumber + ")");
            if (seat == null) { Debug.Log("[RestaurantGuestTest] done: " + _bad + " wrong"); yield break; }
            // carried over: in the hand, then set down at their place (as hands do), standing beside them
            var meP = Media.Radio.LocalPlayer();
            if (meP != null)
            {
                var cc = meP.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
                meP.transform.position = new Vector3(seat.stand.x, seat.stand.y + 0.02f, seat.stand.z) + (seat.stand - seat.point).normalized * 0.5f;
            }
            yield return new WaitForSeconds(1f);
            var placed = plate.GetComponent<Placed>();
            net.SendHandGrab(placed.key, true);
            yield return new WaitForSeconds(0.4f);
            net.SendHandPlace(new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = new Vector3(seat.place.x, seat.table.topY + 0.002f, seat.place.z), rot = placed.transform.rotation });
            net.SendHandGrab(placed.key, false);
            int id = waiting.id;
            for (float t = 0; t < 20f; t += 0.5f)
            {
                var d = R.DinerAt(id);
                if (d != null && d.phase == Diner.Phase.Eating) break;
                yield return new WaitForSeconds(0.5f);
            }
            var after = R.DinerAt(id);
            Say(after != null && after.phase == Diner.Phase.Eating, $"{after?.dinerName} is eating what this guest served");
            for (float t = 0; t < 400f && Restaurants.Results.Count == 0; t += 1f) yield return new WaitForSeconds(1f);
            Say(Restaurants.Results.Count > 0 && Restaurants.Results.Last()["workers"].Any(w => (string)w["n"] == net.playerName), "the end-of-shift card reached this guest, with their share on it");
            Debug.Log(_bad == 0 ? "[RestaurantGuestTest] done: everything right" : $"[RestaurantGuestTest] done: {_bad} wrong");
        }
    }
}
