using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Player;
using Together.Restaurant;
using UnityEngine;

namespace Together.AI
{
    /// <summary>Helping in the restaurant: she can read the orders (who, which table, the dish, how patient they still
    /// are), see which plates on the pass are ready and who they are for, and carry one to its table. She notices a new
    /// order, or a plate put up on the pass, when she is in the restaurant herself. She cooks with her usual kitchen
    /// skills; the customers themselves are the game's, not hers to talk to.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> RestaurantTools() => new[]
        {
            Fn("restaurant_look", "Read the restaurant's order tickets: each customer, their table, what they ordered, how patient they still are, and the plates ready on the pass and who they are for."),
            Fn("restaurant_serve", "Take a ready plate from the pass and put it in front of the customer it is for.", ("customer", "who to serve (their name), or empty for whoever has waited longest")),
        };
        static readonly HashSet<string> RestaurantToolNames = new HashSet<string> { "restaurant_look", "restaurant_serve" };

        readonly HashSet<int> _ordersSeen = new HashSet<int>();
        readonly HashSet<string> _platesSeen = new HashSet<string>();

        void RestaurantStart() => StartCoroutine(RestaurantWatch());

        /// <summary>New orders and plates put up on the pass, noticed while she is in the restaurant.</summary>
        System.Collections.IEnumerator RestaurantWatch()
        {
            var wait = new WaitForSeconds(2f);
            while (true)
            {
                yield return wait;
                var site = Restaurants.OpenSite;
                if (!Restaurants.Open || site == null || _me == null) { _ordersSeen.Clear(); _platesSeen.Clear(); continue; }
                if (!site.Inside(_me.transform.position)) continue;
                foreach (var o in Tickets.Orders())
                {
                    if (o.eating || !_ordersSeen.Add(o.id)) continue;
                    Notice($"A new order on the ticket rail in {site.name}: {o.name} at table {o.table} wants the {o.dish}");
                }
                foreach (var (plate, d) in Ready(site))
                {
                    if (!_platesSeen.Add(plate.Key)) continue;
                    Notice($"The {d.dish} for {d.dinerName} (table {d.tableNumber}) is ready on the pass: restaurant_serve takes it to them");
                }
            }
        }

        /// <summary>The plates on the pass that are right for someone waiting, with who they are for.</summary>
        static List<(Vessel plate, Diner d)> Ready(Site site)
        {
            var list = new List<(Vessel, Diner)>();
            var R = Restaurants.Instance;
            if (R == null || site == null) return list;
            var waiting = R.diners.Values.Where(d => d != null && d.phase == Diner.Phase.Waiting && d.dish != null).OrderBy(d => d.patience).ToList();
            var used = new HashSet<string>();
            foreach (var v in Vessel.All)
            {
                if (v == null || v.Key == null || !v.Dishware || v.S.bits.Count == 0 || (v.transform.position - site.PassPoint).magnitude > 1.2f) continue;
                var who = waiting.FirstOrDefault(d => !used.Contains(d.dinerName) && Menu.Judge(v.S, d.dish, out _, out _) == Menu.Verdict.Right);
                if (who == null) continue;
                used.Add(who.dinerName);
                list.Add((v, who));
            }
            return list;
        }

        async Task<string> DoRestaurant(string name, JObject a)
        {
            var site = Restaurants.OpenSite;
            var R = Restaurants.Instance;
            if (!Restaurants.Open || site == null || R == null) return "no restaurant is open just now";
            if (name == "restaurant_look")
            {
                var orders = Tickets.Orders();
                if (orders.Count == 0) return $"{site.name} is open, and nobody is waiting for food";
                var lines = orders.Select(o => $"{o.name}, table {o.table}: {o.dish}" + (o.eating ? " (eating)" : $" (patience {Mathf.RoundToInt(o.patience * 100)}%)"));
                var ready = Ready(site);
                string pass = ready.Count == 0 ? "Nothing ready on the pass." : "Ready on the pass: " + string.Join("; ", ready.Select(r => $"the {r.d.dish} for {r.d.dinerName}"));
                return $"{site.name}, the tickets: " + string.Join("; ", lines) + ". " + pass;
            }
            // restaurant_serve
            var hands = Hands.Instance;
            if (hands == null) return "your hands aren't working";
            if (hands.Held != null) return "you are already holding " + hands.HeldLabel + ": put it down first";
            string want = ((string)a["customer"] ?? "").Trim().ToLowerInvariant();
            var all = Ready(site);
            if (all.Count == 0) return "there is nothing on the pass ready for anyone waiting";
            var pick = want.Length > 0 ? all.FirstOrDefault(r => r.d.dinerName.ToLowerInvariant().Contains(want) || want.Contains(r.d.dinerName.ToLowerInvariant())) : all[0];
            if (pick.plate == null) return $"nothing on the pass is ready for {a["customer"]} (ready: {string.Join(", ", all.Select(r => r.d.dinerName))})";
            var plate = pick.plate; var diner = pick.d;
            var placed = plate.GetComponent<Placed>();
            if (placed == null) return "you couldn't get hold of the plate";
            string dish = diner.dish, who = diner.dinerName;
            // to the pass, and the plate up in the hand
            var t = new Target { name = "the " + dish, kind = "thing", transform = plate.transform, point = plate.transform.position, placed = placed, col = plate.GetComponentInChildren<Collider>() };
            var went = await WalkTo(t, 0.45f);
            if (went.StartsWith("you are")) await StepIn(t, 0.55f, true);
            if (!went.StartsWith("you are") || !Close(t, 0.8f, true, true)) return went.StartsWith("you are") ? "you couldn't reach the pass" : went;
            var got = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            StartCoroutine(hands.AiGrab(placed, ok => got.TrySetResult(ok)));
            if (!await got.Task) return "you couldn't get hold of the " + dish;
            // to their table, and down at their place
            var seat = site.SeatOf(diner.seatKey);
            if (seat == null || diner.phase != Diner.Phase.Waiting) return $"you are holding the {dish}, but {who} isn't sitting waiting any more";
            var table = new Target { name = $"{who}'s table", kind = "thing", transform = seat.table.p != null ? seat.table.p.transform : null, point = seat.stand, placed = seat.table.p, col = seat.table.p != null ? seat.table.p.GetComponentInChildren<Collider>() : null };
            went = await WalkTo(table, 0.5f);
            if (!went.StartsWith("you are")) return $"you are holding the {dish}, but: {went}";
            if (Vector3.Distance(Flat(_me.transform.position), Flat(seat.place)) > 1.3f) return $"you are holding the {dish}, but you couldn't get close enough to {who}'s place";
            _lookPoint = seat.place;
            var down = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            StartCoroutine(hands.AiSetDown(new Vector3(seat.place.x, seat.table.topY + 0.002f, seat.place.z), () => down.TrySetResult(true)));
            await down.Task;
            return $"you put the {dish} in front of {who} at table {diner.tableNumber}";
        }
    }
}
